# Refactor: Wolverine Statik Kod Üretimi (Pre-Generated Handlers)

## 1. Ne Yaptık?
Catalog, Identity ve ShuffleEngine servisleri üretimde ve konteyner imajında Wolverine handler kodunu artık çalışma anında Roslyn ile derlemiyor; repoya eklenmiş hazır kodu yüklüyor.

- **Mod seçimi:** `ShuffleSeries.Shared.Core.Web/Messaging/WolverineCodegenExtensions.cs` içindeki `UseSharedPreGeneratedCode`, ortam `Production` ise veya süreç resmi .NET imajında çalışıyorsa (`DOTNET_RUNNING_IN_CONTAINER=true`) `TypeLoadMode.Static` seçer. Yerel `dotnet run` ve testler (`Testing` ortamı) `Dynamic` kalır.
- **Üretilen kod:** `ShuffleSeries.{Service}.Api/Internal/Generated/WolverineHandlers/` altında 74 dosya (Catalog 49, Identity 11, ShuffleEngine 14). Elle düzenlenmez.
- **Üretim betiği:** `scripts/wolverine-codegen.sh` üç servis için `dotnet run -- codegen write` çalıştırır; `--check` ile çalışma ağacında fark kalırsa hata verir.
- **Komut satırı:** `Program.cs` dosyaları `await app.RunAsync()` yerine `return await app.RunJasperFxCommands(args)` ile biter; argümansız başlatma eskisi gibi host'u çalıştırır.
- **Roslyn imajdan çıktı:** `WolverineFx.RuntimeCompilation` Api projelerinde yalnız `Debug` yapılandırmasında, test projelerinde her zaman referanslı; `Shared.Core.Application` üzerindeki geçişli referans kaldırıldı. Dockerfile'larda `dotnet restore` artık `-p:Configuration=$BUILD_CONFIGURATION` alır.
- **Kapılar:** `.editorconfig` içinde `**/Internal/Generated/**` `generated_code = true`; CI'da "Verify Wolverine Pre-Generated Code Is Up To Date" adımı.
- **Scaffold:** `scripts/scaffold_service.py` şablonu aynı düzeni üretir.

### Ölçüm (aynı makine, `docker stats`, 512 MB sınır)
| | Catalog | Identity | ShuffleEngine |
| :-- | :-- | :-- | :-- |
| Boşta, önce (Dynamic) | 90 MB | 88 MB | 78 MB |
| Boşta, sonra (Static) | 104 MB | 98 MB | 80 MB |
| Tam E2E sonrası, önce | 347 MB | 298 MB | 284 MB |
| Tam E2E sonrası, sonra | **181 MB** | **138 MB** | **118 MB** |
| Kazanç (E2E sonrası) | -166 MB (%48) | -160 MB (%54) | -166 MB (%58) |

İmaj boyutu servis başına ~313 MB'tan ~284 MB'a indi. "Önce" değerleri v4 refactor ölçümünden alınmıştır; bu oturumda yeniden ölçülmedi. Boşta değer biraz yükseldi: statik modda handler tipleri açılışta yüklenir; ayrıca ölçüm anı farkı olabilir.

---

## 2. Neden Yaptık?
- **Belleği Roslyn tutuyordu:** Dinamik modda her handler ilk kullanımda derlenir; derleyici ve ürettiği derlemeler süreçte kalır. GC ayarları bu yüzden işe yaramamıştı. Statik modda derleyici hiç yüklenmez.
- **Soğuk başlangıç:** İlk istekte derleme beklenmez.
- **Daha küçük saldırı yüzeyi:** Üretim imajında çalışma anında kod derleyen bileşen yok.
- **Neden ortam adı yetmedi?** Compose yığını imajı `Development` ortamında çalıştırıyor (migration + Swagger için). İmajda Roslyn olmadığından orada da statik olmak zorunda; `DOTNET_RUNNING_IN_CONTAINER` bunu ek ayar gerektirmeden söyler.
- **Testler neden dinamik?** Üretilen kod DI kayıtlarının şeklini içine gömer (ör. `internal` somut tip için service location, public tip için doğrudan `new`). Servisleri mock ile değiştiren testlerde hazır kod yanlış olur.

---

## 3. Hangi Pattern'leri Kullandık?
- **Ahead-of-Time Code Generation:** Çalışma anı işi derleme zamanına taşındı.
- **Environment-Based Strategy:** Aynı kod tabanı, ortama göre Static / Dynamic.
- **Generated Code as Source + Drift Gate:** Üretilen kod repoda durur, CI yeniden üretip farkı reddeder (EF Core migration anlık görüntüsüyle aynı mantık).

---

## 4. Nasıl Test Edilir?
```bash
scripts/wolverine-codegen.sh
dotnet build -c Release
dotnet test -c Release
docker compose -f docker-compose.yml -f docker-compose.apps.yml up -d --build
python3 e2e_tests/run_all.py
docker stats --no-stream
```

| # | Senaryo | Beklenen |
| :-- | :--- | :--- |
| 1 | `docker logs shuffleseries_catalog_api` | "The Wolverine code generation mode is Static ..." satırı |
| 2 | İmajda `/app` içeriği | `JasperFx.RuntimeCompiler.dll` ve `Wolverine.RuntimeCompilation.dll` yok |
| 3 | Yeni bir handler ekle, betiği çalıştırmadan `scripts/wolverine-codegen.sh --check` | Çıkış kodu 1, eskimiş dosya listesi |
| 4 | Betiği art arda iki kez çalıştır | İkinci koşuda `git status` değişmez (çıktı deterministik) |
| 5 | `WolverineCodegenExtensionsTests` | Production ve konteyner Static; Development ve Testing Dynamic |
| 6 | Tam E2E sonrası `docker stats` | Servis başına 200 MB altı |

## 5. Ne Zaman Yeniden Üretilir?
Handler, mesaj tipi, validator, Wolverine middleware'i veya bir handler bağımlılığının DI kaydı (yaşam süresi, somut tipin görünürlüğü) değiştiğinde `scripts/wolverine-codegen.sh` çalıştırılıp çıktı commit'lenir.
