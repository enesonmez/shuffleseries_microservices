Bu doküman, ShuffleSeries projesinin uçtan uca geliştirme sürecini aşamalara (Milestones) ve görevlere (Tasks) bölerek detaylandırır. Proje; güvenli, ölçeklenebilir, yüksek performanslı ve "Senior" seviye mimari pratiklere (DDD, CQRS, Event-Driven, Observability) uygun olarak inşa edilecektir.

# Milestone 1: Altyapı, Çekirdek (Shared.Core) ve CI/CD Kurulumu
Mikroservislerin üzerinde yükseleceği ortak yapıların ve dağıtım kanallarının kurulması.
* [x] Task 1.1: Shared.Core Geliştirmeleri
  * Tüm servislerde kullanılacak BaseEntity, CustomException ve ortak DTO'ların oluşturulması.
  * Global Exception Handling Middleware ve standart ProblemDetails yanıt yapısının kurulması.
* [x] Task 1.2: Soft Delete Altyapısı
  * Entity'lere IsDeleted flag'i eklenerek EF Core seviyesinde Global Query Filter (Interceptor veya Base DbContext) ile Soft Delete mantığının entegre edilmesi.
* [x] Task 1.3: Local Development Altyapısı (Docker Compose)
  * Geliştirme ortamında kullanılacak PostgreSQL, MongoDB, Redis, Elasticsearch ve RabbitMQ'nun yapılandırılarak tek bir docker-compose.yml dosyası ile ayağa kaldırılması. (Not: Mikroservis Dockerfile'ları burada değil, her servis geliştirildikçe kendi task'i içinde yazılacaktır).
* [x] Task 1.4: Secret Management (Vault) Entegrasyonu
  * HashiCorp Vault altyapısının docker-compose ortamına servis olarak eklenmesi ve ayağa kaldırılması.
  * Shared.Core içerisine, mikroservisler ayağa kalkarken (Bootstrap aşamasında) konfigürasyonları doğrudan Vault üzerinden güvenli bir şekilde okuyacak .NET Configuration Provider entegrasyonunun yazılması.
* [x] Task 1.5: Swagger altyapısı kurulumu
  * Microsoft.AspNetCore.OpenApi (.NET 10 yerel motoru) ile OpenAPI v3 dokümantasyon altyapısının Shared.Core.Web içerisine kurulması.
  * Klasik Swagger UI (/swagger) ve modern Scalar API Reference (/scalar/v1) arayüzlerinin tek merkezden entegrasyonu.
  * IOpenApiDocumentTransformer ile otomatik JWT Bearer (Authorize) yetkilendirme şemasının OpenAPI dokümanına enjekte edilmesi.
  * Catalog.Api Minimal API endpoint'lerinin zengin OpenAPI metadata'ları (özet, açıklama, tag, typed status codes) ile dokümante edilmesi.
* [x] Task 1.6: CI/CD Pipeline (GitHub Actions)
  * GitHub Actions üzerinde .NET 10 ve Java 21 runtime'ları ile çok aşamalı CI/CD pipeline'ının oluşturulması (.github/workflows/ci.yml).
  * dotnet format --verify-no-changes ile otomatik Clean Code ve stil kapısı (Style Gate).
  * SonarQube / SonarCloud entegrasyonu, XPlat Code Coverage (Cobertura/OpenCover) raporlaması ve otomatik artifact yükleme.
  * Catalog.Api ve ApiGateway için Docker container build doğrulama (Container Integrity Gate).
* [x] Task 1.7: SonarQube Kalite Kapısı, Kod Kapsama (Code Coverage) ve Güvenlik Sıkılaştırması
  * Dockerfile'lar üzerinde Least Privilege prensibi ile non-root `USER app` güvenliği (S6471).
  * CORS mimarisinin güvenli olarak incelenmesi ve onaylanması (S5122).
  * appsettings dosyalarından sabit Vault adreslerinin arındırılması ve 12-factor env yönetimi.
  * BaseEntity eşitlik operasyonlarının Microsoft standartlarına (S3875) uyarlanması.
  * Domain event snapshotting ve Outbox bütünlüğünün `.ToList()` ile güvenceye alınması.
  * Kod kapsama oranının (Code Coverage) %90.2'ye çıkarılması, 171 testin hatasız geçmesi ve SonarQube Quality Gate'in (Green / OK) tescillenmesi.
* [x] Task 1.8: Mimari Bağımlılık ve Testcontainers Tabanlı Gerçek Entegrasyon Test Altyapısı
  * NetArchTest.Rules ile Onion Architecture katman bağımlılıklarını (Domain, Application, Infrastructure, Api) ve CQRS/DDD tasarım kurallarını denetleyen merkezi Architecture Tests projesinin kurulması.
  * Testcontainers for .NET (PostgreSQL) entegrasyonu ile InMemory yerine gerçek Docker veritabanı container'ı üzerinde çalışan izole entegrasyon test altyapısının kurulması.
  * WebApplicationFactory (ASP.NET Core Mvc Testing) ile Minimal API endpoint'lerinin gerçek HTTP istekleriyle uçtan uca test edilmesi.
* [x] Task 1.9: Temel Gözlemlenebilirlik (Observability), Asenkron Serilog Sinks Mimarisi, Outbox Zehirli Mesaj Direnci, Vault Seeding ve Idempotency Temeli
  * CorrelationId & Context Propagation: İstemciden gelen `X-Correlation-ID` header'ını yakalayan, yoksa üreten, Serilog LogContext ve W3C Activity etiketlerine enjekte eden, downstream HTTP çağrılarına taşıyan `CorrelationIdMiddleware` ve `CorrelationIdDelegatingHandler`.
  * Asenkron ve Genişletilebilir Serilog Mimarisi: `Serilog.Sinks.Async` ile non-blocking ring buffer tabanlı; konfigürasyon (`appsettings`/Vault) ve kod üzerinden Console, File (Rolling File), PostgreSQL sink'lerini destekleyen ve yeni sink'lerin (Seq, Loki, Elastic) `ILogSinkConfigurator` ile kolayca takılabildiği modüler loglama altyapısı.
  * OpenTelemetry Enstrümantasyonu: ASP.NET Core, HttpClient ve EF Core çağrılarının W3C trace standartlarında izlenmesi ve OTLP exporter hazırlığı.
  * Standart Health Checks: Liveness (`/health/live`) ve Readiness (`/health/ready`) probe'larının standart JSON sözleşmesiyle sunulması.
  * Wolverine Birleşik Mesajlaşma Mimarisi: MediatR ve MassTransit ikilisi kaldırılarak tüm servislerde (Shared.Core, Catalog, Identity ve Scaffolding) in-memory CQRS ve RabbitMQ transport katmanları Roslyn Source Generator tabanlı, Native AOT uyumlu ve MIT lisanslı `WolverineFx` çatısına göç ettirildi; compile-time Logging ve Performance middleware'leri inşa edildi, `opts.UseFluentValidation()` devreye alındı, Clean Architecture Application ve Infrastructure extension ayrımı tamamlandı ve Outbox publish timeout güvencesi sağlandı.
  * Outbox Dayanıklılığı ve Zehirli Mesaj Koruması: `OutboxMessage` entity'sinde `RetryCount`, PostgreSQL kısmi indeksi (`WHERE "ProcessedOnUtc" IS NULL`), `OccurredOnUtc` indeksi ve `MaxRetries = 3` ile head-of-line blocking önleme.
  * HashiCorp Vault Seeding & Sırsız AppSettings: Tüm loglama tercihleri, OpenTelemetry ayarları ve altyapı sırlarının `init-vault.sh` seed scriptine taşınması, `appsettings.json` dosyalarının sır ve operasyonel değerlerden arındırılması.
  * Inbox & Integration Event Sözleşmeleri: `IIntegrationEvent` ve `InboxMessage` entity'leri ile idempotent event tüketimi temeli.

