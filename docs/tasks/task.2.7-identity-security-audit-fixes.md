# Task 2.7: Identity Güvenlik Denetimi Düzeltmeleri

## Ne Yaptık?

| Sorun | Düzeltme |
| :--- | :--- |
| Şifre değişikliği sırasında uçuşta olan giriş, iptalden sonra çalışan bir refresh token tutuyordu (orta) | `RefreshToken.SecurityStamp` eklendi; `/refresh` güncel damgayla eşleşmeyen token'ı reddediyor |
| `ſ` içeren e-posta, giriş kilidini ayrı bir sayaçla atlatıyordu (düşük) | `RedisLoginAttemptLimiter.FormatKey`, hesap araması gibi `ToUpperInvariant` kullanıyor |
| İmza doğrulama açıkken sosyal giriş her token'ı reddediyordu (hata) | `BaseJwtSocialAuthProvider` içinde `MapInboundClaims = false` |

## Neden Yaptık?

* **Neden damga, neden kilit değil?** `RevokeAllRefreshTokens` yalnızca okuduğu satırları iptal eder, sonradan eklenen satırı göremez. Kullanıcı satırını kilitlemek her girişi yavaşlatırdı. Damga karşılaştırması ek sorgu gerektirmez, çünkü `/refresh` kullanıcıyı zaten yüklüyor.
* **Neden yalnızca sunulan token reddediliyor?** Eski damga bir yarışın sonucudur, hırsızlık kanıtı değildir. Diğer oturumları kapatmak gereksiz olurdu.
* **Neden migration veri dolduruyor?** Boş damga, dağıtımdan sonra herkesin oturumunu kapatırdı. Aktif token'lar kullanıcının mevcut damgasını alır.

## Hangi Pattern'leri Kullandık?

* **Security Stamp:** Kimlik bilgisi değiştiğinde eski oturumları sürüm karşılaştırmasıyla geçersiz kılar.
* **Refresh Token Rotation:** Damga kontrolü rotasyondan önce çalışır. 30 saniyelik tekrar penceresi (Task 2.6) de halef token'ın damgasını denetler; eski damgalı bir oturum pencereyi kullanarak yeni erişim token'ı alamaz.

## Bilinmesi Gerekenler

* `TouchSecurityStamp()` çağıran her işlem artık kullanıcının refresh token'larını geçersiz kılar. Rol ve izin değişiklikleri de buna dahildir. Bugün mevcut bir kullanıcının rolünü yalnızca misafir dönüşümü değiştirir; o akış eski oturumları zaten kapatır ve yeni token'ı rol değişikliğinden sonra üretir.
* Uçuştaki girişin aldığı erişim token'ı kendi kısa ömrü dolana kadar geçerli kalabilir.
* Kademeli dağıtımda eski sürümün ürettiği token'lar boş damga taşır; bu kullanıcılar bir kez yeniden giriş yapar.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.Tests
```

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests
```

| Senaryo | Test |
| :--- | :--- |
| Şifre değişikliği sırasında uçuşta olan giriş, `/refresh` → 401 (PostgreSQL) | `RefreshToken_WhenLoginWasInFlightDuringPasswordChange_ShouldReturn401` |
| Eski damgalı token reddedilir, diğer oturumlar kalır | `Handle_WhenSecurityStampChangedAfterIssue_ShouldRejectOnlyPresentedToken` |
| Tekrar penceresinde halefin damgası eskiyse token dönmez (Task 2.8'den beri diğer oturumlar kapanmaz) | `Handle_WhenSuccessorHasStaleSecurityStamp_ShouldNotReturnIt_EvenWithinGrace` |
| Aynı hesaba giden yazımlar aynı sayacı kullanır | `IsLockedAsync_WhenSpellingResolvesToSameAccount_ShouldUseSameCounter` |
| İmzalı Google token'ı kabul edilir | `ValidateTokenAsync_WhenSignatureIsValid_ShouldReturnPrincipalFromRawClaims` |
