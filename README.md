# 🎬 ShuffleSeries.Microservices

ShuffleSeries is a distributed, high-performance, and resilient microservices platform designed to provide smart, randomized content selection ("shuffle") across movies, series, and standalone episodes (such as *Black Mirror* or *Love, Death & Robots*).

Built with **.NET 10** and **C# 14**, the platform adheres to **Clean Architecture (Onion Architecture)**, **Domain-Driven Design (DDD)**, **CQRS**, and **Event-Driven Architecture**.

---

## 🏛️ System Architecture

The following diagram illustrates the high-level architecture and communication patterns across ShuffleSeries services:

```mermaid
flowchart TD
    Client["📱 Web & Mobile Clients"] -->|"HTTPS / REST"| Gateway["🚪 ShuffleSeries.ApiGateway\n(YARP, Rate Limiting, Auth)"]

    Gateway -->|"Reverse Proxy"| Identity["🔑 Identity Service\n(Auth, Guest Sessions, SSO)"]
    Gateway -->|"Reverse Proxy"| Catalog["📦 Catalog Service\n(Movies, Series, Platforms, Moods)"]
    Gateway -->|"Reverse Proxy"| Shuffle["🎲 Shuffle Engine Service\n(In-Memory Roulette & Swipe)"]
    Shuffle -->|"gRPC (HTTP/2 h2c)\nCold Start & Roulette Sync"| Catalog
    Shuffle -->|"gRPC (HTTP/2 h2c)\nSpend a Ticket"| Gamification
    Shuffle -->|"gRPC (HTTP/2 h2c)\nSaved Titles"| Library
    Gateway -->|"Reverse Proxy"| Library["📚 User Library Service\n(Watchlist, Watched, Ratings)"]
    Library -->|"gRPC (HTTP/2 h2c)\nFirst Save of a Title"| Catalog
    Gateway -->|"Reverse Proxy"| Gamification["🎟️ Economy Service\n(Tickets; planned: Streak, XP, Premium)"]
    Gateway -->|"Reverse Proxy"| Profile["👤 Profile & Preferences\n(PostgreSQL JSONB)"]
    Gateway -->|"Reverse Proxy"| Search["🔍 Search Service\n(Elasticsearch Engine)"]
    Gateway -->|"Reverse Proxy"| History["📊 History & Analytics\n(Swipe Telemetry, Watch History)"]
    Gateway -->|"Reverse Proxy"| Notification["🔔 Notification Service\n(Push, Email & Retention)"]

    Catalog -->|"Transactional Outbox"| RabbitMQ["📨 RabbitMQ (Event Bus)"]
    Identity -->|"Transactional Outbox"| RabbitMQ
    Library -->|"Transactional Outbox"| RabbitMQ
    Gamification -->|"Transactional Outbox"| RabbitMQ
    Profile -->|"Transactional Outbox"| RabbitMQ

    RabbitMQ -->|"Subscribe (InBox)"| Shuffle
    RabbitMQ -->|"Subscribe (InBox)"| Library
    RabbitMQ -->|"Subscribe (InBox)"| Search
    RabbitMQ -->|"Subscribe (InBox)"| Gamification
    RabbitMQ -->|"Subscribe (InBox)"| History
    RabbitMQ -->|"Subscribe (InBox)"| Notification

    Shuffle -->|"In-Memory Cache & Sets"| Redis[("⚡ Redis (Cache & Token Blacklist)")]
    Gateway -->|"Verify Token Blacklist (Edge)"| Redis
    Identity -->|"Write Revoked Tokens & Timestamps"| Redis
    Catalog -->|"Read/Write"| PostgresCatalog[("🐘 PostgreSQL (Catalog)")]
    Library -->|"Read/Write"| PostgresLibrary[("🐘 PostgreSQL (Library)")]
    Gamification -->|"Read/Write"| PostgresEconomy[("🐘 PostgreSQL (Economy)")]
    Profile -->|"Read/Write"| PostgresProfile[("🐘 PostgreSQL (Profile)")]
    Search -->|"Search Index"| Elastic[("🔎 Elasticsearch")]
    History -->|"Sharded Collections"| Mongo[("🍃 MongoDB (Telemetry & History)")]
    Notification -->|"APNs & FCM"| PushGateway["📲 Mobile Push Services"]
    Vault[("🔐 HashiCorp Vault\n(Secret Management & KV v2)")]

    SharedCore["🧱 ShuffleSeries.Shared.Core\n(Domain Primitives, Vault Configuration Provider, Soft Delete, Token Blacklist, ProblemDetails)"] -.-> Catalog
    SharedCore -.-> Identity
    SharedCore -.-> Gateway
    SharedCore -.-> Shuffle
    SharedCore -.-> Search
    SharedCore -.-> Profile
    SharedCore -.-> Library
    SharedCore -.-> Gamification
    SharedCore -.-> History
    SharedCore -.-> Notification

    Vault -.->|"Inject Secrets at Bootstrap"| Catalog
    Vault -.->|"Inject Secrets at Bootstrap"| Identity
    Vault -.->|"Inject Secrets at Bootstrap"| Gateway
    Vault -.->|"Inject Secrets at Bootstrap"| Shuffle
    Vault -.->|"Inject Secrets at Bootstrap"| Library
```

---

## 🔄 Closed-Loop Event Choreography Matrix

ShuffleSeries leverages a decentralized **Event Choreography** pattern over RabbitMQ. To eliminate distributed data inconsistencies and temporal coupling:
- **Publishers** commit domain events alongside their transactional state using the **Transactional Outbox Pattern**.
- **Consumers** process incoming messages with idempotency guarantees using the **InBox Pattern**.
- Every published event has explicit, purposeful consumers—guaranteeing a **closed-loop event matrix** with zero orphaned events.

```mermaid
flowchart TD
    classDef pub fill:#1e293b,stroke:#38bdf8,stroke-width:2px,color:#fff;
    classDef evt fill:#0f172a,stroke:#fbbf24,stroke-width:1.5px,color:#fef08a;
    classDef sub fill:#1e293b,stroke:#4ade80,stroke-width:2px,color:#fff;

    subgraph FLOW_IDENTITY ["1️⃣ Identity & Account Lifecycle Stream"]
        direction LR
        P_ID["🔑 Identity Service\n(Outbox Publisher)"]:::pub -->|"Publishes"| E_ID["UserRegisteredEvent\nUserAccountDeletedEvent"]:::evt
        E_ID -->|"InBox"| C_ID1["🔔 Notification (Welcome Email)"]:::sub
        E_ID -->|"InBox"| C_ID2["🎟️ Economy (Erase Tickets)"]:::sub
        E_ID -->|"InBox"| C_ID3["👤 Profile (Create Initial Profile)"]:::sub
        E_ID -->|"InBox"| C_ID4["📊 Analytics (GDPR Anonymization)"]:::sub
        E_ID -->|"InBox"| C_ID5["📚 User Library (Erase Lists)"]:::sub
    end

    subgraph FLOW_CATALOG ["2️⃣ Content Catalog & Metadata Synchronization Stream"]
        direction LR
        P_CAT["📦 Catalog Service\n(Outbox Publisher)"]:::pub -->|"Publishes"| E_CAT["MediaCreated / Updated / Deleted\nPlatformUpdatedEvent\nMoodUpdatedEvent"]:::evt
        E_CAT -->|"InBox"| C_CAT1["🎲 Shuffle Engine (Redis Cache Sync)"]:::sub
        E_CAT -->|"InBox"| C_CAT2["🔍 Search Service (Elasticsearch Index)"]:::sub
        E_CAT -->|"InBox"| C_CAT3["🔔 Notification (New Media Push)"]:::sub
        E_CAT -->|"InBox"| C_CAT4["📚 User Library (Refresh or Hide Saved Titles)"]:::sub
    end

    subgraph FLOW_SWIPE ["3️⃣ Swipe Arena & Real-Time Action Stream"]
        direction LR
        P_SHUF["🎲 Shuffle Engine\n(Outbox Publisher)"]:::pub -->|"Publishes"| E_SWIPE["ShuffleSwipedEvent\n(Action: Skip / Save / Watched)"]:::evt
        E_SWIPE -->|"InBox"| C_SWP2["📊 Analytics (Swipe Log, planned)"]:::sub
    end

    subgraph FLOW_LIBRARY ["4️⃣ User Library, Watch & Rating Stream"]
        direction LR
        P_LIB["📚 User Library\n(Outbox Publisher)"]:::pub -->|"Publishes"| E_LIB["MediaAddedToWatchlistEvent\nMediaWatchedEvent\nMediaRatedEvent (3-State)"]:::evt
        E_LIB -->|"InBox"| C_LIB0["🎲 Shuffle Engine (Update Affinity Vector)"]:::sub
        E_LIB -->|"InBox"| C_LIB1["🎟️ Tickets (+3 Tickets per 3 Ratings)"]:::sub
        E_LIB -->|"InBox"| C_LIB2["🔍 Search (Trending Roulettes Count)"]:::sub
        E_LIB -->|"InBox"| C_LIB3["📊 Analytics (Watch History & Recs)"]:::sub
    end

    subgraph FLOW_PREMIUM ["5️⃣ Gamification & Premium Subscription Stream"]
        direction LR
        P_GAM["🎟️ Tickets & Gamification\n(Outbox Publisher)"]:::pub -->|"Publishes"| E_GAM["UserSubscribed / Cancelled\nBadgeUnlocked / LevelUp"]:::evt
        E_GAM -->|"InBox"| C_GAM0["🔑 Identity (Promote/Demote Premium Role)"]:::sub
        E_GAM -->|"InBox"| C_GAM1["🎲 Shuffle Engine (Redis Premium Unlock)"]:::sub
        E_GAM -->|"InBox"| C_GAM2["🔔 Notification (Badge & VIP Push)"]:::sub
        E_GAM -->|"InBox"| C_GAM3["👤 Profile (Update Active Title)"]:::sub
        E_GAM -->|"InBox"| C_GAM4["📊 Analytics (IAP Conversion Telemetry)"]:::sub
    end

    subgraph FLOW_PROFILE ["6️⃣ User Preferences Invalidation Stream"]
        direction LR
        P_PROF["👤 Profile Service\n(Outbox Publisher)"]:::pub -->|"Publishes"| E_PROF["ProfileUpdatedEvent\n(Genres / Platforms Changed)"]:::evt
        E_PROF -->|"InBox"| C_PROF1["🎲 Shuffle Engine (Invalidate Cached Pool)"]:::sub
    end
```

