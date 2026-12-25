using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShuffleSeries.Catalog.Infrastructure.Persistence;

namespace ShuffleSeries.Catalog.IntegrationTests.Infrastructure.Persistence.Migrations;

public class PlatformDataMigrationTests(CatalogApiFactory factory) : CatalogIntegrationTestBase(factory)
{
    private static readonly Guid _bluTvId = Guid.NewGuid();
    private static readonly Guid _localId = Guid.NewGuid();
    private static readonly Guid _movieId = Guid.NewGuid();

    [Fact]
    public async Task Migrations_ShouldTurnBluTvIntoHboMax_AndTreatStoredDataAsTurkish()
    {
        await using var context = await CreateDatabaseBeforeHboMaxAsync();

        await context.Database.MigrateAsync();
        await CatalogDbSeeder.SeedAsync(context);

        var platforms = await context.Platforms.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        platforms.Should().NotContain(p => p.Slug == "blutv");
        var hboMax = platforms.Should().ContainSingle(p => p.Slug == "hbo-max").Subject;
        hboMax.Id.Should().Be(_bluTvId);
        hboMax.Name.Should().Be("HBO Max");
        hboMax.BaseWebUrl.Should().Be("https://www.hbomax.com");
        hboMax.BaseAppSchemeUrl.Should().BeNull();
        hboMax.BrandColorHex.Should().Be("#000000");
        hboMax.CountryCodes.Should().Equal("DE", "GB", "TR", "US");
        platforms.Single(p => p.Id == _localId).CountryCodes.Should().Equal("TR");
        platforms.Single(p => p.Id == _localId).BrandColorHex.Should().BeNull();

        var images = await context.Moods.AsNoTracking().ToDictionaryAsync(x => x.Code, x => x.ImageUrl);
        images["beyin-yakanlar"].Should().Be("/assets/moods/beyin-yakanlar-v1.webp");
        images["custom"].Should().BeNull();

        var link = (await context.Set<Domain.Entities.MediaPlatform>().AsNoTracking().ToListAsync()).Should().ContainSingle().Subject;
        (link.MediaId, link.PlatformId, link.CountryCode).Should().Be((_movieId, _bluTvId, "TR"));
    }

    [Fact]
    public async Task Rollback_ShouldKeepTheTurkishLinkOfEachPlatform()
    {
        await using var context = await CreateDatabaseBeforeHboMaxAsync();
        await context.Database.MigrateAsync();
        var movie = await context.Movies.Include(m => m.MediaPlatforms).SingleAsync(m => m.Id == _movieId);
        movie.AddPlatform(_bluTvId, "US", "https://www.hbomax.com");
        await context.SaveChangesAsync();

        await context.Database.MigrateAsync("ReplaceBluTvWithHboMax");

        (await context.Database.SqlQueryRaw<string>("SELECT \"WebUrl\" AS \"Value\" FROM \"MediaPlatforms\"").ToListAsync())
            .Should().Equal("https://www.blutv.com");
    }

    // Own database: the shared one is already on the latest migration, and the model no longer fits the old tables.
    private async Task<CatalogDbContext> CreateDatabaseBeforeHboMaxAsync()
    {
        await using var shared = Factory.CreateDbContext();
        var connectionString = new NpgsqlConnectionStringBuilder(shared.Database.GetConnectionString())
        {
            Database = $"migration_{Guid.NewGuid():N}"
        }.ConnectionString;
        var context = new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(connectionString).Options);

        await context.Database.MigrateAsync("MakeTmdbIdUniquePerMediaType");
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO "Platforms" ("Id", "Name", "Slug", "LogoUrl", "InactiveLogoUrl", "BaseWebUrl", "BaseAppSchemeUrl", "DisplayOrder", "CreatedAtUtc")
            VALUES ({_bluTvId}, 'BluTV', 'blutv', 'https://b', 'https://bi', 'https://www.blutv.com', 'blutv://', 5, now()),
                   ({_localId}, 'Local', 'local', 'https://l', 'https://li', 'https://local.tv', NULL, 6, now());
            INSERT INTO "Moods" ("Id", "Code", "AmbientColorHex", "DisplayOrder", "CreatedAtUtc")
            VALUES ({Guid.NewGuid()}, 'beyin-yakanlar', '#8B5CF6', 3, now()), ({Guid.NewGuid()}, 'custom', '#112233', 10, now());
            INSERT INTO "Media" ("Id", "MediaType", "TmdbId", "ImdbId", "ReleaseYear", "PosterUrl", "RuntimeMinutes", "CreatedAtUtc")
            VALUES ({_movieId}, 1, 1, 'tt0000001', 2020, 'https://p', 100, now());
            INSERT INTO "MediaPlatforms" ("Id", "MediaId", "PlatformId", "WebUrl", "CreatedAtUtc")
            VALUES ({Guid.NewGuid()}, {_movieId}, {_bluTvId}, 'https://www.blutv.com', now());
            """);
        return context;
    }
}
