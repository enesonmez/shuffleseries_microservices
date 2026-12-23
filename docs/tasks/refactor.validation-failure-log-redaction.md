# Refactor: Başarısız Komutların Parola ve Token'larını Loglardan Çıkarma

## 1. Ne Yaptık?
Başarısız olan her komut, parolası ve token'larıyla birlikte düz metin olarak loga yazılıyordu. Örnek: yanlış parolayla giriş, kayıtlı e-postayla kayıt, kısa parola seçme. İki sızıntı noktası kapandı:

| Nokta | Önce | Sonra |
| :--- | :--- | :--- |
| Wolverine'in `Invocation of {Message} failed!` satırı | `RegisterCommand { Email = ..., Password = ... }` | Yalnızca komutun tip adı |
| Doğrulama istisnasının metni | `Validation failure on: RegisterCommand { ... }` | `One or more validation errors occurred.` |

- `WolverineFailedMessageEnricher` (`Shared.Core.Web/Logging`): `UseSharedSerilog` hattında çalışır, yani konsol, dosya ve PostgreSQL hedeflerinin hepsi temizlenmiş kaydı alır.
- `LoggingMiddleware.OnException`: Doğrulama istisnasını komut içeriği olmadan, hata listesini koruyarak yeniden fırlatır.
- 400 `VALIDATION_ERROR` yanıtı, log seviyesi ve yığın izi değişmedi.

---

## 2. Neden Yaptık?
- **Maske neden yetmedi?** `SensitiveDataDestructuringPolicy` yalnızca `{@Nesne}` biçiminde loglanan nesnelere bakar. Wolverine `{Message}` yazdığı için Serilog nesnenin `ToString()` metnini alır; `record` tipleri orada bütün alanları basar.
- **Middleware neden yetmedi?** `LoggingMiddleware` kendi satırını temizliyordu ama istisnayı aynen yukarı bırakıyordu. Wolverine onu ayrıca kendi logluyor.
- **Neden log seviyesini kısmadık?** `MessageFailureLogLevel` satırı susturur, ama kuyruktan gelen mesajların hata kaydını ve yığın izini de götürür.
- **Neden komutlarda `ToString()` ezmedik?** Her yeni komutta hatırlamak gerekirdi. Ortak hat bütün servisleri ve gelecekteki komutları kapsar.

---

## 3. Hangi Pattern'leri Kullandık?
- **Log Enricher:** Kayıt hedeflere ulaşmadan tek noktada düzeltilir.
- **Exception Translation:** Hassas veri taşıyan kütüphane istisnası, aynı tipte temiz bir istisnaya çevrilir.
- **Gerçek Hat Testi:** Test, log çağrısını taklit etmek yerine gerçek Wolverine ve `UseSharedSerilog` hattını çalıştırır, sonra bütün log olaylarında sır arar.

---

## 4. Nasıl Test Edilir?
```bash
dotnet test ShuffleSeries.Shared.Core/ShuffleSeries.Shared.Core.Tests --filter "FullyQualifiedName~SerilogExtensionsTests"
python3 e2e_tests/run_all.py
docker logs shuffleseries_identity_api 2>&1 | grep -cE "Pass(word)?123!"
```

| # | Senaryo | Beklenen |
| :-- | :--- | :--- |
| 1 | Doğrulamadan geçemeyen komut | Parola ve e-posta hiçbir log olayında yok; tip adı var |
| 2 | Handler içinde hata veren geçerli komut | Aynı |
| 3 | E2E sonrası `docker logs ... \| grep -c` | 0 |
| 4 | Hatalı istek yanıtı | 400 `VALIDATION_ERROR`, alan bazlı hata listesi aynen |

**Wolverine sürümü yükseltilirken:** Enricher, Wolverine'in log şablonunu metin olarak eşler. Şablon değişirse 1. ve 2. senaryo kırmızıya döner.

**Kalan:** Alan istisnalarının kendi metni loglanmaya devam eder; örneğin `EmailAlreadyInUseException` e-postayı içerir. Parola veya token içermez.
