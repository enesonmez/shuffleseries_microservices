using Microsoft.Extensions.Logging;
using Quartz;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Domain.Enums;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.BackgroundJobs;

[DisallowConcurrentExecution]
public sealed class EnsureShuffleCacheWarmJob(
    IShuffleCacheWarmingService cacheWarmingService,
    IShuffleCandidateIndex candidateIndex,
    ILogger<EnsureShuffleCacheWarmJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var cancellationToken = context?.CancellationToken ?? CancellationToken.None;

        try
        {
            await cacheWarmingService.EnsureWarmedAsync(forceRebuild: false, cancellationToken);

            // Every pod needs its own copy before Redis fails, even if no user has asked it for cards yet.
            foreach (var kind in Enum.GetValues<ShuffleMediaKind>())
            {
                await candidateIndex.GetAsync(kind, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(
                    ex,
                    "Cold-start / periodic cache warming check encountered a transient error; next scheduled cycle will retry.");
            }
        }
    }
}
