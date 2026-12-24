using Polly;
using Polly.CircuitBreaker;
using Polly.Registry;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Infrastructure.Configuration;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.Services;

internal sealed class RedisStoreGuard(ResiliencePipelineProvider<string> pipelines) : IShuffleStoreGuard
{
    public const string PipelineName = "shuffle-redis";

    private readonly ResiliencePipeline _pipeline = pipelines.GetPipeline(PipelineName);

    // A Redis that hangs answers no call but keeps the connection open, so every request would wait for the timeout.
    // The open circuit skips Redis until a single trial call succeeds again.
    public static void Configure(ResiliencePipelineBuilder builder) =>
        builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
        {
            ShouldHandle = args => ValueTask.FromResult(RedisFailure.Matches(args.Outcome.Exception)),
            FailureRatio = 0.5,
            MinimumThroughput = 5,
            SamplingDuration = TimeSpan.FromSeconds(10),
            BreakDuration = TimeSpan.FromSeconds(15)
        });

    public async Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> action,
        Func<T> fallback,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _pipeline.ExecuteAsync(async token => await action(token), cancellationToken);
        }
        catch (Exception ex) when (ex is BrokenCircuitException or ShufflePoolNotReadyException || RedisFailure.Matches(ex))
        {
            return fallback();
        }
    }
}
