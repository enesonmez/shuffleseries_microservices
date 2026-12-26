# Task 8.1: Bilet Ekonomisi (Economy Servisi)

## Ne Yaptık?

* **Yeni servis:** `ShuffleSeries.Economy`, port 5015, kendi veritabanı `shuffleseries_economy`. Oyunlaştırma (8.2) ve Premium (8.3) de buraya eklenecek.
* **Bakiye:** `GET /api/tickets/balance`. İlk çağrı cüzdanı açar.
* **Kurallar:** `GET /api/tickets/rules`. Mobil 3, 14 ve 15 gibi sayıları artık kendi içinde tutmaz.
* **Harcama:** iç gRPC `TicketGrpc.SpendTicket`. Gateway'de rotası yoktur; Task 4.2b'de Shuffle Engine çağıracak.
* **Olaylar:** Oy verilince ödül sayılır, hesap silinince bütün bilet verisi kalıcı silinir.

| Kullanıcı | Bilet |
| :-- | :-- |
| Misafir | Toplam 3, yenilenmez, başka yolla kazanamaz |
| Yeni hesap | 14 gün sınırsız (balayı) |
| Balayından sonra | Günde 15, artanı ertesi güne kalmaz; 3 oyda +3, günde en fazla 9 |
| Premium | Sınırsız |

## Nasıl Çalışıyor?

```mermaid
sequenceDiagram
    participant M as Mobil
    participant S as Shuffle Engine (4.2b)
    participant E as Economy
    M->>M: Sıradaki kartı hemen gösterir
    M->>S: Kart gösterildi (anahtar)
    S->>E: SpendTicket(anahtar) + kullanıcının token'ı
    alt Anahtar daha önce geldi
        E-->>S: spent, güncel bakiye (bilet düşmez)
    else Bilet var
        E->>E: 1 bilet düş, anahtarı yaz (tek transaction)
        E-->>S: spent, güncel bakiye
    else Bilet yok
        E-->>S: spent = false (anahtar yazılmaz)
    end
```

## Neden Yaptık?

* **Neden bilet olayla düşmüyor?** Olay saniyeler sonra işlenir. Hızlı kaydıran kullanıcı bu sürede bakiyesinden fazla kart görürdü.
* **Neden kimlik gRPC'de de token'dan okunuyor?** İstek `user_id` taşısaydı, iç ağdaki her hata başkasının biletini harcayabilirdi.
* **Neden `UserRegisteredEvent` dinlenmiyor?** Olay 10 saniyeye kadar gecikir. Hesap açan misafir bu sürede sınırsız yerine "0 bilet" görürdü. Token'daki `is_guest` aynı bilgiyi hemen verir.
* **Neden gece çalışan iş yok?** Kota, günün ilk isteğinde yenilenir. Uygulamayı açmayan kullanıcı için hiçbir şey çalışmaz, geciken iş yüzünden kimse biletsiz kalmaz.
* **Neden kurallar önbellekte?** Her istek okur, yılda birkaç kez değişir. Süreç belleğinde 1 dakika durur. Redis tek satır için yeni bir bağımlılık olurdu. Cüzdan önbelleğe alınmaz.
* **Neden `RatedMedia`?** Oy değiştirmek veya listeden silip yeniden oylamak ikinci kez ödüle sayılmasın diye. Balayında oylanan içerik de yazılır.

## Hangi Pattern'leri Kullandık?

* **Idempotency Key:** Yanıtı kaybolan istek aynı anahtarla tekrar gönderilir, bilet bir kez düşer.
* **Optimistic Concurrency (`xmin`) ve yeniden deneme:** Aynı cüzdana aynı anda gelen isteklerden yavaş olan, güncel bakiyeyle baştan çalışır.
* **Inbox:** Aynı oy olayı iki kez gelse de bir kez sayılır.
* **Lazy Renewal:** Kota zamanlayıcıyla değil, kullanıldığı anda yenilenir.
* **Append-only kurallar:** Değişiklik yeni satırdır, eskisi geçmiş olarak kalır. SQL örneği: [db-design.md](../db-design.md) §6.1.

## Tehditler ve Önlemler

| Tehdit | Önlem |
| :-- | :-- |
| Başkasının biletini okuma veya harcama | Hiçbir istek kullanıcı kimliği almaz |
| Aynı anda çok istekle fazla harcama | `xmin`, son savunma olarak veritabanında `CHECK >= 0` |
| Oylamayla sınırsız bilet | İçerik başına bir kez, günde en fazla 9 |
| Dışarıdan harcama | Gateway rotası yok, port yayınlanmaz, gRPC yine de token ister |
| Silinen hesaptan kalan veri | `ON DELETE CASCADE`; geç gelen oy hiçbir şey yazmaz |

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Economy/ShuffleSeries.Economy.Tests
```

```bash
dotnet test ShuffleSeries.Economy/ShuffleSeries.Economy.IntegrationTests
```

Bütün yığın ayaktayken:

```bash
python3 e2e_tests/test_economy_api_gateway.py
```

Elle denemek için: `ShuffleSeries.Economy.Api.http`.

| Senaryo | Beklenen |
| :--- | :--- |
| Misafir 4 kart görür | 3'ü geçer, 4.'sü geçmez; ertesi gün de yenilenmez |
| Misafir hesap açar, hemen bakiye sorar | Sınırsız, 14 gün |
| Aynı anahtar aynı anda 10 kez | 1 bilet düşer |
| Aynı anda 5 kart, 3 bilet | Tam 3'ü geçer |
| Yetersiz kalan anahtar, bilet gelince | Geçer |
| Gece yarısı (UTC) | Günlük 15'e döner, kazanılan kalır |
| Bir günde 12 içerik oylanır | 9 bilet |
| Aynı içerik 3 kez oylanır | 1 oy sayılır |
| Hesap silinir, sonra oy gelir | Hiçbir satır kalmaz |
| Token'sız gRPC, bozuk anahtar | `Unauthenticated`, `InvalidArgument` |
| Eksi değerli kural veya günlük sınırı aşan ödül | Veritabanı reddeder |

## Bilinmesi Gerekenler

* **Bugün bilet harcayan kimse yok.** Harcama Task 4.2b ile bağlanır. gRPC, testlerde ve yerel Docker ağında gerçek token'la denendi; dışarı kapalı olduğu için E2E'de yoktur.
* **Oy olayını yayınlayan da yok.** Task 7.2, `MediaRatedEvent`'i `shuffleseries.userlibrary` exchange'ine yayınlayınca ödül kendiliğinden çalışır.
* **Balayının son anı:** Balayında gösterilip ertesi gün bildirilen kart 1 bilet düşürebilir.
* **`IsPremium`** son görülen token'dan yazılır ve yalnızca oylama ödülünü etkiler. Harcamada her zaman o anki token geçerlidir.
* **İstekler sırayla gönderilmeli (4.2b, mobil 3.3):** Aynı anda 5 kart bildirilince sonuç doğrudur, ama kaybeden istekler yeniden çalışır ve loga ortalama 9 hata satırı düşer. 30 paralel istekte yaklaşık yarısı `Aborted` alır; aynı anahtarla tekrar güvenlidir.
* **Ölçüm (yerel Docker, 20 paralel istek):** Harcamaların yarısı 7 ms, %95'i 13 ms içinde bitti; balayındaki kullanıcıda 3 ve 5 ms.
* **Sonraki görevler:** Onaysız 3 gün (2.9), ödüllü reklam (8.4) ve balayının tekrar alınmasını önleme (8.5) bu servise eklenir.
