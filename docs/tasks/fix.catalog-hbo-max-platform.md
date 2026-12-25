# Görev Dokümanı: BluTV Yerine HBO Max

## 1. Ne Yaptık?

BluTV, Türkiye'de [HBO Max'e dönüştü](https://help.hbomax.com/tr/Answer/Detail/000002564). `GET /api/catalog/platforms` artık HBO Max döner.

| Alan | Eski | Yeni |
| :--- | :--- | :--- |
| `Name` / `Slug` | `BluTV` / `blutv` | `HBO Max` / `hbo-max` |
| `BaseWebUrl` | `https://www.blutv.com` | `https://www.hbomax.com` |
| `BaseAppSchemeUrl` | `blutv://` | `null` |

* `CatalogDbSeeder`: yeni veritabanı HBO Max ile kurulur.
* `ReplaceBluTvWithHboMax` migration'ı: var olan satır yerinde güncellenir.

## 2. Neden Yaptık?

* **Neden yalnızca seeder yetmez?** Seeder satırları `Slug` ile arar ve sadece eksik olanı ekler. Slug orada değişseydi eski veritabanında BluTV kalır, yanına ikinci bir platform eklenirdi.
* **Neden silip yeniden eklemedik?** İçerik bağları, rulet havuzları ve kütüphane kayıtları platformun `Id` değerini tutar. Migration bu yüzden satırı günceller, `Id` değişmez.
* **Neden uygulama şeması boş?** Resmî kaynaklarda HBO Max için özel bir şema (`hbomax://` gibi) bulamadık. HBO Max alan adı, `/movie/*` ve `/show/*` yollarını uygulamaya bağlayan [Universal Links tanımını](https://www.hbomax.com/.well-known/apple-app-site-association) yayınlıyor; istemci web adresini kullanır.
* **Neden ülkesiz web adresi?** `https://www.hbomax.com` tarayıcıda kullanıcının ülkesine yönlendiriyor (Türkiye'den `/tr/tr`). Türkiye sayfasını yazmak diğer ülkelerdeki kullanıcıyı yanlış yere götürürdü.
* **Logo:** `hbo-max.svg` ve `hbo-max-inactive.svg` adresleri diğer platformlardaki adlandırmayı izler. Dosyaların yayında olup olmadığı doğrulanmadı.

## 3. Diğer Servislere Yansıması

Migration doğrudan SQL çalıştırır, bu yüzden `PlatformUpdatedDomainEvent` **üretilmez**.

* **Catalog:** platform listesi Redis'te 1 saat saklanır; eski liste en geç o sürede yenilenir.
* **Shuffle Engine:** kart içindeki platform adını ve logosunu saklar. Platforma bağlı içerik varsa eski ad, havuz yeniden kurulana kadar (en geç yaklaşık 12 saat) görünebilir. Geliştirme veritabanında BluTV'ye bağlı içerik yoktu.
* **User Library:** yalnızca platform `Id` ve bağlantıları saklar, adı saklamaz. Etkilenmez.

## 4. Hangi Pattern'leri Kullandık?

* **Data Migration:** tek seferlik veri düzeltmesi, EF Core geçmişinde izlenir ve her ortamda bir kez çalışır.
* **Idempotent Seeder:** migration'dan sonra çalışır, `hbo-max` satırını görür ve yeniden eklemez.

## 5. Nasıl Test Edilir?

| Test | Beklenen |
| :--- | :--- |
| `PlatformDataMigrationTests` | Eski sürümdeki BluTV satırı aynı `Id` ile HBO Max olur, seeder ikinci satır eklemez |
| `GetActivePlatforms_ShouldReturnSeededPlatforms_AndServeFromCache` | Listede HBO Max var, BluTV yok |
| `e2e_tests/test_catalog_api_gateway.py` | Aynı denetim Gateway üzerinden |

```bash
dotnet test ShuffleSeries.Catalog/ShuffleSeries.Catalog.IntegrationTests --filter "FullyQualifiedName~PlatformDataMigration"
```
