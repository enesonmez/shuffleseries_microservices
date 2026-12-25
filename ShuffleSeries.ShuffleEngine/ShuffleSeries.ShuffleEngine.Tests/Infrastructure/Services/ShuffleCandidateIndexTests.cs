using Moq;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Infrastructure.Services;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Infrastructure.Services;

public class ShuffleCandidateIndexTests
{
    private readonly Mock<IShufflePoolStore> _poolStore = new();
    private readonly Mock<TimeProvider> _clock = new();
    private readonly ShuffleCandidateIndex _index;
    private DateTimeOffset _now = DateTimeOffset.UtcNow;

    public ShuffleCandidateIndexTests()
    {
        _clock.Setup(x => x.GetUtcNow()).Returns(() => _now);
        _poolStore
            .Setup(x => x.GetMediaByIdsAsync(It.IsAny<IReadOnlyList<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Guid> ids, CancellationToken _) => [.. ids.Select(id => TestSnapshots.Movie(id))]);
        _index = new ShuffleCandidateIndex(_poolStore.Object, _clock.Object);
    }

    [Fact]
    public async Task GetAsync_ShouldReadRedisOncePerMinute_AndAgainAfterInvalidate()
    {
        GivenPool(TestCandidates.Create());

        await _index.GetAsync(ShuffleMediaKind.Movie);
        _now += TimeSpan.FromSeconds(59);
        await _index.GetAsync(ShuffleMediaKind.Movie);
        VerifyLoads(1);

        _now += TimeSpan.FromSeconds(2);
        await _index.GetAsync(ShuffleMediaKind.Movie);
        VerifyLoads(2);

        _index.Invalidate();
        await _index.GetAsync(ShuffleMediaKind.Movie);
        VerifyLoads(3);
    }

    [Fact]
    public async Task GetAsync_WhenManyRequestsArriveTogether_ShouldLoadOnlyOnce()
    {
        var release = new TaskCompletionSource<IReadOnlyList<ShuffleCandidate>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _poolStore.Setup(x => x.GetCandidatesAsync(ShuffleMediaKind.Movie, It.IsAny<CancellationToken>())).Returns(release.Task);

        var requests = Enumerable.Range(0, 50).Select(_ => _index.GetAsync(ShuffleMediaKind.Movie)).ToList();
        release.SetResult([TestCandidates.Create()]);
        await Task.WhenAll(requests);

        VerifyLoads(1);
    }

    [Fact]
    public async Task GetAsync_WhenThePoolWasNeverFilled_ShouldReportNotReady_AndRecoverOnTheNextCall()
    {
        GivenPool();

        var act = () => _index.GetAsync(ShuffleMediaKind.Movie);
        (await act.Should().ThrowAsync<ShufflePoolNotReadyException>()).Which.Code.Should().Be("SHUFFLE_POOL_NOT_READY");

        GivenPool(TestCandidates.Create());
        (await _index.GetAsync(ShuffleMediaKind.Movie)).Should().HaveCount(1);
    }

    [Fact]
    public async Task GetAsync_WhenTheCatalogSimplyHasNoSuchTitles_ShouldReturnAnEmptyPool()
    {
        GivenPool();
        _poolStore.Setup(x => x.IsPoolWarmedAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        (await _index.GetAsync(ShuffleMediaKind.Movie)).Should().BeEmpty();
    }

    [Fact]
    public async Task GetShowcase_ShouldKeepTheContentOfTheHundredBestTitles()
    {
        var titles = Enumerable.Range(0, 150).Select(i => TestCandidates.Create(baseScore: i / 15.0)).ToArray();
        GivenPool(titles);

        await _index.GetAsync(ShuffleMediaKind.Movie);

        var showcase = _index.GetShowcase(ShuffleMediaKind.Movie);
        showcase.Titles.Should().HaveCount(150);
        showcase.Featured.Should().BeEquivalentTo(titles.Skip(50));
        showcase.Media.Keys.Should().BeEquivalentTo(titles.Skip(50).Select(t => t.Id));
    }

    [Fact]
    public async Task GetShowcase_ShouldKeepTitlesOfASmallCountry_ThatNeverReachTheTopHundred()
    {
        var big = Enumerable.Range(0, 150).Select(_ => TestCandidates.Create(baseScore: 9)).ToArray();
        var small = TestCandidates.Create(baseScore: 1, country: "DE");
        GivenPool([.. big, small]);

        await _index.GetAsync(ShuffleMediaKind.Movie);

        _index.GetShowcase(ShuffleMediaKind.Movie).Featured.Should().HaveCount(101).And.Contain(small);
    }

    [Fact]
    public async Task GetShowcase_ShouldSurviveInvalidationExpiryAndFailedReloads()
    {
        GivenPool(TestCandidates.Create());
        await _index.GetAsync(ShuffleMediaKind.Movie);
        _index.Invalidate();
        _now += TimeSpan.FromHours(5);
        _poolStore
            .Setup(x => x.GetCandidatesAsync(ShuffleMediaKind.Movie, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException());

        await _index.Invoking(i => i.GetAsync(ShuffleMediaKind.Movie)).Should().ThrowAsync<TimeoutException>();

        _index.GetShowcase(ShuffleMediaKind.Movie).Featured.Should().HaveCount(1);
    }

    [Fact]
    public void GetShowcase_WhenThisPodNeverLoadedThePool_ShouldReportNotReady() =>
        _index.Invoking(i => i.GetShowcase(ShuffleMediaKind.Movie)).Should().Throw<ShufflePoolNotReadyException>();

    [Fact]
    public async Task GetAsync_WhileAnotherRequestReloads_ShouldReturnTheOldDataInsteadOfWaiting()
    {
        var old = TestCandidates.Create();
        GivenPool(old);
        await _index.GetAsync(ShuffleMediaKind.Movie);
        _index.Invalidate();
        var slowReload = new TaskCompletionSource<IReadOnlyList<ShuffleCandidate>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _poolStore.Setup(x => x.GetCandidatesAsync(ShuffleMediaKind.Movie, It.IsAny<CancellationToken>())).Returns(slowReload.Task);

        var reloading = _index.GetAsync(ShuffleMediaKind.Movie);
        var meanwhile = await _index.GetAsync(ShuffleMediaKind.Movie).WaitAsync(TimeSpan.FromSeconds(5));
        slowReload.SetResult([TestCandidates.Create(), TestCandidates.Create()]);

        meanwhile.Should().Equal(old);
        (await reloading).Should().HaveCount(2);
    }

    private void GivenPool(params ShuffleCandidate[] candidates) =>
        _poolStore
            .Setup(x => x.GetCandidatesAsync(ShuffleMediaKind.Movie, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidates);

    private void VerifyLoads(int times) =>
        _poolStore.Verify(x => x.GetCandidatesAsync(ShuffleMediaKind.Movie, It.IsAny<CancellationToken>()), Times.Exactly(times));
}
