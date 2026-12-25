using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;
using ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Persistence;

public class PlatformLinkMigrationTests(UserLibraryApiFactory factory) : UserLibraryIntegrationTestBase(factory)
{
    [Fact]
    public async Task Migration_ShouldTreatStoredLinksAsTurkish()
    {
        // Own database: the shared one is already on the latest migration
        var shared = await QueryDbAsync(db => Task.FromResult(db.Database.GetConnectionString()));
        var connectionString = new NpgsqlConnectionStringBuilder(shared) { Database = $"migration_{Guid.NewGuid():N}" }.ConnectionString;
        await using var context = new UserLibraryDbContext(
            new DbContextOptionsBuilder<UserLibraryDbContext>().UseNpgsql(connectionString).Options);
        var (linked, unlinked, platform) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await context.Database.MigrateAsync("InitialUserLibrarySchema");
        await InsertAsync(linked, $$"""[{"PlatformId": "{{platform}}", "WebUrl": "https://web", "AppSchemeUrl": null}]""");
        await InsertAsync(unlinked, "[]");

        await context.Database.MigrateAsync();

        var snapshots = await context.MediaSnapshots.AsNoTracking().ToDictionaryAsync(s => s.Id);
        var link = snapshots[linked].Details.Platforms.Should().ContainSingle().Subject;
        (link.PlatformId, link.CountryCode, link.WebUrl).Should().Be((platform, "TR", "https://web"));
        snapshots[unlinked].Details.Platforms.Should().BeEmpty();

        Task<int> InsertAsync(Guid id, string platforms)
        {
            var details = $$"""{"Titles": {}, "PosterUrl": "p", "ReleaseYear": 2020, "MoodIds": [], "GenreIds": [], "Platforms": {{platforms}}}""";
            return context.Database.ExecuteSqlAsync(
                $"""INSERT INTO "MediaSnapshots" ("Id", "Kind", "Details", "CreatedAtUtc", "IsDeleted") VALUES ({id}, 1, {details}::jsonb, now(), false)""");
        }
    }
}
