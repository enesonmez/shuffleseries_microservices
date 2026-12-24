using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Models;

namespace ShuffleSeries.UserLibrary.Tests.Common;

internal static class TestMedia
{
    public static MediaDetails Details(string title = "Inception", params Guid[] moodIds) =>
        new(
            new Dictionary<string, string> { ["en"] = title },
            "https://img/poster.jpg",
            "https://img/backdrop.jpg",
            2010,
            148,
            moodIds,
            [],
            []);

    public static MediaSnapshot Movie(Guid id, MediaDetails? details = null) =>
        new(id, LibraryMediaKind.Movie, seriesId: null, details ?? Details());

    public static MediaSnapshot Series(Guid id, MediaDetails? details = null) =>
        new(id, LibraryMediaKind.Series, seriesId: null, details ?? Details("Black Mirror"));

    public static MediaSnapshot Episode(Guid id, Guid seriesId, MediaDetails? details = null) =>
        new(id, LibraryMediaKind.StandaloneEpisode, seriesId, details ?? Details("San Junipero") with
        {
            Episode = new MediaEpisodeDetails(new Dictionary<string, string> { ["en"] = "Black Mirror" }, 3, 4)
        });
}