### 📋 Event Choreography Routing Matrix

| Stream / Pipeline | Publisher (Outbox) | Published Domain Events | InBox Consumers (Subscribers) | Architectural Function |
| :--- | :--- | :--- | :--- | :--- |
| **1. Identity & Auth** | `Identity Service` | `UserRegisteredEvent`<br>`UserAccountDeletedEvent` | • `Notification Service`<br>• `Tickets & Gamification`<br>• `Profile Service`<br>• `User Library`<br>• `History & Analytics` | Onboarding lifecycle, welcome emails, In-Place guest elevation (`ConvertFromGuest`), and GDPR right-to-be-forgotten cleanup. |
| **2. Catalog & Metadata** | `Catalog Service` | `MediaCreated/Updated/Deleted`<br>`EpisodeCreated/Updated/Deleted`<br>`PlatformUpdatedEvent`<br>`MoodUpdatedEvent` | • `Shuffle Engine`<br>• `User Library`<br>• `Search Service`<br>• `Notification Service` | Instant Redis memory-set synchronization, up-to-date titles in users' lists, standalone episode roulette pools, Elasticsearch index updates with platform/mood facets, and push alerts for favorite genres. |
| **3. Swipe Arena** | `Shuffle Engine` | `ShuffleSwipedEvent` | • `History & Analytics` | Swipe telemetry (the consumer comes with Task 9.1). Tickets are spent over gRPC when a card is shown, not through this event. |
| **4. User Library** | `User Library` | `MediaAddedToWatchlist`<br>`MediaWatchedEvent`<br>`MediaRatedEvent` | • `Tickets & Gamification`<br>• `Search Service`<br>• `History & Analytics` | Awarding +3 tickets on every 3 ratings (at most 9 a day), updating "Trending Roulettes" daily counts, and chronological watch history tracking. |
| **5. Gamification & IAP** | `Tickets & Gamification` | `UserSubscribed/Cancelled`<br>`BadgeUnlockedEvent`<br>`LevelUpEvent` | • `Identity Service`<br>• `Shuffle Engine`<br>• `Notification Service`<br>• `Profile Service`<br>• `History & Analytics` | Dynamic Premium role promotion/demotion in Identity, real-time Redis entitlement caching, celebration badge push notifications, and revenue analytics. |
| **6. Profile & Settings** | `Profile Service` | `ProfileUpdatedEvent` | • `Shuffle Engine` | Immediate invalidation of pre-computed in-memory shuffle pools when user changes platforms or genres. |

---

## 🗄️ Database Architecture & Relational Schema Design

ShuffleSeries enforces a strict **Database-per-Service** architecture on PostgreSQL. Direct cross-database SQL queries are strictly prohibited; inter-service communication occurs asynchronously via **RabbitMQ Event Choreography** or synchronously through authenticated gateway routing.

Comprehensive entity-relationship diagrams, table structures, constraints, partial indexes, and architectural rationale (TPH, Entity Translation Pattern, RTR, Hybrid RBAC+PBAC) are documented in the specification below:

👉 **[Complete Database Design Specification & ER Diagrams (docs/db-design.md)](./docs/db-design.md)**

### 📊 Service Database Overview

| Bounded Context | Database Engine | Primary Patterns & Key Structures | Schema Highlights |
| :--- | :--- | :--- | :--- |
| **`Identity Service`** | PostgreSQL | • Hybrid RBAC + PBAC<br>• Refresh Token Rotation (RTR)<br>• External Social SSO (`UserLogins`)<br>• Transactional Outbox | `Users`, `Roles`, `Permissions`, `UserRoles`, `RolePermissions`, `UserPermissions`, `RefreshTokens`, `UserLogins`, `OutboxMessages` |
| **`Catalog Service`** | PostgreSQL | • Table-per-Hierarchy (TPH) for Media<br>• Entity Translation Pattern (i18n)<br>• Standalone Episode Partial Index<br>• Deep Linking (Web & App Schemes)<br>• Multi-Genre & 9-Mood Taxonomy | `Media` (`Movie`, `Series`), `MediaTranslations`, `Seasons`, `Episodes`, `EpisodeTranslations`, `Platforms`, `MediaPlatforms`, `EpisodePlatforms`, `Genres`, `GenreTranslations`, `MediaGenres`, `Moods`, `MoodTranslations`, `MediaMoods`, `OutboxMessages` |
| **`Shuffle Engine Service`** | Redis + PostgreSQL | • Hybrid Redis Pools (`ZSET`, `HASH`, `SET`)<br>• `Rating >= 7.5` Safety Net Masterpieces Pool<br>• Per-Item 24h Cooldown `ZSET` & Lua Feature Vector<br>• Distributed-Locked Cold-Start gRPC Warming<br>• Centralized PostgreSQL Transactional `InboxMessages` | Redis: `shuffle:media:{id}`, `shuffle:episode:{id}`, `shuffle:pool:*`, `shuffle:safety-net:*`, `cooldown:user:{id}`, `shuffle:user:{id}:affinity`, `shuffle:user:{id}:entitlement`<br>PostgreSQL: `InboxMessages`, `OutboxMessages` |
| **`User Library Service`** | PostgreSQL | • One row per user and title<br>• Local copy of saved titles (`jsonb`), kept fresh by events<br>• Row version against out-of-order updates<br>• Transactional Inbox | `LibraryItems`, `MediaSnapshots`, `InboxMessages`, `OutboxMessages` |
| **`Economy Service`** | PostgreSQL | • One wallet per user, renewed on first use of the day<br>• Idempotency key per shown card<br>• Row version against double spending<br>• Rules as append-only rows with database checks<br>• Transactional Inbox | `TicketWallets`, `TicketSpends`, `RatedMedia`, `TicketRules`, `InboxMessages`, `OutboxMessages` |

---

## 🧩 Solution Structure

```
├── ShuffleSeries.Shared.Core/          # Reusable foundational library for all microservices
│   ├── ShuffleSeries.Shared.Core.Domain/          # BaseEntity, AggregateRoot, Domain Events, Repositories
│   ├── ShuffleSeries.Shared.Core.Exceptions/      # CustomException hierarchy (Business, NotFound, Conflict, etc.)
│   ├── ShuffleSeries.Shared.Core.Application/     # Common DTOs (ApiResponse, PaginationRequest, PaginatedList)
│   ├── ShuffleSeries.Shared.Core.Infrastructure/  # EF Core Interceptors (Outbox messaging, Soft Delete)
│   ├── ShuffleSeries.Shared.Core.Web/             # RFC 9457 GlobalExceptionHandler, ProblemDetails, CORS, OpenAPI
│   ├── ShuffleSeries.Shared.Core.Testing/         # Shared helpers for the integration tests of every service
│   └── ShuffleSeries.Shared.Core.Tests/           # Unit test suite for shared core primitives
├── ShuffleSeries.Catalog/              # Catalog bounded context
│   ├── ShuffleSeries.Catalog.Domain/              # Rich Domain entities, Aggregates, Domain Services
│   ├── ShuffleSeries.Catalog.Application/         # CQRS Commands, Queries, Wolverine Handlers, Validators
│   ├── ShuffleSeries.Catalog.Infrastructure/      # EF Core PostgreSQL persistence, Outbox jobs, Repositories
│   ├── ShuffleSeries.Catalog.Api/                 # Minimal API endpoints, gRPC Services (catalog.proto) & OpenAPI specification
│   ├── ShuffleSeries.Catalog.Tests/               # Unit test suite (Moq, Domain, Validators)
│   └── ShuffleSeries.Catalog.IntegrationTests/    # Real DB integration tests (Testcontainers, Respawn, WebApplicationFactory)
├── ShuffleSeries.Identity/             # Identity & Access Management bounded context
│   ├── ShuffleSeries.Identity.Domain/             # User aggregate, Roles, Permissions, UserLogins, RefreshTokens
│   ├── ShuffleSeries.Identity.Application/        # CQRS Commands, Queries, PasswordHasher, TokenService, Resolvers
│   ├── ShuffleSeries.Identity.Infrastructure/     # EF Core PostgreSQL persistence, JwtTokenService, Outbox processor
│   ├── ShuffleSeries.Identity.Api/                # Minimal API endpoints (/api/auth) & OpenAPI specification
│   ├── ShuffleSeries.Identity.Tests/              # Unit test suite (Domain, Argon2id Hasher, Token Rotation, Resolvers)
│   └── ShuffleSeries.Identity.IntegrationTests/   # Real DB integration tests (Testcontainers PostgreSQL, Respawn)
├── ShuffleSeries.ShuffleEngine/        # Shuffle Engine & Real-Time Recommendation Core bounded context
│   ├── ShuffleSeries.ShuffleEngine.Domain/        # Quality score, card selector, UserFeatureVector, Entitlement & Snapshots
│   ├── ShuffleSeries.ShuffleEngine.Application/   # CQRS CacheSync & Recommendations features, 11 Inbox-guarded event consumers
│   ├── ShuffleSeries.ShuffleEngine.Infrastructure/# Pipelined Redis stores (ZSet/Hash/Set/Lua), Catalog gRPC client & Inbox
│   ├── ShuffleSeries.ShuffleEngine.Api/           # Minimal API card and admin sync endpoints (/api/shuffle) & OpenAPI
│   ├── ShuffleSeries.ShuffleEngine.Tests/         # 1:1 SUT-mirrored unit tests (Domain, Consumers, Warming, gRPC client)
│   └── ShuffleSeries.ShuffleEngine.IntegrationTests/ # Real Testcontainers (PostgreSQL, Redis & RabbitMQ) integration suite
├── ShuffleSeries.UserLibrary/          # Watchlist and watched titles bounded context
│   ├── ShuffleSeries.UserLibrary.Domain/          # LibraryItem aggregate, MediaSnapshot (local copy of a saved title)
│   ├── ShuffleSeries.UserLibrary.Application/     # Save, remove and list features, 5 Inbox-guarded event consumers
│   ├── ShuffleSeries.UserLibrary.Infrastructure/  # EF Core PostgreSQL persistence, Catalog gRPC client
│   ├── ShuffleSeries.UserLibrary.Api/             # Minimal API endpoints (/api/library) & OpenAPI specification
│   ├── ShuffleSeries.UserLibrary.Tests/           # Unit tests (Domain, Handlers, gRPC client, outage timing)
│   └── ShuffleSeries.UserLibrary.IntegrationTests/ # Real Testcontainers (PostgreSQL & RabbitMQ) integration suite
├── ShuffleSeries.Economy/              # Ticket economy bounded context
│   ├── ShuffleSeries.Economy.Domain/          # TicketWallet aggregate, TicketRules
│   ├── ShuffleSeries.Economy.Application/     # Balance, spend and rules features, 2 Inbox-guarded event consumers
│   ├── ShuffleSeries.Economy.Infrastructure/  # EF Core PostgreSQL persistence, in-memory rules cache
│   ├── ShuffleSeries.Economy.Api/             # Minimal API endpoints (/api/tickets) & internal TicketGrpc service
│   ├── ShuffleSeries.Economy.Tests/           # Unit tests (wallet rules, validators)
│   └── ShuffleSeries.Economy.IntegrationTests/ # Real Testcontainers (PostgreSQL & RabbitMQ), gRPC and race tests
├── ShuffleSeries.ArchitectureTests/    # Centralized Architecture Dependency Tests (NetArchTest.Rules)
├── ShuffleSeries.ApiGateway/           # YARP-based intelligent API Gateway
│   ├── ShuffleSeries.ApiGateway.Api/              # Reverse proxy, Rate Limiting, Centralized Swagger aggregation
│   └── ShuffleSeries.ApiGateway.IntegrationTests/ # Gateway HTTP pipeline & routing integration tests
└── docs/                               # Architectural documentation, roadmaps, and task guides
    ├── db-design.md                    # Database design, ER diagrams & relational schemas (PostgreSQL)
    ├── prd.md                          # Product Requirements Document (PRD) & business specifications
    ├── roadmap.md                      # Milestone & task tracking
    ├── lessons.md                      # Knowledge base of architectural decisions & lessons learned
    └── tasks/                          # Educational documentation for each milestone task
```

