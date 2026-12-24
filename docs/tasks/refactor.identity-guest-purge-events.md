# Refactor: Misafir Temizliğinin Diğer Servislere Duyurulması

## Ne Yaptık?

* `PurgeAbandonedGuestAccountsJob`, sildiği her misafir için outbox'a bir `UserAccountDeletedDomainEvent` yazıyor. `ProcessOutboxMessagesJob` onu `UserAccountDeletedEvent` olarak RabbitMQ'ya gönderiyor.
* Silme ve outbox kaydı aynı transaction'da. Biri başarısız olursa ikisi de geri alınır.
* İş her çalışmada en fazla 500 misafir siliyor ve 24 saat yerine saatte bir çalışıyor.

Kimin silineceği değişmedi: 60 günden eski olan ve son 60 günde geçerli oturumu bulunmayan misafirler.

## Neden Yaptık?

`ExecuteDeleteAsync` doğrudan SQL çalıştırır; entity yüklenmediği için domain event de oluşmaz. Misafir Identity'den siliniyordu ama diğer servislerin haberi olmuyordu. Shuffle Engine'deki kullanıcı verisi ve User Library'deki liste satırları sahipsiz kalıyordu.

| Karar | Neden? |
| :--- | :--- |
| `DELETE ... RETURNING "Id"` | Yayınlanan liste, gerçekten silinen listedir. Önce seçip sonra silmek iki listenin ayrışmasına izin verir. Entity yüklenmez |
| `FOR UPDATE SKIP LOCKED` | `[DisallowConcurrentExecution]` yalnızca tek pod'u korur. İki pod aynı anda çalışırsa her biri farklı misafirleri alır |
| `= ANY(ARRAY(...))` | Alt sorgu tam bir kez çalışır ve `LIMIT` aşılmaz. `IN (...)` yazımında sorgu planı alt sorguyu tekrarlayabilir |
| Çalışma başına tek parti | Outbox 10 saniyede 100 mesaj gönderir ve eskiden yeniye sıralar. Binlerce satır bir anda yazılırsa yeni kayıt olayları dakikalarca bekler. 500 satır en fazla 50 saniye sürer |
| Olayda `Email` boş | Misafirin gerçek e-postası yoktur, tüketici yalnızca `UserId` kullanır |
| Silinmiş hesaplar atlanır | Onların olayı, hesap silinirken zaten yayınlandı |

## Hangi Pattern'leri Kullandık?

* **Transactional Outbox:** Veri değişikliği ile olay kaydı birlikte kaydedilir. RabbitMQ'ya doğrudan yazsaydık, silme ile gönderme arasındaki bir çökme olayı kaybettirirdi.
* **Competing Consumers (`SKIP LOCKED`):** Birden fazla pod aynı işi birbirini beklemeden paylaşır.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests --filter "FullyQualifiedName~PurgeAbandonedGuestAccountsJobTests"
```

| Senaryo | Beklenen |
| :--- | :--- |
| Terk edilmiş misafir | Token'larıyla birlikte silinir, outbox'ta doğru `UserId` ile tek kayıt oluşur ve RabbitMQ'ya gönderilir |
| Yeni misafir, oturumu süren eski misafir, kayıtlı kullanıcı, silinmiş hesap | Hiçbiri etkilenmez, olay oluşmaz |
| 501 misafir birikmiş | İlk çalışma 500, ikincisi 1 misafir siler |
| Silmeden sonra outbox yazımı başarısız olur | Misafir yerinde kalır, outbox boştur. Sonraki çalışma tek kayıtla tamamlar |
| Misafiri başka bir pod kilitlemiş | Beklemeden atlanır, diğerleri silinir |

## Bilinmesi Gerekenler

* Günlük üst sınır 12.000 misafirdir (24 x 500). Her gün bundan fazlası terk edilirse `BatchSize` artırılmalıdır.
* Bu değişiklikten önce silinen misafirler için olay yayınlanmaz, çünkü kimlikleri artık Identity'de yoktur.
* Outbox satırı, RabbitMQ kapalıyken de "işlendi" olarak işaretlenir (gerçek konteyner durdurularak ölçüldü). Mesaj o sırada yalnızca servisin belleğindedir; servis yeniden başlarsa olay kaybolabilir. Bu, bütün servislerdeki bütün olaylar için geçerlidir ve ayrı bir iştir.
