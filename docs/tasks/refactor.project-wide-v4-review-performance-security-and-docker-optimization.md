# Refactor — Proje Geneli v4: Güvenlik, Performans, Kural Uyumu ve Docker Optimizasyonu

## 1. Ne Yaptık?
Projenin tamamı üç bağımsız incelemeyle (`performance-guard`, `threat-modeling`, `architecture-standard` + `ponytail`) tarandı; doğrulanan bulgular altı aşamada düzeltildi.

1. **Güvenlik**
   - Repodaki 2033'e kadar geçerli Admin token'ları ve herkese açık varsayılan `JWT_SECRET` kaldırıldı; anahtar artık zorunlu (`${JWT_SECRET:?}`), `.http` ve E2E token'ları `e2e_tests/dev_tokens.py` ile kök `.env`'den üretiliyor.
   - Tüm compose portları `127.0.0.1`'e bağlandı; sosyal giriş imza doğrulaması varsayılan olarak açık; `ASPNETCORE_ENVIRONMENT` dışarıdan değiştirilebilir.
   - `X-Forwarded-For` yalnız loopback'ten kabul ediliyor; ek ağlar `ForwardedHeaders:KnownNetworks` ile veriliyor.
   - Hesap bazlı giriş kilidi: 15 dakikada 10 hatalı deneme → `429 LOGIN_ATTEMPTS_EXCEEDED`.
   - Koddaki varsayılan RabbitMQ/Vault kimlik bilgileri kaldırıldı; RabbitMQ ayarı tek yardımcıdan (`RabbitMqConnectionFactoryExtensions`) okunuyor.
   - Identity handler'larında token kara liste servisi zorunlu bağımlılık oldu.
2. **Performans**
   - Platform güncellemesi tam havuz yeniden kurulumu yerine ısınma işaretini siliyor; Mood/Genre güncellemesi yeniden kurulum tetiklemiyor.
   - Outbox parti boyutu 20 → 100; OpenTelemetry oran tabanlı örnekleme; `AddDbContextPool`; Redis toplu yazımda paylaşılan anahtara tek `EXPIRE`; bağlantı havuzu 50 → 30.
3. **Mimari kurallar**
   - 1-Class-1-File ihlalleri, referanssız kod, ShuffleEngine asimetrileri ve çıplak `catch` blokları giderildi; yanlış klasördeki testler SUT yoluna taşındı; 14 eksik Catalog validator testi yazıldı.
4. **Merkezi paket sürümleri**: `Directory.Packages.props`.
5. **Gerçek PostgreSQL testleri**: EF Core InMemory tamamen kaldırıldı; 12 test sınıfı Testcontainers'a taşındı (yeni `ShuffleSeries.Shared.Core.IntegrationTests` projesi dahil), üretimdeki InMemory'ye özel dallar silindi.
6. **Docker**: `aspnet:10.0-noble-chiseled-extra` tabanı, CI ile aynı derleme kuralları, salt-okunur dosya sistemi, CPU/bellek sınırları, kullanılmayan MongoDB/Elasticsearch `profiles` arkasında.

### Ölçümler (Apple Silicon, Docker Desktop, aynı koşullar)
| Ölçüm | Önce | Sonra |
| :--- | :--- | :--- |
| İmaj boyutu (servis başına, `docker images`) | ~450 MB | ~310 MB |
| Bellek, boşta (Catalog / Identity / ShuffleEngine / Gateway) | 110 / 103 / 83 / 44 MB | 90 / 88 / 78 / 41 MB |
| Bellek, tam E2E sonrası | 403 / 330 / 306 / 90 MB | 347 / 298 / 284 / 71 MB |
| Bellek sınırı | Yok (ana makinenin tamamı) | 512 MB (gateway 256 MB) |
| Varsayılan `docker compose up` ile başlayan kullanılmayan altyapı | MongoDB + Elasticsearch | Yok |

---

## 2. Neden Yaptık?
- **Açık imza anahtarı = herkes Admin (OWASP API2/API8):** Fallback secret repoda durduğu sürece token kara listesi dahil hiçbir kontrol anlam taşımaz; saldırgan yeni `jti` ile token basabilir. Bu yüzden imza anahtarı için fallback tamamen kaldırıldı.
- **Güvenli varsayılan (fail-safe):** İmza doğrulaması, port bağlama ve vekil güveni "belirtilmezse güvenli" olacak şekilde çevrildi; yerel kolaylık `.env` içinde bilinçli bir tercih olarak kalıyor.
- **IP sınırı tek başına yetmez (OWASP API4):** IP değiştiren saldırgana karşı hesap bazlı sayaç gerekir.
- **Olay başına yeniden kurulum pahalıdır:** N taksonomi olayı tüm kataloğu N kez gRPC ile sayfalıyordu; ısınma işaretini silmek bunları tek kuruluma indirir.
- **InMemory yalan söyler:** Outbox/Inbox'ın gerçek SQL yolu hiç test edilmiyordu. Taşıma sırasında yalnız InMemory'de geçen iki sahte senaryo bulundu.
- **Küçük ve kilitli imaj:** Kabuksuz, root olmayan, salt-okunur konteyner saldırı yüzeyini küçültür; sınırlar tek servisin tüm makineyi tüketmesini önler.
- **Bellek GC ayarıyla düşmüyor:** `DOTNET_GCgen0MaxBudget` + `DOTNET_GCConserveMemory` denendi, fark ölçülmedi (343 MB / 347 MB). Yük sonrası belleği Wolverine'in çalışma anındaki Roslyn derlemesi tutuyor; kalıcı çözüm statik kod üretimidir (kapsam dışı, aşağıda).

