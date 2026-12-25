# Task 2.6: Misafirin Apple/Google ile Dönüşümü ve Refresh Token Hoşgörüsü

## 1. Ne Yaptık?
Mobil istemcinin takıldığı iki boşluk kapandı.

### 1.1. Misafir, Apple/Google ile aynı `UserId` üzerinde kalıcı hesaba geçer
- **Yeni endpoint:** `POST /api/auth/convert-guest/social`, gövde `{ "provider": "Google", "idToken": "..." }`. Misafirin erişim token'ı zorunludur.
- **Domain:** `User.ConvertFromGuestWithSocial`. E-posta/şifre dönüşümüyle ortak adımlar (e-posta, durum, token iptali, `UserRegisteredDomainEvent`) `ElevateGuest` içinde toplandı.
- **Application:** `ConvertGuestSocialCommand`, handler ve validator. İki dönüştürme handler'ının ortak son adımı (rol değişimi, token iptali, yanıt) `GuestConversionService` içinde.

| Durum | Yanıt | Misafir oturumu |
| :--- | :--- | :--- |
| Başarılı | 200, aynı `UserId`, yeni token çifti | Eski tüm token'lar iptal |
| Gövde hatalı | 400 `VALIDATION_ERROR` | Sağlam |
| Token yok | 401 | - |
| ID token geçersiz veya e-posta doğrulanmamış | 401 `INVALID_EXTERNAL_TOKEN` | Sağlam |
| Sosyal hesap başka kullanıcıya bağlı | 409 `SOCIAL_ACCOUNT_ALREADY_LINKED` | Sağlam |
| E-posta başka kullanıcıya ait | 409 `USER_ALREADY_EXISTS` | Sağlam |
| Çağıran zaten kayıtlı | 422 `USER_ALREADY_REGISTERED` | - |

409 alan istemci kullanıcıya "Bu hesap zaten var, giriş yapılsın mı?" diye sorar. Evet ise aynı `idToken` ile `social-login` çağırır. Misafir verisi bu durumda taşınmaz.

### 1.2. Kaybolan `/refresh` yanıtı artık hesabı kapatmaz
- Yeni refresh token rastgele değil, eskisinden türetilir: `HMACSHA512(HKDF(Jwt:Secret), eskiToken)`. Aynı eski token her zaman aynı yeni token'ı verir.
- Az önce döndürülmüş token tekrar gelirse, üç koşul birlikte sağlandığında aynı yeni token döner:
  1. İlk döndürmenin üzerinden 30 saniyeden az geçmiş. Pencere tekrar denemelerle uzamaz.
  2. Türetilen token'ın özeti `ReplacedByTokenHash` ile aynı. Çıkış, parola değişimi veya dönüştürmeyle iptal edilen token bu koşulu geçemez.
  3. Yeni token hâlâ aktif, yani hiç kullanılmamış.
- Koşullardan biri bozulursa bugünkü hırsızlık akışı çalışır: bütün oturumlar kapanır, 401 `TOKEN_REUSE_DETECTED` döner.
- **Ayar:** `JWT_REFRESH_TOKEN_REUSE_GRACE_SECONDS` (0-60, varsayılan 30, 0 kapatır). Zincir: `.env` → Vault → `Jwt:RefreshTokenReuseGraceSeconds`.

**Bilinen sınır:** Yanıt kaybolur ve uygulama 30 saniyeden sonra yeniden denerse misafir hesabı yine kaybolur.

### 1.3. Aynı akışta kapatılan üç açık
- `convert-guest` yalnızca isteği yapan erişim token'ını iptal ediyordu; misafirin diğer token'ları 60 dakikaya kadar kalıcı hesapta geçerliydi. Artık her iki dönüştürme de kullanıcının tüm eski token'larını iptal eder.
- `social-login` sağlayıcı adını istekteki yazımla kaydediyordu; `google` ve `Google` ayrı bağlantı olabiliyordu. Artık doğrulanmış sağlayıcı adı kaydedilir.
- Sağlayıcısı `null` olan `social-login` isteği validator içinde hata fırlatıyordu; artık 400 döner.

---

## 2. Neden Yaptık?
- **Neden ayrı endpoint?** `social-login` isteğine yanlışlıkla eklenen bir `Authorization` başlığı sessizce hesap dönüştürmemeli. Niyet URL'den okunur.
- **Neden hesap birleştirme yok?** Birleştirme, `UserId` taşıyan her serviste veri taşıma ve dağıtık transaction demektir. Task 2.5'te bilinçli olarak kaldırıldı.
- **Neden türetilmiş token?** İkinci bir rastgele token üretseydik iki oturum dalı açılırdı ve geciken ilk yanıt istemcinin elindeki token'ı ezebilirdi. Türetmede bütün yanıtlar aynı token'ı taşır, varış sırası önemsizleşir. Ham token'ı saklamak da gerekmez; veritabanında yine yalnızca SHA-256 özeti durur.
- **Neden IP eşleşmesi aranmıyor?** Wi-Fi'dan mobil veriye geçiş tam da yanıtın kaybolduğu andır.
- **Neden `DbUpdateException` için tek tekrar?** Aynı anda gelen iki refresh isteğinden ikincisi satır sürümü (`xmin`) çakışması yaşar. Wolverine handler'ı yeni scope ile bir kez daha çalıştırır, güncel veriyi okur ve hoşgörü yoluna düşer. Kural Identity'nin tüm komutlarını kapsar: aynı sosyal hesap için yarışan iki misafirden ikincisi 500 yerine 409 alır.