---

## 🛠️ Technology Stack

| Category | Technology |
| :--- | :--- |
| **Framework & Language** | .NET 10, C# 14 |
| **Architecture** | Onion Architecture, Domain-Driven Design (DDD), CQRS (Wolverine POCO) |
| **API & Networking** | Minimal APIs, YARP API Gateway, gRPC |
| **Messaging & CQRS Bus** | Wolverine (WolverineFx, Native AOT Source Generators, MIT License) |
| **API Documentation** | OpenAPI v3 (Microsoft.AspNetCore.OpenApi), Swagger UI, Scalar API Reference |
| **Event Streaming** | RabbitMQ (WolverineFx.RabbitMQ, Outbox & InBox patterns for guaranteed delivery) |
| **Databases & Stores** | PostgreSQL, MongoDB, Redis, Elasticsearch |
| **Secret Management** | HashiCorp Vault (KV-v2 engine, automated seeding) |
| **Resilience** | Microsoft.Extensions.Http.Resilience (Hedging, Retry, Circuit Breaker, Timeout, RateLimiter) |
| **Observability** | OpenTelemetry, Serilog, Prometheus, Jaeger |
| **Testing Architecture** | xUnit, AwesomeAssertions, Moq, NetArchTest.Rules, Testcontainers (PostgreSQL, Redis, RabbitMQ), WebApplicationFactory, Respawn, Coverlet |
| **CI/CD & Quality** | GitHub Actions, SonarQube / SonarCloud, Docker Buildx |

---

## 🧱 Shared.Core Building Blocks

`ShuffleSeries.Shared.Core` provides enterprise-grade abstractions across every microservice:

### 1. Domain Primitives (`ShuffleSeries.Shared.Core.Domain`)
- **`BaseEntity<TId>` & `BaseEntity`**: Identity-based equality, operator overloads (`==`, `!=`), audit fields, and built-in `ISoftDeletable` and `IHardDeletable` implementations.
- **`ISoftDeletable`**: Domain contract defining `IsDeleted`, `DeletedAtUtc`, `DeletedBy`, and domain-driven soft delete operations.
- **`IHardDeletable`**: Dedicated interface for explicit physical hard-delete intent (`IsHardDeleteRequested`, `HardDelete()`).
- **`AggregateRoot<TId>` & `AggregateRoot`**: Generic DDD Aggregate Root base class supporting any primary key type (`Guid`, `string`), encapsulating domain event publishing (`RaiseDomainEvent`, `ClearDomainEvents`).
- **`IAggregateRoot`**: Universal interface abstracting domain event collection for outbox interceptors across diverse storage backends.
- **`IDomainEvent`**: Core event contract for cross-boundary event propagation.

### 2. Standardized Exceptions (`ShuffleSeries.Shared.Core.Exceptions`)
- **`CustomException`**: Abstract base exception carrying `HttpStatusCode`, machine-readable `Code`, and human-readable `Title`.
- **`BadRequestException`**: HTTP 400 for client contract mismatches, malformed IDs, or parameter violations.
- **`BusinessException`**: HTTP 422 for domain rule violations.
- **`NotFoundException`**: HTTP 404 for missing resources, with `(entityName, key)` formatting.
- **`ConflictException`**: HTTP 409 for duplicate key / conflicting states.
- **`Validation (RFC 7807)`**: Native `FluentValidation.ValidationException` intercepted directly by `GlobalExceptionHandler` with zero redundant wrapping (Ponytail YAGNI).
- **`UnauthorizedException` & `ForbiddenException`**: HTTP 401 and HTTP 403 access control exceptions.
- **`InternalServerException`**: HTTP 500 for internal server failures.

### 3. Production-Ready ProblemDetails (`ShuffleSeries.Shared.Core.Web`)
- **`GlobalExceptionHandler`**: ASP.NET Core `IExceptionHandler` implementation adhering to RFC 7807 and RFC 9457 with `Response.HasStarted` resilience.
- **Observability**: Automatically enriches error responses with `traceId` (`Activity.Current?.Id ?? HttpContext.TraceIdentifier`).
- **Security by Design (OWASP API8)**: Masks sensitive internal stack traces in non-development environments while maintaining detailed structured logging.

### 4. Centralized CORS Management (`ShuffleSeries.Shared.Core.Web`)
- **`AddSharedCors` & `UseSharedCors`**: Extension methods enabling environment-aware CORS. Enforces strict `Cors:AllowedOrigins` and credentials when configured; adheres to **Fail-Closed** security by default (blocking cross-origin requests if no valid origins are configured or if `"*"` is specified, in strict compliance with OWASP A05 and SonarQube S5122).

### 5. Common DTOs (`ShuffleSeries.Shared.Core.Application`)
- **`PaginatedList<T>`**: Immutable, paginated result set with seamless `System.Text.Json` deserialization (`[JsonConstructor]`).
- **`PaginationRequest`**: Centralized single source of truth for pagination; clamps bounds (1 to 100) and calculates SQL `Skip` (OFFSET) and `Take` (LIMIT) automatically.
- **`ApiResponse<T>` & `ApiResponse`**: Standardized response envelope model.

### 6. Infrastructure, Soft Delete, Hard Delete & Pagination (`ShuffleSeries.Shared.Core.Infrastructure`)
- **`QueryablePaginationExtensions`**: EF Core extensions (`ApplyPagination`, `ToPaginatedListAsync`) that apply safe pagination directly to `IQueryable` without manual offset math.
- **`SoftDeleteInterceptor`**: EF Core `SaveChangesInterceptor` that intercepts entity deletions (`EntityState.Deleted`) and transforms them into soft-deleted state updates (`EntityState.Modified`) with UTC timestamps.
- **`HardDeleteScope`**: Ambient `AsyncLocal<bool>` scope (`using (HardDeleteScope.Begin())`) allowing explicit physical deletions (e.g. GDPR, Apple Account Deletion, Retention Purges) by bypassing the soft-delete interceptor cleanly.
- **Domain `HardDelete()`**: Entity-level intent marker (`entity.HardDelete()`) that instructs the interceptor to permit physical deletion of that specific entity instance.
- **`ModelBuilderExtensions`**: Dynamically registers Global Query Filters (`e => !e.IsDeleted`) across all `ISoftDeletable` entities via Expression Trees (supporting `.IgnoreQueryFilters()`).
- **`InsertOutboxMessagesInterceptor`**: Collects and serializes uncommitted aggregate domain events into the transactional `OutboxMessages` table atomically.

### 7. Secret Management & Vault Configuration Provider (`ShuffleSeries.Shared.Core.Infrastructure`)
- **`VaultConfigurationProvider`**: Native, `HttpClient`-based .NET `ConfigurationProvider` that securely pulls secrets from HashiCorp Vault KV-v2 (`/v1/{mount}/data/{path}`) during bootstrap.
- **Hierarchical Path Support**: Transparently reads and merges shared infrastructure secrets (`shuffleseries/shared`) with microservice-specific secrets (`shuffleseries/{serviceName}`).
- **Key Normalization & Nested JSON**: Automatically normalizes double underscores (`__`) and nested JSON structures into standard .NET `Section:Key` configuration paths.
- **Secret-Free `appsettings.json`**: Removes all plaintext passwords and connection strings from source control in strict adherence to OWASP API8.

### 8. OpenAPI, Swagger & Scalar Documentation (`ShuffleSeries.Shared.Core.Web`)
- **`AddSharedSwagger` & `UseSharedSwagger`**: Single-line extension methods configuring native .NET 10 OpenAPI document generation, classic Swagger UI, and modern Scalar documentation.
- **`OpenApiSecurityDocumentTransformer`**: Automatically instruments OpenAPI documents with JWT Bearer security schemes (`Bearer {token}`) for seamless interactive authentication.
- **Dual UI Support**: Simultaneously exposes `/swagger` (classic Swagger UI) and `/scalar/v1` (modern high-performance Scalar API Reference) backed by the same `/openapi/v1.json` specification.

