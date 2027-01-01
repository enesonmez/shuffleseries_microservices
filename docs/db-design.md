# 🗄️ ShuffleSeries Database Design Specification

Bu doküman, ShuffleSeries mikroservis ekosisteminin veri katmanını oluşturan **Identity**, **Catalog**, **ShuffleEngine**, **UserLibrary** ve **Economy** servislerinin veritabanı mimarisini, ER (Entity-Relationship) diyagramlarını, tablo yapılarını, indeks stratejilerini ve uygulanan kurumsal tasarım desenlerini (design patterns) detaylandırmaktadır.

---

## 📌 Genel Veritabanı Mimarisi ve Prensipleri

ShuffleSeries platformu, mikroservis mimarisinin en temel ilkelerinden biri olan **Database-per-Service (Servis Başına Veritabanı)** modelini katı bir şekilde uygular:

1. **Bağımsız Şemalar ve Bounded Context İzolasyonu:** Her mikroservis (`Identity`, `Catalog`, `UserLibrary` vb.) yalnızca kendi PostgreSQL veritabanına ve şemasına erişir. Servisler arası doğrudan SQL JOIN veya veritabanı seviyesinde çapraz bağımlılık **kesinlikle yasaktır**.
2. **ACID Uyumluluğu ve Güvenilirlik:** İlişkisel veri tutarlılığı, yabancı anahtarlar (Foreign Keys), kaskad kuralları (`ON DELETE CASCADE` / `RESTRICT`) ve transaction izolasyonu ile PostgreSQL motoru üzerinde garanti altına alınır.
3. **UTC Zaman Damgası Standartı:** Tüm tarih-saat alanları zaman dilimi karmaşasını önlemek adına istisnasız `timestamp with time zone` (UTC) olarak saklanır (`CreatedAtUtc`, `ModifiedAtUtc`, `DeletedAtUtc`).
4. **Soft-Delete ve Denetim (Auditability):** `Shared.Core` tarafından sağlanan `ISoftDeletable` sözleşmesiyle fiziksel silme yerine mantıksal silme (`IsDeleted = true`) uygulanır. EF Core seviyesindeki Global Query Filter'lar (`e => !e.IsDeleted`) sayesinde atıl veya silinmiş veriler sorgulardan otomatik elenir.
5. **Transactional Outbox Deseni:** Veritabanı yazma operasyonu ile mesaj kuyruğuna (RabbitMQ) event fırlatma işlemi arasındaki dual-write problemini önlemek amacıyla her serviste yerel bir `OutboxMessages` tablosu bulunur.

---

## 🔑 1. ShuffleSeries.Identity Veritabanı Mimarisi

Identity Bounded Context; kimlik doğrulama (Authentication), yetkilendirme (Authorization), harici sosyal SSO entegrasyonları, misafir oturumları ve oturum güvenliğini (Refresh Token Rotation) yönetir.

### 1.1. Identity Entity-Relationship (ER) Diyagramı

```mermaid
erDiagram
    Users ||--o{ UserRoles : "belongs to"
    Roles ||--o{ UserRoles : "assigned to"
    Roles ||--o{ RolePermissions : "contains"
    Permissions ||--o{ RolePermissions : "granted by"
    Users ||--o{ UserPermissions : "overrides (PBAC)"
    Permissions ||--o{ UserPermissions : "overridden for"
    Users ||--o{ RefreshTokens : "owns active sessions"
    Users ||--o{ UserLogins : "linked social accounts"
    
    Users {
        uuid Id PK
        string Email
        string NormalizedEmail UK "Unique where IsDeleted=false"
        string PasswordHash "Nullable for guests/SSO"
        string SecurityStamp
        string Status "Active, Inactive, Suspended"
        boolean IsGuest "Guest session flag"
        boolean IsDeleted "Soft delete flag"
        timestamp CreatedAtUtc
        timestamp ModifiedAtUtc
        timestamp DeletedAtUtc
    }

    Roles {
        uuid Id PK
        string Name
        string NormalizedName UK "Unique index"
        string Description
        boolean IsDefault "Auto-assigned to new users"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    Permissions {
        uuid Id PK
        string Code UK "Unique permission key (catalog:read)"
        string Group "Functional domain grouping"
        string Description
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    UserRoles {
        uuid UserId PK,FK "Cascade on delete"
        uuid RoleId PK,FK "Cascade on delete"
        timestamp AssignedAtUtc
    }

    RolePermissions {
        uuid RoleId PK,FK "Cascade on delete"
        uuid PermissionId PK,FK "Cascade on delete"
    }

    UserPermissions {
        uuid UserId PK,FK "Cascade on delete"
        uuid PermissionId PK,FK "Cascade on delete"
        boolean IsGranted "Explicit Allow or Explicit Deny"
        timestamp AssignedAtUtc
    }

    RefreshTokens {
        uuid Id PK
        uuid UserId FK "Cascade on delete"
        string TokenHash UK "SHA-256 hash of plain token"
        string SecurityStamp "User stamp at issue time"
        timestamp ExpiresAtUtc "Indexed for cleanup"
        string ReplacedByTokenHash "RTR reuse detection tracking"
        string CreatedByIp
        timestamp RevokedAtUtc "Null if active"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    UserLogins {
        uuid Id PK
        uuid UserId FK "Cascade on delete"
        string Provider "Google, Apple"
        string ProviderKey "External subject ID"
        string ProviderEmail
        timestamp LinkedAtUtc
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    OutboxMessages {
        uuid Id PK
        string Type "Integration event type name"
        jsonb Content "Event JSON payload"
        timestamp OccurredOnUtc "Event creation timestamp"
        timestamp ProcessedOnUtc "Null while pending"
        text Error "Failure trace"
        int RetryCount "Defaults to 0"
    }
```

---

### 1.2. Identity Veri Sözlüğü (Data Dictionary)

#### A. `Users` Tablosu
Sistemdeki tüm kullanıcı profillerini (misafirler, e-posta/şifre kullanıcıları ve sosyal SSO kullanıcıları) temsil eder.