---

## 3. Hangi Pattern'leri Kullandık?
- **In-Place Elevation:** Kayıt yerinde yükselir, `UserId` değişmez, diğer servislerde veri taşınmaz.
- **Refresh Token Rotation + Reuse Interval:** Tek kullanımlık token ve kısa, dar koşullu tekrar penceresi.
- **Deterministic Key Derivation (HKDF + HMAC):** İmzalama anahtarı doğrudan kullanılmaz; `refresh-token-rotation` etiketiyle ayrı bir anahtar türetilir.
- **Optimistic Concurrency + Retry:** Kilit tutulmaz; kaybeden istek güncel veriyle tekrar dener.
- **Token Blacklist (kullanıcı geneli kesim zamanı):** `blacklist:user:{userId}` kesim anından önce üretilen her token'ı reddeder.

---

## 4. Güvenlik Etkisi (STRIDE)

| Tehdit | Senaryo | Durum |
| :--- | :--- | :--- |
| **Spoofing** | Çalınan eski refresh token 30 saniye içinde, yeni token kullanılmadan sunulur | **Kabul edilen artık risk.** Saldırgan yeni token'ı ve bir erişim token'ı alır. İki taraf aynı token'ı tutar: ilk kullanan döndürür, diğeri pencere dışında veya zincir ilerledikten sonra kullanınca hırsızlık tespiti çalışır |
| **Spoofing** | Başkasının e-postasıyla dönüştürme (Pre-Account Takeover) | `email_verified` denetimi sağlayıcı sınıfında, değişmedi; e-posta kayıtlıysa 409 |
| **Tampering** | `Jwt:Secret` sızması | Bugün de her erişim token'ı taklit edilebilir. Ek etki: elinde eski bir refresh token da olan saldırgan zinciri türetebilir. Sır değişince türetme de değişir |
| **Repudiation** | Hoşgörünün kötüye kullanımı | Her kullanım kullanıcı kimliğiyle uyarı seviyesinde loglanır; token loglanmaz |
| **Information Disclosure** | 409 ile hesap varlığı öğrenme | Yanıt yalnızca o e-postanın sahibi olduğunu ID token ile kanıtlayana döner |
| **Denial of Service** | Pencere içinde tekrar yağmuru | Hoşgörü yolu veritabanına yazmaz; Gateway'de IP başına saniyede 5 istek sınırı geçerli |
| **Elevation of Privilege** | Saldırganın kurduğu misafir oturumunu kurbanın kalıcı hesaba çevirmesi | Misafirken verilen tüm refresh ve erişim token'ları dönüştürme anında iptal edilir |

---

## 5. Nasıl Test Edilir?
```bash
scripts/ci-local.sh
docker compose -f docker-compose.yml -f docker-compose.apps.yml up -d --build
python3 e2e_tests/run_all.py
```
Elle denemek için `ShuffleSeries.Identity.Api.http` içindeki 6.6-6.13 ve 7.1-7.2 istekleri kullanılır.

| # | Senaryo | Beklenen | Nerede |
| :-- | :--- | :--- | :--- |
| 1 | Misafir Google ile dönüşür | 200, aynı `UserId`, misafirken alınan her erişim token'ı 401 | Entegrasyon, E2E |
| 2 | Sosyal hesap veya e-posta başkasına ait | 409, misafir oturumu çalışmaya devam eder | Entegrasyon, E2E |
| 3 | `email_verified=false` | 401, kullanıcı misafir kalır | Entegrasyon |
| 4 | Kayıtlı kullanıcı veya anonim çağırır | 422 / 401 | Entegrasyon, E2E |
| 5 | İki misafir aynı sosyal hesap için yarışır | Biri 200, diğeri 409 | Entegrasyon |
| 6 | Refresh yanıtı kaybolur, istemci hemen tekrar dener | 200, aynı refresh token | Entegrasyon, E2E |
| 7 | Eşzamanlı refresh istekleri | Hepsi 200, hepsi aynı refresh token | Entegrasyon |
| 8 | Eski token, yenisi kullanıldıktan sonra sunulur | 401, bütün oturumlar kapanır | Entegrasyon, E2E |
| 9 | Eski token pencere dışında sunulur | 401, bütün oturumlar kapanır | Birim, Entegrasyon |
| 10 | Pencere 0 | Hoşgörü yok, hırsızlık akışı (çıkışla iptal edilen token için bkz. Task 2.8) | Birim |
| 11 | Pencere ayarı 0-60 dışında | 30 saniye kullanılır | Birim |
