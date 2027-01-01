using System.Reflection;
using Microsoft.Extensions.Logging;
using Quartz;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.Shared.Core.Domain.Outbox;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Infrastructure.Messaging;
using ShuffleSeries.Shared.Core.Infrastructure.Outbox;
using ShuffleSeries.ShuffleEngine.Domain.Events;
using ShuffleSeries.ShuffleEngine.Infrastructure.Persistence;
using Wolverine;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.BackgroundJobs;

[DisallowConcurrentExecution]
public sealed class ProcessOutboxMessagesJob(
    ShuffleEngineDbContext dbContext,
    IMessageBus messageBus,
    TimeProvider timeProvider,
    ILogger<ProcessOutboxMessagesJob> logger) : IJob
{
    private static readonly Assembly _domainAssembly = typeof(CardSwipedDomainEvent).Assembly;

    public Task Execute(IJobExecutionContext context) =>
        OutboxBatchProcessor.ProcessBatchAsync(
            dbContext,
            _domainAssembly,
            timeProvider,
            logger,
            PublishIntegrationEventAsync,
            new OutboxBatchOptions(RetentionDays: 1), // one row per swipe: a week of them would fill the disk
            context?.CancellationToken ?? CancellationToken.None);

    private async Task<string> PublishIntegrationEventAsync(
        IDomainEvent domainEvent,
        OutboxMessage outboxMessage,
        CancellationToken cancellationToken)
    {
        if (domainEvent is not CardSwipedDomainEvent swiped)
        {
            throw new InvalidOperationException($"Domain event '{domainEvent.GetType().Name}' has no mapped integration event contract.");
        }

        await messageBus.PublishConfirmedAsync(
            new ShuffleSwipedEvent(outboxMessage.Id, swiped.UserId, swiped.MediaId, swiped.Action, outboxMessage.OccurredOnUtc),
            cancellationToken);
        return nameof(ShuffleSwipedEvent);
    }
}