---

## 3. Hangi Pattern'leri Kullandık?
- **Fail-Fast & Secure by Default:** Zorunlu sır, eksik kimlik bilgisinde açılışta hata.
- **Account Lockout (sabit pencereli sayaç):** Redis'te atomik `INCR` + `EXPIRE` (Lua); TTL'siz anahtar oluşamaz.
- **Cache Invalidation by Marker (coalescing):** Olaylar ısınma işaretini siler, periyodik iş tek kurulum yapar.
- **Object Pooling:** `AddDbContextPool`.
- **Parent-Based Ratio Sampling:** İz kararını kök span verir, alt servisler uyar.
- **Central Package Management.**
- **Fixture per Collection + Database per Test:** Tek PostgreSQL konteyneri, test başına boş veritabanı.
- **Multi-Stage Build + Distroless (chiseled) Runtime.**

---

## 4. Nasıl Test Edilir?
```bash
dotnet build -c Release
dotnet test -c Release                      # Docker açık olmalı (Testcontainers)
docker compose -f docker-compose.yml -f docker-compose.apps.yml up -d --build
python3 e2e_tests/run_all.py
```

| # | Senaryo | Beklenen |
| :-- | :--- | :--- |
| 1 | Eski (repodan silinen) Admin token'ı ile `GET /api/catalog/movies` | 401 |
| 2 | `.env` içinde `JWT_SECRET` yokken `docker compose config` | "required variable JWT_SECRET is missing" hatası |
| 3 | `docker ps` port sütunu | Tüm portlar `127.0.0.1:` ile başlar |
| 4 | Aynı e-postaya 10 hatalı giriş, ardından 11. deneme (doğru parola dahil) | 429, `code: LOGIN_ATTEMPTS_EXCEEDED` |
| 5 | Var olmayan e-postaya 10 hatalı giriş, 11. deneme | 429 (hesap varlığı sızmaz) |
| 6 | Özel ağdan `X-Forwarded-For` ile istek (KnownNetworks boş) | Başlık yok sayılır, gerçek eş IP'si kullanılır |
| 7 | `MessageBroker:Username` olmadan servis açılışı | `InvalidOperationException` |
| 8 | Platform `Updated` olayı | Yalnız `ClearWarmMarkerAsync`; Mood/Genre `Updated` → işlem yok |
| 9 | Outbox'ta yanlış biçimli JSON içeriği | `RetryCount` artar, `Error` dolar, yayın yapılmaz |
| 10 | Inbox: ilk çağrı hata, ikinci çağrı başarı | Kayıt `IsProcessed = true`, `Error = null` |
| 11 | `docker inspect <servis>` | `ReadonlyRootfs=true`, `CapDrop=[ALL]`, `User=1654`, bellek sınırı tanımlı |

Sonuç: 1313 birim/mimari/entegrasyon testi ve 4 E2E paketi (249 senaryo) geçti.

---

## 5. Kapsam Dışı Bırakılan Açık Bulgular
- **Wolverine statik kod üretimi:** Yük sonrası servis başına ~300 MB belleğin ana kaynağı çalışma anı Roslyn derlemesi. `TypeLoadMode.Static` + önceden üretilmiş kod ayrı bir görevdir.
- PBKDF2 yineleme sayısı (100.000 → 210.000; yeniden hash yolu gerekir).
- Gateway'de TLS/HSTS ve güvenlik başlıkları (ingress kararı).
- Catalog gRPC'de kimlik doğrulama (ağ izolasyonuna dayanıyor).
- Isınma sayfalamasında `COUNT(*)` + `OFFSET` (100k+ katalogda keyset sayfalama).
- Redis `BacklogPolicy.FailFast`, `catalog.proto` ve `TestJwtGenerator` kopyaları, `launchSettings.json` izleme kararı.
- Yalnız testlerin kullandığı üyeler: `IEpisodeRepository.GetStandaloneEpisodesAsync`, `IPermissionRepository.GetAllAsync/GetByCodeAsync`, `HardDeleteScope.Begin`; işlenmeyen `TriggerReason`.
- Domain varlıklarındaki `DateTime.UtcNow` varsayılanları ve birden çok SUT'u kapsayan paket test dosyaları.