# Milestone 2: API Gateway ve Identity (Auth) Service
Kullanıcı girişlerinin, sosyal kimlik doğrulamanın ve sistem trafiğinin yönetilmesi.
* [x] Task 2.1: YARP API Gateway Kurulumu
  * YARP tabanlı Gateway projesinin oluşturulması.
  * Mobil uygulamalardan gelecek yüksek istekleri (özellikle auth ve shuffle endpoint'lerini) korumak için Rate Limiting konfigürasyonlarının yapılması.
  * Gateway seviyesinde JWT Validasyonu (Authentication) yapısının kurulması.
  * Role & Claims bazlı Yetkilendirme (Authorization) politikalarının YARP route'larına entegre edilmesi (Böylece geçersiz token'a veya yetkisiz claim'e sahip istekler iç servislere hiç ulaşmadan Gateway'den döner).
* [x] Task 2.2: Identity Service Geliştirmesi
  * POST /api/auth/register: Yeni kullanıcı e-posta/şifre kaydı.
  * POST /api/auth/login: Credential doğrulaması ve JWT + Refresh Token dönülmesi.
  * POST /api/auth/refresh: Süresi dolan JWT'nin refresh token ile yenilenmesi.
  * POST /api/auth/revoke: Kullanıcı çıkış yaptığında token'ın geçersiz kılınması.
  * POST /api/auth/guest: Misafir kullanıcı oturumu oluşturma (Anonim session ID, Guest JWT ve başlangıç 3 bilet hakkı ile sıfır sürtünmeli başlatma).
  * POST /api/auth/social-login: Apple ve Google SSO (Tek Tıkla Giriş) ID token doğrulaması ve otomatik hesap eşleme.
  * POST /api/auth/convert-guest: Misafir oturumunun aynı UserId ile yerinde kalıcı hesaba dönüştürülmesi (In-Place Elevation).
  * POST /api/auth/change-password: Yetkilendirilmiş kullanıcının parolasını güncellemesi ve aktif oturumları yenilemesi.
  * DELETE /api/auth/account: Kullanıcı hesabını ve tüm kişisel verilerini kalıcı olarak silme (Apple App Store Guideline 5.1.1(v) ve GDPR/KVKK yasal uyumluluk gereksinimi).
* [x] Task 2.3: Güvenlik ve Token Blacklist Mimarisi
  * Sektörde kullanılan tüm JWT güvenlik mekanizmalarının oluşturulması (`jti`, `iat`, `nbf`, `security_stamp`, katı `ClockSkew = TimeSpan.Zero` tolerans sıfırlaması - OWASP API4).
  * Revoke edilen (kullanımdan kalkan) token'lar için Redis üzerinde yüksek performanslı iki kademeli Blacklist (`ITokenBlacklistService` & `RedisTokenBlacklistService`):
    * Tekil token seviyesinde kalan TTL ömrüyle `blacklist:token:{jti}` kaydı.
    * Hesap silme (`/account`) ve Token Reuse saldırılarında tüm oturumları anında geçersiz kılan `blacklist:user:{userId}` Unix zaman damgası kaydı.
  * API Gateway seviyesinde `OnTokenValidated` hook'u ile Redis Blacklist sınır denetimi (Edge Enforcement) sağlanarak iptal edilmiş token'ların downstream mikroservislere ulaşmadan RFC 7807 `401 Unauthorized` (`AUTH_TOKEN_REVOKED`) ile kesilmesi.
  * HashiCorp Vault üzerinden merkezi Redis yapılandırması (`Redis:Host`, `Redis:Port`, `Redis:Password`), fail-open dayanıklılık stratejisi ve 35/35 tam başarılı uçtan uca `curl` test paketi ile doğrulanması.
* [x] Task 2.4: Outbox Pattern ve Identity Event Choreography
  * Dağıtık sistem tutarlılığı için Transactional Outbox Pattern uygulanması.
  * Identity Domain Event'lerinin (`UserRegisteredDomainEvent`, `UserAccountDeletedDomainEvent`) Bounded Context sınırlarını ihlal etmeden `ShuffleSeries.Shared.Core.Domain.Events` altındaki public Integration Event sözleşmelerine (`UserRegisteredEvent`, `UserAccountDeletedEvent`) Anti-Corruption Layer (ACL) prensibiyle dönüştürülmesi.
  * Outbox mesaj `Id` değerinin Integration Event `Id` alanına atanarak downstream consumer'lar için güvenli InBox Idempotency (deduplication) güvencesi sağlanması.
  * Arka plan Quartz `ProcessOutboxMessagesJob` üzerinde poison message koruması (`MaxRetries = 3`), retry sayacı yönetimi ve `ProcessedOnUtc` takibi.
  * `UserRegisteredEvent` fırlatılması (Tüketenler: Notification Service -> Hoş geldin e-postası, Economy -> Streak/XP profilini ilklendirme, Profile Service -> Başlangıç profil kaydı).
  * `UserAccountDeletedEvent` fırlatılması (Tüketenler: Profile, User Library, Ticket Economy, Notification -> Cihaz tokenlarını ve kişisel verileri temizleme).
* [x] Task 2.5: Identity Sıkılaştırma (Hardening), ConvertFromGuest Mimarisi ve Üretim Hazırlığı
  * MergeGuestAccount ve UserMergedEvent mimarisinin tamamen kaldırılarak, sektör standardı sürtünmesiz ConvertFromGuest (In-Place Elevation) mimarisine geçilmesi (UserId korunarak veritabanında yerinde dönüşüm, dağıtık mikroservislerde veri taşıma ihtiyacının sıfırlanması).
  * POST /api/auth/convert-guest: Misafir oturumunun aynı UserId ile kalıcı e-posta/şifre hesabına dönüştürülmesi ve UserRegisteredEvent fırlatılması.
  * POST /api/auth/change-password: Mevcut şifre doğrulaması, yeni şifre hashleme ve oturumların iptali ile şifre güncelleme desteği.
  * Sosyal Giriş Güvenlik Sıkılaştırması: BaseJwtSocialAuthProvider içinde email_verified claim denetimi ile Pre-Account Takeover koruması.
  * Zamanlama Saldırısı Koruması: LoginCommandHandler içinde kullanıcı bulunamadığında sahte hash (DummyHash) ile sabit zamanlı (constant-time) yanıt eşitliği.
  * API Gateway Güvenlik Altyapısı: Program.cs içinde UseForwardedHeaders middleware'i ile reverse proxy arkasında gerçek istemci IP çözümlemesi.
  * Performans & Bellek Optimizasyonu: UserRepository içinde gereksiz RefreshTokens yüklemelerinin arındırılması ve süresi 30 günden eski/iptal edilmiş token'lar için periyodik PurgeExpiredRefreshTokensJob arka plan işi.
* [x] Task 2.6: Misafirin Apple/Google ile Dönüşümü ve Refresh Token Hoşgörüsü
  * POST /api/auth/convert-guest/social: Misafir oturumunun aynı UserId ile Apple/Google hesabına yerinde dönüştürülmesi; sosyal hesap veya e-posta başkasına aitse 409 ve misafir oturumunun korunması.
  * Her iki dönüştürmede misafirken verilen tüm erişim ve refresh token'larının iptali.
  * Refresh token tekrar penceresi (varsayılan 30 sn, ayarlanabilir): yanıtı kaybolan istemciye aynı halef token'ın dönmesi; pencere dışı veya halefi kullanılmış tekrarın hırsızlık sayılmaya devam etmesi.
  * Veritabanı yarışını kaybeden komutların güncel veriyle bir kez tekrarlanması (Wolverine RetryOnce).
* [x] Task 2.7: Güvenlik Denetimi (run-1) Düzeltmeleri
  * Refresh token'ların `SecurityStamp`'e bağlanması, giriş kilidi anahtarının hesap aramasıyla aynı normalizasyonu kullanması ve imzalı sosyal giriş token'larında claim eşleme hatasının giderilmesi.
* [x] Task 2.8: Unutulmuş Cihazın Token'ı Hırsızlık Sayılmasın
  * Çıkış veya toplu iptalle (parola değişimi, misafir dönüşümü) ölmüş oturumun refresh token'ı tekrar gelince yalnızca o isteğin reddedilmesi; canlı halefi olabilecek token'ın tekrarının hırsızlık sayılmaya devam etmesi.
  * Rotasyon kaydının çıkışla silinememesi ve yanıtı kaybolmuş refresh'ten sonraki çıkışın halef token'ı da iptal etmesi.
  * Başkasının devam ettirdiği oturumdan çıkışın hırsızlık sayılması ve bütün oturumları kapatması.
