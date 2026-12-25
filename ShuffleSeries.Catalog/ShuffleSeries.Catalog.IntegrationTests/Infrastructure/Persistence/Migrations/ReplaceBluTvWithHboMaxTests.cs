using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShuffleSeries.Catalog.Domain.Entities;
using ShuffleSeries.Catalog.Infrastructure.Persistence;

namespace ShuffleSeries.Catalog.IntegrationTests.Infrastructure.Persistence.Migrations;

public class ReplaceBluTvWithHboMaxTests(CatalogApiFactory factory) : CatalogIntegrationTestBase(factory)
{
    [Fact]
    public async Task Up_Should_TurnBluTvIntoHboMax_And_KeepItsId()
    {
        // Own database: the shared one is already on the latest migration.
        await using var context = CreateContextForNewDatabase();
        await context.Database.MigrateAsync("MakeTmdbIdUniquePerMediaType");
        var bluTv = Platform.Create(
            "BluTV", "blutv", "https://example.com/b.svg", "https://example.com/bi.svg", "https://www.blutv.com", "blutv://", 5);
        context.Platforms.Add(bluTv);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await context.Database.MigrateAsync();
        await CatalogDbSeeder.SeedAsync(context);

        var platforms = await context.Platforms.IgnoreQueryFilters().AsNoTracking().ToListAsync();
        platforms.Should().NotContain(p => p.Slug == "blutv");
        var hboMax = platforms.Should().ContainSingle(p => p.Slug == "hbo-max").Subject;
        hboMax.Id.Should().Be(bluTv.Id);
        hboMax.Name.Should().Be("HBO Max");
        hboMax.BaseWebUrl.Should().Be("https://www.hbomax.com/tr/tr");
        hboMax.BaseAppSchemeUrl.Should().BeNull();
    }

    private CatalogDbContext CreateContextForNewDatabase()
    {
        using var shared = Factory.CreateDbContext();
        var connectionString = new NpgsqlConnectionStringBuilder(shared.Database.GetConnectionString())
        {
            Database = $"migration_{Guid.NewGuid():N}"
        }.ConnectionString;

        return new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseNpgsql(connectionString).Options);
    }
}
