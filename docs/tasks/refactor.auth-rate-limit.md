# Refactor: Ortak IP Kullanan Telefonlar İçin Hız Sınırı

## Ne Yaptık?

* **Oturum uçlarını ayırdık:** `/api/auth/refresh`, `/revoke`, `/me` ve `/account` artık IP başına sıkı sınıra girmiyor; genel sınır (saniyede 100) geçerli.
* **Sıkı sınıra yoğunluk payı ekledik:** Giriş, kayıt, misafir oturumu ve parola değiştirmede bir IP bir anda 20 istek gönderebilir, sonra saniyede 5.
* **IPv6'yı `/64` bloğuna göre sayıyoruz.**
* **429 yanıtına `Retry-After` ekledik.**

## Neden Yaptık?

Turkcell ve Vodafone gibi operatörlerde birçok telefon internete aynı IP ile çıkar (CGNAT). Bütün `/api/auth/*` uçları IP başına saniyede 5 istekle sınırlıydı. Bir bildirimden sonra aynı saniyede uygulamayı açanlar birbirini engelleyebilirdi; aynı IP'den saniyede 5 istek gönderen tek kişi de herkesin token yenilemesini durdurabilirdi.

| Uç | Sınır | Gerekçe |
| :--- | :--- | :--- |
| `login`, `register`, `guest`, `social-login`, `convert-guest` | IP başına bir anda 20, sonra saniyede 5 | Kimlik henüz belli değil; misafir token'ı toplamak sınırı yükseltmemeli |
| `change-password` | Aynı | Mevcut parolayı doğrular ve hesap kilidi yok; çalınmış token'la parola denenebilir |
| `refresh`, `revoke`, `me`, `account` | Genel sınır: kullanıcı veya IP başına saniyede 100 | Refresh token rastgeledir, deneyerek bulunamaz |

## Hangi Pattern'leri Kullandık?

* **Token Bucket:** Kovada 20 hak vardır, saniyede 5 hak eklenir. Sabit pencerenin aksine kısa yoğunluğu geçirir, sürekli hızı yine sınırlar.
* **Güvenli varsayılan:** Sıkı sınır `/api/auth/{**catch-all}` rotasında kaldı. Yeni eklenen bir auth ucu kendiliğinden sıkı sınıra girer; gevşek uçlar `auth-session-route` içinde tek tek yazılıdır.

## Bilinen Sınırlar

* **Sessizlikten sonra 40 istek geçebilir.** .NET'in sınırlayıcısı, birkaç saniye dolu bekleyen kovayı kullanım başlayınca bir kez daha doldurur. Ölçüm: 8 saniye bekleyen kovadan önce 20, 0,3 saniye sonra 20 istek daha geçti; sonrasında saniyede 5.
* **Aynı IP'deki kötü niyetli biri hâlâ etkili olabilir.** Token'sız istekler IP başına saniyede 100'lük genel sınırı paylaşır. Reddedilen giriş isteği bu sınırdan 2 hak harcar; saniyede yaklaşık 60 giriş denemesi, aynı IP'dekilerin yenilemesini de durdurur. Önceden saniyede 5 istek yetiyordu.
* **Sayaçlar her Gateway'in kendi belleğindedir.** Üç Gateway çalışırsa sınır fiilen üç katına çıkar. Identity sayısı bunu etkilemez. Hesap kilidi (15 dakikada 10 hatalı giriş) Redis'tedir ve ortaktır.
* **Canlıda `FORWARDED_HEADERS_KNOWN_NETWORKS` zorunludur.** Yük dengeleyicinin ağı yazılmazsa bütün kullanıcılar tek IP görünür. Araya CDN de girerse `ForwardLimit = 1` ayrıca değişmelidir.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Tests --filter "FullyQualifiedName~RateLimiting"
dotnet test ShuffleSeries.ApiGateway/ShuffleSeries.ApiGateway.IntegrationTests
python3 e2e_tests/run_all.py
```

| Test | Beklenen |
| :--- | :--- |
| Yeni bir IP'den aynı anda 40 giriş isteği | En çok 20'si 429; hepsinde `Retry-After` |
| Aynı anda 40 `refresh`, `revoke`, `me`, `account` isteği | 429 yok |
| Aynı anda 40 `guest`, `change-password` isteği | 429 var |
| Aynı `/64` bloğundan iki IPv6 adresi | Ortak sayaç |
| Farklı `/64` bloğundan iki IPv6 adresi | Ayrı sayaç |