| Kolon Adı | Veri Tipi | Nullable | Varsayılan | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | `gen_random_uuid()` | **Primary Key** |
| `Email` | `varchar(256)` | Hayır | - | Kullanıcı e-posta adresi |
| `NormalizedEmail`| `varchar(256)` | Hayır | - | Büyük harfe dönüştürülmüş e-posta. **Unique Partial Index:** `WHERE "IsDeleted" = false` |
| `PasswordHash` | `varchar(512)` | Evet | `NULL` | Argon2id şifre özeti, PHC biçiminde: `$argon2id$v=19$m=19456,t=2,p=1$salt$hash`. Misafir ve doğrudan SSO girişlerinde `NULL` olabilir. |
| `SecurityStamp` | `varchar(64)` | Hayır | - | Kullanıcı şifresi veya yetkileri değiştiğinde güncellenen güvenlik mührü |
| `Status` | `varchar(32)` | Hayır | `'Active'` | Kullanıcı durumu (`Active`, `Inactive`, `Suspended`). B-Tree indeksli. |
| `IsGuest` | `boolean` | Hayır | `false` | Misafir oturumu bayrağı. Kayıtlı hesaba dönüştürüldüğünde (`ConvertFromGuest`) `false` olur. |
| `IsDeleted` | `boolean` | Hayır | `false` | Mantıksal silme bayrağı (Soft Delete). B-Tree indeksli. |
| `CreatedAtUtc` | `timestamp with time zone` | Hayır | - | Oluşturulma tarihi (UTC) |
| `CreatedBy` | `text` | Evet | `NULL` | Kaydı oluşturan aktör |
| `ModifiedAtUtc`| `timestamp with time zone` | Evet | `NULL` | Son güncellenme tarihi (UTC) |
| `ModifiedBy` | `text` | Evet | `NULL` | Son güncelleyen aktör |
| `DeletedAtUtc` | `timestamp with time zone` | Evet | `NULL` | Mantıksal silinme tarihi (UTC) |
| `DeletedBy` | `text` | Evet | `NULL` | Mantıksal silen aktör |

#### B. `Roles` Tablosu
Sistemdeki statik ve dinamik yetki gruplarını (`Guest`, `Standard`, `Premium`, `Admin`) modeller.

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** |
| `Name` | `varchar(64)` | Hayır | Rol adı |
| `NormalizedName`| `varchar(64)`| Hayır | Normalleştirilmiş rol adı. **Unique Index**. |
| `Description` | `varchar(256)`| Hayır | Rol açıklaması |
| `IsDefault` | `boolean` | Hayır | Yeni kayıt olan kullanıcılara otomatik atanma bayrağı |
| `IsDeleted` | `boolean` | Hayır | Soft Delete bayrağı |
| `CreatedAtUtc` | `timestamp with time zone` | Hayır | Oluşturulma zamanı (UTC) |

#### C. `Permissions` Tablosu
Granüler işlem bazlı izin tanımlarını barındırır (`catalog:read`, `catalog:write`, `shuffle:unlimited` vb.).

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** |
| `Code` | `varchar(128)`| Hayır | İzin anahtar kodu (örn: `catalog:movies:create`). **Unique Index**. |
| `Group` | `varchar(64)` | Hayır | Modül kategorisi (örn: `Catalog`, `Identity`, `Shuffle`) |
| `Description` | `varchar(256)`| Hayır | İznin yaptığı işi anlatan açıklama metni |
| `IsDeleted` | `boolean` | Hayır | Soft Delete bayrağı |
| `CreatedAtUtc` | `timestamp with time zone` | Hayır | Oluşturulma zamanı (UTC) |

#### D. `UserRoles`, `RolePermissions` ve `UserPermissions` (Yetki Kesişim Tabloları)
- **`UserRoles`**: Kompozit Primary Key `(UserId, RoleId)`. `Users` veya `Roles` silindiğinde `ON DELETE CASCADE`.
- **`RolePermissions`**: Kompozit Primary Key `(RoleId, PermissionId)`. `Roles` veya `Permissions` silindiğinde `ON DELETE CASCADE`.
- **`UserPermissions`**: Kompozit Primary Key `(UserId, PermissionId)`. `IsGranted (boolean)` kolonu içerir. Kullanıcıya özel izin verme (`true`) veya rolünden gelen izni özellikle kısıtlama/yasaklama (`false`) amacıyla **Policy-Based Access Control (PBAC)** katmanı olarak çalışır.

#### E. `RefreshTokens` Tablosu
OWASP API4 kurallarına tam uyumlu **Refresh Token Rotation (RTR)** mekanizmasını yönetir.

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** |
| `UserId` | `uuid` | Hayır | `Users(Id)` ile ilişkili **Foreign Key** (`ON DELETE CASCADE`). B-Tree indeksli. |
| `TokenHash` | `varchar(256)`| Hayır | Plain token'ın SHA-256 hash'i. Veritabanı sızıntılarına karşı plaintext saklanmaz. **Unique Index**. |
| `SecurityStamp` | `varchar(64)` | Hayır | Token üretildiği andaki `Users.SecurityStamp`. `/refresh` sırasında kullanıcının güncel damgasıyla eşleşmezse token reddedilir. |
| `ExpiresAtUtc` | `timestamp with time zone` | Hayır | Token son geçerlilik tarihi. Süresi dolan token'ları toplu temizlemek için B-Tree indeksli. |
| `ReplacedByTokenHash` | `varchar(256)` | Evet | Bu token yenilendiğinde üretilen yeni token'ın hash'i. **Partial Index:** `WHERE "ReplacedByTokenHash" IS NOT NULL`. Token hırsızlığı/tekrar kullanım (reuse detection) tespitinde ve kaybolan yanıtın kısa pencere içinde tekrarlanmasında kullanılır. |
| `CreatedByIp` | `varchar(64)` | Evet | Token'ı talep eden istemci IP adresi |
| `RevokedAtUtc` | `timestamp with time zone` | Evet | Token iptal edildiyse iptal tarihi |
| `IsDeleted` | `boolean` | Hayır | Soft Delete bayrağı |

#### F. `UserLogins` Tablosu
Harici OAuth2/OIDC kimlik sağlayıcılarını (Apple, Google) yönetir.

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** |
| `UserId` | `uuid` | Hayır | `Users(Id)` ile ilişkili **Foreign Key** (`ON DELETE CASCADE`). B-Tree indeksli. |
| `Provider` | `varchar(64)` | Hayır | Sağlayıcı adı (`Google`, `Apple`) |
| `ProviderKey` | `varchar(256)`| Hayır | Sağlayıcıdan gelen benzersiz Subject ID (`sub`). |
| `ProviderEmail`| `varchar(256)`| Evet | Sağlayıcıdaki e-posta |
| `LinkedAtUtc` | `timestamp with time zone` | Hayır | Hesabın bağlandığı an (UTC) |
| - | - | - | **Unique Composite Index:** `(Provider, ProviderKey)` |

---

### 1.3. Identity Mimarisi ve Tasarım Tercihleri ("Neden Bu Pattern?")

1. **Neden Hybrid RBAC + PBAC?:**
   Sadece RBAC (Role-Based) kullanılsaydı, örneğin tek bir kullanıcıya özel beta özelliği açmak veya bir kullanıcının yetkisini geçici olarak askıya almak için sonsuz sayıda yeni rol (rol enflasyonu) türetmek gerekirdi. `UserPermissions` tablosu ile kullanıcı bazında spesifik izinler ezilebilir (`IsGranted = true/false`). Çözümlenen efektif izinler JWT claim'lerine (`permissions: [...]`) gömülerek API Gateway katmanında veritabanına gitmeden sub-microsecond yetki doğrulaması yapılır.