### 9. Core Observability, Serilog Sinks & PII Masking (`ShuffleSeries.Shared.Core.Web` & `Application`)
- **Distributed Correlation ID Tracking**: `CorrelationIdMiddleware` and `ICorrelationIdContext` intercept incoming `X-Correlation-ID` headers (or generate new unique trace IDs), echoing them back on responses and injecting them into Serilog `LogContext` and W3C `Activity` tags. `CorrelationIdDelegatingHandler` automatically propagates correlation headers across downstream HTTP calls.
- **Extensible Serilog Sinks Architecture**: Pluggable `ILogSinkConfigurator` strategy pattern supporting Console (JSON & Text), Rolling File, and PostgreSQL sinks via `appsettings.json`, ready to accept future sinks (Seq, Loki, Elastic) with zero core modifications.
- **OWASP API8 PII Sensitive Data Masking**: `ISensitiveDataMasker` and `[MaskSensitiveData]` attribute recursively traverse complex object hierarchies via `JsonNode`, replacing passwords, JWT tokens, API keys, CVV, and SSN with `***MASKED***`, backed by a thread-safe reflection cache.
- **No Command Contents in Failure Logs**: Wolverine logs a failed command with its `ToString()`, which prints every field of a record. The shared Serilog pipeline keeps only the command name, and validation exceptions no longer carry the command text. A test runs the real pipeline and scans every log event for secrets.
- **Wolverine Compile-Time Pipeline & Observability**: Native compile-time source-generated middleware (`opts.UseFluentValidation()`, `LoggingMiddleware`, `PerformanceMiddleware`) with automatic RFC 7807 ProblemDetails mapping, recursive PII masking (`***MASKED***`), and 500ms slow-request thresholds. Clean Architecture separation is enforced via `Add{Service}ApplicationMessaging` (handlers, middleware, validation) and `Add{Service}MessagingTransport` (RabbitMQ transport). Observability and correlation IDs propagate seamlessly through Wolverine `IMessageBus` and Serilog.
- **Pre-Generated Wolverine Handlers (Static Codegen)**: In Production and inside the container image, services load the handler code committed under `*.Api/Internal/Generated` instead of compiling it with Roslyn at runtime. Memory after a full E2E run dropped from ~300-350 MB to ~120-180 MB per service, and the image no longer ships the runtime compiler. Run `scripts/wolverine-codegen.sh` after changing handlers, messages, middleware or their DI registrations; CI rejects stale code with `--check`.
- **Standardized Health Checks**: Exposes `/health/live` (Liveness probe for process health) and `/health/ready` (Readiness probe with JSON component status breakdown for PostgreSQL, Redis, and queues).
- **Idempotency & Inbox Foundation**: `IIntegrationEvent` contract and `InboxMessage` entity in `Shared.Core.Domain` providing the bedrock for duplicate-free distributed event consumption.

### 10. Identity & Access Management (`ShuffleSeries.Identity`)
- **Hybrid RBAC + PBAC Architecture**: Enterprise authorization where standard roles (`Guest`, `Standard`, `Premium`, `Admin`) bundle granular permissions, while `UserPermission` enables user-specific exception overrides (grant or revoke). Dynamic permission resolution bakes effective permissions into JWT claims (`permissions: ["catalog:read"]`), enabling zero-database-lookup authorization checks at the API Gateway level.
- **OWASP API4 Refresh Token Rotation (RTR) & Reuse Detection**: Single-use, cryptographically secure refresh tokens stored as SHA-256 hashes. Presentation of an already used token triggers automated **Token Family Invalidation**, terminating all active user sessions immediately. A token whose session was already ended by a sign-out or a password change is only refused, so a forgotten device cannot sign the user out elsewhere. Each refresh token also stores the user's `SecurityStamp` from the moment it was issued, so a login that was still running during a password change cannot keep a working session.
- **Lost Response Tolerance for Token Refresh**: Mobile networks can drop a `/refresh` response. Each new refresh token is derived from the old one (HKDF + HMAC-SHA512), so a client that retries within 30 seconds gets the same new token again. This works only while the new token is still unused; a later replay is treated as theft. Set `JWT_REFRESH_TOKEN_REUSE_GRACE_SECONDS` (0-60) to change or disable the window.
- **Dedicated External SSO Linking (`UserLogins`)**: Supports Apple & Google SSO without polluting core user profiles. Seamlessly manages external provider identities (`Provider`, `ProviderKey`) with zero plaintext credential storage, strictly complying with YAGNI and OWASP API8.
- **Dedicated `IAuthResponseService`**: Centralizes JWT access token generation, cryptographically secure refresh token creation, role/permission resolution, and standard/guest token lifetime rules across all 6 sign-in commands (`Register`, `Login`, `SocialLogin`, `ConvertGuest`, `ConvertGuestSocial`, `CreateGuestSession`), adhering strictly to DRY and single-responsibility principles.
- **Frictionless Guest Sessions & In-Place Elevation (`ConvertFromGuest`)**: Instant anonymous session creation (`POST /api/auth/guest`) issuing a guest JWT and initial tickets; seamless conversion to a registered account with email and password (`POST /api/auth/convert-guest`) or with Apple/Google (`POST /api/auth/convert-guest/social`), preserving the exact `UserId` in-place, eliminating distributed data migrations across downstream microservices and raising `UserRegisteredDomainEvent`.
- **GDPR & KVKK Compliance on Account Deletion (`DELETE /api/auth/account`)**: Immediately scrubs external SSO identities (`UserLogin.Anonymize()` clearing `ProviderKey` and `ProviderEmail`) and bulk-zeroes historical IP addresses on refresh tokens (`CreatedByIp = "0.0.0.0"`) via EF Core `ExecuteUpdateAsync()` without loading entities into memory.
- **🔑 Password Management & Timing Attack Defense**: Passwords are hashed with Argon2id (19 MiB, 2 passes, the first choice of OWASP) through `NSec.Cryptography` (libsodium) and stored in the standard PHC format, so the cost travels with each hash. A hash with a different cost is replaced at the next successful sign-in without ending any session. An unknown email runs the same hash as a wrong password, so it is not answered noticeably faster. Changing the password (`POST /api/auth/change-password`) revokes active tokens and updates the Redis blacklist.
- **Pre-Account Takeover Defense**: Strict `email_verified == "true"` validation on all incoming external social ID tokens (Google, Apple).
- **Periodic Background Token Purge**: Efficient 30-day retention cleanup of expired/revoked refresh tokens via Quartz `PurgeExpiredRefreshTokensJob` utilizing EF Core `ExecuteDeleteAsync()` for zero-heap-allocation bulk deletion.
- **Abandoned Guest Purge**: `PurgeAbandonedGuestAccountsJob` runs every hour and deletes up to 500 guests that had no session for 60 days. Each deletion and its `UserAccountDeletedEvent` outbox record are saved in one transaction, so other services can remove their data too.

### 11. High-Performance Redis Token Blacklist & Edge Enforcement (`Shared.Core` & `ApiGateway`)
- **Two-Tier Revocation Strategy (OWASP API4)**:
  - **Single Token Revocation (`blacklist:token:{jti}`)**: Clean logouts (`POST /api/auth/revoke`) write the token's unique ID (`jti`) to Redis with TTL equal to the token's remaining lifetime (`exp - now`). Expired keys are automatically purged by Redis with zero memory leaks.
  - **Bulk User Revocation (`blacklist:user:{userId}`)**: Account deletion (`DELETE /api/auth/account`) and token reuse attacks store the current Unix timestamp in Redis. Any token presented with `iat <= user.revokedAt` is immediately rejected, invalidating all devices in a single O(1) Redis write.
  - **Atomic Multi-Key Evaluation (`MGET`) & Millisecond Accuracy (`iat_ms`)**: Token and session revocation checks are executed concurrently via a single roundtrip Redis `MGET` (`StringGetAsync([tokenKey, userKey])`). Tokens embed high-precision `iat_ms` timestamps to eliminate same-second revocation race conditions.
- **Zero Clock Skew Enforcement**: Eliminates the default 5-minute ASP.NET Core tolerance (`ClockSkew = TimeSpan.Zero`), preventing revoked or expired tokens from being honored past their exact expiration.
- **Fail-Open Read / Fail-Closed Write Strategy**: Redis blacklist read outages fail-open with diagnostic warning alerts (`_logger.LogWarning`) to prevent catastrophic cascading outages on edge ingress traffic, preserving 99.99% availability. In contrast, revocation writes (`POST /api/auth/revoke`, password changes, deletions) fail-closed by re-throwing on Redis exceptions to guarantee untrusted revoked sessions are never silently acknowledged.
- **Perimeter Defense at API Gateway Edge**: Token validation hook (`JwtBearerEvents.OnTokenValidated`) inspects the Redis blacklist directly at the gateway, returning RFC 7807 `401 Unauthorized` (`AUTH_TOKEN_REVOKED`) before malicious or stale requests can consume downstream microservice CPU, memory, or database connections.
- **Strict IP Partitioning for Brute-Force Rate Limiting (`RateLimitingExtensions`)**: Sign-in, sign-up, guest and password-change requests are counted by client IP, not by user, so collecting guest tokens does not raise the limit. One IP can send 20 at once (40 at most after a quiet period), then 5 per second, because many phones share one mobile operator address. An IPv6 `/64` block counts as one client. Token refresh, sign-out, `/me` and account deletion use only the general limit, and a `429` tells the client when to retry (`Retry-After`).
- **🎴 Card Draw Limit (`CardDrawLimiter`)**: Drawing cards is free, so the Gateway allows each user 30 card requests at once, then one every 2 seconds. This keeps a bot from copying the catalog. New endpoints under `/api/shuffle` are limited by default; only `swipe-action` and the admin endpoints are not. The count lives in the memory of each Gateway instance.
- **🔐 Per-Account Login Lockout (`ILoginAttemptLimiter`)**: IP limits alone do not stop an attacker who rotates IP addresses. Identity also counts failed logins per account in Redis (10 failures in 15 minutes) and then answers `429 LOGIN_ATTEMPTS_EXCEEDED`, for existing and unknown accounts alike, so the lock never reveals whether an account exists.
- **🧱 Password Hashing Bulkhead (`PasswordHashingLimiter`)**: Per-IP limits do not stop an attack from many addresses. The four endpoints that hash a password share one limit: as many at a time as there are CPUs, 50 waiting, the rest get `429 RATE_LIMIT_EXCEEDED`. Token refresh, guest and social sign-in keep working during such an attack, and memory use stays bounded.
- **🛡️ Explicit Proxy Trust (`ForwardedHeaders:KnownNetworks`)**: `X-Forwarded-For` is accepted from loopback only by default. Real proxy or ingress networks must be listed in configuration, so a client inside a private network cannot fake its IP to bypass rate limits.