* [x] Refactor: Parola Hash'inin Argon2id'ye Geçişi
  * PBKDF2 yerine Argon2id (19 MiB, 2 geçiş); maliyetin hash ile saklanması ve farklı maliyetli hash'in başarılı girişte yenilenmesi.
  * Parola hash'i hesaplayan endpoint'lere ortak eşzamanlılık sınırı: çok adresli saldırıda diğer endpoint'lerin çalışmaya devam etmesi.
* [x] Refactor: Misafir Temizliğinin Diğer Servislere Duyurulması
  * 60 gündür kullanılmayan misafirler silinirken her biri için aynı transaction'da outbox kaydı yazılması ve `UserAccountDeletedEvent` yayınlanması.
* [ ] Task 2.9: E-posta Doğrulama ve Parola Sıfırlama (Yayından önce zorunlu)
  * Bağımlılık: E-posta gönderimi bugün yok; Task 9.2'nin e-posta kısmı bu görevden önce veya bununla birlikte yapılır. Balayı kuralı için Task 8.1.
  * Karar (26.12.2026): Doğrulama girişi engellemez, ama balayının devamı ona bağlıdır.
    * Hesap açılınca oturum ve balayı hemen başlar. Adres 3 gün içinde doğrulanırsa balayı 14 güne tamamlanır; doğrulanmazsa biletler donar.
    * Donunca yalnızca çevirme durur ve doğrulama ekranına yönlendirilir. Listem, arama ve hesap ayarları çalışır, kazanılan biletler silinmez, Premium etkilenmez. Günlük 15 bilete düşürülmez; çoğu kişi farkı görmez ve doğrulamaz.
    * Geç doğrulayan gün kaybetmez: kalan 11 gün doğrulama anından başlar.
    * 3 günlük süre bilet kuralları tablosunda durur. E-posta servisi çalışmazsa süre uzatılır ve bu, bekleyen kullanıcılara da uygulanır; kısaltma yalnızca yeni kaydolana işler.
    * Identity token'a doğrulanma bilgisini ekler, bilet servisi kuralı buna göre uygular. Doğrulama yanıtı yeni token döner, böylece hak hemen açılır.
  * Doğrulanmamış adresin değiştirilebilmesi: yanlış yazılan adrese kod ulaşmaz, kullanıcı kilitli kalır. Değişiklik 3 günlük süreyi yeniden başlatmaz.
  * E-postayla kayıtta ve misafir dönüşümünde adrese 6 haneli kod gönderilmesi, kodun doğrulanması ve yeniden istenmesi. Apple/Google ile gelen adres zaten doğrulanmış sayılır.
  * Google ya da Apple ilk kez bağlanınca parola yalnızca adres doğrulanmamışsa silinir ve diğer oturumlar kapanır; doğrulanmışsa ikisi de kalır. Bugün adres doğrulaması olmadığı için her durumda silinir (`SocialLoginCommandHandler.LinkExistingUser`); amaç, başkasının adresiyle önceden hesap açanı dışarıda bırakmaktır.
  * Kullanıcı bilgisinde (`GET /api/auth/me`) adresin doğrulanıp doğrulanmadığının dönmesi.
  * Parola sıfırlama: aynı kod düzeniyle. Kodu giren kişi adresini de doğrulamış olur; parola değişince bütün oturumlar kapanır.
  * Karar (27.12.2026): Parolası olmayan hesap (Google/Apple) aynı kod düzeniyle parola oluşturabilir; hem giriş ekranındaki sıfırlamadan hem oturum açıkken Hesabım ekranından. Oturumun açık olması yetmez, e-postaya giden kod her zaman istenir: açık telefonu eline geçiren hesaba kendi parolasını koyamasın. Bağlı Google/Apple girişi kalır, `signInMethods` ikisini birden döner.
  * Ön koşul (Apple): "E-postamı gizle" seçen kullanıcının adresi Apple'ın yönlendirme adresidir. Gönderen alan adı Apple Developer hesabında [kaydedilir](https://developer.apple.com/help/account/capabilities/configure-private-email-relay-service/), alan adında SPF kaydı bulunur (DKIM de önerilir). Kayıtsız göndericinin e-postası ulaşmaz, geri döner.
  * Güvenlik: kod tek kullanımlık, kısa ömürlü ve deneme sınırlıdır; yalnızca özeti saklanır, log ve outbox kayıtlarında açık hâli kalmaz. İstek sınırlanır. Sıfırlama yanıtı, adresin kayıtlı olup olmadığını belli etmez.
* [x] Task 2.10: Kullanıcı Bilgisinde Giriş Yöntemi (Mobil Task 2.4 bekliyor)
  * Sorun: `GET /api/auth/me` hesabın parolası olup olmadığını söylemiyordu. Google ile girene "Parolayı değiştir" gösterilirse her deneme `INVALID_CURRENT_PASSWORD` alır.
  * Yanıta `signInMethods` alanı eklenir: `Password` (parola özeti varsa), `Google`, `Apple` (bağlı girişler). Misafirde boştur. Yalnızca yöntemin adı döner; sağlayıcıdaki kimlik ve parola özeti dönmez.

# Milestone 3: Catalog Service (The Source of Truth)
İçeriklerin (film, dizi, antoloji bölümleri), yayın platformlarının ve özgün ruh hali türlerinin çok dilli, CQRS, gRPC ve Event-Driven mimaride inşası.
* [x] Task 3.1: Çok Dilli Domain Modellemesi, Veritabanı ve Seed Altyapısı
  * Çoklu Dil Mimarisi: Genişletilebilir Entity Translation Pattern (`MediaTranslation`, `MoodTranslation`, `GenreTranslation` ile ISO dil desteği).
  * Zengin Medya & Antoloji Modellemesi: Film, dizi, sezon ve bağımsız bölüm hiyerarşisi; antoloji ve bağımsız bölümler için Bölüm Ruleti altyapısı.
  * Taksonomi ve Varlık Standartları: Dijital yayın platformları (deep link entegrasyonu), PRD 6 özgün ruh hali ve platform-bağımsız tür taksonomisi.
  * Veritabanı Altyapısı: PostgreSQL ilişkisel şeması, soft-delete mekanizması, kısmi indeksler ve otomatik veritabanı tohumlama (CatalogDbSeeder).
* [x] Task 3.2: CQRS ve Minimal API Geliştirmeleri (Read & Write)
  * Dinamik Çoklu Dil ve İçerik Yönetimi: `Accept-Language` ve `?lang=` üzerinden dinamik dil çözümleme (Graceful Fallback).
  * Write Minimal API'leri (Admin / Yönetim):
    * POST / PUT / DELETE /api/catalog/movies: Çok dilli film yönetimi.
    * POST / PUT / DELETE /api/catalog/series & /episodes: Dizi, sezon ve bağımsız bölüm yönetimi.
    * POST / PUT / DELETE /api/catalog/platforms, /moods & /genres: Platform, ruh hali ve klasik tür yönetimi.
    * POST / DELETE /api/catalog/moods/{id}/translations & /genres/{id}/translations: Taksonomi granüler dil ve çeviri yönetimi (Simetrik REST).
    * POST / PUT /api/catalog/media/{id}/platforms, /moods & /genres: Platform, mood ve tür ilişkilendirmeleri.
    * POST / DELETE /api/catalog/episodes/{id}/platforms & /translations: Antoloji bölümü platform deep link ve dil yönetimi.
  * Read Minimal API'leri (İstemci & Detay Odaklı):
    * GET /api/catalog/platforms, /moods & /genres: Metadata listeleri (`IMemoryCache` / Redis Read-Through Caching).
    * GET /api/catalog/platforms/{id}, /moods/{id} & /genres/{id}: Taksonomi tekil detay sorguları (`Location` header simetrisi & `GetByIdForDetailAsync`).
    * GET /api/catalog/movies/{id}: Film zengin detay sayfası.
    * GET /api/catalog/series/{id}: Dizi detay sayfası (sezon ve bölüm hiyerarşisi ile).
    * GET /api/catalog/episodes/{id}: Antoloji bölümü bağımsız detay sayfası.
    * GET /api/catalog/admin/media: CMS/Backoffice için sayfalı ve filtreli yönetim listesi (Admin rolüne özel).
  * Granüler PBAC ve API Güvenliği: Kaynak bazlı izinler (PBAC) ve OWASP API standartlarına dayalı penetrasyon testi doğrulaması.
  * Performans, Dayanıklılık ve Veritabanı Optimizasyonları: PostgreSQL GIN trigram indeksleme, Cache Stampede koruması, Cartesian split query ve bellek izolasyonu.
  * Kapsamlı Test ve Mimari Doğrulama: xUnit birim testleri, Onion Architecture mimari testleri, Testcontainers (PostgreSQL) entegrasyon testleri ve API Gateway üzerinden uçtan uca (E2E) test otomasyonu.