2. **Neden In-Place Guest Elevation?:**
   Misafir kullanıcı (`IsGuest = true`) kayıtlı hesaba geçtiğinde (`POST /api/auth/convert-guest` veya Apple/Google için `POST /api/auth/convert-guest/social`), yeni bir `UserId` üretmek yerine mevcut kayıt yerinde güncellenir. Bu sayede downstream mikroservislerde (User Library, History, Tickets) yüzlerce satırlık veri taşıma (migration) maliyeti ve distributed transaction riski sıfıra indirilir.
3. **Neden RTR Reuse Detection?:**
   Bir Refresh Token kullanıldığında yenisi üretilir ve eski token'ın `ReplacedByTokenHash` alanına yeni hash yazılır. Yeni token eskisinden türetildiği için, yanıtı ağda kaybolan istemci 30 saniye içinde aynı eski token'ı gönderirse ve yeni token hiç kullanılmamışsa aynı yanıt tekrar döner. Bunun dışında daha önce kullanılmış bir token tekrar sunulursa sistem bunu anında algılar, söz konusu kullanıcıya ait tüm token ailesini (`UserId` altındaki tüm oturumları) iptal eder ve Redis kara listesine yazarak saldırıyı bloke eder.

---

## 📦 2. ShuffleSeries.Catalog Veritabanı Mimarisi

Catalog Bounded Context; film, dizi, sezon, antoloji ve bağımsız bölümlerin hiyerarşik veri modelini, çoklu dil çevirilerini (Entity Translation Pattern), yayın platformlarını ve derin bağlantıları (Deep Linking) ile ruh hali (Mood) eşleştirmelerini barındıran **Tek Gerçeklik Kaynağıdır (Source of Truth)**.

### 2.1. Catalog Entity-Relationship (ER) Diyagramı

```mermaid
erDiagram
    Media ||--o{ MediaTranslations : "has localized content"
    Media ||--o{ MediaPlatforms : "available on (movies/series)"
    Platforms ||--o{ MediaPlatforms : "hosts media"
    Media ||--o{ MediaMoods : "categorized by vibe"
    Moods ||--o{ MediaMoods : "tags media"
    Moods ||--o{ MoodTranslations : "has localized names/tags"
    Media ||--o{ MediaGenres : "categorized by genre"
    Genres ||--o{ MediaGenres : "tags media"
    Genres ||--o{ GenreTranslations : "has localized names"
    Media ||--o{ Seasons : "contains (Series only)"
    Seasons ||--o{ Episodes : "contains"
    Episodes ||--o{ EpisodeTranslations : "has localized titles"
    Episodes ||--o{ EpisodePlatforms : "deep links per episode"
    Platforms ||--o{ EpisodePlatforms : "direct play stream"

    Media {
        uuid Id PK
        int MediaType "1=Movie, 2=Series (TPH Discriminator)"
        int TmdbId UK "Unique per MediaType, active rows only"
        string ImdbId UK "Unique, active rows only"
        double Rating
        int VoteCount
        int ReleaseYear "Indexed"
        string PosterUrl "Vertical Hero OLED poster"
        string BackdropUrl "16:9 cinematic backdrop"
        int RuntimeMinutes "Movie specific"
        string Director "Movie specific"
        int SeriesType "Series specific: 1=Standard, 2=Episodic, 3=Seasonal"
        int TotalSeasons "Series specific"
        boolean IsDeleted "Soft delete flag"
        timestamp CreatedAtUtc
        timestamp ModifiedAtUtc
    }

    MediaTranslations {
        uuid Id PK
        uuid MediaId FK "Cascade on delete"
        string LanguageCode "tr, en, de"
        string Title "Indexed"
        string Overview "Max 2000 chars"
        string Tagline
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    Seasons {
        uuid Id PK
        uuid SeriesId FK "Cascade on delete"
        int SeasonNumber
        string Title "Nullable custom season title"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    Episodes {
        uuid Id PK
        uuid SeasonId FK "Cascade on delete"
        int EpisodeNumber
        boolean IsStandalone "Flag for Episode Roulette (~45m)"
        int RuntimeMinutes
        double Rating
        string ThumbnailUrl "OLED episode still frame"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    EpisodeTranslations {
        uuid Id PK
        uuid EpisodeId FK "Cascade on delete"
        string LanguageCode "tr, en"
        string Title
        string Overview
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    Platforms {
        uuid Id PK
        string Name "Netflix, Prime Video, HBO Max"
        string Slug UK "Unique url/filter slug"
        string LogoUrl "Active state vector logo"
        string InactiveLogoUrl "Monochrome inactive vector logo"
        string BaseWebUrl
        string BaseAppSchemeUrl "netflix://, primevideo://"
        text_array CountryCodes "ISO 3166-1: TR, US, GB, DE"
        string BrandColorHex "Brand color, #E50914"
        int DisplayOrder "Indexed for UI ordering"
        boolean IsActive "Indexed"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    MediaPlatforms {
        uuid Id PK
        uuid MediaId FK "Cascade on delete"
        uuid PlatformId FK "Restrict on delete"
        string CountryCode "ISO 3166-1, part of the unique key"
        string WebUrl "Fallback browser URL"
        string AppSchemeUrl "Native mobile deep link"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    EpisodePlatforms {
        uuid Id PK
        uuid EpisodeId FK "Cascade on delete"
        uuid PlatformId FK "Restrict on delete"
        string CountryCode "ISO 3166-1, part of the unique key"
        string WebUrl "Direct episode stream URL"
        string AppSchemeUrl "Direct episode mobile deep link"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    Moods {
        uuid Id PK
        string Code UK "Unique mood slug (beyin-yakanlar)"
        string AmbientColorHex "Hex color code (#FF4500)"
        string IconUrl "Vector icon asset"
        string ImageUrl "Mood card artwork"
        int DisplayOrder "Indexed"
        boolean IsActive "Indexed"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    MoodTranslations {
        uuid Id PK
        uuid MoodId FK "Cascade on delete"
        string LanguageCode "tr, en"
        string Name "Localized mood name"
        string Description "Localized mood description"
        string VibeTags "Comma-separated tag list"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    MediaMoods {
        uuid Id PK
        uuid MediaId FK "Cascade on delete"
        uuid MoodId FK "Restrict on delete"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    Genres {
        uuid Id PK
        string Code UK "Unique genre slug (science-fiction)"
        int DisplayOrder "Indexed"
        boolean IsActive "Indexed"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    GenreTranslations {
        uuid Id PK
        uuid GenreId FK "Cascade on delete"
        string LanguageCode "tr, en"
        string Name "Localized genre name"
        string Description "Optional localized genre description"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    MediaGenres {
        uuid Id PK
        uuid MediaId FK "Cascade on delete"
        uuid GenreId FK "Restrict on delete"
        boolean IsDeleted
        timestamp CreatedAtUtc
    }

    OutboxMessages {
        uuid Id PK
        string Type "Integration event type name"
        jsonb Content "Event JSON payload"
        timestamp OccurredOnUtc
        timestamp ProcessedOnUtc "Indexed where null"
        text Error
        int RetryCount
    }
```

