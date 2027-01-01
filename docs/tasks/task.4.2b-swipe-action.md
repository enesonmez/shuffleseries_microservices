# Task 4.2b: Swipe Arenası ve Bilet Harcama

## Ne Yaptık?

* **`POST /api/shuffle/swipe-action`:** Kaydırmayı bildirir. Yeni kart gösterildiyse 1 bilet düşer, ekrandan giden kart 24 saat gelmez.
* **Listem muafiyeti:** "İzleyeceklerim" ve "İzlediklerim"deki yapımlar rulette çıkmaz.
* **`LibraryGrpc.GetSavedTitles`:** Library'nin yeni iç gRPC ucu. Gateway'de rotası yoktur.
* **`ShuffleSwipedEvent`:** Her kaydırma outbox üzerinden yayınlanır. Dinleyeni Task 9.1 ile gelecek.

Kartlar mobile yine mevcut `GET /api/shuffle/...` uçlarından gider. `swipe-action` kart döndürmez.

## Nasıl Çalışıyor?

```mermaid
sequenceDiagram
    participant M as Mobil
    participant S as Shuffle Engine
    participant L as User Library
    participant E as Economy
    M->>S: GET /movies?count=5 (ücretsiz)
    S->>L: GetSavedTitles (kullanıcının token'ı)
    S-->>M: 5 kart, listedekiler hariç
    M->>M: Sıradaki kartı hemen gösterir
    M->>S: POST /swipe-action (anahtar)
    S->>S: Eski kartı 24 saat beklet, olayı outbox'a yaz
    S->>E: SpendTicket(anahtar)
    S-->>M: ticket: spent + güncel bakiye
```

İstek: `{ "idempotencyKey", "mediaId", "action", "newCardShown" }`. `action`: 1 geçildi, 2 listeye eklendi, 3 izlendi.

| Durum | `mediaId` + `action` | `newCardShown` | Bilet |
| :-- | :-- | :-- | :-- |
| Çevir, Keşfetmeye devam | boş | `true` | 1 |
| Geç veya İzledim, yeni kart geldi | dolu | `true` | 1 |
| Geç, yeni kart gelmedi | dolu | `false` | 0 |
| Listeme ekle | dolu (2) | `false` | 0 |

`ticket` yalnızca yeni kart gösterildiyse doludur.

## Neden Yaptık?

* **Neden listeyi olayla kopyalamadık?** Library olay yayınlamıyor ve silmeyi doğrudan SQL ile yapıyor. Kopya için outbox, silme olayı ve eski verinin aktarımı gerekirdi; yine de 10 saniyeye kadar eski kalırdı.
* **Neden sağa kaydırmada listeye mobil ekliyor?** `POST /api/library/watchlist` zaten var ve tekrar edilebilir. Shuffle Engine ekleseydi iki servise yazan, yarıda kalabilen bir istek olurdu.
* **Neden bilet bitince hata dönmüyor?** Kaydırma yine de işlenmiştir. Mobil `spent: false` görünce bilet bitti ekranını açar; aynı anahtar sonra kullanılabilir.
* **Neden üç eylem de bekleme listesine yazıyor?** Listeye ekleme isteği yoldayken çekilen destede aynı kart çıkmasın diye.
* **Neden bilet en son düşüyor?** Önceki adımlar tekrar edilebilir. Yarıda kalan istek aynı anahtarla baştan gönderilir; bir olay ve bir bilet üretir.

## Hangi Pattern'leri Kullandık?

* **Idempotency Key:** Tek anahtar hem bileti hem olayı korur.
* **Transactional Outbox:** Olay önce PostgreSQL'e yazılır, 10 saniyelik iş RabbitMQ'ya iletir. Serviste entity olmadığı için satırı `ShuffleOutbox` yazar.
* **Graceful Degradation:** Library kapalıyken kart gelmeye devam eder; Redis kapalıyken bilet yine düşer.
* **Circuit Breaker:** Library üst üste yanıt vermezse 5 saniye boyunca hiç sorulmaz, kartlar beklemeden gelir.
* **Token Forwarding:** İç servisler kullanıcıyı isteğin içinden değil, iletilen token'dan öğrenir.

## Tehditler ve Önlemler