### 12. Transactional Outbox & Identity Event Choreography (`Shared.Core.Domain.Events` & `Identity.Infrastructure`)
- **Dual-Write Prevention & Transactional Outbox**: All entity state mutations and event dispatches are committed within a single PostgreSQL ACID transaction via `InsertOutboxMessagesInterceptor`. A resilient Quartz background job (`ProcessOutboxMessagesJob`) powered by `OutboxBatchProcessor` polls and publishes integration events to RabbitMQ.
- **Broker-Confirmed Publishing (`UseSharedRabbitMq` & `PublishConfirmedAsync`)**: An outbox row counts as processed only after RabbitMQ has confirmed the message. Messages are persistent, so they also survive a RabbitMQ restart. While RabbitMQ is down, rows wait and keep their retries.
- **Multi-Replica Non-Blocking Queueing (`FOR UPDATE SKIP LOCKED`)**: Multi-pod worker deployments select pending outbox messages without deadlock or message duplication using relational `FOR UPDATE SKIP LOCKED` query batching. Each run continues until nothing is pending, so a busy hour leaves no backlog.
- **Automatic 7-Day Outbox Retention Purge**: Background outbox batch processors automatically purge successfully processed outbox records older than 7 days (1 day for swipes, which write one row each) using high-performance EF Core `ExecuteDeleteAsync()` bulk deletions.
- **Anti-Corruption Layer (ACL) Domain-to-Integration Translation**: Identity domain events (`UserRegisteredDomainEvent`, `UserAccountDeletedDomainEvent`) remain strictly private to the Identity Bounded Context and are translated into standardized public integration event contracts (`UserRegisteredEvent`, `UserAccountDeletedEvent`) in `ShuffleSeries.Shared.Core.Domain.Events`.
- **1-to-1 Outbox to InBox Idempotency Mapping**: The integration event's `Id` directly mirrors `outboxMessage.Id`, providing downstream consumers (`Notification`, `Economy`, `Profile`, `UserLibrary`, `History`) with deterministic deduplication keys against network duplicates.
- **Poison Message Quarantine**: Configured with `MaxRetries = 3` and automated failure tracking to prevent corrupted payloads from halting background processing queues.

### 13. Content Catalog, Multi-Language & Anthology Modeling (`ShuffleSeries.Catalog`)
- **Extensible Entity Translation Pattern**: Eliminates hardcoded language columns (`TitleTr`, `TitleEn`) by modeling dedicated `MediaTranslation`, `MoodTranslation`, `GenreTranslation`, and `EpisodeTranslation` entities indexed on composite unique keys `(EntityId, LanguageCode)`. Enables dynamic support for 50+ languages without database migrations or schema alterations.
- **TPH (Table-per-Hierarchy) Media Modeling**: Concrete `Movie` and `Series` entities inheriting from the abstract `Media` Aggregate Root, featuring OLED-optimized vertical Hero posters, 16:9 backdrops, source-independent ratings, and directors/runtimes.
- **Anthology Modeling & Episode Roulette**: Rich `Series` -> `Season` -> `Episode` hierarchy supporting `SeriesType` (`Standard`, `EpisodicAnthology`, `SeasonalAnthology`). Standalone episodes (~45 min independent stories from series like *Black Mirror* or *Love, Death & Robots*) are marked with `IsStandalone = true`.
- **Sub-Millisecond Filtered Partial Index**: PostgreSQL partial index `HasFilter("\"IsStandalone\" = true AND \"IsDeleted\" = false")` reduces index footprint by over 90% and provides microsecond-level query speed for the Shuffle Engine.
- **Streaming Platforms & Deep Linking**: First-class `Platform` entity with active/inactive SVG logos, base web URLs, and deep link mobile URI schemes (`netflix://`, `primevideo://`).
- **Brand Colors & Mood Artwork**: Platforms carry one brand color for every country, and moods an optional image, so clients can draw onboarding from server data.
- **Self-Served Artwork**: Catalog serves its own small images under `/assets`, public and cached for a year, so no storage account is needed.
- **Country Availability**: A platform is one global brand with a list of countries, and a title is linked to a platform once per country (`TR`, `US`, `GB`, `DE` at launch). Serving a new country is a data change, not a code change.
- **Standardized Multi-Genre Taxonomy**: Dedicated `Genre` and `MediaGenre` entities covering all standard TMDB genres with multi-language naming for search indexing and recommendation affinity scoring.
- **PRD 9 Vibe-Centric Moods (3x3 Grid)**: Ambient colors, vector icons, and multi-language descriptors for all 9 launch moods covering 100% of entertainment tastes (`kafa-dagitmalik`, `icini-isitanlar`, `beyin-yakanlar`, `zeka-oyunlari`, `gaza-getirenler`, `gerim-gerim-gerenler`, `dunyadan-uzaklas`, `gozyasi-garantili`, `ufkunu-genislet`).
- **Cartesian Explosion Prevention (`AsSplitQuery`)**: All repository queries loading multi-level child collections strictly utilize split queries to guarantee linear database I/O and minimal memory allocations.
- **Idempotent Automated Database Seeder**: Seamlessly initializes 9 launch moods, standard genres, top streaming platforms, and sample media (*Inception*, *Black Mirror*) across startup and integration test lifecycles.
- **TMDb & IMDb External Identifier Deduplication**: Media entities enforce external identifiers (`TmdbId` > 0 and `ImdbId` regex `^tt\d{7,10}$`). `TmdbId` is governed by a composite partial unique index `(MediaType, TmdbId) WHERE "IsDeleted" = false` allowing identical IDs across movies and series (as TMDB maintains independent ID sequences for movies vs TV shows), while eliminating artificial Title uniqueness constraints to seamlessly support independent works and remakes sharing identical names.

### 14. Catalog CQRS, Minimal APIs & Content Negotiation (`ShuffleSeries.Catalog`)
- **End-to-End CQRS Architecture (Wolverine POCO & FluentValidation)**: Fully segregated Read and Write models for Movies, Series, Episodes, Platforms, Moods, Genres, Media Associations, and CMS Admin Backoffice.
- **Lightweight Minimal API Endpoints (`/api/catalog/...`)**:
  - `POST / PUT / DELETE /api/catalog/movies`: Rich multi-language movie management with inline taxonomy associations.
  - `POST / PUT / DELETE /api/catalog/series`: Series management with full symmetry supporting optional inline platform, mood, and genre associations.
  - `POST / PUT / DELETE /api/catalog/episodes`: Standalone and seasonal episode management.
  - `POST / PUT / DELETE /api/catalog/platforms`, `/moods` & `/genres`: Streaming platforms, vibe moods, and genre taxonomy with HATEOAS `Location` header (`Results.CreatedAtRoute`).
  - `POST / DELETE /api/catalog/moods/{id}/translations` & `/genres/{id}/translations`: Symmetric granular multi-language taxonomy translation management.
  - `POST / PUT / DELETE /api/catalog/media/{id}/...`: Association and translation management.
  - `GET /api/catalog/platforms?country=TR`, `/moods` & `/genres`: Read-through cached taxonomy lists. `GET /api/catalog/countries` lists the served countries.
  - `country` is required wherever platforms are returned (platforms, details, cards and library lists). It never comes from the language.
  - `GET /api/catalog/platforms/{id}`, `/moods/{id}` & `/genres/{id}`: Detailed taxonomy lookups backed by zero-tracking queries (`GetByIdForDetailAsync`).
  - `GET /api/catalog/movies/{id}` & `/series/{id}`: Localized media detail pages with content negotiation (`SeriesDetailResponse`).
  - `GET /api/catalog/episodes/{id}`: Standalone episode detail page for Episode Roulette.
  - `GET /api/catalog/admin/media`: Paginated, filtered, culture-safe searchable CMS backoffice list.