---

### 2.2. Catalog Veri Sözlüğü (Data Dictionary)

#### A. `Media` Tablosu (TPH - Table-per-Hierarchy)
Film (`Movie`) ve Dizi (`Series`) varlıklarını tek bir tabloda polimorfik olarak saklar.

| Kolon Adı | Veri Tipi | Nullable | Varsayılan | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | `gen_random_uuid()` | **Primary Key** |
| `MediaType` | `integer` | Hayır | - | **TPH Discriminator**: `1 = Movie`, `2 = Series`. `CreatedAtUtc` ile birlikte kısmi indekslidir (`WHERE "IsDeleted" = false`). |
| `TmdbId` | `integer` | Hayır | - | TMDB ID'si (`27205`), 0'dan büyük olmalıdır. **Unique Partial Index:** `(MediaType, TmdbId) WHERE "IsDeleted" = false`; TMDB'de bir film ile bir dizi aynı numarayı taşıyabilir. |
| `ImdbId` | `varchar(20)` | Hayır | - | IMDb ID'si (`tt1375666`). **Unique Partial Index:** `WHERE "IsDeleted" = false`. |
| `Rating` | `double precision` | Evet | `NULL` | Yapımın puanı (0.0 - 10.0). Kaynaktan bağımsızdır; IMDb puanı olarak gösterilmez |
| `VoteCount` | `integer` | Evet | `NULL` | Puanı oluşturan oy adedi |
| `ReleaseYear` | `integer` | Hayır | - | Çıkış yılı. Filtreleme ve arama için B-Tree indeksli. |
| `PosterUrl` | `varchar(500)` | Hayır | - | OLED optimize dikey afiş URL'i |
| `BackdropUrl` | `varchar(500)` | Evet | `NULL` | 16:9 yatay görsel afiş URL'i |
| `RuntimeMinutes`| `integer` | Evet | `NULL` | **Movie özel kolonu:** Film süresi (dakika) |
| `Director` | `varchar(150)` | Evet | `NULL` | **Movie özel kolonu:** Yönetmen adı |
| `SeriesType` | `integer` | Evet | `NULL` | **Series özel kolonu:** `1 = Standard`, `2 = EpisodicAnthology`, `3 = SeasonalAnthology` |
| `TotalSeasons` | `integer` | Evet | `0` | **Series özel kolonu:** Toplam sezon adedi |
| `IsDeleted` | `boolean` | Hayır | `false` | Soft Delete bayrağı. Kendi indeksi yoktur, kısmi indekslerin koşuludur. |
| `DeletedAtUtc` | `timestamp with time zone` | Evet | `NULL` | Silinme tarihi (UTC) |
| `DeletedBy` | `text` | Evet | `NULL` | Silen kullanıcı / servis |
| `CreatedAtUtc` | `timestamp with time zone` | Hayır | - | Oluşturulma tarihi (UTC) |
| `CreatedBy` | `text` | Evet | `NULL` | Oluşturan kullanıcı / servis |
| `ModifiedAtUtc`| `timestamp with time zone` | Evet | `NULL` | Son güncellenme tarihi (UTC) |
| `ModifiedBy` | `text` | Evet | `NULL` | Güncelleyen kullanıcı / servis |
| `DeletedAtUtc` | `timestamp with time zone` | Evet | `NULL` | Silinme tarihi (UTC) |
| `DeletedBy` | `text` | Evet | `NULL` | Silen kullanıcı / servis |

#### B. `MediaTranslations` Tablosu
Medya içeriklerinin dil bazlı metinsel verilerini saklar (Entity Translation Pattern).

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** |
| `MediaId` | `uuid` | Hayır | `Media(Id)` ile ilişkili **Foreign Key** (`ON DELETE CASCADE`). B-Tree indeksli. |
| `LanguageCode` | `varchar(10)` | Hayır | IETF dil kodu (`tr`, `en`, `de`). B-Tree indeksli. |
| `Title` | `varchar(250)`| Hayır | Yerelleştirilmiş başlık. Arama ve sıralama için B-Tree indeksli. |
| `Overview` | `varchar(2000)`| Hayır | Yerelleştirilmiş konu özeti |
| `Tagline` | `varchar(500)`| Evet | Varsa yerelleştirilmiş slogan |
| `IsDeleted` | `boolean` | Hayır | Soft Delete bayrağı |
| - | - | - | **Unique Composite Index:** `(MediaId, LanguageCode) WHERE "IsDeleted" = false` |

#### C. `Seasons` Tablosu
Dizilere ait sezon bilgilerini modeller.

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** |
| `SeriesId` | `uuid` | Hayır | `Media(Id)` ile ilişkili **Foreign Key** (`ON DELETE CASCADE`). |
| `SeasonNumber` | `integer` | Hayır | Sezon sırası (1, 2, ...) |
| `Title` | `varchar(150)`| Evet | Varsa sezona özel başlık (örn: antolojilerde alt başlık) |
| `IsDeleted` | `boolean` | Hayır | Soft Delete bayrağı |
| - | - | - | **Unique Composite Index:** `(SeriesId, SeasonNumber) WHERE "IsDeleted" = false` |

#### D. `Episodes` Tablosu (Bölüm Ruleti & Antoloji Odaklı)
Sezon altındaki bağımsız veya sıralı bölümleri saklar.

| Kolon Adı | Veri Tipi | Nullable | Varsayılan | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | `gen_random_uuid()` | **Primary Key** |
| `SeasonId` | `uuid` | Hayır | - | `Seasons(Id)` ile ilişkili **Foreign Key** (`ON DELETE CASCADE`). B-Tree indeksli. |
| `EpisodeNumber` | `integer` | Hayır | - | Bölüm numarası |
| `IsStandalone` | `boolean` | Hayır | `false` | **Bölüm Ruleti Bayrağı:** ~45 dakikalık bağlamdan bağımsız tüketilebilir bölümler için `true`. |
| `RuntimeMinutes`| `integer` | Evet | `NULL` | Bölüm süresi (dakika) |
| `Rating` | `double precision`| Evet | `NULL` | Bölüm puanı (0.0 - 10.0) |
| `ThumbnailUrl` | `varchar(500)`| Evet | `NULL` | Bölüm OLED ekran yakalama görseli |
| `IsDeleted` | `boolean` | Hayır | `false` | Soft Delete bayrağı. B-Tree indeksli. |
| - | - | - | - | **Unique Composite Index:** `(SeasonId, EpisodeNumber) WHERE "IsDeleted" = false` |
| - | - | - | - | **Kritik Partial Index (Rulet Motoru):** `CREATE INDEX ... ON "Episodes" ("IsStandalone") WHERE "IsStandalone" = true AND "IsDeleted" = false;` |

