using Moq;
using ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetSavedTitles;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Tests.Application.Features.Library.Queries.GetSavedTitles;

public class GetSavedTitlesQueryHandlerTests
{
    [Fact]
    public async Task Handle_ShouldKeepTheTwoListsApart()
    {
        var (userId, listed, watched) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var items = new Mock<ILibraryItemRepository>();
        items
            .Setup(i => i.GetMediaIdsAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([(watched, LibraryStatus.Watched), (listed, LibraryStatus.Watchlist)]);

        var saved = await new GetSavedTitlesQueryHandler(items.Object).Handle(new GetSavedTitlesQuery(userId), CancellationToken.None);

        saved.WatchlistIds.Should().Equal(listed);
        saved.WatchedIds.Should().Equal(watched);
    }

    [Fact]
    public void Validator_ShouldRequireAUser()
    {
        var validator = new GetSavedTitlesQueryValidator();

        validator.Validate(new GetSavedTitlesQuery(Guid.Empty)).IsValid.Should().BeFalse();
        validator.Validate(new GetSavedTitlesQuery(Guid.NewGuid())).IsValid.Should().BeTrue();
    }
}
