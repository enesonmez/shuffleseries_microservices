# Task 2.10: Kullanıcı Bilgisinde Giriş Yöntemi

## Ne Yaptık?

`GET /api/auth/me` yanıtına `signInMethods` alanı eklendi.

| Hesap | `signInMethods` |
| :-- | :-- |
| E-posta ve parola | `["Password"]` |
| Google ya da Apple | `["Google"]`, `["Apple"]` |
| İkisi birden (Task 2.9'dan sonra mümkün) | `["Password", "Google"]` |
| Misafir | `[]` |

## Neden Yaptık?

* **Sorun:** Parolası olmayan kullanıcıya "Parolayı değiştir" gösterilirse her deneme `INVALID_CURRENT_PASSWORD` alır. Mobil Hesabım ekranı (Task 2.4) bunu önceden bilmelidir.
* **Neden uygulama kendisi hatırlamıyor?** Hesaba başka cihazdan Google bağlanabilir, parola silinebilir. Doğru bilgi yalnızca sunucudadır.
* **Neden `hasPassword` ve sağlayıcı adı için iki alan değil?** Tek liste ikisini de söyler, çelişen iki alan oluşmaz.
* **Neden token'da değil?** Yalnızca bir ekran okuyor; token'da olsaydı değişiklik bir sonraki yenilemeye kadar eski kalırdı.

## Hangi Pattern'leri Kullandık?

* **CQRS okuma tarafı:** Bilgi hesaplanır, saklanmaz. Şema değişmedi, migration yok.
* **Açık sözleşme:** Yalnızca yöntemin adı döner. Sağlayıcıdaki kullanıcı kimliği ve parola özeti handler'dan dışarı çıkmaz.

## Nasıl Test Edilir?

```bash
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests --filter "FullyQualifiedName~GetCurrentUser"
```

| Senaryo | Nerede |
| :-- | :-- |
| Parolalı hesap | Birim, entegrasyon, E2E |
| Parola ve iki Google hesabı: her yöntem bir kez yazılır | Birim |
| Misafir boş, Google'a dönüşünce `Google` | Entegrasyon (gerçek PostgreSQL), E2E |

Entegrasyon testi, `GetByIdWithDetailsAsync` içindeki `UserLogins` yüklemesi çıkarılınca başarısız oluyor; denendi.