#### E. `EpisodeTranslations` Tablosu
Bölümlere ait başlık ve özet çevirilerini barındırır.

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** |
| `EpisodeId` | `uuid` | Hayır | `Episodes(Id)` ile ilişkili **Foreign Key** (`ON DELETE CASCADE`). |
| `LanguageCode`| `varchar(10)` | Hayır | Dil kodu (`tr`, `en`) |
| `Title` | `varchar(250)`| Hayır | Bölüm başlığı (örn: *San Junipero*, *White Christmas*) |
| `Overview` | `varchar(2000)`| Evet | Bölüm özeti |
| `IsDeleted` | `boolean` | Hayır | Soft Delete bayrağı |
| - | - | - | **Unique Composite Index:** `(EpisodeId, LanguageCode) WHERE "IsDeleted" = false` |

#### F. `Platforms` Tablosu
İçeriklerin yayınlandığı dijital akış platformlarını (Netflix, Prime Video, HBO Max vb.) modeller.

| Kolon Adı | Veri Tipi | Nullable | Varsayılan | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | `gen_random_uuid()` | **Primary Key** |
| `Name` | `varchar(100)`| Hayır | - | Platform adı |
| `Slug` | `varchar(100)`| Hayır | - | Benzersiz URL/filtre slug'ı (`netflix`). **Unique Partial Index:** `WHERE "IsDeleted" = false`. |
| `LogoUrl` | `varchar(500)`| Hayır | - | Aktif renkli vektör logo |
| `InactiveLogoUrl`| `varchar(500)`| Hayır | - | Pasif/seçilmemiş gri vektör logo |
| `BaseWebUrl` | `varchar(500)`| Hayır | - | Platform web ana adresi (`https://www.netflix.com`) |
| `BaseAppSchemeUrl`| `varchar(250)`| Evet | `NULL` | Mobil native şema (`netflix://`) |
| `CountryCodes` | `text[]` | Hayır | - | Platformun hizmet verdiği ülkeler (ISO 3166-1, ör. `{DE,GB,TR,US}`). En az bir ülke zorunludur. |
| `BrandColorHex` | `varchar(7)` | Evet | `NULL` | Marka rengi (`#RRGGBB`). Her ülkede aynıdır; boşsa istemci nötr renk gösterir. |
| `DisplayOrder` | `integer` | Hayır | `0` | UI listeleme önceliği. B-Tree indeksli. |
| `IsActive` | `boolean` | Hayır | `true` | Platform aktiflik durumu. B-Tree indeksli. |
| `IsDeleted` | `boolean` | Hayır | `false` | Soft Delete bayrağı |

#### G. `MediaPlatforms` ve `EpisodePlatforms` Tabloları (Deep Linking)
- **`MediaPlatforms`**: Film ve dizilerin platformlardaki doğrudan sayfa bağlantılarını saklar.
  - `MediaId` (`Media(Id)` FK Cascade), `PlatformId` (`Platforms(Id)` FK Restrict), `CountryCode` (`varchar(2)`), `WebUrl` (`varchar(1000)`), `AppSchemeUrl` (`varchar(500)`).
  - **Unique Composite Index:** `(MediaId, PlatformId, CountryCode) WHERE "IsDeleted" = false`.
- **`EpisodePlatforms`**: Antoloji dizilerinin bağımsız bölümlerine doğrudan atlama sağlayan bağlantıları saklar.
  - `EpisodeId` (`Episodes(Id)` FK Cascade), `PlatformId` (`Platforms(Id)` FK Restrict), `CountryCode` (`varchar(2)`), `WebUrl` (`varchar(1000)`), `AppSchemeUrl` (`varchar(500)`).
  - **Unique Composite Index:** `(EpisodeId, PlatformId, CountryCode) WHERE "IsDeleted" = false`.

#### H. `Moods` ve `MoodTranslations` Tabloları (PRD 9 Temel Ruh Hali)
PRD'de belirtilen his odaklı 9 kategoriyi modeller (`kafa-dagitmalik`, `icini-isitanlar`, `beyin-yakanlar`, `zeka-oyunlari`, `gaza-getirenler`, `gerim-gerim-gerenler`, `dunyadan-uzaklas`, `gozyasi-garantili`, `ufkunu-genislet`).

- **`Moods`**:
  - `Id` (uuid PK), `Code` (`varchar(100)`, Unique Index), `AmbientColorHex` (`varchar(20)` - OLED arka plan rengi), `IconUrl` (`varchar(500)`), `ImageUrl` (`varchar(500)`, boş olabilir; istemci `AmbientColorHex` rengine düşer), `DisplayOrder` (`integer`), `IsActive` (`boolean`), `IsDeleted` (`boolean`).
- **`MoodTranslations`**:
  - `Id` (uuid PK), `MoodId` (`Moods(Id)` FK Cascade), `LanguageCode` (`varchar(10)`), `Name` (`varchar(100)`), `Description` (`varchar(500)`), `VibeTags` (`varchar(500)`).
  - **Unique Composite Index:** `(MoodId, LanguageCode) WHERE "IsDeleted" = false`.
- **`MediaMoods`**:
  - `MediaId` (`Media(Id)` FK Cascade), `MoodId` (`Moods(Id)` FK Restrict).
  - **Unique Composite Index:** `(MediaId, MoodId) WHERE "IsDeleted" = false`.

#### I. `Genres` ve `GenreTranslations` Tabloları (Standart Film & Dizi Türleri)
Evrensel tür taksonomisini (Aksiyon, Komedi, Bilim Kurgu, Dram, Korku vb.) platform-bağımsız olarak saklar.

- **`Genres`**:
  - `Id` (uuid PK), `Code` (`varchar(100)`, Unique Index: `science-fiction`, `action`), `DisplayOrder` (`integer`), `IsActive` (`boolean`), `IsDeleted` (`boolean`).
  - **Unique Filtered Index:** `(Code) WHERE "IsDeleted" = false`.
- **`GenreTranslations`**:
  - `Id` (uuid PK), `GenreId` (`Genres(Id)` FK Cascade), `LanguageCode` (`varchar(10)`), `Name` (`varchar(100)`), `Description` (`varchar(500)`).
  - **Unique Composite Index:** `(GenreId, LanguageCode) WHERE "IsDeleted" = false`.