* [x] Task 3.3: gRPC İletişim Uç Noktası (Shuffle Engine Entegrasyonu)
  * Shuffle Engine Redis Cold Start / Cache Warming ve Bölüm Ruleti beslemesi için `CatalogGrpcService` geliştirilmesi (`GetBulkMediaForShuffle`, `GetStandaloneEpisodesForRoulette`, `GetMediaById`).
  * gRPC sözleşmesinde çok dilli içerik sözlüklerinin (`map<string, LocalizedMediaPayload>`) taşınması.
* [x] Task 3.4: Transactional Outbox Pattern ve RabbitMQ Entegrasyonu
  * Dağıtık veri tutarlılığı için Transactional Outbox Pattern uygulanması.
  * Çok dilli `MediaCreated/Updated/DeletedEvent`, `EpisodeCreated/Updated/DeletedEvent` ve `CatalogTaxonomyChangedEvent` mesajlarının RabbitMQ'ya asenkron fırlatılması (Search ve Shuffle servisleri beslemesi).
  * Çoklu pod dağıtımlarında yarış durumlarını ve mükerrer mesaj iletimini önleyen `OutboxBatchProcessor` (PostgreSQL `FOR UPDATE SKIP LOCKED`), zehirli mesaj koruması (`MaxRetries = 3`) ve 7 günlük retention purge entegrasyonu.
* [x] Task 3.5: Ülke Desteği
  * Platformların ve içerik bağlantılarının ülkeye göre tutulması; ilk ülkeler TR, US, GB ve DE. Yeni ülke eklemek veri işidir.
  * `country` (ISO 3166-1) parametresinin platform, detay, kart ve Listem okumalarında zorunlu olması.
  * GET /api/catalog/countries: En az bir aktif platformu olan ülkeler.
* [x] Task 3.5.1: Ruh Hali Görseli ve Platform Rengi
  * Ruh hali yanıtında `imageUrl`, platform yanıtında `brandColorHex`; ikisi de boş olabilir.
  * Görsellerin Catalog tarafından `/assets/moods/` altında, token istemeden sunulması.
* [x] Task 3.6: Kaynaktan Bağımsız Puan Alanı
  * `ImdbRating` ve `ImdbVotes` alanlarının `Rating` ve `VoteCount` olması. IMDb verisinin ticari kullanımı lisans ister.
