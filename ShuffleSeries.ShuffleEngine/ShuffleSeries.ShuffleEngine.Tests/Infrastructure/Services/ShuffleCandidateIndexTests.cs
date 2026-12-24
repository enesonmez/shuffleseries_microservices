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

    private void GivenPool(params ShuffleCandidate[] candidates) =>
        _poolStore
            .Setup(x => x.GetCandidatesAsync(ShuffleMediaKind.Movie, It.IsAny<CancellationToken>()))
            .ReturnsAsync(candidates);

    private void VerifyLoads(int times) =>
        _poolStore.Verify(x => x.GetCandidatesAsync(ShuffleMediaKind.Movie, It.IsAny<CancellationToken>()), Times.Exactly(times));
}
