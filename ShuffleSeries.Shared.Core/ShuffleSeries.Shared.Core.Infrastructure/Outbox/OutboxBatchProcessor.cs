using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShuffleSeries.Shared.Core.Domain.Outbox;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Infrastructure.Messaging;

namespace ShuffleSeries.Shared.Core.Infrastructure.Outbox;

/// <summary>
/// Çoklu mikroservis pod'larında mükerrer yayınları önleyen (PostgreSQL FOR UPDATE SKIP LOCKED),
/// zehirli mesajları karantinaya alan ve eski işlenmiş mesajları temizleyen merkezi Outbox işleyicisi.
/// </summary>
public static class OutboxBatchProcessor
{
    public const int DefaultMaxRetries = 3;
    public const int DefaultBatchSize = 100;
    public const int DefaultRetentionDays = 7;

    private static long _lastPurgeTicks;
    private static readonly long _purgeIntervalTicks = TimeSpan.FromHours(1).Ticks;

    /// <summary>Publishes the pending messages batch by batch until none is left, RabbitMQ is down or a message fails.</summary>
    public static async Task ProcessBatchAsync(
        DbContext dbContext,
        Assembly domainAssembly,
        TimeProvider timeProvider,
        ILogger logger,
        Func<IDomainEvent, OutboxMessage, CancellationToken, Task<string>> publishDelegate,
        OutboxBatchOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(domainAssembly);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(publishDelegate);

        var effectiveOptions = options ?? OutboxBatchOptions.Default;

        while (await PublishNextBatchAsync(dbContext, domainAssembly, timeProvider, logger, publishDelegate, effectiveOptions, cancellationToken))
        {
            dbContext.ChangeTracker.Clear();
        }

        await TryPurgeProcessedMessagesAsync(dbContext, timeProvider, effectiveOptions.RetentionDays, logger, cancellationToken);
    }

    /// <summary>
    /// True when more messages may be waiting. False after a failed message: it keeps the pause between its retries.
    /// </summary>
    private static async Task<bool> PublishNextBatchAsync(
        DbContext dbContext,
        Assembly domainAssembly,
        TimeProvider timeProvider,
        ILogger logger,
        Func<IDomainEvent, OutboxMessage, CancellationToken, Task<string>> publishDelegate,
        OutboxBatchOptions options,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var messages = await dbContext.Set<OutboxMessage>()
            .FromSqlInterpolated($@"
                SELECT * FROM ""OutboxMessages""
                WHERE ""ProcessedOnUtc"" IS NULL AND ""RetryCount"" < {options.MaxRetries}
                ORDER BY ""OccurredOnUtc""
                LIMIT {options.BatchSize}
                FOR UPDATE SKIP LOCKED")
            .ToListAsync(cancellationToken);

        try
        {
            foreach (var outboxMessage in messages)
            {
                await ProcessSingleMessageAsync(outboxMessage, domainAssembly, timeProvider, logger, publishDelegate, cancellationToken);
            }
        }
        catch (BrokerUnavailableException ex)
        {
            // An outage is not the message's fault: this row and the ones behind it keep their retries for the next run.
            // shortcut: a message that RabbitMQ can never accept would hold up the rows behind it; add a next-attempt time per row if one ever appears.
            logger.LogWarning(ex, "RabbitMQ is unavailable. The remaining outbox messages stay pending until the next run.");
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return messages.Count == options.BatchSize && messages.TrueForAll(m => m.ProcessedOnUtc is not null);
    }

    private static async Task ProcessSingleMessageAsync(
        OutboxMessage outboxMessage,
        Assembly domainAssembly,
        TimeProvider timeProvider,
        ILogger logger,
        Func<IDomainEvent, OutboxMessage, CancellationToken, Task<string>> publishDelegate,
        CancellationToken cancellationToken)
    {
        try
        {
            var eventType = DomainEventTypeCache.Resolve(domainAssembly, outboxMessage.Type);
            if (eventType is null)
            {
                outboxMessage.Error = $"Not found event type: {outboxMessage.Type}";
                outboxMessage.RetryCount++;
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning("Event type {MessageType} not found for outbox message {MessageId}. Retry: {RetryCount}",
                        outboxMessage.Type, outboxMessage.Id, outboxMessage.RetryCount);
                }
                return;
            }

            if (JsonSerializer.Deserialize(outboxMessage.Content, eventType) is not IDomainEvent domainEvent)
            {
                outboxMessage.Error = "The message content could not be deserialized.";
                outboxMessage.RetryCount++;
                if (logger.IsEnabled(LogLevel.Warning))
                {
                    logger.LogWarning("Message content could not be deserialized for outbox message {MessageId}. Retry: {RetryCount}",
                        outboxMessage.Id, outboxMessage.RetryCount);
                }
                return;
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
            var publishTypeName = await publishDelegate(domainEvent, outboxMessage, timeoutCts.Token);

            outboxMessage.ProcessedOnUtc = timeProvider.GetUtcNow().UtcDateTime;
            outboxMessage.Error = null;

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Outbox message {MessageId} of type {MessageType} published successfully as {PublishType}.",
                    outboxMessage.Id,
                    outboxMessage.Type,
                    publishTypeName);
            }
        }
        catch (Exception ex) when (ex is not BrokerUnavailableException)
        {
            outboxMessage.Error = ex.Message;
            outboxMessage.RetryCount++;

            if (logger.IsEnabled(LogLevel.Error))
            {
                logger.LogError(
                    ex,
                    "Failed to process outbox message {MessageId} of type {MessageType}. Retry: {RetryCount}",
                    outboxMessage.Id,
                    outboxMessage.Type,
                    outboxMessage.RetryCount);
            }
        }
    }

    private static async Task TryPurgeProcessedMessagesAsync(
        DbContext dbContext,
        TimeProvider timeProvider,
        int retentionDays,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var nowTicks = timeProvider.GetUtcNow().UtcTicks;
        var lastTicks = Volatile.Read(ref _lastPurgeTicks);
        if (nowTicks - lastTicks < _purgeIntervalTicks)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _lastPurgeTicks, nowTicks, lastTicks) != lastTicks)
        {
            return;
        }

        await PurgeProcessedMessagesAsync(dbContext, timeProvider, retentionDays, logger, cancellationToken);
    }

    private static async Task PurgeProcessedMessagesAsync(
        DbContext dbContext,
        TimeProvider timeProvider,
        int retentionDays,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (retentionDays <= 0)
        {
            return;
        }

        try
        {
            var cutoffUtc = timeProvider.GetUtcNow().AddDays(-retentionDays).UtcDateTime;
            var deletedCount = await dbContext.Set<OutboxMessage>()
                .Where(m => m.ProcessedOnUtc != null && m.ProcessedOnUtc < cutoffUtc)
                .ExecuteDeleteAsync(cancellationToken);

            if (deletedCount > 0 && logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Purged {DeletedCount} processed outbox messages older than {CutoffUtc}.", deletedCount, cutoffUtc);
            }
        }
        catch (Exception ex)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(ex, "Failed to purge old processed outbox messages.");
            }
        }
    }
}
