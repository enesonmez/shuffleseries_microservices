using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Tests.Domain.Entities;

public class LibraryItemTests
{
    private static readonly DateTime _added = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _later = _added.AddDays(1);

    [Fact]
    public void Create_ShouldKeepWhoWhatWhereAndWhy()
    {
        var (userId, mediaId, moodId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var item = LibraryItem.Create(userId, mediaId, LibraryStatus.Watchlist, moodId, _added);

        item.UserId.Should().Be(userId);
        item.MediaId.Should().Be(mediaId);
        item.MoodId.Should().Be(moodId);
        item.Status.Should().Be(LibraryStatus.Watchlist);
        item.ListedAtUtc.Should().Be(_added);
        item.Id.Should().NotBeEmpty();
    }

    [Fact]
    public void Create_WithoutUserOrMedia_ShouldThrow()
    {
        var withoutUser = () => LibraryItem.Create(Guid.Empty, Guid.NewGuid(), LibraryStatus.Watched, null, _added);
        var withoutMedia = () => LibraryItem.Create(Guid.NewGuid(), Guid.Empty, LibraryStatus.Watched, null, _added);

        withoutUser.Should().Throw<ArgumentException>().WithParameterName("userId");
        withoutMedia.Should().Throw<ArgumentException>().WithParameterName("mediaId");
    }

    [Theory]
    [InlineData(LibraryStatus.Watchlist, LibraryStatus.Watched)]
    [InlineData(LibraryStatus.Watched, LibraryStatus.Watchlist)]
    public void MoveTo_OtherList_ShouldPutItOnTopThere_AndKeepTheMood(LibraryStatus from, LibraryStatus to)
    {
        var moodId = Guid.NewGuid();
        var item = LibraryItem.Create(Guid.NewGuid(), Guid.NewGuid(), from, moodId, _added);

        item.MoveTo(to, _later);

        item.Status.Should().Be(to);
        item.ListedAtUtc.Should().Be(_later);
        item.MoodId.Should().Be(moodId);
    }

    [Theory]
    [InlineData(LibraryStatus.Watchlist)]
    [InlineData(LibraryStatus.Watched)]
    public void MoveTo_SameList_ShouldNotChangeItsPosition(LibraryStatus status)
    {
        var item = LibraryItem.Create(Guid.NewGuid(), Guid.NewGuid(), status, null, _added);

        item.MoveTo(status, _later);

        item.ListedAtUtc.Should().Be(_added);
    }
}
