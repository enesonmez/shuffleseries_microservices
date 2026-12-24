using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Registry;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Infrastructure.Services;
using StackExchange.Redis;

namespace ShuffleSeries.ShuffleEngine.Tests.Infrastructure.Services;

public class RedisStoreGuardTests
{
    private readonly RedisStoreGuard _guard = new(
        new ServiceCollection()
            .AddResiliencePipeline(RedisStoreGuard.PipelineName, RedisStoreGuard.Configure)
            .BuildServiceProvider()
            .GetRequiredService<ResiliencePipelineProvider<string>>());

    public static TheoryData<Exception> StoreFailures =>
    [
        new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"),
        new RedisTimeoutException("hangs", CommandStatus.Unknown),
        new ShufflePoolNotReadyException()
    ];

    [Theory]
    [MemberData(nameof(StoreFailures), DisableDiscoveryEnumeration = true)]
    public async Task ExecuteAsync_WhenTheStoreFails_ShouldUseTheFallback(Exception failure) =>
        (await RunAsync(() => throw failure)).Should().Be("fallback");

    [Fact]
    public async Task ExecuteAsync_WhenTheStoreWorks_ShouldReturnItsResult() =>
        (await RunAsync(() => "store")).Should().Be("store");

    [Fact]
    public async Task ExecuteAsync_ForBusinessErrors_ShouldNeitherFallBackNorOpenTheCircuit()
    {
        for (var i = 0; i < 20; i++)
        {
            var act = () => RunAsync(() => throw new ShuffleItemNotFoundException(Guid.NewGuid()));
            await act.Should().ThrowAsync<ShuffleItemNotFoundException>();
        }

        (await RunAsync(() => "store")).Should().Be("store");
    }

    [Fact]
    public async Task ExecuteAsync_AfterRepeatedStoreFailures_ShouldStopCallingTheStore()
    {
        var calls = 0;
        for (var i = 0; i < 20; i++)
        {
            await RunAsync(() =>
            {
                calls++;
                throw new RedisTimeoutException("hangs", CommandStatus.Unknown);
            });
        }

        calls.Should().Be(5, "the circuit opens after five failures and the remaining requests go straight to the fallback");
    }

    private Task<string> RunAsync(Func<string> action) =>
        _guard.ExecuteAsync(_ => Task.FromResult(action()), () => "fallback", CancellationToken.None);
}
