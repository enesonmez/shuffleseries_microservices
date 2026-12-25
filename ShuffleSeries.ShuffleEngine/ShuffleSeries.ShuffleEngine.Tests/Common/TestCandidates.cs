using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Domain.Services;

namespace ShuffleSeries.ShuffleEngine.Tests.Common;

internal static class TestCandidates
{
    public static readonly ShuffleFilter AnyTitle = new("TR", [], new HashSet<Guid>());

    public static readonly UserFeatureVector NoTastes = UserFeatureVector.Empty(Guid.NewGuid(), DateTime.UtcNow);

    public static ShuffleCandidate Create(
        double rating = 8.0,
        int? votes = 200_000,
        int year = 2020,
        ShuffleMediaKind kind = ShuffleMediaKind.Movie,
        int? runtimeMinutes = 120,
        string? directorKey = null,
        Guid[]? platformIds = null,
        string country = "TR",
        Guid[]? moodIds = null,
        Guid[]? genreIds = null,
        Guid? seriesId = null,
        int seriesPoolSize = 1,
        double? baseScore = null) =>
        new(
            Guid.NewGuid(),
            kind,
            baseScore ?? BaseQualityScoreCalculator.CalculateMediaScore(rating, votes, year, 2026),
            rating,
            votes,
            year,
            runtimeMinutes,
            directorKey,
            [.. (platformIds ?? [Guid.NewGuid()]).Select(id => new ShuffleAvailability(country, id))],
            moodIds ?? [],
            genreIds ?? [],
            seriesId,
            seriesPoolSize);
}
