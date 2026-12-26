# Fix: Yarıda Kalan Olayların Kaybolması (Inbox)

## Ne Yaptık?

* **Hata:** Bir pod olayı "işleniyor" diye işaretleyip bitiremeden ölürse, RabbitMQ aynı olayı hemen başka bir pod'a verir. Inbox bunu tekrar sanıp atlıyor, mesaj onaylanıp siliniyordu. İş hiç yapılmıyordu.
* **Düzeltme:** Inbox artık iki durumu ayırır.

| Inbox kaydı | Eskiden | Şimdi |
| :-- | :-- | :-- |
| Olay bitmiş | Atlanır | Atlanır |
| İşaretli, bitmemiş, 2 dakikadan yeni | Atlanır, **olay kaybolur** | Mesaj 5 saniye sonra kuyruğa döner |
| İşaretli, bitmemiş, 2 dakikadan eski | Yeniden işlenir | Yeniden işlenir |

* **Kapsam:** Kod `Shared.Core`'da olduğu için olay dinleyen bütün servisler düzelir: Shuffle Engine, User Library ve Economy. Servislerde değişiklik gerekmedi.

## Neden Yaptık?

* **Ne kaybolabilirdi?** Hesap silme (KVKK), Premium abonelik, oy ve katalog güncellemeleri. Hata log'da "duplicate skipped" diye göründüğü için fark edilmezdi.
* **Ne zaman olur?** Dağıtım sırasında kapanan pod, bellek yetmezliği ya da kısa bir veritabanı kesintisi. Kesintide sunucu `INSERT`'i kaydeder ama yanıtı ulaşmaz; olay işaretli kalır.
* **Neden hemen yeniden işlemiyoruz?** İşaretin sahibi yaşıyor olabilir. Aynı anda iki pod çalışırsa bir oy iki kez sayılır.
* **Neden DLQ değil?** Mesajda sorun yok. En geç iki dakikada işaret eskir ve olay işlenir.

## Hangi Pattern'leri Kullandık?

* **Idempotent Consumer (Inbox):** Aynı olay bir kez etki eder.
* **Lease (süreli sahiplik):** İşaret iki dakika geçerlidir, sonra başkası devralır.
* **Requeue with delay:** `IntegrationEventFailurePolicy`, kesintilerde kullandığı beklemeyi burada da kullanır.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.IntegrationTests --filter FullyQualifiedName~InboxProcessorTests
```

```bash
dotnet test ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.IntegrationTests --filter FullyQualifiedName~PodDied
```

| Senaryo | Beklenen |
| :--- | :--- |
| Olay işlenirken ikinci pod'a da gelir | İkinci pod bekler, birincisi bitince atlar |
| Pod işaretledikten sonra ölür | Olay kuyrukta kalır, işaret eskiyince işlenir |
| Bitmiş olay yeniden gelir | Atlanır |

## Bilinmesi Gerekenler

* Ölen pod'un olayı en geç yaklaşık iki dakika gecikir.
* Aynı anda iki kez gelen olayın ikincisi 5 saniye bekler. Bu sürede kuyruğun 32 mesajlık ön yüklemesinden bir yer tutar.
* İki dakikadan uzun süren bir işleyici iki kez çalışabilir. Bugün böyle bir işleyici yok.
