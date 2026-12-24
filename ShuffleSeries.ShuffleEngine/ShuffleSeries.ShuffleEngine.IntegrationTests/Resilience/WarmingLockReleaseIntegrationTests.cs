using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Infrastructure.Services;
using ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure;
using StackExchange.Redis;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Resilience;

public class WarmingLockReleaseIntegrationTests(ShuffleEngineApiFactory factory)
    : ShuffleEngineIntegrationTestBase(factory)
{
    private const string LockKey = "shuffleseries:shuffle:lock:warming";

    private IDatabase Redis => Factory.Redis.GetDatabase();

    [Fact]
    public async Task EnsureWarmedAsync_WhenRedisAnswersTooLateAtRelease_ShouldStillRemoveTheLock()
    {
        // Longer than the application's 1 second SyncTimeout
        await WarmAsync(beforeRelease: () => Factory.Redis.GetServers()[0].Execute("CLIENT", "PAUSE", "1500", "ALL"));

        (await Redis.KeyExistsAsync(LockKey)).Should().BeFalse();
    }

    [Fact]
    public async Task EnsureWarmedAsync_WhenAnotherPodOwnsTheLockAtRelease_ShouldLeaveItAlone()
    {
        await WarmAsync(beforeRelease: () => Redis.StringSet(LockKey, "other-pod", TimeSpan.FromSeconds(120)));

        ((string?)await Redis.StringGetAsync(LockKey)).Should().Be("other-pod");
    }

    private async Task WarmAsync(Action beforeRelease)
    {
        using var scope = Factory.Services.CreateScope();
        var service = ActivatorUtilities.CreateInstance<ShuffleCacheWarmingService>(
            scope.ServiceProvider, new BeforeReleaseHook(beforeRelease));

        (await service.EnsureWarmedAsync(forceRebuild: true)).WasSkipped.Should().BeFalse();
    }

    // Invalidate is the last step before the lock is released
    private sealed class BeforeReleaseHook(Action action) : IShuffleCandidateIndex
    {
        public void Invalidate() => action();

        public Task<IReadOnlyList<ShuffleCandidate>> GetAsync(ShuffleMediaKind kind, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ShuffleShowcase GetShowcase(ShuffleMediaKind kind) => throw new NotSupportedException();
    }
}
