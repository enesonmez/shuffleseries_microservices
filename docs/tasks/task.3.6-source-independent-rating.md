# Görev Dokümanı: Kaynaktan Bağımsız Puan Alanı (Task 3.6)

## 1. Ne Yaptık?

`ImdbRating` alanı `Rating`, `ImdbVotes` alanı `VoteCount` oldu. `ImdbId` değişmedi; o bir kimliktir, puan değildir.

| Yer | Eski | Yeni |
| :--- | :--- | :--- |
| Catalog istek ve yanıtları (film, dizi, bölüm, yönetim listesi) | `imdbRating`, `imdbVotes` | `rating`, `voteCount` |
| Yönetim listesi sıralaması | `sortBy=imdbRating` | `sortBy=rating` |
| Shuffle Engine kart yanıtı | `imdbRating` | `rating` |
| gRPC (`catalog.proto`, üç kopya) | `imdb_rating`, `imdb_votes` | `rating`, `vote_count` (alan numaraları aynı) |
| Veritabanı (`Media`, `Episodes`) | `ImdbRating`, `ImdbVotes`, `IX_Episodes_ImdbRating` | `Rating`, `VoteCount`, `IX_Episodes_Rating` |
| Redis havuzu | `imdbRating`, `imdbVotes`, `shuffle:meta:warmed:v2` | `rating`, `voteCount`, `shuffle:meta:warmed:v3` |

Bölümlerin ve kartların oy sayısı alanı yoktu, eklenmedi. Skor eşikleri (7,5 puan, 50.000 oy) değişmedi; Task 3.7'de ayarlanacak.

## 2. Neden Yaptık?

* **Neden yeni ad?** IMDb verisinin ticari kullanımı lisans ister, puanlar TMDB'den gelecek. TMDB puanını "IMDb" adıyla göstermek yanlış olur.
* **Neden `TmdbRating` değil?** Kaynak yine değişirse sözleşme bir kez daha kırılırdı.
* **Neden eski adlar bir süre birlikte dönmüyor?** Yayında kullanıcı yok. İki ad taşımak yalnızca silinmesi gereken kod bırakır.
* **Neden `RenameColumn`?** Kolonu silip yeniden eklemek puanları silerdi. Yeniden adlandırma satırlara dokunmaz.
* **Neden ısınma işaretinin sürümü arttı?** Eski havuz kayıtlarında `rating` alanı yoktur. İşaret aynı kalsaydı havuz 12 saate kadar puansız kalırdı.
* **Neden gRPC alan numaraları aynı?** Protobuf veriyi numarayla taşır. Eski ve yeni sürüm yan yana çalışırken puan kaybolmaz.

## 3. Hangi Pattern'leri Kullandık?

* **Kaynaktan Bağımsız Alan Modeli:** Dış sağlayıcının adı domain'e girmez. Yalnızca o sağlayıcıya ait kimlikler (`ImdbId`, `TmdbId`) adını taşır.
* **Sürümlü Önbellek İşareti:** Saklanan biçim değişince işaretin sürümü artar, havuz ilk açılışta yeniden kurulur.

## 4. İstemci İçin Dikkat

* Eski adla gönderilen puan hata vermez, yok sayılır. `PUT` isteğinde bu, kayıtlı puanı siler.
* `sortBy=imdbRating` 400 döner.
* Puanın yanına "IMDb" yazılmaz.

## 5. Nasıl Test Edilir?

| Senaryo | Beklenen | Test |
| :--- | :--- | :--- |
| Puanı olan eski veritabanı güncellenir | Film, dizi ve bölüm puanları ile oylar korunur | `RatingColumnMigrationTests.Migration_ShouldKeepStoredRatingsAndVotes` |
| Migration geri alınır | Değerler eski kolonlara döner | `RatingColumnMigrationTests.Rollback_ShouldKeepStoredRatingsAndVotes` |
| Puan 0-10 dışında, oy negatif | 400 | `CreateMovie`, `CreateSeries`, `CreateEpisode` doğrulayıcı testleri |
| `sortBy=rating` | Puana göre sıralı liste | `GetAdminMediaListQueryValidatorTests`, E2E Catalog paketi |
| Puan ve oy Redis'e yazılıp okunur | Aday aynı değerleri taşır | `RedisShufflePoolStoreTests`, E2E Shuffle Engine paketi |

```bash
dotnet test ShuffleSeries.Catalog/ShuffleSeries.Catalog.IntegrationTests --filter "FullyQualifiedName~RatingColumnMigration"
```
