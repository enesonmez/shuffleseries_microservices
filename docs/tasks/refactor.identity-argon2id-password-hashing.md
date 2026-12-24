# Refactor: Parola Hash'i Argon2id'ye Geçti

## Ne Yaptık?

* Parolalar PBKDF2 yerine Argon2id ile saklanıyor: 19 MiB bellek, 2 geçiş, 1 iş parçacığı. Bu, [OWASP Password Storage Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html)'in ilk önerisidir (24.12.2026).
* Biçim, maliyeti de taşıyan standart PHC biçimidir: `$argon2id$v=19$m=19456,t=2,p=1$salt$hash`.
* Maliyeti farklı olan hash, başarılı girişte yenilenir. Açık oturumlar kapanmaz.
* Kayıt, giriş, misafir dönüştürme ve parola değiştirme ortak bir eşzamanlılık sınırı paylaşır (`PasswordHashingLimiter`). Fazlası `429 RATE_LIMIT_EXCEEDED` alır.
* Eski PBKDF2 hash'leri desteklenmiyor. Canlı kullanıcı olmadığı için geçiş kodu yazılmadı.

## Neden Yaptık?

* **Neden Argon2id?** Her deneme 19 MiB bellek ister. Bu, ekran kartıyla toplu parola denemeyi PBKDF2'ye göre çok daha pahalı yapar.
* **Neden NSec.Cryptography?** .NET'te yerleşik Argon2id yok. NSec, yaygın kullanılan libsodium'u sarar, MIT lisanslıdır ve kod yazmayı gerektirmez.
* **Neden ortak sınır?** Gateway'in sınırı IP başınadır. Çok adresli bir saldırı giriş isteğiyle CPU'yu doldurur ve token yenileme gibi ucuz istekler de saniyelerce beklerdi.
* **Neden izin sayısı CPU sayısı kadar?** Hash CPU'yu tam kullanır, fazlası işi hızlandırmaz. Kullanılan bellek de sınırlanmış olur. 50 istek sırada bekleyebilir.
* **Neden sahte hash'i `PasswordHasher` üretiyor?** Olmayan hesap, gerçek hash ile aynı maliyette reddedilmelidir. Sabit metin olsaydı maliyet değişince ucuz kalırdı.
* **Neden koşullu yazma?** Giriş hash'i okuduktan sonra parola değişirse, koşulsuz yazma eski parolayı geri getirirdi. `UpgradePasswordHashAsync` yalnızca hash hâlâ okunan değerse yazar.

## Hangi Pattern'leri Kullandık?

* **Bulkhead:** Pahalı iş kendi bölmesinde kalır, diğer endpoint'leri batırmaz. ASP.NET Core'un hazır `ConcurrencyLimiter`'ı kullanıldı.
* **Rehash on Login ve Optimistic Concurrency:** Hash girişte, okunan değer koşuluyla yenilenir.
* **Port/Adapter:** Application katmanı algoritmayı bilmez.

## Ölçümler

Apple Silicon üzerinde, Linux konteynerinde, 1 CPU ve 512 MB sınırıyla. Saldırı Gateway'i atlar ve her istekte yeni bir hesap dener; bu, çok adresli saldırıya karşılık gelir.

| Saldırı altında token yenileme (ortanca) | Sınır yokken | Sınırla |
| :--- | :--- | :--- |
| Saldırı yok | 17 ms | 16 ms |
| 20 bağlantı | 690 ms | 49 ms |
| 120 bağlantı | 4.952 ms | 42 ms |

* Identity saniyede 40–45 hash hesaplar (PBKDF2 ile, 220.000 yinelemede yaklaşık 13). Tek adresin 5 isteği bunun yaklaşık %11'idir.
* Bellek en çok 239 MB oldu.
* 401 süresi: olmayan hesap en az 21 ms, yanlış parola en az 23 ms.

## Bilinmesi Gerekenler

* **Yerel veritabanındaki eski parolalarla giriş yapılamaz.** O e-postalar kayıtlı olduğu için yeniden kayıt da 409 döner; eski kullanıcılar silinmelidir.
* **Çok adresli saldırıda girişin kendisi yine yavaşlar**, gerçek kullanıcı da 429 alabilir. Yaklaşık dokuz adres 1 CPU'luk Identity'nin giriş kapasitesini doldurur. Bunu yalnızca Gateway'in önündeki bir CDN/WAF durdurur; sınır diğer endpoint'leri korur.
* Var olan hesapta yanıt yaklaşık 2 ms daha uzundur, çünkü rol ve izin sorguları da çalışır. Bu fark değişiklikten önce de vardı. Kayıt endpoint'i 409 ile hesabın varlığını zaten bildirir.
* Maliyet ileride artırılırsa, yenilenmemiş hash'ler daha çabuk reddedilir ve süreden ayırt edilebilir. O gün eski hash'ler sıfırlanmalıdır.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.Tests
```

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests
```

| Senaryo | Test |
| :--- | :--- |
| Bağımsız kütüphanenin (argon2-cffi) hash'i doğrulanır | `VerifyPassword_WithIndependentArgon2idVector_ShouldUseTheStoredCost` |
| Bozuk, eski veya başka türde hash reddedilir | `VerifyPassword_WithMalformedOrUnsupportedHash_ShouldReturnFalse` |
| Sahte hash gerçek hash maliyetindedir | `DummyPasswordHash_ShouldCostTheSameAsARealHash_AndMatchNothing` |
| Ucuz hash girişte yenilenir, oturum açık kalır (PostgreSQL) | `Login_WithCheaperHash_ShouldUpgradeHash_AndKeepExistingSessions` |
| Bu arada değişen parola ezilmez (PostgreSQL) | `UpgradePasswordHashAsync_WhenPasswordChangedMeanwhile_ShouldKeepTheNewPassword` |
| 300 eşzamanlı girişte fazlası 429 alır, misafir girişi çalışır | `Login_WhenFloodedFromManyAddresses_ShouldShedLoad_AndKeepOtherEndpointsWorking` |