#### J. `MediaGenres` Tablosu (Medya - Tür Çoka-Çok İlişkisi)
Film ve dizilerin birden fazla türe bağlanmasını sağlar.

- **`MediaGenres`**:
  - `Id` (uuid PK), `MediaId` (`Media(Id)` FK Cascade), `GenreId` (`Genres(Id)` FK Restrict).
  - **Unique Composite Index:** `(MediaId, GenreId) WHERE "IsDeleted" = false`.
  - **Reverse FK Index:** `HasIndex(x => x.GenreId)` (Ters yönde hızlı arama ve tam tablo taramasını önleme kuralı).

---

### 2.3. Catalog Mimarisi ve Tasarım Tercihleri ("Neden Bu Pattern?")

1. **Neden TPH (Table-per-Hierarchy)?:**
   Film ve Dizi varlıkları için TPT (Table-per-Type) seçilseydi, her bir medya listeleme veya shuffle sorgusunda `Media` tablosu ile `Movies` ve `Series` tabloları arasında pahalı `LEFT JOIN` işlemleri çalıştırılacaktı. TPH sayesinde tüm ortak alanlar ve ayrıştırıcı kolonlar (`MediaType`) tek bir tabloda toplanarak sıfır JOIN ile maksimum disk I/O ve sorgu performansı elde edilmiştir.
2. **Neden Entity Translation Pattern?:**
   Tabloya `TitleTr`, `TitleEn`, `OverviewTr` gibi statik kolonlar eklemek (Naive yaklaşım), ileride Almanca, İspanyolca gibi yeni diller eklendiğinde tablo şemasında DDL değişiklikleri (`ALTER TABLE`) ve migration zorunluluğu doğuracaktı. Ayrı çeviri tabloları (`MediaTranslations`, `EpisodeTranslations`, `MoodTranslations`, `GenreTranslations`) sayesinde sistem, tek bir migration çalıştırmadan sonsuz sayıda dili dinamik olarak destekleyebilir.
3. **Neden Standalone Episode Filtreli Kısmi İndeks (Filtered Partial Index)?:**
   Veritabanında on binlerce dizi bölümü bulunabilir. Ancak Bölüm Ruleti modülü yalnızca `IsStandalone = true` olan bölümleri filtreler. Tüm tabloya indeks atmak yerine:
   ```sql
   CREATE INDEX "IX_Episodes_IsStandalone" ON "Episodes" ("IsStandalone") 
   WHERE "IsStandalone" = true AND "IsDeleted" = false;
   ```
   filtreli indeksi kullanılmıştır. Bu sayede indeks boyutu %90'ın üzerinde küçülmüş, RAM'de tutulan B-Tree düğümleri optimize edilmiş ve rulet motoru için mikro-saniye seviyesinde arama hızı sağlanmıştır.
4. **Neden Ülke Platformda Dizi, İçerik Bağında Satır?:**
   Platform tek bir global markadır; ülkeye göre değişen tek bilgisi nerede sunulduğudur, bunun için `CountryCodes` yeterlidir. İçerikte ise hem izlenebilirlik hem bağlantı adresi ülkeye göre değişir, bu yüzden her ülke ayrı satırdır. Bölümün bir ülkede kendi bağlantısı yoksa dizinin o ülkedeki bağlantısı kullanılır.
5. **Neden Çift Seviyeli Deep Linking (Media & Episode Platforms)?:**
   Standart bir film için `netflix.com/title/123` bağlantısı yeterlidir. Ancak Bölüm Ruleti'nde kullanıcıya örneğin *Black Mirror: White Christmas* önerildiğinde, kullanıcının dizinin 1. Sezon 1. Bölümüne değil, doğrudan o bağımsız bölüme gitmesi gerekir. `EpisodePlatforms` tablosu bu kullanıcı deneyimi gereksinimini kusursuz şekilde karşılar.
5. **Neden LanguageCode Value Object ve EF Core Value Converter?:**
   Çoklu dil yönetiminde dil kodlarını (`LanguageCode`) salt `string` olarak taşımak DDD *Primitive Obsession* anti-pattern'ine yol açar ve geliştirici hatalarına (yazım hatası: `'tur'`, `'invalid'`) zemin hazırlar. Klasik `enum` ise Açık/Kapalı Prensibini (OCP) çiğner. `ShuffleSeries.Shared.Core.Domain.ValueObjects.LanguageCode` nesnesi; `LanguageCode.Turkish`, `LanguageCode.English` gibi tip güvenli sabitler ve `LanguageCode.From` doğrulama mantığı sunar. EF Core seviyesinde `HasConversion(x => x.Value, v => LanguageCode.From(v))` uygulanarak veritabanında kolon `character varying(10)` olarak küçük harfli standart ISO formatında saklanmaya devam eder, kompozit tekil indeksler (`MediaId, LanguageCode`) bozulmaz ve sıfır migration ile tam tip güvenliği sağlanır.
6. **Neden Dual-Taxonomy (Genre vs. Mood) ve Platform-Bağımsız Tür Mimarisi?:**
   Sektörde (TMDB, IMDb, Netflix) tür (`Genre`) içeriğin ne olduğunu (objektif: *Bilim Kurgu, Komedi, Korku*) tanımlarken; `Mood` izleyicinin ruh halini ve aradığı etkiyi (sübjektif: *Beyin Yakan, Kafa Dağıtmalık, Tırnak Yedirten*) modeller. Aynı türe ait yapımlar (örn. *Alien* vs *Interstellar* vs *Spaceballs*) taban tabana zıt ruh hallerine hitap eder; bu sebeple `Genre` ile `Mood` veritabanında doğrudan birbirine bağlanmaz, `Media` üzerinde iki bağımsız boyut olarak kesişir. Ayrıca `Genre` tablosu 3. parti sağlayıcı (TMDB) kimliklerinden arındırılarak platform-bağımsız (pure domain) tutulmuş; TMDB'nin 19 standart türü referans adlarıyla tohumlanarak dış servis eşleştirmelerinin adapter katmanında yönetilmesi güvenceye alınmıştır.

---

## 📨 3. Transactional Outbox Tablo Yapısı (`OutboxMessages`)

Dual-Write problemini engellemek amacıyla hem Identity hem de Catalog veritabanlarında `OutboxMessages` tablosu mevcuttur.