- **Distributed Redis Caching Architecture (`ICatalogCacheService` & `RedisCatalogCacheService`)**: Eliminates multi-replica cache inconsistencies (stale reads) across horizontal scaling by serving platforms, moods, and genres via centralized `StackExchange.Redis` with sub-millisecond ping latency (~0.3ms). Features zero-copy direct UTF-8 byte deserialization (`SerializeToUtf8Bytes` and `(byte[])` reads) eliminating intermediate string allocations, per-key `SemaphoreSlim` double-checked locking against Cache Stampede (thundering herd), random TTL Jitter (+0..180s) against Cache Avalanche, and fail-open resilience to preserve 99.99% database fallback availability. Synchronous blocking operations and in-memory caching layers were removed to eliminate memory pressure and thread pool starvation. Automated asynchronous cache invalidation (`RemoveAsync`) is triggered on every taxonomy create, update, or delete mutation.
- **Language Content Negotiation (`ILanguageContext`)**: Resolves client language requests with zero 404s via a 5-step fallback hierarchy: `?lang=` -> `Accept-Language` header -> `tr` -> `en` -> first available translation.
- **High-Performance Internal gRPC Sync (`CatalogGrpcService` & `catalog.proto`)**: Dedicated HTTP/2 cleartext (`h2c`, port `8081` / host `5012`) gRPC endpoint for Shuffle Engine Cold Start / Cache Warming (`GetBulkMediaForShuffle`), Episode Roulette (`GetStandaloneEpisodesForRoulette`), and single-item sync (`GetMediaById`). Carries complete multi-language dictionaries (`map<string, LocalizedMediaPayload>`), platform deep links, and taxonomy IDs through Wolverine `IMessageBus` with zero N+1 queries, ghost-episode soft-delete filtering, bounded pagination, and Edge Isolation (blocked on YARP Gateway).
- **Culture-Safe PostgreSQL Search (`EF.Functions.ILike`)**: Employs native database-level case-insensitive matching to permanently eliminate Turkish culture casing anomalies (`İ/ı/i/I`).
- **Episode Domain Events & Outbox Integration (Symmetric Coarse-Grained Model)**: Integrated `Episode` with the Transactional Outbox pattern via the `IHaveDomainEvents` interface without forcing it into an unnatural aggregate root. Maintained architectural symmetry with `Media`, `Platform`, `Mood`, and `Genre` using coarse-grained lifecycle events (`EpisodeCreatedDomainEvent`, `EpisodeUpdatedDomainEvent`, `EpisodeDeletedDomainEvent`). Implemented the `RaiseUpdatedEvent` deduplication guard to eliminate outbox message stampedes across multi-field mutations within a single unit of work.
- **Security by Design, Granular PBAC & Vault SSOT**: Every endpoint—including client reads—is strictly enforced via JWT Bearer authentication and fine-grained resource policies (`CanReadCatalogMovies`, `CanCreateCatalogMovies`, `CanReadCatalogSeries`, `CanReadCatalogEpisodes`, `CanManageCatalogAssociations`, etc., and `CanReadAdminMedia` for CMS). In strict compliance with OWASP API8, zero hardcoded secrets exist in `appsettings.json`; all JWT signing keys (`Jwt:Secret`, `Jwt:Issuer`, `Jwt:Audience`) are dynamically pulled at bootstrap from HashiCorp Vault (`shuffleseries/shared`) matching the Identity Service pattern.
- **Performance Guard & High-Concurrency Hardening**:
  - **Cache Stampede (Thundering Herd) Defense**: `RedisCatalogCacheService` enforces per-key `SemaphoreSlim` double-checked locking, guaranteeing lock-free $O(1)$ reads on cache hits and single-flight execution on cache misses.
  - **Cache Avalanche Prevention**: Dynamic $+ \text{Random}(0, 180\text{s})$ TTL jitter applied across all cached taxonomy keys.
  - **Over-Fetching Elimination & Focused Aggregate Loading**: Avoids loading full aggregate deep graphs; `CreateEpisode` uses lightweight `GetByIdWithSeasonsAsync`, and media associations load focused collections (`GetByIdWithPlatforms/Moods/Genres/Translations`).
  - **ChangeTracker Snapshot Isolation (`GetByIdForDetailAsync`)**: Read-only detail queries strictly encapsulate EF Core `.AsNoTracking()` within infrastructure repository implementations without leaking ORM flags into domain contracts, eliminating ChangeTracker overhead.
  - **Optimized Partial Outbox Indexing**: Composite filtered index `(OccurredOnUtc) WHERE "ProcessedOnUtc" IS NULL AND "RetryCount" < 3` (`IX_OutboxMessages_Pending`) guarantees index-only scans for background outbox message dispatchers.
  - **Wolverine & RabbitMQ Dual-Track Health & Boundary Isolation**: Outbound message routing strictly enforces `IIntegrationEvent` contracts, preventing internal domain event leakage across service boundaries, while `/health/ready` verifies both the external RabbitMQ AMQP broker and the internal Wolverine runtime engine.

---

### 15. Shuffle Engine Real-Time Synchronization & Redis In-Memory Core (`ShuffleSeries.ShuffleEngine`)
- **Hybrid Redis Data Topology (`ZSET` + `HASH` + `SET`)**: Eliminates relational `JOIN` bottlenecks by storing localized media and standalone episode cards in UTF-8 `HASH` keys (`shuffle:media:{id}`, `shuffle:episode:{id}`), ranking candidate pools in `BaseQualityScore`-ordered `ZSET`s (`shuffle:pool:{movies|series|episodes}`), and keeping one `SET` of standalone episodes per series (`shuffle:idx:series:{id}:episodes`) so deleting a series also removes its episodes. Platform, mood and genre filters run on the in-process candidate index (section 16), so Redis holds no sets for them. Two-pass `IBatch` pipelining syncs 100 items in just two TCP roundtrips with zero UTF-16 string allocations.
- **Safety Net Masterpieces Pool (`Rating >= 7.5`)**: Dedicated `shuffle:safety-net:{movies|series|episodes}` sorted sets ensure cold-start guest and newly registered users never encounter low-quality recommendations on their initial spins.
- **Per-Item 24h Cooldown `ZSET` & Lua Feature Vectors**: User skips (`cooldown:user:{userId}`) use Unix expiration timestamps as `ZSET` scores so each skipped card expires at its exact 24th hour without extending older entries. Behavioral 3-state ratings (`MediaRatedEvent`: `+30%`, `+10%`, `-50%`) and onboarding mood boosts (`+15%`) update `shuffle:user:{userId}:affinity` atomically via Redis Lua scripts with `[-0.80, +1.50]` clamping.
- **Centralized PostgreSQL Transactional Inbox (`InboxProcessor`)**: Shared claim, run and seal guard (`ON CONFLICT ("Id") DO NOTHING`) in `Shared.Core.Infrastructure` guarantees every RabbitMQ event (`MediaCreated/Updated/Deleted`, `EpisodeCreated/Updated/Deleted`, `CatalogTaxonomyChanged`, `UserSubscribed/Cancelled`, `MediaRated`, `UserAccountDeleted`) takes effect once across multi-pod deployments. An event whose pod died halfway goes back to the queue and runs again after two minutes. The guard is paired with `occurredAtTicks` out-of-order protection and 7-day `ExecuteDeleteAsync()` retention cleanup.
- **Distributed-Locked Cold-Start Cache Warming (`CatalogGrpc` HTTP/2 `h2c`)**: On cold start or periodic Quartz health checks (`EnsureShuffleCacheWarmJob`), `ShuffleCacheWarmingService` acquires a local `SemaphoreSlim` + Redis `SET NX PX` lease (owner-verified Lua release) and streams paginated media and standalone episodes (`PageSize = 100`) over resilient HTTP/2 gRPC (`AddStandardResilienceHandler`) using staggered TTLs (`WarmMarker = 12h` vs `Pools = 24h` + random jitter).

---

### 16. 🎲 Recommendation Engine & Card Endpoints (`ShuffleSeries.ShuffleEngine`)
Six read-only endpoints deal 1 to 5 cards per request: `movies`, `series`, `episodes/roulette`, `series/{seriesId}/episodes`, `similar/{mediaId}` and `vip-weekend` (Premium). Drawing cards is free and writes nothing, so mobile clients can prefetch safely. Two OpenTelemetry counters, `shuffle.cards.drawn` and `shuffle.cards.shown`, show whether clients report the cards they use.

```mermaid
flowchart LR
    A["📱 Request"] --> B["In-process candidate index\n(60 s)"]
    A --> C["Redis: cooldown\n& taste vector"]
    A --> L["📚 User Library (gRPC):\nsaved titles"]
    B --> D["1. Hard filters"]
    C --> D
    L --> D
    D --> E["2. Score x taste"]
    E --> F["3. Softmax draw\n75% main pool, 25% hidden gems"]
    F --> G["Redis: content of\nthe drawn cards"]
```

- **Softmax Draw Without Repeats (Gumbel top-k)**: Good titles come up far more often than weak ones, but the wheel stays surprising. One pass over the pool, no allocation per candidate.
- **Hidden Gems**: One card in four comes from well-rated titles with fewer than 50,000 votes.
- **Fair Scoring**: Ratings are weighted by vote count, and a sitcom with hundreds of episodes gets the same share of the episode wheel as a short anthology.
- **Cold Start**: The first deck of a new user comes only from the Safety Net pool.
- **No Saved Titles**: Titles on the watchlist or the watched list are never dealt. When the library does not answer within a second, cards still come, without this filter. If that keeps happening, a circuit breaker stops asking for five seconds at a time, so cards stay fast.
- **Only Watchable Titles**: Cards are filtered by the `country` of the request, even when the user picked no platform.
- **Never a Blank Screen**: When no card is left, the response suggests the closest mood and how many cards other platforms have.
- **Premium Check on Fresh Data**: The subscription record in Redis wins over the token, so new subscribers do not wait for a token refresh.
- **Swipes Are Reported, Not Waited For**: The phone shows the next card at once and sends `POST /api/shuffle/swipe-action` in the background. That request takes the ticket, keeps the old card away for 24 hours and stores a `ShuffleSwipedEvent` in the outbox. It can be repeated with the same key after any error.
- **Keeps Dealing When Redis Is Down**: Every pod remembers the 100 best titles of each kind. If Redis fails, cards come from this list and the response says `isFallback: true`. A Polly circuit breaker skips a hanging Redis, and queue messages wait on RabbitMQ until Redis is back.

---

### 17. 📚 Watchlist & Watched Titles (`ShuffleSeries.UserLibrary`)
Two lists per user, for guests too: `/api/library/watchlist` and `/api/library/watched`. Each has `GET` (pages and a `type` filter), `POST` and `DELETE`.

```mermaid
flowchart LR
    A["📱 POST /watchlist"] --> B{"Has anyone saved\nthis title before?"}
    B -- "Yes" --> D[("🐘 LibraryItems\n+ MediaSnapshots")]
    B -- "No" --> C["📦 Catalog (gRPC)"] --> D
    E["📨 Catalog events"] --> D
    F["📱 GET /watchlist"] --> D
```

- **One Row per User and Title**: A title is in one list at most. Posting it to the other list moves it.
- **Safe to Repeat**: Every write answers `204`, also the second time. A phone that lost an answer simply sends the request again.
- **Lists Do Not Need Catalog**: The service keeps a small copy of every saved title and updates it from Catalog events. When Catalog is down, lists still open; only a title nobody has saved yet gets `503`, within 3 seconds.
- **Names Stay in Catalog**: Rows carry platform, mood and genre identifiers, so renaming one never makes a list stale.
- **Deleted Titles Are Hidden, Not Erased**: They leave the lists and the counts, but the user's own row stays.
- **Privacy**: The user always comes from the token. Removing a title or deleting the account erases the rows for good.
- **Ready to Shuffle?**: `itemsNeededForShuffle` tells how many titles are missing before "Shuffle from my list" can start.

---

### 18. 🎟️ Ticket Economy (`ShuffleSeries.Economy`)
Every card a user sees costs one ticket. The app reads the balance from `GET /api/tickets/balance` and the numbers below from `GET /api/tickets/rules`.

