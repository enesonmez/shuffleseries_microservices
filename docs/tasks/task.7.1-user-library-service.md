# Task 7.1: İzleyeceklerim ve İzlediklerim (UserLibrary Servisi)

## Ne Yaptık?

* **Yeni servis:** `ShuffleSeries.UserLibrary`, port 5014, kendi veritabanı `shuffleseries_library`.
* **İki liste, altı uç:** `/api/library/watchlist` ve `/api/library/watched` için `GET`, `POST`, `DELETE`. Misafirler de liste tutar; hesaba dönüşünce `UserId` değişmediği için liste aynen kalır.
* **Catalog ile eşitleme:** Kaydedilen içerik Catalog'da değişince liste güncellenir, silinince listeden kalkar.
* **Hesap silme:** Kullanıcının bütün satırları kalıcı silinir. Bu madde Task 7.2'deydi; arada kişisel veri kalmasın diye buraya alındı.
* **Ortak kod:** ShuffleEngine'deki inbox servisi, kuyruk hata kuralı ve dil seçme sırası `Shared.Core`'a taşındı. ShuffleEngine'in davranışı değişmedi.

## Nasıl Çalışıyor?

```mermaid
sequenceDiagram
    participant M as Mobil
    participant L as UserLibrary
    participant C as Catalog
    participant R as RabbitMQ
    M->>L: POST /watchlist { mediaId, moodId }
    alt İçeriği ilk kez biri kaydediyor
        L->>C: gRPC: içeriği getir
        C-->>L: ad, afiş, tür, platform...
    end
    L-->>M: 204
    M->>L: GET /watchlist
    L-->>M: Sayfa (yalnızca kendi veritabanından)
    C->>R: İçerik değişti veya silindi
    R->>L: Kopyayı tazele veya gizle
```

| İçerik şu an | `POST /watchlist` | `POST /watched` | `DELETE /watchlist/{id}` | `DELETE /watched/{id}` |
| :-- | :-- | :-- | :-- | :-- |
| Listede yok | Ekler | İzlendi kaydeder | Etkisiz | Etkisiz |
| İzleyeceklerim'de | Etkisiz | Taşır | Siler | Etkisiz |
| İzlediklerim'de | Geri taşır | Etkisiz | Etkisiz | Siler |

Dört yazma ucu da 204 döner.

## Neden Yaptık?

* **Neden içeriğin kopyasını tutuyoruz?** İstemci okusa 20 satır için 20 istek gerekirdi. Her listelemede gRPC çağırsak Catalog durunca liste de açılmazdı. Kopya sayesinde liste tek veritabanından gelir; bedeli birkaç saniyelik gecikmedir.
* **Neden platform ve ruh hali adı yanıtta yok?** Mobil bu listeleri zaten Catalog'dan alıyor. Kimlik döndüğümüz için bir ad değiştiğinde hiçbir satır eskimez.
* **Neden tekrar eden istek hata almıyor?** Yanıtı ağda kaybolan telefon isteği yeniden gönderir. 409 veya 404 görse, doğru yaptığı işlemi geri alırdı.
* **Neden tek tablo?** Tekil indeks `(UserId, MediaId)`, bir içeriğin iki listede birden olmasını veritabanında engeller. Taşımak tek bir güncellemedir.
* **Neden silinen içerik gizleniyor?** Katalogdaki bir düzeltme, kullanıcının izleme geçmişini geri dönülmez biçimde silmemeli.
* **Neden ayrı bir izin yok?** Dört rolün de alacağı bir izin hiçbir şeyi ayırmaz. Kimlik token'dan okunur ve her sorgu `UserId` ile süzülür.
* **Neden Redis yok?** Liste, indeksli iki sorgudur. Redis bir bağımlılık daha ekler, bugün bir şey kazandırmaz.

## Hangi Pattern'leri Kullandık?

* **Event-Carried State Transfer:** Başka servisin verisinin, ihtiyaç kadar yerel kopyası.
* **Inbox:** Aynı olay iki kez gelse de bir kez işlenir.
* **Optimistic Concurrency (`xmin`):** Aynı içeriğin iki güncellemesi yarışırsa eski veri yazılmaz.
* **İki tekrar (`DbUpdateException`):** Aynı anda gelen istek tekil indekse çarpar, yeniden çalışır ve satırı bulur. İki tekrar gerekir, çünkü istek önce içeriğin kopyası, sonra kullanıcının kendi satırı için yarışı kaybedebilir.
* **gRPC deadline:** Catalog yanıt vermezse yeni içerik en çok 3 saniyede 503 alır.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.Tests
```

```bash
dotnet test ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.IntegrationTests
```

Bütün yığın ayaktayken:

```bash
python3 e2e_tests/test_user_library_api_gateway.py
```

Elle denemek için: `ShuffleSeries.UserLibrary.Api.http`.

| Senaryo | Beklenen |
| :--- | :--- |
| Aynı içerik iki kez eklenir | 204, tek satır, sıra değişmez |
| Aynı anda on ekleme, iki kullanıcı | Hepsi 204, kullanıcı başına tek satır |
| Başkasının içeriğini silme | 204, kayıt yerinde durur |
| Bilinmeyen içerik veya bağımsız olmayan bölüm | 404 `LIBRARY_MEDIA_NOT_FOUND` |
| `type=books`, boş kimlik | 400 |
| Bütün 4xx yanıtları | 1 saniyenin altında |
| Catalog'da ad değişir | Listede yeni ad |
| Catalog'da dizi silinir | Dizi ve bölümleri listeden kalkar, satırlar veritabanında kalır |
| Hesap silinir | Satırlar kalıcı silinir |
| Catalog kapalı | Liste, taşıma ve silme çalışır; yeni içerik 503 `CATALOG_UNAVAILABLE` |
| Kesintide gelen güncelleme | Catalog dönünce işlenir |

## Bilinmesi Gerekenler

* **Catalog kesintisi, yerel Docker yığınında ölçüldü:**

  | Durum | Yeni içerik ekleme | Liste, taşıma |
  | :--- | :--- | :--- |
  | Catalog donmuş | 503, 3,1 sn | 30-110 ms |
  | Catalog durdurulmuş | 503, 30 ms | 30 ms |
  | 30 sn kesintiden sonra | Catalog döndükten 0,4 sn sonra çalışır | Etkilenmez |

* **Yeni başlayan servis yavaştır:** Konteynerler yeni açıldığında ilk ekleme 2,5 saniye sürdü, sonrakiler 70 ms'nin altında.
* **Misafir temizliği:** Identity, 60 gün kullanılmayan misafirleri silerken `UserAccountDeletedEvent` yayınlamıyor. Bu misafirlerin satırları burada sahipsiz kalır. Düzeltmesi ayrı bir Identity işinde (`refactor.identity-guest-purge-events`).
* **Task 7.2 için:** Oy, `LibraryItem`'a iki sütun olarak eklenir. Listeden çıkarma doğrudan SQL ile silinir ve olay üretmez; Task 4.2b rulet muafiyetini olayla tutacaksa bu değişmelidir.