| Tehdit | Önlem |
| :-- | :-- |
| Başkasının listesini okuma, biletini harcama | Hiçbir iç istek kullanıcı kimliği taşımaz; token'ı her servis kendisi doğrular |
| Aynı isteği tekrarlayarak çift harcama | Anahtar başına bir bilet |
| Uydurma kimliklerle Redis'i doldurma | Kullanıcı başına en yeni 128 kayıt (6 KB), 24 saat ömür, saniyede 100 istek sınırı |
| Token'ın loga düşmesi | Token komut nesnesinde yer almaz; E2E sonrası üç servisin loglarında token bulunmadı |

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.IntegrationTests
dotnet test ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.IntegrationTests
python3 e2e_tests/test_shuffle_engine_api_gateway.py
```

| Senaryo | Beklenen |
| :-- | :-- |
| Misafir üç kart gösterir | Bakiye 2, 1, 0 |
| Dördüncü kart | `200`, `spent: false` |
| Aynı anahtar üç kez | Bir bilet, bir outbox satırı |
| Geçilen kart | Sonraki destede yok |
| Listeye eklenen yapım | Destede yok; listeden silinince geri gelir |
| Başka kullanıcı | Aynı yapımı görmeye devam eder |
| Anahtar boş, `mediaId` var `action` yok, bilinmeyen `action` | 400 |
| Token yok, `shuffle:basic` yetkisi yok | 401, 403 |
| Library gRPC ucuna Gateway'den erişim | 404 |

**Kesinti (yerel Docker, servis donduruldu veya durduruldu):**

| Kapalı servis | Sonuç |
| :-- | :-- |
| User Library | Kart gelir. İlk istekler 1 saniye uzar, devre kesici açılınca gecikme kalkar |
| Economy | 503, en çok 3 saniye. Servis dönünce aynı anahtar bileti bir kez düşer |
| Redis | Yedek deste gelir, bilet yine düşer (entegrasyon testi) |

**Ölçüm (yerel Docker, 5 kartlık deste, boş liste):** Art arda isteklerde ortanca süre değişmedi (1,2 ms), %95'lik süre 1,6 ms'den 2,0 ms'ye çıktı.

**Yük testi (yerel Docker, servis başına 1 çekirdek):** İlk sürümde üç sorun bulundu ve düzeltildi.

| Ölçüm | Önce | Sonra |
| :-- | :-- | :-- |
| 8 saniyelik kaydırma yükünden kalan olaylar | Saniyede 11'i gönderiliyordu | Yük bitince 0,6 saniyede bitti |
| Library donmuşken kart hızı (100 paralel istek) | 100/sn, toparlanmıyor | Yaklaşık 3 saniye sonra 1.700/sn |
| Kullanıcı başına en çok Redis belleği | 232 KB | 6 KB |

| Listedeki yapım | Tek kullanıcı (ortanca) | 20 paralel istek |
| :-- | :-- | :-- |
| 0 | 2,2 ms | 1.351/sn |
| 1.000 | 4,7 ms | 928/sn |
| 5.000 | 11,3 ms | 227/sn |
| 20.000 | 38,7 ms | 20/sn |

## Bilinmesi Gerekenler

* **Günde 128'den fazla kart geçen kullanıcıda** en eski kartlar 24 saat dolmadan dönebilir.
* **Değiştirilmiş bir istemci gösterdiği kartı bildirmeyebilir.** Kart çekmek bilinçli olarak ücretsizdir.
* **Bu kaçak ölçülür, engellenmez (karar, 01.01.2027).** `shuffle.cards.drawn` çekilen, `shuffle.cards.shown` bildirilen kartları sayar; ikincisinin `ticket.spent` etiketi biletin düşüp düşmediğini söyler. Dürüst istemcide de çekilen sayısı fazladır, çünkü kartlar önden çekilir. Bu yüzden oranın kendisine değil, zamanla büyümesine bakılır.
* **Kart çekme, kullanıcı başına dakikada 30 istekle sınırlıdır (`CardDrawLimiter`, Gateway).** Amaç bilet kaçağı değil, bir botun kataloğu kopyalamasıdır. Kova 30 istek alır, 2 saniyede 1 dolar; fazlası `429` ve `Retry-After` alır. `swipe-action` bu sınırın dışındadır: bildirim reddedilseydi bilet düşmezdi.
* **Çekerken bakiye kontrolü yapılmaz.** Bakiye yalnızca istemci bildirince düşer; bildirmeyen istemcinin bakiyesi hiç azalmaz ve kontrolden geçer. Kontrol yalnızca dürüst kullanıcıya takılırdı.
* **Sınırın açığı:** Çok sayıda misafir hesabı açan bot sınırı katlar. Sayaç Gateway'in belleğindedir; birden fazla Gateway kopyası çalışırsa sınır da o kadar katlanır.
* **Sayaçlar kimin kaçırdığını göstermez.** Kullanıcı kimliği etiket yapılmadı: her kullanıcı ayrı bir zaman serisi olurdu ve kimlik kişisel veridir.
* **Sayaçlar henüz bir yerde toplanmıyor.** OTLP ile gönderilir, ama toplayıcı ve panel Task 10.1 ile gelecek.
* **`ShuffleSwipedEvent` bugün dinlenmiyor.** Task 9.1'e kadar yayınlanan olaylar saklanmaz.
* **Çok büyük listeler yavaştır.** Her çekiliş kullanıcının bütün liste kimliklerini okur. Bugün katalog küçük olduğu için sorun değil; Task 3.7'den önce düzeltilecek.
* **Sonraki görev:** Listemden Shuffle ve Seri Film Kuralı, Task 4.2c.