* [ ] Task 3.7: TMDB İçerik Aktarımı (Bağımlılık: Task 3.6, TMDB anahtarı)
  * Hizmet verilen ülkelerdeki popüler film ve dizilerin günlük aktarımı; yalnızca değişen alanların yazılması, en geç 6 ayda bir yenileme.
  * Bir yapımın bütün ülke bağlantılarının tek kayıtta yazılması; bağlantı başına ayrı istek yüz binlerce olay üretir.
  * Ön koşul: `LibraryGrpc.GetSavedTitles` kimlikleri metin yerine 16 baytlık ham veri olarak dönmeli ve yeniden ölçülmeli. 5.000 yapımlık listede kart hızı altıda bire iner; 20.000'de yük altında 1 saniye aşılır, listedeki yapımlar yeniden çıkar ve devre kesici muafiyeti herkes için geçici olarak kapatabilir.
  * Karar gerekli: TMDB, içeriğin platformdaki doğrudan adresini vermez, yalnızca hangi platformda olduğunu verir. Doğrudan adresin nereden alınacağı göreve başlamadan seçilir; yoksa "İzle" platformun ana sayfasını açar. Bu veri için JustWatch kaynak gösterilir ([TMDB](https://developer.themoviedb.org/reference/movie-watch-providers)).
  * Her ülkenin eksik platformlarının eklenmesi, ruh hallerinin tür ve anahtar kelime kurallarıyla atanması, rulet eşiklerinin TMDB oy sayılarına göre ayarlanması.
  * Film serileri (PRD 6.2, Seri Film Kuralı):
    * Serinin ayrı kayıt olarak tutulması: TMDB seri kimliği ve sıralı/bağımsız bilgisi (varsayılan sıralı). Filmde seri bağlantısı ve sıra numarası bulunur.
    * TMDB filmin serisini (`belongs_to_collection`) verir; sıra numarası ve sıralı/bağımsız bilgisi vermez. Sıra, vizyon tarihinden hesaplanır; bağımsız seriler elle seçilen kısa bir listeyle işaretlenir.
    * Serinin bir filmi aktarılırken vizyona girmiş diğer filmlerinin de aktarılması; popüler olmayan ilk film eksik kalmaz.
    * Seri kimliği, sıra, toplam film sayısı ve türün gRPC sözleşmesine (`MediaGrpcModel`) eklenmesi.
  * Referans verisinin (ruh hali, tür, platform) Development dışında da eklenmesi.
* [ ] Task 3.8: Antoloji Bölümlerinin Aktarımı
  * Bölüm Ruleti için seçilmiş antoloji dizilerinin bölümleri.

# Milestone 4: Shuffle Engine Service (The Core Engine)
Sistemin en çok trafik alacak ana damarının performans, esneklik ve oyunlaştırma odaklı geliştirilmesi.
* [x] Task 4.1: Event-Driven Veri Senkronizasyonu ve Redis In-Memory Altyapısı
  * RabbitMQ üzerinden fırlatılan medya, platform ve mood event'lerinin dinlenerek Redis Sorted Sets, Hash ve Set yapılarının anlık güncellenmesi.
  * InBox Pattern kullanılarak aynı event'in iki kez işlenmesinin (Idempotency) önüne geçilmesi.
  * UserSubscribedEvent ve UserSubscriptionCancelledEvent mesajlarının dinlenerek kullanıcının Redis üzerindeki Premium statüsünün ve yetkilerinin milisaniyede güncellenmesi.
  * Kullanıcı için 24 Saatlik Cooldown Seti (`cooldown:user:{userId}`) ve Kullanıcı İlgi Vektörü (Feature Vector) yapılarının Redis'te kurgulanması.
  * Yeni ve misafir kullanıcılar için IMDb > 7.5 "Güvenli Başyapıtlar Havuzu" (Safety Net Pool) önbelleği.
  * Redis'in boş olması (Cold Start) durumunda, Shuffle Engine'in gRPC üzerinden Catalog servisine bağlanarak başlangıç verisini (Bulk) çekmesi ve Redis'i doldurması (Cache Warming).
* [x] Task 4.2a: Öneri Motoru ve Kart Endpoint'leri
  * Kart almak ücretsizdir ve hiçbir şey yazmaz. Ortak parametreler: `count` (1-5, prefetch için), `country` (zorunlu), `platformIds`, `excludeIds` (istemcinin elindeki kartlar).
  * GET /api/shuffle/movies?moodId={moodId}&year={year}&minRating={minRating}: Film Gecesi modu için rulet.
  * GET /api/shuffle/series?moodId={moodId}&minRating={minRating}: Dizi Keşfet modu için rulet.
  * GET /api/shuffle/episodes/roulette?moodId={moodId}&minRating={minRating}: Bölüm Ruleti modu (IsStandalone bölümler). 20-45 dakika tercih edilir, sert filtre değildir; çok bölümlü dizi çarkı ele geçirmez.
  * GET /api/shuffle/series/{seriesId}/episodes: "Sadece Bu Diziyi Shuffle Yap" modu (Örn: Yalnızca Black Mirror bölümleri arasında rulet).
  * GET /api/shuffle/similar/{mediaId}: Detay sayfası ve Akıllı Köprü (Smart Bridge) için benzer ruh halindeki yapımlardan rulet formatında öneri getirme.
  * GET /api/shuffle/vip-weekend: "Hafta Sonu Garantili Başyapıtlar" VIP arenası (Yalnızca Premium). `minRating` filtresi de Premium'a özeldir (PRD 7, Derinlik Kancası).
  * 3 Aşamalı Akıllı Öneri Boru Hattı (ayrıntı: PRD 6.2):
    * 1. Sert Filtreleme: Platform, mod, ruh hali, `excludeIds` ve 24 saatlik Cooldown seti. Adaylar pod belleğindeki 60 saniyelik hafif dizinden okunur.
    * 2. Uygunluk Skorlaması: Temel Kalite (oy sayısıyla ağırlıklı IMDb x 0.5 + Popülerlik x 0.3 + Yenilik x 0.2). İlgi vektörü, yapımın tür, mod ve yönetmen ağırlıklarının ortalamasıyla çıkma olasılığını değiştirir.
    * 3. Ağırlıklı Rastgele Seçim: Softmax ile iki katman; %75 ana havuz, %25 gizli cevher (ağırlıklı puan >= 7.0, oy < 50.000).
  * Soğuk Başlangıç: Oyu, cooldown'ı ve elinde kartı olmayan kullanıcının ilk destesi yalnızca "Güvenli Başyapıtlar Havuzu"ndan gelir.
  * Sıfır Sonuç Durumu: Aday kalmadığında boş liste ile birlikte, katalogda en çok birlikte geçen ruh hali ve diğer platformlardaki kart sayısı önerilir.
* [x] Task 4.2b: Swipe Arenası ve Bilet Harcama
  * POST /api/shuffle/swipe-action (idempotency anahtarı ile): kart ucu değil, bildirim ucudur. Ekrandan giden kartı, ne yapıldığını (geçildi, listeye eklendi, izlendi) ve yerine yeni kart gelip gelmediğini alır.
    * Bilet, kart çekilirken değil gösterilirken düşer: gösterilen her yeni kart 1 bilet. Önden çekilip hiç gösterilmeyen kart ve ardından yeni kart gelmeyen pas geçme ücretsizdir.
    * Bilet, ticket servisine gRPC ile anında düşülür; yanıt güncel bakiyeyi taşır. Bilet yoksa yanıt yine 200'dür ve `ticket.spent` `false` olur (Kıtlık Kancası). Servise ulaşılamazsa `503 TICKETS_UNAVAILABLE`; aynı anahtarla tekrar güvenlidir.
    * Mobil kartı bekletmeden gösterir, istekleri arka planda sırayla gönderir. Aynı cüzdana çakışan istekler doğru sonuç verir ama yeniden çalışır ve hata logu üretir.
    * Karar (01.01.2027): Sağa kaydırmada içeriği listeye mobil ekler (`POST /api/library/watchlist`); `swipe-action` bilet düşmez, platform bağlantılarını tekrar dönmez. Kart yanıtı o ülkedeki bütün platformları zaten taşır (PRD 10, Birden Fazla Platform).
    * Ekrandan giden her kart 24 saatlik Cooldown'a girer; kullanıcı başına en yeni 128 kayıt tutulur (kullanıcı başına 6 KB; fazlası eskiden başlayarak erken döner).
    * Her swipe için outbox üzerinden `ShuffleSwipedEvent` yayınlanır (Tüketen: History & Analytics, Task 9.1; bilet bu olayla düşülmez). Kartta kalma süresi olayda yoktur, Task 9.1'de kararlaştırılır.
  * Kütüphanedeki yapımların ("İzleyeceklerim", "İzlediklerim") rulet havuzundan muafiyeti: kart çekilirken Library'den gRPC ile okunur (`LibraryGrpc.GetSavedTitles`). Library'ye ulaşılamazsa kart yine gelir, muafiyet o istekte uygulanmaz.
* [ ] Task 4.2c: Listemden Shuffle ve Seri Film Kuralı (Bağımlılık: `my-list` için Task 7.2, seri kuralı için Task 3.7)
  * Seri Film Kuralı (PRD 6.2; Bağımlılık: Task 3.7'deki seri verisi):
    * Sıralı seride yalnızca sıradaki filmin aday olması. Bunun için kütüphane bilgisi "izledi" ve "listesinde" olarak ayrı gelir.
    * Bağımsız seride bütün filmlerin aday olması ve olasılığın serideki film sayısına bölünmesi (Bölüm Ruleti'ndeki `SeriesPoolSize` yöntemi).
    * Kart yanıtına seri bilgisinin eklenmesi: sıra, toplam film sayısı, tür ve önceki filmin durumu (izlendi / platformlarda yok). Metni istemci yazar.
    * Yedek destede kütüphane bilinmediği için sıralı serinin izlenebilen ilk filmi gelir.
  * POST /api/shuffle/my-list?type={movie|series|episode}: "Listemden Shuffle Yap" (Kullanıcının listesinde en az 3 içerik kontrolü zorunludur; Premium kurgusu).
* [ ] Task 4.3: Yük Testi ve Ölçüme Dayalı Performans İyileştirmesi
  * Kart endpoint'lerinin yük altında gecikme (p95/p99), bellek tahsisi ve Redis çağrı sayısı ölçümü; Span<T>, Memory<T> ve ArrayPool<T> yalnızca ölçümün gösterdiği darboğazlarda kullanılır.
  * Çok ülkeye açılmadan önce (yaklaşık 20.000 yapım ve 30 ülke; 2.000 yapım ve 4 ülkede sorun ölçülmedi):
    * Aday dizininin yükleme anında ülkeye göre gruplanması. Bir çekim 20.000 yapımda 4 ülkede 1,5 ms, 30 ülkede 6-13 ms sürüyor.
    * Redis'te bağlantıların ülke başına ayrı alanda tutulması ve `maxmemory` değerinin artırılması. Bağlantılar 30 ülkede 360-900 MB tutar, sınır 256 MB.
    * Dakikalık dizin yüklemesinin parçalara bölünmesi ve havuz değişmediyse atlanması.
    * Detay sorgularının bağlantıları veritabanında ülkeye göre süzmesi.
  * Softmax sıcaklığı, %75/%25 payı ve 50.000 oy eşiğinin gerçek katalogla yeniden ayarlanması.
  * Not: Kilitli önbellek ısıtma Task 4.1'de, aday başına bellek tahsis etmeyen seçim Task 4.2a'da tamamlandı.
* [x] Task 4.4: Polly ile Fallback (Circuit Breaker)
  * Yedek deste ("Günün Popülerleri"): Her pod, tür başına en yüksek skorlu 100 yapımın kart içeriğini bellekte tutar. Redis'e ulaşılamadığında veya havuz boşken kartlar buradan çekilir; yanıtta `isFallback: true` döner.
  * Yedek destede platform, ruh hali, yıl ve `excludeIds` filtreleri çalışır; cooldown ve ilgi vektörü uygulanmaz, Premium kararı token'a göre verilir.
  * Circuit Breaker: 10 saniyede en az 5 çağrının yarısı hata verirse 15 saniye boyunca Redis'e gidilmez.
  * Tüm servislerde Redis bağlantısı yokken komutlar beklemeden hata verir (`BacklogPolicy.FailFast`).
  * Kesintide gelen kuyruk mesajları DLQ'ya düşmez; Redis dönünce işlenir.

# Milestone 5: Search Service
Elasticsearch kullanarak hızlı ve Event-Driven metin arama sisteminin kurulması.
* [ ] Task 5.1: Elasticsearch Entegrasyonu ve Arama/Keşif Endpoint'leri
  * GET /api/search?q={text}&type={all|series|movies|episodes}&genreId={genreId}&platformId={platformId}&moodId={moodId}&page=&pageSize=: Dual-Taxonomy (klasik tür ve ruh hali) çoklu facet canlı arama ve filtreleme sonuçları (Debounce desteği, 16:9 yatay kart formatı, kullanıcının platformunda bulunma durumunu bildiren isAvailableOnUserPlatforms alanı ve Akıllı Köprü yönlendirme desteği).
  * GET /api/search/suggest?q={text}: Otomatik tamamlama (Edge N-Gram tokenizers kullanımı).
  * GET /api/search/trending-roulettes: Günün Popüler Ruletleri (Boş arama ekranında diğer kullanıcıların o gün en çok listesine eklediği 3-4 trend yapım mini kartları).
  * GET /api/search/recent: Kullanıcının son arama geçmişi (Arama ekranı boş durumundaki silinebilir çipler; yapılan aramalar otomatik olarak bu listeye işlenir).
  * DELETE /api/search/recent/{term}: Belirli bir arama teriminin geçmişten silinmesi.
  * DELETE /api/search/recent: Kullanıcının tüm arama geçmişini temizlemesi.
* [ ] Task 5.2: Eventual Consistency ve InBox Pattern
  * RabbitMQ Consumer'larının InBox Pattern (Idempotency) ile kurgulanması:
    * MediaCreatedEvent, MediaUpdatedEvent ve MediaDeletedEvent dinlenerek Elasticsearch doküman indeksinin güncellenmesi (Nihai Tutarlılık).
    * PlatformUpdatedEvent ve MoodUpdatedEvent dinlenerek indeksteki denormalize platform/ruh hali metadata alanlarının yenilenmesi.
    * GenreCreatedEvent, GenreUpdatedEvent ve GenreDeletedEvent dinlenerek indeksteki klasik tür facet alanlarının güncellenmesi.
    * MediaAddedToWatchlistEvent dinlenerek "Günün Popüler Ruletleri" (Trending) sayaçlarının ve arama popülerlik skorlarının güncellenmesi.

# Milestone 6: Profile & Preferences Service
Kullanıcının uygulamadaki "kişiliğini" (platformları, his profili ve bildirim ayarları) yönetecek esnek yapının kurulması.
* [ ] Task 6.1: Dinamik Veri Yönetimi
  * JSONB destekli PostgreSQL veritabanının kurgulanması.
* [ ] Task 6.2: Kullanıcı Tercihleri Endpoint'leri
  * GET /api/profile/me: Profil detayları (Avatar, ünvan, genel ayarlar).
  * PUT /api/profile/me: Profil bilgilerini güncelleme.
  * GET / PUT /api/profile/preferences/platforms: Kullanıcının abone olduğu yayın platformlarının yönetimi ("Platformlarım" ekranı).
  * GET / PUT /api/profile/preferences/moods: Kullanıcının favori ruh hali tercihlerinin yönetimi ("Ruh Hali Profilim" ekranı).
  * GET / PUT /api/profile/preferences/notifications: Bildirim tercihleri (Favori ruh hali bildirimleri, Seri hatırlatıcı 🔥, Hafta sonu sürprizi açma/kapatma).
* [ ] Task 6.3: Shuffle Engine İletişimi (gRPC / Redis) ve Event Choreography
  * Shuffle Engine'in tercihleri milisaniyeler içinde okuyabilmesi için gRPC entegrasyonu veya ortak Redis kümesi üzerinden (Asenkron) tercih senkronizasyonunun yapılması.
  * Outbox Pattern: Profil ve tercihler değiştiğinde RabbitMQ'ya ProfileUpdatedEvent atılarak Shuffle Engine'deki pre-computed önbelleğin temizlenmesi (Cache Invalidation).
  * InBox Consumer'ları:
    * UserRegisteredEvent dinlenerek başlangıç profil kaydı ve varsayılan bildirim ayarlarının oluşturulması.
    * BadgeUnlockedEvent dinlenerek profil ekranındaki aktif ünvanın (örn: "Antoloji Avcısı") otomatik güncellenmesi.
    * UserAccountDeletedEvent dinlenerek kullanıcı profilinin kalıcı silinmesi/anonimleştirilmesi.

# Milestone 7: User Library ("Listem") Service
Kullanıcıların "İzleyeceklerim" ve "İzlediklerim" arşivlerini, alt kategori filtrelerini ve 3 durumlu oylama mekanizmasını yöneten bağımsız Bounded Context.
* [x] Task 7.1: İzleyeceklerim (Watchlist) ve İzlediklerim Yönetimi
  * GET /api/library/watchlist?type={all|movies|series|episodes}&page=&pageSize=: "İzleyeceklerim" sekmesi (16:9 yatay afiş kartı, platform logosu, klasik tür ve eklenme sebebi ruh hali modu etiketi, sayfalı liste).
  * POST /api/library/watchlist: Listeye içerik ekleme (Swipe Arenası sağa kaydırma eyleminden veya detay sayfasından tetiklenir).
  * DELETE /api/library/watchlist/{mediaId}: Listeden içerik silme (Liste içi sola kaydırma eylemi).
  * POST /api/library/watched: İçeriği "İzlediklerim" sekmesine taşıma (Liste içi sağa kaydırma eylemi) veya doğrudan izlendi olarak kaydetme.
  * DELETE /api/library/watched/{mediaId}: İçeriği "İzlediklerim" sekmesinden çıkarma / silme.
  * GET /api/library/watched?type={all|movies|series|episodes}&page=&pageSize=: "İzlediklerim" sekmesi listesi.
  * "Listemden Shuffle" (FAB) tetiklenmeden önce listede minimum 3 içerik kontrolü ve 3'ten az ise boş durum rehberliği. İzleyeceklerim yanıtındaki `itemsNeededForShuffle` eksik sayıyı verir; çevirmeyi engelleyen kontrol Task 4.2c'dedir.
  * Liste satırları, kaydedilen içeriğin yerel kopyasından gelir: ilk kayıtta Catalog'dan gRPC ile okunur, `Media*` ve `Episode*` olaylarıyla güncellenir. Catalog'dan silinen içerik listede gizlenir.
  * UserAccountDeletedEvent: Kullanıcı hesabını sildiğinde kütüphane verilerinin kalıcı olarak temizlenmesi (Task 7.2'den alındı).
* [ ] Task 7.2: 3 Durumlu Oylama Sistemi ve Event-Driven Entegrasyon
  * POST /api/library/watched/{mediaId}/rate: "İzlediklerim" sekmesindeki içeriği oylama ("Çift Başparmak / Beğendim / Beğenmedim" formatında 3 durumlu puanlama).
  * Outbox Pattern ile Event Fırlatma:
    * MediaAddedToWatchlistEvent: İçerik listeye eklendiğinde fırlatılır (Tüketenler: Search Service -> Günün Popüler Ruletleri sayaç artırımı, History & Analytics -> Kaydetme telemetrisi).
    * MediaWatchedEvent: İçerik izlendiğinde fırlatılır (Tüketenler: History & Analytics -> İzleme geçmişi zaman çizgisi).
    * MediaRatedEvent: İçerik puanlandığında fırlatılır ("Çift Başparmak" +%30, "Beğendim" +%10, "Beğenmedim" -%50 katsayıları ile; Tüketenler: Ticket Economy -> Her 3 oylamada +3 bilet tanımlama, Shuffle Engine -> Kullanıcı afinite ilgi vektörünü güncelleme, History & Analytics -> Öneri modeli besleme).
  * Shuffle Engine için gRPC Uç Noktası: "Listemden Shuffle" özelliği için kullanıcının watchlist ID listesini ultra-hızlı dönen gRPC metodunun sunulması.

# Milestone 8: Ticket Economy, Gamification & Premium Subscription Service
Kullanıcı tutundurma (retention), bilet ekonomisi (Boiling Frog), oyunlaştırma (Streak, XP, Rozetler) ve mağaza içi satın alma (IAP) yönetimi.
* [x] Task 8.1: Bilet Ekonomisi (Boiling Frog Stratejisi)
  * Karar (26.12.2026): Bilet kuralları (misafir hakkı, balayı süresi, günlük bilet, ödül miktarları) kodda değil, bilet servisinin kendi veritabanında tipli bir tabloda durur; ileride backoffice'ten yönetilir. Genel amaçlı bir "her şeyin ayarı" tablosu yapılmaz, güvenlik ayarları bu tabloya girmez.
    * Her değişiklik yeni satırdır: değerler, geçerlilik başlangıcı, değiştiren kişi. Eski satır silinmez; değerler kaydedilmeden doğrulanır.
    * Verilen söz bozulmaz: balayının bitiş tarihi balayı başlarken kullanıcıya yazılır, yeni kural yalnızca yeni kaydolana işler.
    * Geçerli kuralları dönen okuma ucu: mobil bu sayıları kendi içinde tutmaz.
  * Kararlar (26.12.2026):
    * Harcama: gRPC ile "1 bilet harca" metodu. Bakiye kontrolü ve düşüm tek işlemdir; aynı idempotency anahtarı ikinci kez düşmez. "Bakiye yetersiz" yanıtı anahtarın kalıcı sonucu sayılmaz, aynı anahtar sonra yeniden denenebilir.
    * Günlük yenileme: gece çalışan iş yoktur. Kota, kullanıcının o günkü (UTC) ilk isteğinde yenilenir; yenileme ve düşüm tek işlemdir. Balayının bitişi tarihten hesaplanır. Kural değişikliği o gün başlamış kotayı etkilemez.
    * İki sayaç: günlük bilet ertesi güne kalmaz, kazanılan bilet kalır ve süresi dolmaz. Önce günlük olan harcanır.
    * Oylama ödülü: her 3 oyda +3, günde en fazla 9 bilet. Bir içerik yalnızca bir kez sayılır. Balayında ve Premium'da ödül verilmez.
    * Misafir: toplam 3 bilet, yenilenmez; oylama ve reklamla bilet kazanamaz.
    * Kayıt ilk istekte token'daki `is_guest` bilgisine göre açılır: misafire 3 bilet, kayıtlıya balayı. Kayıt misafirken token kayıtlı diyorsa balayı o anda başlar. Kayıt olayı beklenmez, çünkü outbox 10 saniyede bir çalışır ve hesap açan kullanıcı bu sürede "0 bilet" görürdü.
  * GET /api/tickets/balance: Toplam bilet, günlük ve kazanılan ayrı ayrı, sınırsızlık durumu (♾️), balayının bitişi ve sonraki yenilenme anı (UTC gece yarısı).
  * InBox Consumer'ları:
    * MediaRatedEvent: Oylama ödülünün yukarıdaki kurallarla tanımlanması.
    * UserAccountDeletedEvent: Kullanıcıya ait bilet verilerinin silinmesi.
* [ ] Task 8.2: Oyunlaştırma (Gamification) - Seri (🔥), XP ve Rozetler
  * GET /api/gamification/me: Günlük Seri Durumu (🔥 Streak count), XP seviyesi ve ilerleme çubuğu, kazanılmış en yüksek ünvan (örn: "Antoloji Avcısı"), kazanılmış ve kilitli 3D rozet vitrini (örn: "Sınırsız Sinefil").
  * GET /api/gamification/badges: Tüm 3D rozetler kataloğu (Kazanılma koşulları, kilit durumu, rozet ikonları ve Instagram Story paylaşım metadataları).
  * POST /api/gamification/claim-streak: Uygulamaya 7 gün üst üste giriş yapan kullanıcılar için "Sadakat Bileti" ödülünün talep edilmesi.
  * Outbox: Seviye atlandığında LevelUpEvent, rozet kazanıldığında BadgeUnlockedEvent fırlatılması (Tüketenler: Notification Service -> Tebrik bildirimi, Profile Service -> Ünvan güncelleme).
  * InBox Consumer'ları:
    * UserRegisteredEvent: Yeni kullanıcı için Streak=1 ve Level=1 başlangıç gamification kaydının açılması.
    * UserAccountDeletedEvent: Rozet ve XP verilerinin silinmesi.
  * Günlük giriş ve swipe aksiyonlarında serinin artırılması, 24 saat işlem yapılmadığında serinin sıfırlanması kurgusu.
* [ ] Task 8.3: Premium Abonelik & In-App Purchase (IAP) Mimarisi
  * GET /api/subscriptions/plans: Dinamik abonelik paketleri ve paywall konfigürasyonu (Apple/Google Store Product ID'leri, fiyatlandırma, indirim etiketleri ve avantaj listesi).
  * POST /api/subscriptions/apple/verify: Apple App Store (StoreKit 2) JWS makbuz doğrulaması.
  * POST /api/subscriptions/google/verify: Google Play Billing purchase token doğrulaması.
  * GET /api/subscriptions/status: Kullanıcı aktif abonelik durumu, geçerlilik tarihi, paket tipi (Aylık/Yıllık/Sınırsız).
  * Server-to-Server Webhook'lar: POST /api/subscriptions/webhooks/apple ve /google (Yenileme, iptal, geri ödeme durumlarının anlık işlenmesi).
  * Outbox & Event Choreography (Premium Rol Yükseltme ve Düşürme):
    * UserSubscribedEvent: Abonelik başladığında veya yenilendiğinde fırlatılır (Tüketenler: Identity Service -> Kullanıcının 'Standard' veya 'Guest' rolünü 'Premium'a yükseltme (UserRole güncelleme ve VIP claim atama), Shuffle Engine -> Redis cache sınırsız bilet ve VIP arena kilidi açma, Notification Service -> Tebrik push/email, History & Analytics -> Dönüşüm analitiği).
    * UserSubscriptionCancelledEvent: Abonelik süresi dolduğunda, iptal veya iade edildiğinde fırlatılır (Tüketenler: Identity Service -> 'Premium' rolünü iptal edip 'Standard'a düşürme (Role Downgrade), Shuffle Engine -> Redis cache yetkilerini standart kotalara çekme, History & Analytics -> Churn analitiği).
  * Kullanıcı Premium Geçiş Modelleri:
    * 1. In-App Yükseltme: Mevcut Standart veya Guest kullanıcının mobil paywall üzerinden StoreKit 2 / Google Play ile abone olup makbuz doğrulaması sonucu asenkron rol yükseltmesi.
    * 2. Doğrudan Premium Hesap Açma: Web checkout veya promosyon kodu ile kayıt akışında ödeme onayı sonrası hesabın otomatik Premium statüsüne evrilmesi.
* [ ] Task 8.4: Ödüllü Reklam Doğrulaması (Yayından önce zorunlu; Bağımlılık: Task 8.1, AdMob hesabı)
  * Bilet, istemcinin beyanıyla değil AdMob'un imzalı sunucu bildirimiyle (SSV) tanımlanır (+1 bilet). `claim-ad-reward` ucu yapılmaz.
  * İmza Google'ın açık anahtarıyla doğrulanır; anahtarlar en fazla 24 saat saklanır. Aynı `transaction_id` ikinci kez bilet vermez ([AdMob SSV](https://developers.google.com/admob/android/ssv)).
  * Kişi başına günde en fazla 10 reklam bileti; sayı bilet kuralları tablosunda durur.
  * Mobil, reklam bitince kartı beklemeden gösterir ve harcama isteğini bilet yazılana kadar aynı anahtarla yeniden dener.
* [ ] Task 8.5: Balayının Tekrar Alınmasını Önleme (Yayından önce zorunlu; Bağımlılık: Task 2.9, 8.1)
  * Sorun: Hesabını silip aynı adresle yeniden açan kişi her seferinde 14 günlük sınırsız bilet alır.
  * Adres doğrulanınca (Apple/Google hesabında balayı başlarken) e-postanın anahtarlı özeti (HMAC-SHA256, anahtar Vault'ta) ayrı bir tabloya yazılır. Adresin `+etiket` kısmı özetten önce atılır. Tabloda yalnızca özet ve silinme tarihi durur; kullanıcı kimliği, açık e-posta veya kullanım verisi durmaz.
  * Özet eşleşirse balayının kalanı verilmez, günlük bilet hakkı başlar. Mobil bunu açıkça söyler.
  * Doğrulanmamış adres ne kontrol edilir ne saklanır: başkasının adresini yazan kişi onun hakkını yakamaz ve o adresin daha önce hesabı olup olmadığını öğrenemez.
  * Kayıt, yazılmasından 12 ay sonra kendiliğinden silinir; hesap daha önce silinse de bu süre değişmez. Başka amaçla kullanılmaz, loglanmaz.
  * KVKK/GDPR: Özet, anahtar bizde olduğu için hâlâ kişisel veridir. Dayanak kötüye kullanımı önlemedeki meşru menfaattir (GDPR 47. gerekçe); amaç, dayanak ve 12 aylık süre aydınlatma metninde ve hesap silme ekranında yazar. Kişinin itiraz etmesi hâlinde ne yapılacağı belirlenir. Denge testi yazılır, metin yayından önce hukukçuya onaylatılır.
  * Sınır: Her seferinde yeni hesap açan kişi doğrulamasız 3 günü yeniden alır; başka bir gerçek adresle 14 günü de alır. Kötüye kullanım ölçülürse ikinci adım cihaz işaretidir: iOS DeviceCheck ve Android [device recall](https://developer.android.com/google/play/integrity/device-recall). İkincisi bugün beta, başvuru ve yayında kullanım eşiği istiyor; bu yüzden ilk sürüme giremez.

# Milestone 9: History, Analytics & Notification Servisleri
Kullanıcı telemetrisi ve mobil cihazlarla etkileşim/tutundurma bildirimleri.
* [ ] Task 9.1: History & Analytics Service (MongoDB)
  * POST /api/analytics/events/batch: Mobil istemciden pil ve ağ tasarrufu amacıyla swipe, kartta kalma süresi (dwell time) ve oturum verilerini toplu (batch ingestion) olarak kabul eden yüksek throughput'lu asenkron endpoint (202 Accepted).
  * POST /api/analytics/click-out: Kullanıcı kart üzerindeki "Hemen İzle / Platformda Aç" butonuna basıp dijital yayın platformuna (Netflix, Prime Video vb.) yönlendirildiğinde bu dönüşümün (outbound conversion) kaydedilmesi.
    * Açılan platformun kimliği (`platformId`) de kaydedilir; içerik birden fazla platformda olabilir.
  * GET /api/history/users/me: Kullanıcının kronolojik izleme ve etkileşim geçmişi sorgulama.
  * GET /api/analytics/users/me/dashboard: Profil ekranındaki özet istatistikleri (toplam keşif sayısı, pas geçme oranı, en çok tüketilen ruh hali türleri ve tahmini kazanılan vakit) besleyen MongoDB aggregation endpoint'i.
  * GET /api/analytics/users/me/monthly-habits: Profil dashboard'unda yer alan "Aylık İzleme Alışkanlıkları" grafiğini besleyen zaman serisi analitik verisi.
  * GET /api/analytics/trends/moods: Sistem genelinde en çok çark çevrilen ve tutulan ruh hallerinin trend analitiği (Shuffle Engine Cache Warming ve Fallback popüler listelerini beslemek için).
  * InBox Consumer'ları (Asenkron Telemetri Alımı):
    * ShuffleSwipedEvent: Sola/sağa kaydırma telemetrisi ve kartta kalma süresinin kaydedilmesi.
    * MediaAddedToWatchlistEvent ve MediaWatchedEvent: Kullanıcı dönüşüm ve izleme geçmişi zaman çizelgesinin oluşturulması.
    * MediaRatedEvent: 3 durumlu puanlama verisinin yapay zeka öneri modelini beslemek üzere işlenmesi.
    * UserSubscribedEvent: Premium dönüşüm metriklerinin analitik veri tabanına işlenmesi.
    * UserAccountDeletedEvent: Kullanıcı telemetrisinin KVKK/GDPR "unutulma hakkı" uyarınca anonimleştirilmesi.
  * MongoDB'de telemetri ve analitik verilerinin UserId'ye (Shard Key) göre Sharding kurgusu ile yatayda ölçeklenebilir dağıtılması.
* [ ] Task 9.2: Notification (Push & Email) Service Core
  * POST /api/notifications/devices: Firebase Device Token (iOS/Android APNs & FCM) kaydı.
  * GET /api/notifications/me & PUT /api/notifications/{id}/read: Uygulama içi bildirim zili/geçmişi.
  * PUT /api/notifications/read-all: Tüm okunmamış bildirimleri tek tıkla okundu olarak işaretleme.
  * E-posta gönderim altyapısının (SMTP, SendGrid, Mailgun vb.) Notification servisine entegre edilmesi. Task 2.9 buna bağlıdır ve yayından önce gerekir.
* [ ] Task 9.3: Event-Driven Push & Retention Bildirim Akışları
  * InBox Consumer'ları (Event-Driven Bildirimler):
    * UserRegisteredEvent dinlenerek yeni kayıt olan kullanıcıya "Hoş Geldin" e-postasının asenkron gönderilmesi.
    * MediaCreatedEvent dinlenerek gRPC üzerinden Profile servisinden ilgili türü seven ve bildirimi açık kullanıcılara Push atılması.
    * BadgeUnlockedEvent ve LevelUpEvent dinlenerek kullanıcıya anlık "Tebrikler, yeni bir rozet kazandın! 🏆" kutlama push bildirimi atılması.
    * UserSubscribedEvent dinlenerek Premium üyelik onay e-postası ve VIP ayrıcalıklar bildiriminin iletilmesi.
    * UserAccountDeletedEvent dinlenerek kullanıcıya ait tüm FCM/APNs cihaz token'larının silinmesi.
  * Zamanlanmış Tutundurma (Retention) Bildirim İşleri (Worker):
    * Cuma akşamları sürpriz bilet push bildirimleri ("Cuma Sürprizi: Biletlerin Yüklendi! 🎟️").
    * Her akşam saat 20:00'de serisi bozulma tehlikesinde olan kullanıcılara "Serini Koru! 🔥" push bildirimi.
    * Premium kullanıcılara özel "Hafta Sonu Garantili Başyapıtlar" VIP arena tanıtım push bildirimleri.
    * Bildirim gönderiminde kullanıcının Profile.Preferences.Notifications ayarlarının filtrelenmesi.
  * Idempotency ve Resilience: Gönderilen bildirim hash'inin Redis'te saklanması, FCM/APNs çökmelerine karşı Polly Exponential Backoff ve DLQ (Dead Letter Queue) mimarisi.

# Milestone 10: Merkezi Gözlemlenebilirlik (Observability), APM ve Görselleştirme
Temelde atılan enstrümantasyon (Task 1.9) verilerinin merkezi dashboard'lar ve alarmlar ile operasyonel hale getirilmesi.
* [ ] Task 10.1: Prometheus & Grafana Dashboard'ları (Metrikler)
  * Prometheus üzerinden mikroservislerin `/metrics` endpoint'lerinin pull edilmesi ve scrape konfigürasyonlarının yapılması.
  * Grafana üzerinde SLO/SLA, latency (p95, p99), HTTP 5xx hata oranları, bellek/CPU tüketimi ve business metriklerini gösteren dashboard'ların tasarlanması.
  * Bilet kaçağı paneli: `shuffle.cards.drawn` / `shuffle.cards.shown` oranı (sayaçlar Task 4.2b'de eklendi). Kart çekme sınırının (kullanıcı başına dakikada 30 istek) doğru sayı olup olmadığına da bu ölçümle bakılır.
  * Kritik eşik aşımlarında (hata oranı > %1, p99 > 1s) Slack / E-posta uyarı mekanizmasının (AlertManager) kurulması.
* [ ] Task 10.2: Jaeger / Tempo Dağıtık İzleme Paneli (Distributed Tracing UI)
  * OTLP ile toplanan trace verilerinin Jaeger / Grafana Tempo üzerinde görselleştirilmesi.
  * YARP Gateway -> Identity -> Catalog -> RabbitMQ -> Shuffle Engine uçtan uca istek akışının gecikme analizi (Waterfall trace view).
* [ ] Task 10.3: Merkezi Log Sunucusu ve Log Retention (Seq / Grafana Loki)
  * Serilog ile üretilen yapılandırılmış logların Seq veya Grafana Loki merkezi log deposuna yönlendirilmesi.
  * Log retention (saklama süresi), indeksleme ve arşivleme politikalarının tanımlanması.