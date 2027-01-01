using Grpc.Core;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Polly.Registry;
using ShuffleSeries.Shared.Core.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Infrastructure.Grpc.Library;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.Services;

internal sealed class LibraryClient(
    LibraryGrpc.LibraryGrpcClient grpcClient,
    IAccessTokenContext accessToken,
    ResiliencePipelineProvider<string> pipelines,
    TimeProvider timeProvider,
    ILogger<LibraryClient> logger) : ILibraryClient
{
    public const string PipelineName = "library";

    // Every deck of cards waits for this, so a library that hangs may not hold it up for long
    private static readonly TimeSpan _maxWait = TimeSpan.FromSeconds(1);

    private readonly ResiliencePipeline _pipeline = pipelines.GetPipeline(PipelineName);

    // Around the whole call, because the resilience handler of the HTTP client never sees the deadline run out.
    // The open circuit lets cards come at once until a single trial call succeeds again.
    public static void Configure(ResiliencePipelineBuilder builder) =>
        builder.AddCircuitBreaker(new CircuitBreakerStrategyOptions
        {
            ShouldHandle = args => ValueTask.FromResult(
                args.Outcome.Exception is RpcException { StatusCode: StatusCode.Unavailable or StatusCode.DeadlineExceeded }),
            FailureRatio = 0.5,
            MinimumThroughput = 5,
            // Short, because under load the successes from before the outage outnumber the failures until they are forgotten
            SamplingDuration = TimeSpan.FromSeconds(3),
            BreakDuration = TimeSpan.FromSeconds(5)
        });

    public async Task<IReadOnlyCollection<Guid>> GetSavedTitleIdsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var saved = await _pipeline.ExecuteAsync(
                async token => await grpcClient.GetSavedTitlesAsync(
                    new GetSavedTitlesRequest(),
                    new Metadata { { "authorization", accessToken.AuthorizationHeader } },
                    timeProvider.GetUtcNow().UtcDateTime.Add(_maxWait),
                    token),
                cancellationToken);

            return [.. saved.WatchlistIds.Concat(saved.WatchedIds).Select(Guid.Parse)];
        }
        catch (BrokenCircuitException)
        {
            return []; // Polly logs once when the circuit opens
        }
        catch (RpcException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning(ex, "The library could not be read ({StatusCode}). Cards are dealt without leaving out saved titles.", ex.StatusCode);
            return [];
        }
    }
}
