# Task 4.2a: Öneri Motoru ve Kart Endpoint'leri

## Ne Yaptık?

Shuffle Engine artık kullanıcıya kart veriyor. Altı GET endpoint'i eklendi (`/api/shuffle/...`):

| Endpoint | İşi |
| :--- | :--- |
| `movies`, `series` | Film Gecesi ve Dizi Keşfet |
| `episodes/roulette` | Bölüm Ruleti |
| `series/{seriesId}/episodes` | Yalnızca bu diziyi çevir |
| `similar/{mediaId}` | Benzer ruh halindeki yapımlar |
| `vip-weekend` | Premium'a özel başyapıtlar |

* `count` (1-5), `platformIds` ve `excludeIds` hepsinde ortaktır. `minRating` Premium ister.
* Kart almak bilet düşürmez ve hiçbir şey yazmaz. Bilet, Task 4.2b'deki `swipe-action` ile düşecek.
* Kart kalmadığında yanıt 200'dür; `exhausted` alanı en yakın ruh halini ve diğer platformlardaki kart sayısını söyler.

## Nasıl Çalışıyor?

```mermaid
flowchart LR
    A[İstek] --> B[Aday dizini<br/>pod belleği, 60 sn]
    A --> C[Redis: cooldown<br/>ve ilgi vektörü]
    B --> D[Sert filtre]
    C --> D
    D --> E[Skor x olasılık<br/>+ Gumbel gürültüsü]
    E --> F[%75 ana havuz<br/>%25 gizli cevher]
    F --> G[Redis: seçilen<br/>kartların içeriği]
```

## Neden Yaptık?

* **Neden skorla orantılı çark değil?** Kalite skorları birbirine yakındır (çoğu 5 ile 8 arası). Orantılı seçimde 5.000 içeriklik yapay katalogda kartların yalnızca %15'i IMDb 7,5 ve üzeri, %30'u 6'nın altı çıktı. Softmax aradaki farkı büyütür: aynı katalogda %55 ve %6.
* **Neden iki katman?** Kalite skorunun içinde popülerlik var, bu yüzden az bilinen iyi yapımlar tek havuzda hep geri kalır. Onlara %25'lik ayrı bir pay verildi.
* **Neden oy sayısıyla ağırlıklı puan?** 12 oyla 9,8 alan bir yapım başyapıt değildir. Az oylu puan, katalog ortalamasına (6,5) çekilir.
* **Neden ilgi ağırlıklarının ortalaması?** Eski kuralda tek bir "Beğenmedim", o türdeki her yapımı yarıya indiriyordu. Şimdi etki, yapımın ne kadarının eşleştiğine bağlı.
* **Neden adaylar pod belleğinde?** Aday başına Redis okuması, tek iş parçacıklı Redis'i binlerce içerikte darboğaz yapar. İstek yolunda artık yalnızca kullanıcı durumu ve en çok 7 kartın içeriği okunur.
* **Neden Premium kararı Gateway'de değil?** Gateway yalnızca token'ı görür. Yeni abone olan kullanıcının token'ı bir saate kadar eski kalabilir; Redis'teki abonelik kaydı günceldir.

## Hangi Pattern'leri Kullandık?

* **CQRS Query:** `GetShuffleCardsQuery` ve `GetSimilarCardsQuery` yalnızca okur.
* **Gumbel top-k:** Ağırlıklı ve tekrarsız k kartı tek geçişte çeker. Sıralama yapmaz, aday başına bellek ayırmaz (`stackalloc`).
* **Kilitli yerel önbellek (Cache-Aside with Lock):** Süre dolunca havuzu tek istek okur, diğerleri onu bekler.
* **Domain Service:** `ShuffleCardSelector` ve `NearestMoodFinder` saftır. `Random` dışarıdan verilir, böylece dağılım sabit tohumla test edilir.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.Tests
```

```bash
dotnet test ShuffleSeries.ShuffleEngine/ShuffleSeries.ShuffleEngine.IntegrationTests
```

```bash
python3 e2e_tests/run_all.py
```

| Senaryo | Beklenen |
| :--- | :--- |
| 1.000 içerikte 5.000 çekiliş | Gizli cevher %25 ± 3, IMDb < 6 payı < %10 |
| 236 bölümlük ve 6 bölümlük iki dizi | Çarkta eşit pay |
| Yeni kullanıcının ilk kartı | Güvenli havuzdan |
| Cooldown'daki veya `excludeIds`'teki kart | Gelmez |
| Dizin okunduktan sonra silinen içerik | Gelmez |
| `vip-weekend` veya `minRating`, Premium değilken | 403 `PREMIUM_REQUIRED` |
| Bilinmeyen dizi veya içerik | 404 `SHUFFLE_ITEM_NOT_FOUND` |
| Redis havuzu hiç dolmamışken | 503 `SHUFFLE_POOL_NOT_READY` |

## Bilinmesi Gerekenler

* **Yayına alırken** `POST /api/shuffle/admin/warm-cache` bir kez `forceRebuild: true` ile çağrılmalı. Yoksa eski formülle hesaplanmış skorlar 12 saate kadar kalır.
* Yeni veya değişen içerik en çok 60 saniye geç görünür.
* Softmax sıcaklığı, %25 payı ve 50.000 oy eşiği yapay veriyle seçildi. Gerçek katalogla yeniden ölçülmeli (Task 4.3).
* Ücretsiz kart çekmenin tek sınırı, Gateway'in kullanıcı başına saniyede 100 isteğidir.
