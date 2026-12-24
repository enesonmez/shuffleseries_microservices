# Task 4.4: Redis Çökünce Kart Sunmaya Devam Etme

## Ne Yaptık?

* **Yedek deste ("Günün Popülerleri"):** Her pod, tür başına en yüksek skorlu 100 yapımın kart içeriğini bellekte tutar. Redis'e ulaşılamadığında veya havuz boşken kartlar buradan gelir; yanıtta `isFallback: true` olur.
* **Devre kesici:** Redis çağrıları art arda hata verirse 15 saniye boyunca Redis'e hiç gidilmez.
* **Hemen hata veren Redis istemcisi (tüm servisler):** Bağlantı yokken komutlar artık beklemiyor.
* **Kuyruk mesajları kaybolmuyor:** Kesintide gelen mesaj DLQ'ya düşmez, Redis dönünce işlenir.
* **Bir hata düzeltmesi:** Hatalı istekler (400, 403, 404) Redis sağlamken bile 2,6 saniye sürüyordu.

## Ölçüm

Yerel Docker yığınında, aynı istekler öncesinde ve sonrasında:

| İstek | Redis | Önce | Sonra |
| :--- | :--- | :--- | :--- |
| Kart | Kapalı | 10 sn, sonra 500 | 200, yaklaşık 10 ms |
| Kart | Donmuş | 9-10 sn, sonra 500 | 200; ilk istek 2-3 sn, sonrakiler yaklaşık 10 ms |
| Catalog, Gateway üzerinden | Kapalı | 6-7 sn | Yaklaşık 10 ms |
| Catalog, Gateway üzerinden | Donmuş | 7 sn | İlk istek 1,6 sn, sonrakiler yaklaşık 10 ms |
| 403, 404 | Açık | 2,6 sn | Yaklaşık 10 ms |

Kapalı Redis'te 25 istekten biri 758 ms sürdü; nedenini araştırmadık.

## Nasıl Çalışıyor?

```mermaid
flowchart LR
    A[Kart isteği] --> B{Devre kapalı mı?}
    B -- Evet --> C[Redis ile normal deste]
    B -- Hayır --> E[Yedek deste<br/>pod belleği]
    C -- Redis hatası veya boş havuz --> E
    C --> D[isFallback: false]
    E --> F[isFallback: true]
```

Yedek destede:

| Kural | Durum |
| :--- | :--- |
| Platform, ruh hali, yıl, `minRating`, `excludeIds`, softmax seçimi | Aynen çalışır |
| 24 saatlik cooldown ve ilgi vektörü | Uygulanmaz, ikisi de Redis'te |
| Premium kontrolü | Token'daki izne bakar |
| Bilinmeyen dizi veya içerik | Yine 404; kaynak, son bilinen dizinde aranır |

## Neden Yaptık?

* **Neden içerik de bellekte?** Aday dizini yalnızca skorlama alanlarını tutuyordu, kartın başlığı ve afişi Redis'teydi. Redis yokken dizin tek başına işe yaramaz.
* **Neden hem FailFast hem devre kesici?** FailFast, bağlantının koptuğu bilindiğinde beklemeyi sıfırlar. Redis donduğunda ise bağlantı açık görünür ve her istek zaman aşımını bekler; bu pencereyi devre kesici kapatır.
* **Neden dizin yenilenirken diğerleri eski veriyi kullanıyor?** Hepsi kilitte beklese, donmuş Redis'te sıradaki her istek 2 saniyeyi tek tek öderdi.
* **Neden hatalı istekler yavaştı?** Kuyruk için yazılan "3 kez yeniden dene" kuralı geneldi. Wolverine onu HTTP'den gelen sorgulara da uyguluyordu. Kural artık yalnızca `IIntegrationEvent` işleyen handler'larda.
* **Neden mesajlar için `AndPauseProcessing` kullanmadık?** Kesinti testinde dinleyici bir daha açılmadı: duraklatma, onu isteyen mesajın bitmesini bekliyor. Bunun yerine mesaj 5 saniye bekletilip kuyruğa geri konuyor. Bu sırada onaylanmadığı için pod çökse de kuyrukta kalır.

## Hangi Pattern'leri Kullandık?

* **Circuit Breaker ve Fallback (Polly):** `RedisStoreGuard`. Paket eklemedik; Polly, `Microsoft.Extensions.Http.Resilience` ile geliyor. Devrenin açılıp kapanması kendiliğinden loglanır.
* **Port/Adapter:** Application katmanı yalnızca `IShuffleStoreGuard` arayüzünü bilir, Redis'i ve Polly'yi bilmez.
* **Stale-While-Revalidate:** Dizin yenilenirken eski kopya kullanılır.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Tests
```

```bash
dotnet test ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.IntegrationTests
```

Elle denemek için yerel yığında Redis'i durdurup kart iste, sonra yeniden başlat:

```bash
docker stop shuffleseries_redis
```

```bash
docker start shuffleseries_redis
```

| Senaryo | Beklenen |
| :--- | :--- |
| Redis donmuşken altı kart endpoint'i | 200, `isFallback: true` |
| Redis donmuşken bilinmeyen içerik | 404 |
| Kesintide gelen abonelik mesajı | Redis dönünce işlenir |
| 20 iş hatası (404) | Devre açılmaz |
| Beşinci Redis hatasından sonra | Redis'e gidilmez |
| 400, 403, 404 yanıtları | 1 saniyenin altında |

## Bilinmesi Gerekenler

* Kesinti bittikten sonra normal kartlara dönüş, devre açıksa en çok 15 saniye sürer.
* Kesinti sırasında başlayan bir pod'un yedek destesi yoktur; 503 `SHUFFLE_POOL_NOT_READY` döner.
* Kesintide aboneliğini iptal eden kullanıcı, token'ı bitene kadar (en çok 60 dakika) VIP görebilir. Yeni abone ise token'ı yenilenene kadar göremez.
* Redis yeniden başlarken gelen çıkış ve parola değiştirme istekleri artık beklemeden hata verir. Eskiden kısa kesintiyi bekleyerek atlatabiliyorlardı.
