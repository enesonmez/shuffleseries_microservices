# Görev Dokümanı: Ülke Desteği (Task 3.5)

## 1. Ne Yaptık?

Uygulama Türkiye, ABD ve Avrupa'da yayınlanacak. Platformlar ve içerik bağlantıları artık ülkeye göre tutuluyor ve süzülüyor.

| Servis | Değişiklik |
| :--- | :--- |
| Shared.Core | `CountryCode` (biçim denetimi, büyük harf) ve `MustBeCountryCode()` doğrulama kuralı |
| Catalog | `Platforms.CountryCodes`; `MediaPlatforms` ve `EpisodePlatforms` satırlarında `CountryCode`; yeni `GET /api/catalog/countries` |
| Shuffle Engine | Adaylarda (ülke, platform) çiftleri; `ShuffleFilter` ülkede izlenemeyen yapımı eler; yedek deste ülke başına en iyi 100 yapımı tutar |
| User Library | Saklanan bağlantılarda ülke; liste yalnızca istenen ülkenin bağlantılarını gösterir |

`country` şu okumalarda zorunludur: platform listesi, film, dizi ve bölüm detayı, altı kart endpoint'i, iki Listem listesi.

## 2. Neden Yaptık?

* **Neden şimdi?** TMDB aktarımından sonra yapılsaydı binlerce bağlantının yeniden kurulması gerekirdi. Mobilin kart ekranları da henüz yazılmadı.
* **Neden varsayılan ülke yok?** Eksik parametrede sessizce Türkiye'yi seçmek, ABD'deki kullanıcıya izleyemeyeceği yapımları gösterirdi. 400 hatası sorunu geliştirme sırasında görünür kılar.
* **Neden dilden çıkarmadık?** ABD'de Türkçe kullanan kişi ABD kataloğunu görmelidir.
* **Neden desteklenen ülke listesi kodda değil?** Liste platform verisinden çıkar. Yeni ülke için kod değişmez.
* **Neden platformda dizi, içerik bağında ayrı satır?** Platformun ülkeye göre değişen tek bilgisi nerede sunulduğudur. İçerikte bağlantı adresi de değişir.
* **Neden istemciye güveniyoruz?** Ülke bir yetki değil, tercih bilgisidir; yanlış ülke göndermek kimsenin verisini açmaz.
* **Neden listede kalıyor?** Seyahate çıkan kullanıcının listesi boşalmamalı. Yapım listede kalır, `platforms` boş gelir.

## 3. Hangi Pattern'leri Kullandık?

* **Expand and Backfill Migration:** Yeni kolon var olan satırlara `TR` yazılarak açılır, varsayılan değer hemen kaldırılır. Böylece ülkesi unutulan yeni kayıt sessizce Türkiye sayılmaz.
* **Read-Through Cache, bellekte süzme:** Bütün ülkelerin platformları tek anahtarda durur; ülke sayısı arttıkça önbellek anahtarı artmaz.
* **Specification:** Ülke kuralı yalnızca `ShuffleFilter.Matches` içindedir; ilk deste, benzerler, VIP ve yedek deste aynı kuraldan geçer.
* **Sürümlü önbellek anahtarı:** Platform listesi ve Redis ısınma işareti `v2` oldu; eski biçim okunmaz, havuz ilk açılışta yeniden kurulur.

## 4. Bilinen Sınırlar

* Platformu bir ülkede kapatmak, o ülkedeki içerik bağlantılarını silmez. Aktarım (Task 3.7) bunu düzenli olarak eşitlemelidir.
* Film, dizi ve bölüm oluşturma yanıtındaki `Location` adresi `country` içermez; adres açılırken eklenmelidir.
* Kart verisi her ülkenin bağlantısını taşır. 20-30 ülkeye çıkılırsa Redis boyutu ölçülmelidir (Task 4.3).
* Ruh hali ve tür adları yalnızca Türkçe ve İngilizcedir.

## 5. Nasıl Test Edilir?

| Senaryo | Beklenen | Test |
| :--- | :--- | :--- |
| Aynı platform iki ülkede | Eklenir; aynı ülkede ikinci kez 409 | `MovieTests`, `EpisodeTests` |
| `country` yok, boş veya üç harfli | 400 | `PlatformMoodGenreEndpointsIntegrationTests`, `ShuffleEndpointsIntegrationTests`, `LibraryEndpointsIntegrationTests` |
| Yalnızca TR'de olan film, `country=US` | Kart gelmez | `ShuffleFilterTests`, `Movies_ShouldDependOnTheCountry` |
| Bölümün ABD'de kendi bağlantısı yok | Dizinin ABD bağlantısı kullanılır | `GetStandaloneEpisodesForRouletteQueryHandlerTests` |
| Redis kapalı, küçük ülke | Yedek destede kart vardır | `ShuffleCandidateIndexTests` |
| Eski veritabanı | Bağlantılar `TR` olur, `Id`'ler korunur; geri alma çalışır | `PlatformDataMigrationTests`, `PlatformLinkMigrationTests` |

```bash
python3 e2e_tests/run_all.py
```
