using Moq;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetShuffleCards;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Features.Recommendations.Queries.GetShuffleCards;

public class GetShuffleCardsQueryHandlerTests
{
    private readonly Mock<IShuffleCandidateIndex> _index = new();
    private readonly Mock<IShufflePoolStore> _poolStore = new();
    private readonly Mock<IUserShuffleStateStore> _userState = new();
    private readonly GetShuffleCardsQueryHandler _handler;

    public GetShuffleCardsQueryHandlerTests()
    {
        _index.Setup(x => x.GetAsync(It.IsAny<ShuffleMediaKind>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _userState
            .Setup(x => x.GetActiveCooldownIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());
        _userState
            .Setup(x => x.GetFeatureVectorAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestCandidates.NoTastes);
        _poolStore
            .Setup(x => x.GetMediaByIdsAsync(It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid> ids, CancellationToken _) => [.. ids.Select(id => TestSnapshots.Movie(id))]);
        _poolStore
            .Setup(x => x.GetEpisodesByIdsAsync(It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid> ids, CancellationToken _) => [.. ids.Select(id => TestSnapshots.Episode(id, Guid.NewGuid()))]);

        _handler = new GetShuffleCardsQueryHandler(
            _index.Object,
            _userState.Object,
            new ShuffleCardDealer(_poolStore.Object, _userState.Object),
            TimeProvider.System);
    }

    // stored entitlement: null = no record, otherwise whether it is premium
    [Theory]
    [InlineData(ShuffleMode.VipWeekend, null, false, null, false)]
    [InlineData(ShuffleMode.VipWeekend, null, true, null, true)]
    [InlineData(ShuffleMode.VipWeekend, null, false, true, true)]
    [InlineData(ShuffleMode.VipWeekend, null, true, false, false)]
    [InlineData(ShuffleMode.Movies, 8.0, false, null, false)]
    [InlineData(ShuffleMode.Movies, 8.0, true, null, true)]
    [InlineData(ShuffleMode.Movies, null, false, null, true)]
    public async Task Handle_ShouldLimitVipWeekendAndRatingFilterToPremium_TrustingTheStoredEntitlementFirst(
        ShuffleMode mode,
        double? minRating,
        bool hasClaim,
        bool? storedPremium,
        bool isAllowed)
    {
        if (storedPremium is { } isPremium)
        {
            _userState
                .Setup(x => x.GetEntitlementAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new UserShuffleEntitlement(Guid.NewGuid(), isPremium, "monthly", null, 1, DateTime.UtcNow));
        }

        var act = () => _handler.Handle(Query(mode) with { MinRating = minRating, HasPremiumClaim = hasClaim }, CancellationToken.None);

        if (isAllowed)
        {
            await act.Should().NotThrowAsync();
        }
        else
        {
            (await act.Should().ThrowAsync<PremiumRequiredException>()).Which.Code.Should().Be("PREMIUM_REQUIRED");
        }
    }

    [Fact]
    public async Task Handle_ForVipWeekend_ShouldMixMoviesAndSeriesFromTheSafetyNetOnly()
    {
        var movie = TestCandidates.Create(rating: 8.8);
        var series = TestCandidates.Create(rating: 8.7, kind: ShuffleMediaKind.Series);
        GivenPool(ShuffleMediaKind.Movie, movie, TestCandidates.Create(rating: 6.0));
        GivenPool(ShuffleMediaKind.Series, series);

        var response = await _handler.Handle(Query(ShuffleMode.VipWeekend) with { HasPremiumClaim = true }, CancellationToken.None);

        response.Cards.Select(c => c.Id).Should().BeEquivalentTo([movie.Id, series.Id]);
    }

    [Fact]
    public async Task Handle_ForSeriesEpisodes_ShouldDealOnlyEpisodesOfThatSeries()
    {
        var series = TestCandidates.Create(kind: ShuffleMediaKind.Series);
        var episode = TestCandidates.Create(kind: ShuffleMediaKind.StandaloneEpisode, seriesId: series.Id);
        GivenPool(ShuffleMediaKind.Series, series);
        GivenPool(
            ShuffleMediaKind.StandaloneEpisode,
            episode,
            TestCandidates.Create(kind: ShuffleMediaKind.StandaloneEpisode, seriesId: Guid.NewGuid()));

        var response = await _handler.Handle(Query(ShuffleMode.SeriesEpisodes) with { SeriesId = series.Id }, CancellationToken.None);

        response.Cards.Should().ContainSingle().Which.Id.Should().Be(episode.Id);
    }

    [Fact]
    public async Task Handle_ForUnknownSeries_ShouldThrowNotFound()
    {
        var act = () => _handler.Handle(Query(ShuffleMode.SeriesEpisodes) with { SeriesId = Guid.NewGuid() }, CancellationToken.None);

        await act.Should().ThrowAsync<ShuffleItemNotFoundException>();
    }

    private static GetShuffleCardsQuery Query(ShuffleMode mode) =>
        new(mode, Guid.NewGuid(), HasPremiumClaim: false, "en", Count: 5, [], []);

    private void GivenPool(ShuffleMediaKind kind, params ShuffleCandidate[] candidates) =>
        _index.Setup(x => x.GetAsync(kind, It.IsAny<CancellationToken>())).ReturnsAsync(candidates);
}