| User | Tickets |
| :--- | :--- |
| Guest | 3, once |
| New account | No limit for 14 days (the honeymoon) |
| Account after that | 15 a day, plus 3 for every 3 ratings (at most 9 a day) |
| Premium | No limit |

```mermaid
flowchart LR
    A["📱 Card is shown"] --> B["🎲 Shuffle Engine\nPOST /api/shuffle/swipe-action"]
    B -->|"gRPC SpendTicket\nuser token + card key"| C["🎟️ Economy"]
    C --> D{"Key seen before?"}
    D -- "Yes" --> E["Balance, nothing taken"]
    D -- "No" --> F["Take 1 ticket and store the key\nin one transaction"]
```

- **Safe to Repeat**: Every shown card has its own key. A phone that lost the answer sends the same request again and pays once.
- **No Double Spending**: Five requests at once with three tickets left spend exactly three. A row version makes the slower request run again.
- **No Nightly Job**: The daily tickets are renewed by the first request of the day (UTC). Users who are away cost nothing.
- **The Token Decides**: Guest, account or Premium comes from the user's own token, also over gRPC. A guest who signs up is unlimited at once, without waiting for an event.
- **Rules Are Data**: A change is a new row with a start date. It never shortens a honeymoon that is running.

---

### 19. Architecture Governance, Scaffolding & Universal Fitness Tests (The 3-Pillar Defense)

```mermaid
flowchart LR
    Rule["📜 Declarative Standard\n(.agents/rules/architecture-standard.md)"] --> Scaffold["⚙️ Deterministic CLI\n(scripts/scaffold_service.py)"]
    Scaffold --> Onion["🧅 5-Layer Symmetric Service\n(Domain, App, Infra, Api, Tests)"]
    Onion --> Fitness["🛡️ Executable Governance\n(MicroserviceArchitectureTestBase - 139 Tests)"]
```

- **Declarative Guard (`.agents/rules/architecture-standard.md` & `AGENTS.md`)**: Complete architectural specification for all ShuffleSeries microservices, enforcing 5-layer Onion anatomy (`Domain`, `Application`, `Infrastructure`, `Api`, `Tests`, `IntegrationTests`), strict **1-Class-1-File** discipline, **1:1 SUT test folder mirroring**, pure BCL `Infrastructure` isolation (zero `Microsoft.AspNetCore.*` coupling), and standardized `Program.cs` middleware ordering.
- **One Rule Set for Every AI Agent (`CLAUDE.md` & `.claude/`)**: `CLAUDE.md` imports `AGENTS.md`, and `.claude/{rules,skills,commands}` are symlinks to `.agents/{rules,skills,workflows}`. Edit files only under `.agents/`; Claude Code picks up the change automatically.
- **Universal Architecture Test Base (`MicroserviceArchitectureTestBase`)**: Reusable `NetArchTest.Rules` fitness function base class enforcing **28+ automated invariants** per service (**171 total architecture tests** across Catalog, Identity, Shuffle Engine, User Library, Economy, Shared.Core, and ApiGateway): layer dependency boundaries, cross-bounded-context isolation (`ForbiddenBoundedContextPrefixes`), zero `Microsoft.AspNetCore` references in `Infrastructure`, `public sealed` Wolverine CQRS handlers & commands/queries, `internal sealed` repositories & EF Core configurations, command-validator pairings, readonly aggregate root collections, async `CancellationToken` parameters, and Quartz concurrency controls.
- **Deterministic Microservice Scaffolding Engine (`scripts/scaffold_service.py`)**: Production-ready Python CLI generating full 6-project Onion + Test suites in 2 seconds, pre-configured with `<InternalsVisibleTo>`, WolverineFx, FluentValidation, EF Core `IX_OutboxMessages_Pending` partial index, Redis & RabbitMQ health checks, OpenAPI, symmetric multi-layer `Dockerfile`, `launchSettings` ports, solution registration, and immediate `MicroserviceArchitectureTestBase` derivation.
- **📦 Central Package Versions (`Directory.Packages.props`)**: every NuGet version lives in one file, so services cannot drift apart. Project files only name the packages they use.
- **🐘 Real-Database Tests Only**: no test uses the EF Core InMemory provider. Anything that touches the database runs against real PostgreSQL in Testcontainers, including the Outbox (`FOR UPDATE SKIP LOCKED`) and Inbox (`INSERT ... ON CONFLICT`) SQL paths.

---

## 🚀 Getting Started & Testing

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Docker Engine 25+, Docker Compose v2+)

### 🐳 Local Infrastructure Setup (Docker Compose)
All backing infrastructure services (PostgreSQL, Redis, RabbitMQ, Vault) are orchestrated via a single `docker-compose.yml`. MongoDB and Elasticsearch are not used by any service yet, so they sit behind opt-in profiles and do not start by default. Microservice development runs directly via IDE (Rider / Visual Studio / VS Code) against these backing services.

1. **Configure Environment Variables:**
   ```bash
   cp .env.example .env
   ```
   Then set a random `JWT_SECRET` in `.env` (it is required and has no default):
   ```bash
   openssl rand -base64 48
   ```

   Turn on the check that stops commits with secrets (once per clone):
   ```bash
   git config core.hooksPath .githooks
   ```

2. **Start All Infrastructure Services:**
   ```bash
   docker compose up -d
   # Optional, only when you work on History or Search:
   docker compose --profile history --profile search up -d
   ```

3. **Verify Service Health:**
   ```bash
   docker compose ps
   ```

| Service | Container Name | Host Port | Management UI / API | Default Credentials | Description |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **🐘 PostgreSQL** | `shuffleseries_postgres` | `5432` | `localhost:5432` | `admin` / `SuperSecretSecurePassword2026!!` | Relational store (one database per service) |
| **🍃 MongoDB** | `shuffleseries_mongodb` | `27017` | `localhost:27017` | `admin` / `SuperSecretMongoPassword2026!!` | NoSQL document store (History & Analytics), profile `history` |
| **⚡ Redis** | `shuffleseries_redis` | `6379` | `localhost:6379` | Auth: `SuperSecretRedisPassword2026!!` | In-memory cache, Shuffle store & Blacklist |
| **🔎 Elasticsearch** | `shuffleseries_elasticsearch` | `9200` | `http://localhost:9200` | Single-node (Security disabled locally) | Search engine, autocomplete & indexing, profile `search` |
| **📨 RabbitMQ** | `shuffleseries_rabbitmq` | `5672`, `15672` | `http://localhost:15672` | `guest_123` / `guest_123` | Message broker & Web Management console |
| **🔐 HashiCorp Vault** | `shuffleseries_vault` | `8200` | `http://localhost:8200` | Token: `root` | Centralized secrets engine & configuration store |

