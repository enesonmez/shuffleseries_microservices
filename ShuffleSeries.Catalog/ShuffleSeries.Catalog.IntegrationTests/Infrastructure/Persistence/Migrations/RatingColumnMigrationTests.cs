using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Catalog.Infrastructure.Persistence;

namespace ShuffleSeries.Catalog.IntegrationTests.Infrastructure.Persistence.Migrations;

public class RatingColumnMigrationTests(CatalogApiFactory factory) : CatalogIntegrationTestBase(factory)
{
    private const string PreviousMigration = "ReplaceMindBendingMoodText";

    private static readonly Guid _seriesId = Guid.NewGuid();
    private static readonly Guid _episodeId = Guid.NewGuid();

    [Fact]
    public async Task Migration_ShouldKeepStoredRatingsAndVotes()
    {
        await using var context = await CreateDatabaseWithRatingsAsync();

        await context.Database.MigrateAsync();

        var series = await context.Series.AsNoTracking().SingleAsync(s => s.Id == _seriesId);
        (series.Rating, series.VoteCount).Should().Be((8.7, 620_000));
        (await context.Episodes.AsNoTracking().SingleAsync(e => e.Id == _episodeId)).Rating.Should().Be(7.7);
    }

    [Fact]
    public async Task Rollback_ShouldKeepStoredRatingsAndVotes()
    {
        await using var context = await CreateDatabaseWithRatingsAsync();
        await context.Database.MigrateAsync();

        await context.Database.MigrateAsync(PreviousMigration);

        (await context.Database.SqlQueryRaw<string>("""
            SELECT concat_ws('|', m."ImdbRating", m."ImdbVotes", e."ImdbRating") AS "Value"
            FROM "Media" m CROSS JOIN "Episodes" e
            """).ToListAsync()).Should().Equal("8.7|620000|7.7");
    }

    private async Task<CatalogDbContext> CreateDatabaseWithRatingsAsync()
    {
        var context = await CreateDatabaseAtMigrationAsync(PreviousMigration);
        var seasonId = Guid.NewGuid();
        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO "Media" ("Id", "MediaType", "TmdbId", "ImdbId", "ReleaseYear", "PosterUrl", "ImdbRating", "ImdbVotes", "CreatedAtUtc")
            VALUES ({_seriesId}, 2, 1, 'tt0000001', 2011, 'https://p', 8.7, 620000, now());
            INSERT INTO "Seasons" ("Id", "SeriesId", "SeasonNumber", "CreatedAtUtc")
            VALUES ({seasonId}, {_seriesId}, 1, now());
            INSERT INTO "Episodes" ("Id", "SeasonId", "EpisodeNumber", "ImdbRating", "CreatedAtUtc")
            VALUES ({_episodeId}, {seasonId}, 1, 7.7, now());
            """);
        return context;
    }
}