```mermaid
flowchart LR
    A["Entity State Change\n(Users / Media)"] -->|"Same ACID Transaction"| B[("PostgreSQL\nBusiness Tables")]
    A -->|"Same ACID Transaction"| C[("OutboxMessages\nTable")]
    C -.->|"Quartz Polls\nProcessedOnUtc IS NULL"| D["Outbox Processor Job"]
    D -->|"Publish Integration Event"| E["RabbitMQ Exchange"]
    E -->|"Publisher Confirm"| D
    D -->|"Mark Processed\nProcessedOnUtc = UtcNow"| C
```

| Kolon Adı | Veri Tipi | Nullable | Varsayılan | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | `gen_random_uuid()` | **Primary Key** |
| `Type` | `varchar(255)` | Hayır | - | Entegrasyon event'inin tam CLR tipi |
| `Content` | `jsonb` | Hayır | - | Event'in JSON verisi (PostgreSQL native `jsonb`) |
| `OccurredOnUtc` | `timestamp with time zone` | Hayır | - | Event'in fırlatıldığı an. Sıralı okuma için B-Tree indeksli. |
| `ProcessedOnUtc`| `timestamp with time zone` | Evet | `NULL` | RabbitMQ mesajı onayladıktan sonra yazılır. Henüz işlenmemişleri ultra hızlı çekmek için **Partial Index:** `WHERE "ProcessedOnUtc" IS NULL`. |
| `Error` | `text` | Evet | `NULL` | Hata fırlatıldıysa stack trace |
| `RetryCount` | `integer` | Hayır | `0` | Mesajın kendi hatasındaki deneme sayısı (Max 3, sonra poison quarantine). Broker kesintisi artırmaz. |

---

## 🛠️ 4. ShuffleSeries.ShuffleEngine Veri Katmanı (PostgreSQL Inbox/Outbox & Redis In-Memory Topolojisi)

`ShuffleEngine` Bounded Context, katalog verilerini ilişkisel tabloda kopyalamaz (Ponytail YAGNI); milisaniye altı okuma performansı için sıcak havuzları **Redis** üzerinde, mesajlaşma tutarlılığını ise `shuffleseries_shuffle` **PostgreSQL** veritabanındaki `InboxMessages` ve `OutboxMessages` tablolarında yönetir.

### 4.1. PostgreSQL İdempotency Şeması (`InboxMessages`)

| Kolon Adı | Veri Tipi | Nullable | Açıklama / Kısıtlar |
| :--- | :--- | :--- | :--- |
| `Id` | `uuid` | Hayır | **Primary Key** (`IIntegrationEvent.Id` ile birebir eşleşir; `ON CONFLICT DO NOTHING` kilidi) |
| `EventType` | `varchar(255)` | Hayır | Olay sınıf adı (`MediaCreatedEvent`, `MediaRatedEvent` vb.) |
| `Content` | `jsonb` | Hayır | Olayın serileştirilmiş JSON yükü |
| `OccurredOnUtc` | `timestamp with time zone` | Hayır | Olayın kaynak serviste üretildiği UTC zamanı |
| `ReceivedAtUtc` | `timestamp with time zone` | Hayır | Tüketiciye ulaştığı UTC zamanı |
| `ProcessedAtUtc` | `timestamp with time zone` | Evet | İşlenme zamanı. **Partial Index (`IX_InboxMessages_Processed`):** `WHERE "ProcessedAtUtc" IS NOT NULL` (7 günlük retention purge için) |
| `CorrelationId` | `varchar(128)` | Evet | Uçtan uca dağıtık izleme kimliği |
| `Error` | `text` | Evet | Geçici hata durumunda son hata mesajı |

### 4.2. Redis In-Memory Anahtar Sözlüğü (`shuffleseries:` Ön Ekli)

| Anahtar Şablonu | Veri Tipi | TTL Politikası | Mimari Rolü |
| :--- | :--- | :--- | :--- |
| `shuffle:media:{mediaId}` | `HASH` | `24s + jitter(0..300s)` | Film/dizi skorlama alanları (`kind`, `baseScore`, `availability` = `TR:{platformId},US:{platformId}`, `moodIds`, `genreIds`, `occurredAtTicks`) ve UTF-8 JSON `payload` |
| `shuffle:episode:{episodeId}` | `HASH` | `24s + jitter(0..300s)` | Bağımsız bölüm skorlama alanları ve üst dizi bağlamlı UTF-8 JSON `payload` |
| `shuffle:pool:{movies\|series\|episodes}` | `ZSET` | `24s + jitter(0..300s)` | `BaseQualityScore` skoruyla sıralı ana aday havuzları |
| `shuffle:safety-net:{movies\|series\|episodes}` | `ZSET` | `24s + jitter(0..300s)` | Yeni/misafir kullanıcılar için ağırlıklı puanı `>= 7.5` olan Güvenli Başyapıtlar Havuzu |
| `shuffle:idx:{platform\|mood\|genre}:{id}:*` | `SET` | `24s + jitter(0..300s)` | $O(1)$ taksonomi ve platform kesişim indeksleri |
| `shuffle:idx:series:{seriesId}:episodes` | `SET` | `24s + jitter(0..300s)` | Diziye bağlı bağımsız bölümler (Cascade silme ve dizi içi rulet) |
| `shuffle:meta:warmed:v3` | `STRING` | `12s + jitter(0..300s)` | Havuz ısınma işaretçisi (havuzlardan 12 saat önce düşerek kesintisiz yenileme tetikler) |
| `cooldown:user:{userId}` | `ZSET` | `24s + jitter(0..120s)` | `score = expiresAtUnixSeconds` ile öğe bazlı 24 saatlik soğuma seti; ekrandan giden her kart yazılır, en yeni 128 kayıt kalır (`listpack`, 6 KB) |
| `shuffle:user:{userId}:affinity` | `HASH` | `30g + jitter(0..300s)` | Lua ile `[-0.80, +1.50]` aralığında sınırlandırılmış kullanıcı ilgi vektörü |
| `shuffle:user:{userId}:entitlement` | `HASH` | Abonelik süresi + jitter | `occurredAtTicks` korumalı milisaniyelik VIP/Premium yetki önbelleği |

---

## 📚 5. ShuffleSeries.UserLibrary Veritabanı Mimarisi

Veritabanı: `shuffleseries_library`. "İzleyeceklerim" ve "İzlediklerim" tek tabloda durur; hangi listede olduğunu `Status` söyler.

```mermaid
erDiagram
    MediaSnapshots ||--o{ LibraryItems : "MediaId (RESTRICT)"
    LibraryItems {
        uuid Id PK
        uuid UserId "JWT'den, başka serviste yaşar"
        uuid MediaId FK
        int Status "1 İzleyeceklerim, 2 İzlediklerim"
        uuid MoodId "Eklenme sebebi, NULL olabilir"
        timestamptz ListedAtUtc "Bu listeye girdiği an"
    }
    MediaSnapshots {
        uuid Id PK "Catalog'daki film, dizi veya bölüm kimliği"
        int Kind "1 Film, 2 Dizi, 3 Bağımsız bölüm"
        uuid SeriesId "Yalnızca bölümde dolu"
        jsonb Details "Satırda gösterilen her şey"
        xid xmin "Satır sürümü"
    }
```

