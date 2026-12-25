using ShuffleSeries.UserLibrary.Application.Features.Library.Responses;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Models;
using ShuffleSeries.UserLibrary.Domain.Repositories;
using ShuffleSeries.UserLibrary.Tests.Common;

namespace ShuffleSeries.UserLibrary.Tests.Application.Features.Library.Responses;

public class LibraryItemResponseTests
{
    private static LibraryItem ItemFor(MediaSnapshot media, Guid? moodId = null) =>
        LibraryItem.Create(Guid.NewGuid(), media.Id, LibraryStatus.Watchlist, moodId, DateTime.UtcNow);

    [Fact]
    public void Movie_ShouldCarryEverythingTheRowShows()
    {
        var (moodId, genreId, platformId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var media = TestMedia.Movie(Guid.NewGuid(), TestMedia.Details(moodIds: moodId) with
        {
            Titles = new Dictionary<string, string> { ["tr"] = "Başlangıç", ["en"] = "Inception" },
            GenreIds = [genreId],
            Platforms =
            [
                new MediaPlatformLink(platformId, "TR", "https://netflix.com/title/1", "nflx://title/1"),
                new MediaPlatformLink(platformId, "US", "https://netflix.com/us/title/1", null)
            ]
        });
        var item = ItemFor(media, moodId);

        var row = LibraryItemResponse.FromEntry(new LibraryEntry(item, media), "tr", "TR");

        row.Should().BeEquivalentTo(new LibraryItemResponse(
            media.Id,
            LibraryMediaKind.Movie,
            "Başlangıç",
            "tr",
            "https://img/poster.jpg",
            "https://img/backdrop.jpg",
            2010,
            148,
            moodId,
            [moodId],
            [genreId],
            [new LibraryPlatformResponse(platformId, "https://netflix.com/title/1", "nflx://title/1")],
            Episode: null,
            item.ListedAtUtc));
    }

    [Fact]
    public void Episode_ShouldNameItsSeries_AndFallBackToAnAvailableLanguage()
    {
        var seriesId = Guid.NewGuid();
        var media = TestMedia.Episode(Guid.NewGuid(), seriesId);

        var row = LibraryItemResponse.FromEntry(new LibraryEntry(ItemFor(media), media), "tr", "TR");

        row.Kind.Should().Be(LibraryMediaKind.StandaloneEpisode);
        row.Title.Should().Be("San Junipero");
        row.ResolvedLanguage.Should().Be("en");
        row.Episode.Should().Be(new LibraryEpisodeInfoResponse(seriesId, "Black Mirror", 3, 4));
    }
}