> 🔒 Every published port is bound to `127.0.0.1` by default, so nothing in the local stack is reachable from other machines on your network. Only the API Gateway can be opened, and only if you ask for it: see [Reaching the Gateway from a phone](#-reaching-the-gateway-from-a-phone-on-the-same-wi-fi).

### 🚢 Running Full Application Stack in Docker (`docker-compose.apps.yml`)
To run both the backing infrastructure and application microservices (`Catalog.Api` and `ApiGateway`) fully containerized (e.g. for E2E testing or staging):
```bash
docker compose -f docker-compose.yml -f docker-compose.apps.yml up -d --build
```
This boots:
- `shuffleseries_identity_api` on port `5011` (`http://localhost:5011/swagger`)
- `shuffleseries_catalog_api` on port `5010` (`http://localhost:5010/swagger`) and gRPC HTTP/2 (`h2c`) on port `5012`
- `shuffleseries_shuffleengine_api` on port `5013` (`http://localhost:5013/swagger`)
- `shuffleseries_userlibrary_api` on port `5014` (`http://localhost:5014/swagger`); its gRPC port stays inside the Docker network
- `shuffleseries_economy_api` on port `5015` (`http://localhost:5015/swagger`); its gRPC port stays inside the Docker network
- `shuffleseries_api_gateway` on port `5001` (`http://localhost:5001/swagger`)
- All backing services connected via `shuffleseries_network`

To stop the application containers:
```bash
docker compose -f docker-compose.apps.yml down
```

#### 📦 Container images and resource limits
| Topic | What the images do |
| :--- | :--- |
| **Base image** | `aspnet:10.0-noble-chiseled-extra`: no shell, no package manager, runs as non-root, ICU and time zones included |
| **Same rules as CI** | The build copies `Directory.Build.props`, `Directory.Packages.props` and `.editorconfig`, so the NuGet audit gate and analyzers also run inside the image build |
| **Size** | About 310 MB per image (was about 450 MB) |
| **Runtime hardening** | Read-only root file system, `/tmp` in memory, all Linux capabilities dropped, `no-new-privileges` |
| **Limits** | Services: 1 CPU / 512 MB. Gateway: 1 CPU / 256 MB. Change them with `APP_CPU_LIMIT`, `APP_MEMORY_LIMIT`, `GATEWAY_CPU_LIMIT`, `GATEWAY_MEMORY_LIMIT` in `.env` |

The images have no shell, so `docker exec ... sh` does not work. Use `docker logs <container>` and the `/health/*` endpoints instead.

#### 🔑 Tokens for the `.http` collections
No tokens are stored in the repository. Create short-lived ones (8 hours) signed with your own `JWT_SECRET`:
```bash
python3 e2e_tests/dev_tokens.py
```
This writes `http-client.private.env.json` (git-ignored). Pick the `dev` environment in your IDE's HTTP client to use `{{AdminToken}}`, `{{PremiumToken}}`, `{{StandardToken}}` and `{{GuestToken}}`.

4. **Stop Services:**
   ```bash
   docker compose down
   # To also wipe persistent data volumes:
   docker compose down -v
   ```

### 📱 Reaching the Gateway from a Phone on the Same Wi-Fi
A real phone cannot reach `127.0.0.1` on your Mac. `GATEWAY_BIND_ADDRESS` opens the Gateway (port `5001`), and nothing else, on the address you choose.

1. Find the Wi-Fi address of your Mac (Wi-Fi is usually `en0`):
   ```bash
   ipconfig getifaddr en0
   ```
2. Write it in `.env`, for example `GATEWAY_BIND_ADDRESS=192.168.1.20`.
3. Recreate only the Gateway container:
   ```bash
   docker compose -f docker-compose.yml -f docker-compose.apps.yml up -d --no-deps api-gateway
   ```
   The phone now reaches the Gateway at `http://192.168.1.20:5001`.
4. **When you finish**, set `GATEWAY_BIND_ADDRESS=127.0.0.1` again (or delete the line) and repeat step 3.

> ⚠️ While it is open, everyone on that Wi-Fi can call the Gateway, and the traffic is plain HTTP. Use it only on a network you trust.
>
> While it is open, `http://localhost:5001` does not answer, so the E2E tests fail. Use the Wi-Fi address on the Mac too. If the Mac gets a new Wi-Fi address, repeat the steps: Docker cannot start the Gateway on an address the Mac no longer has.

### ✅ Run the CI Checks Locally (before opening a PR)
```bash
scripts/ci-local.sh            # secrets, format, NuGet audit, build, all tests
scripts/ci-local.sh --docker   # also builds the five service images
```
The .NET SDK version is pinned in `global.json`, and CI reads the same file. If `dotnet` reports that the SDK is missing, install that version; this keeps analyzer results identical on your machine and in CI.

### 🔨 Build Solution
```bash
dotnet build
```

### ⚙️ Scaffolding a New Microservice (Deterministic CLI)
To generate a new Bounded Context microservice with 100% architectural symmetry:
```bash
# Preview generated 35-file tree without touching disk
python3 scripts/scaffold_service.py ShuffleEngine --dry-run

# Scaffold all 5 layers + 2 test suites, link to solution and ArchitectureTests
python3 scripts/scaffold_service.py ShuffleEngine --port 5003

# Sort the usings (their order depends on the service name), then verify the build and the tests.
# The integration test starts PostgreSQL and RabbitMQ in Docker.
dotnet format
dotnet build
dotnet test --filter FullyQualifiedName~ShuffleEngine
```

### 🧪 Test Execution (Unit, Architecture, Real Integration & Pentest E2E)
ShuffleSeries enforces a strict, multi-tiered testing strategy:
- **Unit Tests (`ShuffleSeries.Shared.Core.Tests`, `ShuffleSeries.Catalog.Tests`, `ShuffleSeries.Identity.Tests`, `ShuffleSeries.ShuffleEngine.Tests`, `ShuffleSeries.UserLibrary.Tests`, `ShuffleSeries.Economy.Tests`):** Fast, isolated tests for domain entities, validation logic, and CQRS/event handlers.
- **Architecture Dependency Tests (`ShuffleSeries.ArchitectureTests`):** Universal Architectural Fitness Functions (**139 tests**) via `NetArchTest.Rules` and `MicroserviceArchitectureTestBase` verifying layer boundaries (Domain, Application, Infrastructure, Api), cross-bounded-context isolation, command-validator pairings, aggregate root encapsulation, sealed handlers/validators, and CQRS/DDD conventions across all microservices.
- **Real Infrastructure Integration Tests (`ShuffleSeries.Catalog.IntegrationTests`, `ShuffleSeries.Identity.IntegrationTests`, `ShuffleSeries.ShuffleEngine.IntegrationTests`, `ShuffleSeries.UserLibrary.IntegrationTests`, `ShuffleSeries.Economy.IntegrationTests`, `ShuffleSeries.ApiGateway.IntegrationTests`):** End-to-end HTTP and event-choreography pipeline tests using `WebApplicationFactory`, real `Testcontainers for .NET` (**PostgreSQL, Redis & RabbitMQ**), `Respawn` and Redis `allowAdmin` database flushes for clean isolation, plus deterministic on-demand outbox/inbox verification.
- **Master E2E & Penetration Testing Suite (`e2e_tests/`):** 6 comprehensive black-box E2E and adversarial penetration suites (`300+` checks) through YARP API Gateway covering SSRF, SQLi/Trigram blind fuzzing, BOLA/IDOR, ReDoS/DoS, HTTP Parameter Pollution, JWT Algorithm Confusion, gRPC Cold-Start Cache Warming, live Outbox -> RabbitMQ -> Inbox -> Redis synchronization, the shuffle card endpoints, swipes that spend tickets, and the user library.

```bash
# Run all 1,580+ tests across the entire solution
dotnet test

# Run Architecture Dependency Tests (Fitness Functions)
dotnet test ShuffleSeries.ArchitectureTests/ShuffleSeries.ArchitectureTests.csproj

# Run Real Integration Tests (with Testcontainers PostgreSQL, Redis & RabbitMQ)
dotnet test ShuffleSeries.Catalog/ShuffleSeries.Catalog.IntegrationTests/ShuffleSeries.Catalog.IntegrationTests.csproj
dotnet test ShuffleSeries.Identity/ShuffleSeries.Identity.IntegrationTests/ShuffleSeries.Identity.IntegrationTests.csproj
dotnet test ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.IntegrationTests/ShuffleSeries.UserLibrary.IntegrationTests.csproj
dotnet test ShuffleSeries.Economy/ShuffleSeries.Economy.IntegrationTests/ShuffleSeries.Economy.IntegrationTests.csproj
dotnet test ShuffleSeries.ApiGateway/ShuffleSeries.ApiGateway.IntegrationTests/ShuffleSeries.ApiGateway.IntegrationTests.csproj

# Run Master End-to-End & Penetration Testing Suites through YARP API Gateway
python3 e2e_tests/run_all.py
```

### 🏃 Run Services Locally
```bash
# Identity Service
dotnet run --project ShuffleSeries.Identity/ShuffleSeries.Identity.Api

# Catalog Service
dotnet run --project ShuffleSeries.Catalog/ShuffleSeries.Catalog.Api

# User Library Service
dotnet run --project ShuffleSeries.UserLibrary/ShuffleSeries.UserLibrary.Api

# Economy Service
dotnet run --project ShuffleSeries.Economy/ShuffleSeries.Economy.Api

# API Gateway
dotnet run --project ShuffleSeries.ApiGateway/ShuffleSeries.ApiGateway.Api
```
*(Automatically applies EF Core migrations to PostgreSQL, seeds initial roles & permissions, injects secrets from Vault, and starts Wolverine against RabbitMQ)*

#### 📖 Interactive API Documentation Endpoints
- **API Gateway Aggregated Swagger UI (All Services):** [http://localhost:5001/swagger](http://localhost:5001/swagger)
- **Identity Swagger UI (Standalone):** [http://localhost:5002/swagger](http://localhost:5002/swagger)
- **Identity Scalar API Reference (Modern UI):** [http://localhost:5002/scalar/v1](http://localhost:5002/scalar/v1)
- **Identity OpenAPI v3 Specification:** [http://localhost:5002/openapi/v1.json](http://localhost:5002/openapi/v1.json)
- **Catalog Swagger UI (Standalone):** [http://localhost:5000/swagger](http://localhost:5000/swagger)
- **Catalog Scalar API Reference (Modern UI):** [http://localhost:5000/scalar/v1](http://localhost:5000/scalar/v1)
- **Catalog OpenAPI v3 Specification:** [http://localhost:5000/openapi/v1.json](http://localhost:5000/openapi/v1.json)

---

## 🚀 Continuous Integration & Quality Gates (CI/CD)

The platform is fortified with an automated, multi-stage GitHub Actions pipeline (`.github/workflows/ci.yml`):

```mermaid
flowchart LR
    A["🧹 Style Gate\n(dotnet format)"] --> B["🔨 Build & Restore\n(.NET 10 Release)"]
    B --> C["🧪 Automated Tests\n(1,700+ Tests + Real Testcontainers)"]
    D --> E["🐳 Docker Integrity Gate\n(Non-Root 'app' Containers)"]
    C --> D["🛡️ SonarQube Quality Gate\n(0 Smells, 0 Bugs, 93.1% Coverage)"]
```

- **Clean Code Gate:** Automatically verifies code formatting (`dotnet format --verify-no-changes`).
- **Code Coverage & Quality:** Collects XPlat Code Coverage (Cobertura & OpenCover) across **1,585 automated tests** (Unit, 139 Architecture Fitness Functions, and real PostgreSQL/Redis/RabbitMQ Testcontainers integration suites), achieving **90.5% code coverage** (exceeding the 80% Quality Gate threshold).
- **SonarQube Quality Gate:** Validates **0 Bugs**, **0 Vulnerabilities**, **0 Code Smells**, and **100% Security Hotspots Reviewed**.
- **Container Verification:** Validates Docker builds for microservices and API Gateway on every push and pull request, enforcing the non-root `USER app` security standard.
- **Documentation-Only Changes:** When every changed file is a `.md` file, the build, tests and Docker images are skipped. The secret check still runs.
- **Fine-Grained Permission-Based Access Control (PBAC):** Every Catalog endpoint is secured via resource-level granular permissions (`catalog:movies:*`, `catalog:series:*`, `catalog:episodes:*`, `catalog:platforms:*`, `catalog:moods:*`, `catalog:genres:*`, `catalog:associations:manage`, `catalog:admin:read`) backed by idempotent database seeding (`IdentityDbSeeder`).

### 🛡️ Running SonarQube & Coverage Locally (Shift-Left Quality)
You can run the exact same SonarQube analysis and code coverage locally before pushing:
```bash
# Start SonarQube and run full test coverage analysis
SONAR_TOKEN="<your-token>" ./scripts/run-sonar.sh
```
Explore the local analysis dashboard at [http://localhost:9000/dashboard?id=ShuffleSeries](http://localhost:9000/dashboard?id=ShuffleSeries).
To stop SonarQube after analysis:
```bash
docker compose -f docker-compose.sonarqube.yml down
```

---

## 🗺️ Roadmap & Progress
- Track current and upcoming milestones in [docs/roadmap.md](./docs/roadmap.md).
- Product Requirements Document (PRD) and business specifications are in [docs/prd.md](./docs/prd.md).
- Database design specifications, ER diagrams, and relational schemas are in [docs/db-design.md](./docs/db-design.md).
- Architectural guidelines and lessons learned are documented in [docs/lessons.md](./docs/lessons.md).
- Task-specific guides and architectural rationale can be found in [docs/tasks/](./docs/tasks/).