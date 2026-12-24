using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Tests.Common;

internal static class TestSnapshots
{
    public static ShuffleMediaSnapshot Movie(Guid id, params (string Language, string Title)[] titles) =>
        new(
            id, ShuffleMediaKind.Movie, 1, "tt0000001", 8.0, 200_000, 2020, "https://img/poster.jpg", null, 120, "Director",
            null, null, 8.0, IsSafetyNetEligible: true, [], [], [],
            [new ShufflePlatformDeepLink(Guid.NewGuid(), "Netflix", "netflix", "https://img/n.svg", "https://netflix.com/title/1", "netflix://title/1")],
            Texts(titles));

    public static ShuffleEpisodeSnapshot Episode(Guid id, Guid seriesId) =>
        new(
            id, seriesId, Guid.NewGuid(), 3, 4, 61, 8.6, "https://img/still.jpg", "https://img/series.jpg", 2016, 8.4,
            IsSafetyNetEligible: true, [], [], [], [], Texts([("en", "San Junipero")]), Texts([("en", "Black Mirror")]));

    public static ShuffleShowcase Showcase(params ShuffleCandidate[] titles) =>
        new(
            titles,
            titles,
            titles.Where(t => t.Kind != ShuffleMediaKind.StandaloneEpisode).ToDictionary(t => t.Id, t => Movie(t.Id, ("en", "Title"))),
            titles.Where(t => t.Kind == ShuffleMediaKind.StandaloneEpisode).ToDictionary(t => t.Id, t => Episode(t.Id, t.SeriesId ?? Guid.Empty)));

    private static Dictionary<string, ShuffleLocalizedText> Texts((string Language, string Title)[] titles) =>
        titles.ToDictionary(t => t.Language, t => new ShuffleLocalizedText(t.Title, "Overview"));
}
