using Moq;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Common.Services;

public class ShuffleCardDealerTests
{
    private readonly Mock<IShufflePoolStore> _poolStore = new();
    private readonly Mock<IUserShuffleStateStore> _userState = new();
    private readonly ShuffleCardDealer _dealer;

    public ShuffleCardDealerTests()
    {
        GivenCooldown();
        GivenTastes(TestCandidates.NoTastes);
        _poolStore
            .Setup(x => x.GetMediaByIdsAsync(It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid> ids, CancellationToken _) => [.. ids.Select(id => TestSnapshots.Movie(id, ("en", "Title")))]);
        _dealer = new ShuffleCardDealer(_poolStore.Object, _userState.Object, new TestLibraryClient());
    }

    [Fact]
    public async Task DealAsync_ForANewUser_ShouldDealTheFirstDeckFromTheSafetyNet()
    {
        var proven = Enumerable.Range(0, 3).Select(_ => TestCandidates.Create(rating: 8.8, votes: 500_000)).ToList();
        ShuffleCandidate[] pool = [.. proven, .. Enumerable.Range(0, 200).Select(_ => TestCandidates.Create(rating: 7.3, votes: 500_000))];

        var response = await _dealer.DealAsync(Deal(pool, count: 3), CancellationToken.None);

        response.Cards.Select(c => c.Id).Should().BeEquivalentTo(proven.Select(p => p.Id));
        response.Exhausted.Should().BeNull();
    }

    [Fact]
    public async Task DealAsync_WhenTheSafetyNetCannotFillTheFirstDeck_ShouldUseTheWholePool()
    {
        ShuffleCandidate[] pool = [TestCandidates.Create(rating: 8.8), TestCandidates.Create(rating: 6.0)];

        var response = await _dealer.DealAsync(Deal(pool, count: 2), CancellationToken.None);

        response.Cards.Should().HaveCount(2);
    }

    [Fact]
    public async Task DealAsync_ShouldSkipCooldownAndCardsTheClientAlreadyHolds()
    {
        var passed = TestCandidates.Create();
        var held = TestCandidates.Create();
        var fresh = TestCandidates.Create();
        GivenCooldown(passed.Id);

        var response = await _dealer.DealAsync(Deal([passed, held, fresh], count: 5, excludeIds: [held.Id]), CancellationToken.None);

        response.Cards.Should().ContainSingle().Which.Id.Should().Be(fresh.Id);
    }

    [Fact]
    public async Task DealAsync_ShouldNotDealSavedTitles_AndStillTreatTheDeckAsTheFirstOne()
    {
        var saved = TestCandidates.Create(rating: 8.8, votes: 500_000);
        var proven = TestCandidates.Create(rating: 8.8, votes: 500_000);
        ShuffleCandidate[] pool = [saved, proven, .. Enumerable.Range(0, 50).Select(_ => TestCandidates.Create(rating: 7.3, votes: 500_000))];
        var dealer = new ShuffleCardDealer(_poolStore.Object, _userState.Object, new TestLibraryClient(saved.Id));

        var response = await dealer.DealAsync(Deal(pool, count: 1), CancellationToken.None);

        response.Cards.Should().ContainSingle().Which.Id.Should().Be(proven.Id);
    }

    [Fact]
    public async Task DealAsync_WhenADrawnTitleWasJustDeleted_ShouldStillFillTheDeck()
    {
        var pool = Enumerable.Range(0, 5).Select(_ => TestCandidates.Create()).ToArray();
        _poolStore
            .Setup(x => x.GetMediaByIdsAsync(It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid> ids, CancellationToken _) => [.. ids.Skip(1).Select(id => TestSnapshots.Movie(id))]);

        var response = await _dealer.DealAsync(Deal(pool, count: 3), CancellationToken.None);

        response.Cards.Should().HaveCount(3);
    }

