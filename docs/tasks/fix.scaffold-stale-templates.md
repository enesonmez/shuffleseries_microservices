# Fix: Servis Üretim Şablonunun Eskimesi

## 1. Ne Yaptık?
`scripts/scaffold_service.py` ile üretilen servis derlenmiyordu. Şablonlar güncel servislere (Identity, UserLibrary) göre düzeltildi:

| Şablon | Sorun | Düzeltme |
| :--- | :--- | :--- |
| `{Ad}DbContext.cs` | CS0234: `ApplySoftDeleteQueryFilters` başka namespace'e taşınmış | `Shared.Core.Infrastructure.Extensions` |
| `Program.cs` | CS1503: seeder imzası `(context, serviceProvider)` olmuş | `(context, _) => {Ad}DbSeeder.SeedAsync(context)` |
| Repository, handler, `DbContext`, endpoint | IDE0005: gereksiz `using` | Silindi |
| `Infrastructure/DependencyInjectionTests.cs` | Bağlantı dizesi verilmediği için test hata alıyordu | Yapılandırmaya eklendi |
| `{Ad}ApiFactory.cs`, `{Ad}IntegrationTestBase.cs` | JWT, Vault, bağlantı dizesi ve RabbitMQ ayarı yoktu; test hiç başlamıyordu | Ayarlar, RabbitMQ konteyneri, `MigrateAsync` ve `DbSeeder` eklendi; Respawn fabrikaya taşındı |

Betiğin son mesajına ve `README.md`'ye `dotnet format` adımı eklendi.

---

## 2. Neden Yaptık?
- **Neden önemli?** `AGENTS.md` yeni servislerin yalnızca bu betikle açılmasını ister; bozuk şablon her yeni servisi bozar.
- **Neden fark edilmedi?** Şablondaki C# kodu düz metindir. `Shared.Core` değişince derleyici şablona bakmaz.
- **Neden `UseSetting` değil, ortam değişkeni?** `UseSetting` değerleri programa argüman olarak gider, `RunJasperFxCommands(args)` tanımadığı argümanda sunucuyu başlatmadan çıkar.
- **Neden `__EFMigrationsHistory` Respawn dışında tutulmuyor?** Yeni serviste henüz migration yoktur ve bu tek tablodur. Dışarıda tutulursa Respawn "No tables found" hatası verir. Konteyner her çalıştırmada yeni kurulduğu için sıfırlanmasının zararı yoktur.
- **Neden `dotnet format` ayrı bir adım?** `using` sırası servisin adına bağlıdır (`History` < `Shared` < `UserLibrary`), şablonda sabitlenemez.

---

## 3. Hangi Pattern'leri Kullandık?
- **Test Fixture + Respawn:** Konteynerler koleksiyon başına bir kez açılır, her testten önce yalnızca veri silinir.
- **Gerçek bağımlılıkla test:** PostgreSQL ve RabbitMQ, Testcontainers ile gerçek çalışır.

---

## 4. Nasıl Test Edilir?
Deneme servisi depoya girmesin diye geçici bir kopyada:
```bash
T=$(mktemp -d) && git archive HEAD | tar -x -C "$T" && cd "$T"
python3 scripts/scaffold_service.py ScaffoldProbe --port 5099
dotnet build
dotnet test --filter FullyQualifiedName~ScaffoldProbe
```

| # | Senaryo | Sonuç |
| :-- | :--- | :--- |
| 1 | `dotnet build` (bütün çözüm) | 0 hata, 0 uyarı |
| 2 | Mimari testler | 32 geçti |
| 3 | Birim testleri | 4 geçti |
| 4 | Entegrasyon testi (Docker gerekir) | 1 geçti |
| 5 | `dotnet format`, sonra `dotnet format --verify-no-changes` | Fark yok |
| 6 | Wolverine `codegen write` | Kod üretildi |
