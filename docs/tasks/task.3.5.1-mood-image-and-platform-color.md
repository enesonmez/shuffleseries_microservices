# Görev Dokümanı: Ruh Hali Görseli ve Platform Rengi (Task 3.5.1)

## 1. Ne Yaptık?

Mobil onboarding, ruh hallerini görselli ızgara, platformları renkli liste olarak gösterecek. Catalog iki yeni alan döner:

| Alan | Uç nokta | Kural |
| :--- | :--- | :--- |
| `imageUrl` | `GET /api/catalog/moods` | `/assets/...` ile başlayan yol veya tam adres. Yolu istemci Gateway adresiyle birleştirir. Boş olabilir. Boşsa istemci `ambientColorHex` rengini gösterir |
| `brandColorHex` | `GET /api/catalog/platforms` | `#RRGGBB`, büyük harf. Boş olabilir. Ülkeye göre değişmez |

Yönetim istekleri iki alanı da kabul eder. `PUT` alanı göndermezse değer silinir (diğer isteğe bağlı alanlarla aynı).

## 2. Neden Yaptık?

* **Neden isteğe bağlı?** Elle eklenen ruh halinin görseli, elle eklenen platformun rengi olmayabilir. Uydurmak yerine boş bırakıyoruz.
* **Neden yalnızca altı haneli renk?** İstemci kontrast hesabını tek biçimle yapar.
* **Neden yazı rengi yok?** Renkten hesaplanabilir; istemci kendi temasına göre seçer.
* **Neden kart ve Listem yanıtlarında yok?** İstemci platform listesini zaten tutar ve rengi `platformId` ile bulur.

* **Neden görselleri Catalog sunuyor?** `assets.shuffleseries.com` henüz yok. Dokuz küçük dosya için ayrı depolama hesabı ve alan adı gerekmez. CDN'e geçilirse yalnızca `imageUrl` değerleri değişir.
* **Neden tam adres yerine yol?** Gateway adresi ortama göre değişir (yerel, Wi-Fi, canlı). Tam adres veritabanına yazılsaydı her ortamda farklı veri gerekirdi.
* **Neden token istemiyor?** Görseller herkese açık. Gateway yolu yalnızca `GET` ve `HEAD` kabul eder.
* **Neden dosya adında sürüm var?** Görsel bir yıl önbelleklenir. Değişen görsel yeni adla (`beyin-yakanlar-v2.webp`) eklenir.
* **"Beyin Yakanlar" metni:** Uygulama mağazalarında yaş sınırını yükseltebilecek ifade "ters köşe" / "plot twist" ile değiştirildi. Migration yalnızca eski metni değiştirir, elle düzenlenmiş metne dokunmaz.

Dokuz görsel 720x780 WebP, toplam yaklaşık 106 KB; proje için çizildi, dış kaynaklı içerik yok. İstemci ölçüye güvenmemeli, kırparak göstermelidir.

### Görsel ekleme veya değiştirme

1. Dosyayı `ShuffleSeries.Catalog.Api/wwwroot/assets/moods/{kod}-v1.webp` olarak ekle.
2. `Moods.ImageUrl` değerini `/assets/moods/{kod}-v1.webp` yap (seeder ve veri migration'ı).

### Renklerin kaynağı

| Platform | Renk | Kaynak |
| :--- | :--- | :--- |
| Netflix | `#E50914` | [Netflix marka sayfası](https://brand.netflix.com/en/assets/logos) (Simple Icons üzerinden) |
| Prime Video | `#0779FF` | 2024 logosunun dosyasındaki renk |
| Disney+ | `#316777` | 2024 logosundaki renk geçişinin orta tonu |
| Apple TV+ | `#000000` | Logo rengi |
| HBO Max | `#000000` | Logo rengi |

Netflix dışındakiler resmî bir marka kılavuzundan doğrulanamadı. Apple TV+ ve HBO Max aynı renktir; listede yalnızca renkle ayırt edilemezler, platform adı mutlaka yazılmalıdır.

## 3. Hangi Pattern'leri Kullandık?

* **Expand Migration:** İki boş geçilebilir kolon eklenir, bilinen beş platformun rengi doldurulur. Eski istemciler etkilenmez.
* **Always-Valid Entity:** Renk biçimi hem doğrulayıcıda hem `Platform` içinde denetlenir.

## 4. Nasıl Test Edilir?

| Senaryo | Beklenen | Test |
| :--- | :--- | :--- |
| Platform ve ruh hali listeleri | Renk dolu, görsel eklenince döner | `PlatformColorAndMoodImage_ShouldComeWithTheLists` |
| `javascript:` görsel, `#FFF` renk | 400 | `InvalidImageOrColor_ShouldReturn400` |
| Dokuz ruh halinin adresi | Hepsi açılır | `EverySeededMood_ShouldPointToAnExistingImage` |
| Görsel dosyası | Token istemeden gelir, bir yıl önbelleklenir, klasör dışına çıkılamaz | `AssetsIntegrationTests`, `AssetsRoute_ShouldBePublic_AndReadOnly` |
| Eski veritabanı | Bilinen platformlar renk alır, elle eklenen boş kalır | `PlatformDataMigrationTests` |

```bash
dotnet test ShuffleSeries.Catalog/ShuffleSeries.Catalog.IntegrationTests --filter "FullyQualifiedName~PlatformMoodGenre"
```