    [Fact]
    public async Task DealAsync_WhenNoCardsAreLeft_ShouldSuggestTheNearestMoodAndOtherPlatforms()
    {
        var (netflix, prime) = (Guid.NewGuid(), Guid.NewGuid());
        var (mindBending, thrilling) = (Guid.NewGuid(), Guid.NewGuid());
        var passed = TestCandidates.Create(platformIds: [netflix], moodIds: [mindBending, thrilling]);
        ShuffleCandidate[] pool =
        [
            passed,
            TestCandidates.Create(platformIds: [netflix], moodIds: [thrilling]),
            TestCandidates.Create(platformIds: [prime], moodIds: [mindBending])
        ];
        GivenCooldown(passed.Id);
        var deal = Deal(pool, count: 3) with { Filter = TestCandidates.AnyTitle with { PlatformIds = [netflix], MoodId = mindBending } };

        var response = await _dealer.DealAsync(deal, CancellationToken.None);

        response.Cards.Should().BeEmpty();
        response.Exhausted.Should().Be(new ShuffleExhaustedResponse(thrilling, 1, 1));
    }

    [Fact]
    public async Task DealAsync_WhenSimilarTitlesRunOut_ShouldCountOnlySimilarTitlesOnOtherPlatforms()
    {
        var mood = Guid.NewGuid();
        var source = TestCandidates.Create(moodIds: [mood]);
        ShuffleCandidate[] pool =
        [
            source,
            TestCandidates.Create(moodIds: [mood], platformIds: [Guid.NewGuid()]),
            TestCandidates.Create(moodIds: [Guid.NewGuid()], platformIds: [Guid.NewGuid()])
        ];
        var deal = Deal(pool, count: 3) with
        {
            Filter = TestCandidates.AnyTitle with { PlatformIds = [Guid.NewGuid()] },
            SimilarTo = source
        };

        var response = await _dealer.DealAsync(deal, CancellationToken.None);

        response.Exhausted.Should().Be(new ShuffleExhaustedResponse(null, 0, 1));
    }

    [Fact]
    public void DealFromShowcase_ShouldApplyFiltersWithoutCallingTheStore()
    {
        var netflix = Guid.NewGuid();
        var wanted = TestCandidates.Create(platformIds: [netflix]);
        var held = TestCandidates.Create(platformIds: [netflix]);
        var elsewhere = TestCandidates.Create(platformIds: [Guid.NewGuid()]);
        var deal = Deal([], count: 5) with
        {
            Filter = TestCandidates.AnyTitle with { PlatformIds = [netflix], ExcludedIds = new HashSet<Guid> { held.Id } }
        };

        var response = ShuffleCardDealer.DealFromShowcase(deal, [TestSnapshots.Showcase(wanted, held, elsewhere)]);

        response.IsFallback.Should().BeTrue();
        response.Cards.Should().ContainSingle().Which.Id.Should().Be(wanted.Id);
        _poolStore.VerifyNoOtherCalls();
    }

    [Fact]
    public void DealFromShowcase_WhenNothingMatches_ShouldStillExplainWhatToLoosen()
    {
        var elsewhere = TestCandidates.Create(platformIds: [Guid.NewGuid()]);
        var deal = Deal([], count: 1) with { Filter = TestCandidates.AnyTitle with { PlatformIds = [Guid.NewGuid()] } };

        var response = ShuffleCardDealer.DealFromShowcase(deal, [TestSnapshots.Showcase(elsewhere)]);

        response.Cards.Should().BeEmpty();
        response.Exhausted.Should().Be(new ShuffleExhaustedResponse(null, 0, 1));
    }

    private static ShuffleDeal Deal(ShuffleCandidate[] pool, int count, Guid[]? excludeIds = null) =>
        new(Guid.NewGuid(), "en", count, pool, TestCandidates.AnyTitle with { ExcludedIds = new HashSet<Guid>(excludeIds ?? []) });

    private void GivenCooldown(params Guid[] ids) =>
        _userState
            .Setup(x => x.GetActiveCooldownIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>(ids));

    private void GivenTastes(UserFeatureVector tastes) =>
        _userState
            .Setup(x => x.GetFeatureVectorAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(tastes);
}
