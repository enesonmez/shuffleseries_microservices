# Refactor: Outbox Satırı Ancak RabbitMQ Onaylayınca "İşlendi" Sayılır

## 1. Ne Yaptık?
RabbitMQ kapalıyken outbox satırı yine "işlendi" olarak işaretleniyordu. Servis, RabbitMQ dönmeden yeniden başlarsa olay kayboluyor ve tabloda iz kalmıyordu. Kaybolan bir `UserAccountDeletedEvent`, diğer servislerde silinmemiş kişisel veri demektir.

| Durum | Önce | Sonra |
| :--- | :--- | :--- |
| RabbitMQ kapalı | Satır birkaç ms'de "işlendi", mesaj yalnız bellekte | Satır bekler, `RetryCount` 0 kalır |
| Kesinti sırasında servis kapanır | Olay kaybolur | RabbitMQ dönünce bir kez iletilir |
| RabbitMQ mesajı aldı, okunmadan yeniden başladı | Mesaj silinir | Mesaj diskte durur |
| RabbitMQ donmuş | Kapalı olduğu durumla aynı | İş 10 sn'de durur, satırlar bekler |
| İçerik bozuk | 3 denemede karantina | Aynı |

- `UseSharedRabbitMq` (`Shared.Core.Infrastructure/Messaging`): bağlantıyı ve giden olay yolunu tek yerde kurar. Identity, Catalog, ShuffleEngine, UserLibrary ve `scaffold_service.py` şablonu bunu kullanır. ShuffleEngine ve UserLibrary bugün olay yayınlamaz; ilk outbox işleri eklendiğinde ayar hazırdır.
- `PublishConfirmedAsync`: RabbitMQ mesajı kabul edince döner, etmezse `BrokerUnavailableException` fırlatır.
- `OutboxBatchProcessor`: bu istisnada partiyi durdurur. Giden satırlar kaydedilir, kalanlar sonraki çalışmayı bekler.

---

## 2. Neden Yaptık?
- **`SendInline()` neden tek başına yetmedi?** Denendi, mesaj yine kayboldu. Wolverine 6.62 satır içi gönderimde bağlantı hatasını yakalar, arka planda üç kez dener, sonra mesajı atar. `PublishAsync` ise başarılıymış gibi döner.
- **Publisher confirm neden iki ayar?** `PublisherConfirmationsEnabled` onayı ister, `PublisherConfirmationTrackingEnabled` gönderimi o onaya kadar bekletir. İkincisi olmadan çağrı, veri sokete yazılınca döner.
- **Mesaj neden kalıcı (`Persistent`)?** Wolverine satır içi modda mesajı geçici işaretler. RabbitMQ geçici mesajı da onaylar ama yeniden başlarken siler.
- **Kesinti neden deneme sayılmıyor?** İş 10 saniyede bir çalışır, hak 3'tür. Sayılsaydı 30 saniyelik kesinti bekleyen bütün olayları karantinaya düşürürdü.
- **Parti neden ilk kesintide duruyor?** RabbitMQ bir mesajı alamıyorsa sıradakini de alamaz. Devam etmek her satır için ayrı zaman aşımı beklemektir.
- **Wolverine'in kendi kalıcı outbox'ı neden değil?** Yeni paket, yeni tablolar ve iki paralel outbox gerektirirdi.

**Maliyet:** RabbitMQ onayını beklemek 100 satırda toplam 0,1–0,2 saniye (yerel konteyner).

---

## 3. Hangi Pattern'leri Kullandık?
- **Transactional Outbox + Publisher Confirm:** veri ile olay aynı transaction'da yazılır, satır broker onayıyla kapanır.
- **At-Least-Once + Inbox:** zaman aşımına uğrayan mesaj RabbitMQ'ya ulaşmış olabilir ve ikinci kez gider. Olayın `Id` değeri aynıdır, tüketicinin Inbox'ı ikinciyi eler.
- **Poison Message Quarantine:** yalnız mesajın kendi hatası deneme hakkı harcar.

---

## 4. Nasıl Test Edilir?
```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests --filter "FullyQualifiedName~BrokerOutage"
dotnet test ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Tests --filter "FullyQualifiedName~IntegrationEventPublishing"
```

| # | Senaryo (gerçek RabbitMQ konteyneri) | Beklenen |
| :-- | :--- | :--- |
| 1 | RabbitMQ kapalı, iş çalışır, servis kapanır, RabbitMQ döner | Olay kuyrukta tam bir kez |
| 2 | RabbitMQ kapalıyken iş 4 kez çalışır (hak 3) | 3 satır bekler, `RetryCount` 0; dönünce her biri bir kez iletilir |
| 3 | Bozuk içerikli satır ve arkasında sağlam satır | Bozuk olan 3 denemede karantinada, sağlam olan iletilir |
| 4 | Olay iletildi, okunmadan RabbitMQ yeniden başladı | Olay kuyrukta |

Eski kodda 1. senaryo, `Persistent` ayarı olmadan 4. senaryo kırmızıdır.

**Wolverine sürümü yükseltilirken:** hata bilgisi `ConfigureSending` kancasından gelir. Davranış değişirse 1. ve 2. senaryo kırmızıya döner.

**Kalan sınır:** RabbitMQ'nun hiçbir zaman kabul etmeyeceği tek bir mesaj, arkasındaki satırları bekletir. Olaylarımız küçük ve sabit biçimli olduğu için beklenmiyor; kodda `shortcut:` notu var.
