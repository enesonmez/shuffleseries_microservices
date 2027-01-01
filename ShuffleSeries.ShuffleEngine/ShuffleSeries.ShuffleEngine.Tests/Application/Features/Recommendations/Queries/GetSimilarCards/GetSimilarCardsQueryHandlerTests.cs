using Moq;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetSimilarCards;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Features.Recommendations.Queries.GetSimilarCards;

public class GetSimilarCardsQueryHandlerTests
{
    private readonly Mock<IShuffleCandidateIndex> _index = new();
    private readonly Mock<IShufflePoolStore> _poolStore = new();
    private readonly Mock<IUserShuffleStateStore> _userState = new();
    private readonly GetSimilarCardsQueryHandler _handler;

    public GetSimilarCardsQueryHandlerTests()
    {
        _index.Setup(x => x.GetAsync(It.IsAny<ShuffleMediaKind>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _userState
            .Setup(x => x.GetActiveCooldownIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        _userState
            .Setup(x => x.GetFeatureVectorAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestCandidates.NoTastes);
        _handler = CreateHandler(isStoreDown: false);
    }

    [Fact]
    public async Task Handle_ShouldDealTitlesOfTheSameKindThatShareAMood()
    {
        var mood = Guid.NewGuid();
        var source = TestCandidates.Create(kind: ShuffleMediaKind.Series, moodIds: [mood]);
        var similar = TestCandidates.Create(kind: ShuffleMediaKind.Series, moodIds: [mood]);
        ShuffleCandidate[] series = [source, similar, TestCandidates.Create(kind: ShuffleMediaKind.Series, moodIds: [Guid.NewGuid()])];
        _index.Setup(x => x.GetAsync(ShuffleMediaKind.Series, It.IsAny<CancellationToken>())).ReturnsAsync(series);
        _poolStore
            .Setup(x => x.GetMediaByIdsAsync(It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid> ids, CancellationToken _) => [.. ids.Select(id => TestSnapshots.Movie(id))]);

        var response = await _handler.Handle(Query(source.Id), CancellationToken.None);

        response.Cards.Should().ContainSingle().Which.Id.Should().Be(similar.Id);
    }

    [Fact]
    public async Task Handle_ForUnknownTitle_ShouldThrowNotFound()
    {
        var act = () => _handler.Handle(Query(Guid.NewGuid()), CancellationToken.None);

        (await act.Should().ThrowAsync<ShuffleItemNotFoundException>()).Which.Code.Should().Be("SHUFFLE_ITEM_NOT_FOUND");
    }

    [Fact]
    public async Task Handle_WhenTheStoreIsDown_ShouldFindTheSourceAmongTitlesWithoutStoredContent()
    {
        var mood = Guid.NewGuid();
        var source = TestCandidates.Create(moodIds: [mood]);
        var similar = TestCandidates.Create(moodIds: [mood]);
        _index
            .Setup(x => x.GetShowcase(ShuffleMediaKind.Movie))
            .Returns(TestSnapshots.Showcase(similar) with { Titles = [source, similar] });

        var response = await CreateHandler(isStoreDown: true).Handle(Query(source.Id), CancellationToken.None);

        response.IsFallback.Should().BeTrue();
        response.Cards.Should().ContainSingle().Which.Id.Should().Be(similar.Id);
    }

    private GetSimilarCardsQueryHandler CreateHandler(bool isStoreDown) =>
        new(_index.Object, new TestStoreGuard(isStoreDown), new ShuffleCardDealer(_poolStore.Object, _userState.Object, new TestLibraryClient()));

    private static GetSimilarCardsQuery Query(Guid mediaId) => new(mediaId, Guid.NewGuid(), "en", "TR", Count: 3, [], []);
}