İki tablo da `BaseEntity` denetim alanlarını taşır. `InboxMessages` ve `OutboxMessages` diğer servislerdekiyle aynıdır; outbox'ı Task 7.2 kullanacak.

### 5.1. İndeksler

| İndeks | Neden |
| :--- | :--- |
| `LibraryItems (UserId, MediaId)` tekil, `IsDeleted = false` | İçerik iki kez eklenemez ve iki listede birden olamaz |
| `LibraryItems (UserId, Status, ListedAtUtc DESC)` | Bir listenin sayfasını sıralı okur |
| `LibraryItems (MediaId)` | Yabancı anahtar |
| `MediaSnapshots (SeriesId)`, `SeriesId IS NOT NULL` | Dizi değişince veya silinince kayıtlı bölümlerini bulur |

### 5.2. Tasarım Tercihleri ("Neden?")

* **Neden içeriğin kopyası var?** Liste, Catalog kapalıyken de açılmalı; tür filtresi ve sayfalama tek SQL sorgusunda yapılmalı. Kopya kullanıcı başına değil içerik başına tek satırdır.
* **Neden `jsonb`?** Alanlar hep birlikte okunur ve yazılır, hiçbiriyle arama yapılmaz. Sorguda kullanılan `Kind` ve `SeriesId` ayrı sütundur.
* **Neden platform, tür ve ruh hali adı yok?** Yalnızca kimlikleri tutulur. Adları istemci Catalog'dan alır, böylece ad değişince hiçbir satır eskimez.
* **Neden `xmin`?** Aynı içeriğin iki güncellemesi aynı anda işlenebilir. Yavaş kalan, eski veriyi yazmak yerine çakışma alır ve Catalog'u yeniden okur.
* **Silme:** Kullanıcının listesinden çıkardığı satır ve silinen hesabın satırları kalıcı silinir. Catalog'dan silinen içerikte yalnızca kopya `IsDeleted` olur; kullanıcının satırı kalır ama görünmez.

---

## 🎟️ 6. ShuffleSeries.Economy Veritabanı Mimarisi

Veritabanı: `shuffleseries_economy`. Cüzdanın kimliği kullanıcının kimliğidir; misafir hesap açınca aynı satır devam eder.

```mermaid
erDiagram
    TicketWallets ||--o{ TicketSpends : "UserId (CASCADE)"
    TicketWallets ||--o{ RatedMedia : "UserId (CASCADE)"
    TicketWallets {
        uuid Id PK "UserId, başka serviste yaşar"
        bool IsGuest
        bool IsPremium "Son görülen token'a göre"
        timestamptz HoneymoonEndsAtUtc "Misafirde NULL"
        int QuotaRemaining "Günlük bilet; misafirde tek seferlik 3"
        date QuotaDate "Kotanın ait olduğu UTC günü"
        int EarnedTickets "Oylamayla kazanılan, süresi dolmaz"
        int RatingProgress "Sonraki ödüle sayılan oylar"
        int RatingTicketsToday
        xid xmin "Satır sürümü"
    }
    TicketSpends {
        uuid UserId PK
        uuid IdempotencyKey PK "Gösterilen kartın anahtarı"
        timestamptz SpentAtUtc
    }
    RatedMedia {
        uuid UserId PK
        uuid MediaId PK "Bir kez sayılan içerik"
    }
    TicketRules {
        uuid Id PK
        timestamptz EffectiveFromUtc UK
        int GuestTickets
        int HoneymoonDays
        int DailyTickets
        int RatingsPerReward
        int TicketsPerReward
        int MaxRatingTicketsPerDay
        text CreatedBy "Değiştiren kişi"
    }
```

`TicketWallets` ve `TicketRules` `BaseEntity` denetim alanlarını taşır. `OutboxMessages` ortak kalıp gereği vardır; bu servis henüz olay yayınlamaz.

### 6.1. Kuralları Değiştirme

Satır güncellenmez, yenisi eklenir. Bütün pod'lar en geç bir dakikada yeni kuralı görür. Sınır dışı değeri veritabanı reddeder.

```sql
INSERT INTO "TicketRules" ("Id", "EffectiveFromUtc", "GuestTickets", "HoneymoonDays", "DailyTickets", "RatingsPerReward",
    "TicketsPerReward", "MaxRatingTicketsPerDay", "CreatedAtUtc", "CreatedBy", "IsDeleted")
VALUES (gen_random_uuid(), '2027-02-01T00:00:00Z', 3, 14, 12, 3, 3, 9, now(), 'adını yaz', false);
```

### 6.2. Tasarım Tercihleri ("Neden?")

* **Neden `CHECK`?** Kurallar bugün SQL ile değişiyor, uygulamanın doğrulaması araya girmiyor. Cüzdanda da eksi bakiyeye karşı son savunmadır.
* **Neden ilk kural migration'da?** Seeder yalnızca Development'ta çalışır; kural satırı olmayan servis hiçbir isteğe yanıt veremez.
* **Neden `CASCADE`?** Hesap silinince tek komut her şeyi siler. O anda kaydedilen bir oy yabancı anahtara takılır, geride kişisel veri kalmaz.
* **Neden `TicketSpends` büyümüyor?** Kullanıcının kotası yenilenince kendi 30 günden eski anahtarları silinir. Sınırsız dönemde satır yazılmaz.

---

## 🛠️ 7. Veritabanı Bakım ve Taşıma (Migration) Komutları

EF Core Code-First yaklaşımı ile hazırlanan veritabanı şemalarını yerel PostgreSQL üzerinde güncellemek için aşağıdaki komutlar kullanılır:

```bash
# Identity DB Migration Güncelleme
dotnet ef database update \
  --project ShuffleSeries.Identity/ShuffleSeries.Identity.Infrastructure \
  --startup-project ShuffleSeries.Identity/ShuffleSeries.Identity.Api

# Catalog DB Migration Güncelleme
dotnet ef database update \
  --project ShuffleSeries.Catalog/ShuffleSeries.Catalog.Infrastructure \
  --startup-project ShuffleSeries.Catalog/ShuffleSeries.Catalog.Api

# UserLibrary DB Migration Güncelleme
dotnet ef database update \
  --project ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.Infrastructure \
  --startup-project ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.Api

# Economy DB Migration Güncelleme
dotnet ef database update \
  --project ShuffleSeries.Economy/ShuffleSeries.Economy.Infrastructure \
  --startup-project ShuffleSeries.Economy/ShuffleSeries.Economy.Api
```
