using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Features.CacheSync.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Infrastructure.BackgroundJobs;

namespace ShuffleSeries.ShuffleEngine.Tests.Infrastructure.BackgroundJobs;

public class EnsureShuffleCacheWarmJobTests
{
    private readonly Mock<IShuffleCandidateIndex> _candidateIndex = new();

    [Fact]
    public async Task Execute_ShouldWarmRedisAndLoadEveryPoolIntoThisPod()
    {
        var warmMock = new Mock<IShuffleCacheWarmingService>();
        warmMock.Setup(x => x.EnsureWarmedAsync(false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WarmShuffleCacheResponse(true, 1, 1, 1, 3, 1, DateTime.UtcNow));

        var job = new EnsureShuffleCacheWarmJob(warmMock.Object, _candidateIndex.Object, NullLogger<EnsureShuffleCacheWarmJob>.Instance);
        await job.Execute(Mock.Of<IJobExecutionContext>());

        warmMock.Verify(x => x.EnsureWarmedAsync(false, It.IsAny<CancellationToken>()), Times.Once);
        foreach (var kind in Enum.GetValues<ShuffleMediaKind>())
        {
            _candidateIndex.Verify(x => x.GetAsync(kind, It.IsAny<CancellationToken>()), Times.Once);
        }
    }

    [Fact]
    public async Task Execute_WhenCatalogSyncFailsTransiently_ShouldSwallowWithoutCrashingScheduler()
    {
        var warmMock = new Mock<IShuffleCacheWarmingService>();
        warmMock.Setup(x => x.EnsureWarmedAsync(false, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new CatalogSyncFailedException("Catalog booting"));

        var job = new EnsureShuffleCacheWarmJob(warmMock.Object, _candidateIndex.Object, NullLogger<EnsureShuffleCacheWarmJob>.Instance);

        var act = async () => await job.Execute(Mock.Of<IJobExecutionContext>());
        await act.Should().NotThrowAsync();
    }
}
