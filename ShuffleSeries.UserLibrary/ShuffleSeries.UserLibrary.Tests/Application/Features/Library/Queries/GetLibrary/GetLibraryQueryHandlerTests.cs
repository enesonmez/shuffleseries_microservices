using Moq;
using ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetLibrary;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Tests.Application.Features.Library.Queries.GetLibrary;

public class GetLibraryQueryHandlerTests
{
    [Theory]
    [InlineData(LibraryStatus.Watchlist, 0, 3)]
    [InlineData(LibraryStatus.Watchlist, 2, 1)]
    [InlineData(LibraryStatus.Watchlist, 3, 0)]
    [InlineData(LibraryStatus.Watchlist, 40, 0)]
    [InlineData(LibraryStatus.Watched, 0, null)]
    public async Task ItemsNeededForShuffle_ShouldCountDownToThree_OnlyForTheWatchlist(
        LibraryStatus status,
        int totalCount,
        int? expected)
    {
        var items = new Mock<ILibraryItemRepository>();
        items
            .Setup(i => i.GetPageAsync(It.IsAny<Guid>(), status, LibraryMediaKind.Movie, 2, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([], totalCount));
        var query = new GetLibraryQuery(Guid.NewGuid(), status, "tr", "TR")
        {
            Kind = LibraryMediaKind.Movie,
            PageNumber = 2,
            PageSize = 20
        };

        var page = await new GetLibraryQueryHandler(items.Object).Handle(query, CancellationToken.None);

        page.ItemsNeededForShuffle.Should().Be(expected);
        page.TotalCount.Should().Be(totalCount);
        page.PageNumber.Should().Be(2);
        page.PageSize.Should().Be(20);
    }
}
