# Refactor: Parola Hash Maliyeti

## Ne Yaptık?

* Yeni parolalar PBKDF2-HMAC-SHA512 ile 220.000 yinelemeyle saklanıyor. Eskisi 100.000 idi. Sayı, [OWASP Password Storage Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html)'in 24.12.2026'daki önerisidir.
* Biçim `salt:hash` yerine `yineleme:salt:hash` oldu. Yineleme sayısı olmayan eski kayıtlar 100.000 ile doğrulanır.
* Eski hash, ilk başarılı girişte yenisiyle değişir. Açık oturumlar kapanmaz.
* Sahte hash (`DummyPasswordHash`) artık `PasswordHasher` içinde, güncel yineleme sayısıyla üretiliyor.

Veritabanı şeması ve API değişmedi.

## Neden Yaptık?

* **Neden sahte hash handler'dan taşındı?** Sabit metin olarak durduğunda maliyet artınca ucuz kalırdı. Olmayan hesap daha çabuk reddedilir, süre hangi e-postanın kayıtlı olduğunu gösterirdi.
* **Karar: eski hash de aynı sürede reddedilir.** 100.000 yinelemeli bir hash'te yanlış parola yaklaşık yarı sürede dönerdi. Bu, uzun süredir girmeyen hesapları ele verirdi. Doğrulama başarısız olunca eksik 120.000 yineleme de çalıştırılır.
* **Başarılı girişte süre eşitlenmez.** Eski hash'in ilk başarılı girişi yenileme yüzünden daha uzun sürer. Bunu yalnızca parolayı zaten bilen kişi görebilir.
* **Neden koşullu yazma?** Giriş eski hash'i okuduktan sonra kullanıcı parolasını değiştirirse, koşulsuz yazma eski parolayı geri getirirdi. `UpgradePasswordHashAsync` yalnızca hash hâlâ okunan değerse yazar.
* **Neden `User.UpdatePassword` değil?** O metot `SecurityStamp`'i değiştirir ve bütün oturumları kapatır. Burada parola değişmiyor.
* **Neden Argon2id değil?** OWASP önce onu önerir, ama .NET'te yerleşik değil ve yeni bir paket ister.

## Hangi Pattern'leri Kullandık?

* **Rehash on Login:** Parolanın açık hali yalnızca girişte elimizde olduğu için hash o anda yenilenir.
* **Optimistic Concurrency:** Güncelleme, okunan değeri koşul olarak taşır (`WHERE "PasswordHash" = <okunan>`).
* **Port/Adapter:** Application katmanı yalnızca `NeedsRehash` sorar; algoritmayı ve sayıyı Infrastructure bilir.

## Ölçümler

Apple Silicon üzerinde, Linux konteynerinde, 1 CPU sınırıyla (24.12.2026):

| Ölçüm | En kısa | Ortanca |
| :--- | :--- | :--- |
| Tek hash, 100.000 yineleme | 32 ms | 33–35 ms |
| Tek hash, 220.000 yineleme | 71 ms | 81–82 ms |
| 401, olmayan hesap | 73 ms | 85 ms |
| 401, yeni hash | 75 ms | 89 ms |
| 401, eski hash | 73 ms | 83 ms |

OWASP'nin üst sınırı bir saniyedir.

### Giriş limitleri CPU'yu koruyor mu?

| Saldırı | Sonuç |
| :--- | :--- |
| Tek adresten 15 saniye giriş seli (366 istek) | 297 istek Gateway'de 429 aldı. Saniyede yaklaşık 5 hash, Identity'de bir çekirdeğin %40'ı |
| Tek hesaba çok adresten deneme | 10 hatadan sonra hesap kilitlenir, kilitliyken hash hesaplanmaz |
| Çok adresten, her seferinde farklı e-posta | **Korunmaz.** Bir çekirdek saniyede yaklaşık 13 hash hesaplar; üç adres 1 CPU'luk Identity'yi doldurur. 100.000 yinelemede bu sayı yaklaşık altıydı (hesapla) |

Parola değiştirme, istek başına iki hash hesaplar ve aynı 5 istek/saniye sınırına tabidir. Ölçülmedi; hesapla tek adresten bir çekirdeğin yaklaşık %75'ine çıkabilir.

## Bilinmesi Gerekenler

* Hiç giriş yapmayan kullanıcının hash'i eski kalır.
* Eski sürüm yeni biçimi okuyamaz. Geri dönülürse, yeni hash'i olan kullanıcılar parolayla giremez.
* Canlı sunucunun işlemcisi farklı olacaktır; yayından önce süre orada yeniden ölçülmelidir.
* Sayıyı artırmak için `PasswordHasher.IterationCount` ve testlerdeki `220000` değerleri değiştirilir. Eski kayıtlar kendiliğinden yenilenir.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.Tests
```

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests
```

| Senaryo | Test |
| :--- | :--- |
| Eski ve yeni biçim, bağımsız hesaplanmış vektörle doğrulanır | `VerifyPassword_WithKnownPbkdf2HmacSha512Vector_ShouldUseStoredIterationCount` |
| Bozuk hash reddedilir | `VerifyPassword_WithMalformedHash_ShouldReturnFalse` |
| Eski, yeni ve sahte hash aynı sürede reddedilir | `VerifyPassword_WhenRejected_ShouldCostTheSameForLegacyCurrentAndDummyHash` |
| Eski hash ile giriş: hash yenilenir, eski oturum açık kalır (PostgreSQL) | `Login_WithLegacyHash_ShouldUpgradeHash_AndKeepExistingSessions` |
| Bu arada değişen parola ezilmez (PostgreSQL) | `UpgradePasswordHashAsync_WhenPasswordChangedMeanwhile_ShouldKeepTheNewPassword` |
