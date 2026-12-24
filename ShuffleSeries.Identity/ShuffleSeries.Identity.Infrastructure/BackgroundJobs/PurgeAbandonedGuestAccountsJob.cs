using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Quartz;
using ShuffleSeries.Identity.Domain.Events;
using ShuffleSeries.Identity.Infrastructure.Persistence;
using ShuffleSeries.Shared.Core.Domain.Outbox;

namespace ShuffleSeries.Identity.Infrastructure.BackgroundJobs;

[DisallowConcurrentExecution]
public sealed class PurgeAbandonedGuestAccountsJob : IJob
{
    public const int InactiveDaysThreshold = 60;

    // shortcut: one batch per hourly run (12,000 guests a day) so the outbox stays short, raise it if the backlog keeps growing.
    public const int BatchSize = 500;

    private readonly IdentityDbContext _dbContext;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PurgeAbandonedGuestAccountsJob> _logger;

    public PurgeAbandonedGuestAccountsJob(
        IdentityDbContext dbContext,
        TimeProvider timeProvider,
        ILogger<PurgeAbandonedGuestAccountsJob> logger)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public Task Execute(IJobExecutionContext context) =>
        ExecuteAsync(context.CancellationToken);

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var cutoff = utcNow.AddDays(-InactiveDaysThreshold);

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        // ARRAY(...) runs the subquery exactly once, so LIMIT holds; IN (...) lets the planner repeat it.
        var deletedIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                DELETE FROM "Users"
                WHERE "Id" = ANY(ARRAY(
                    SELECT u."Id" FROM "Users" u
                    WHERE u."IsGuest" AND NOT u."IsDeleted" AND u."CreatedAtUtc" < {cutoff}
                      AND NOT EXISTS (
                          SELECT 1 FROM "RefreshTokens" rt
                          WHERE rt."UserId" = u."Id" AND NOT rt."IsDeleted" AND rt."ExpiresAtUtc" > {cutoff})
                    LIMIT {BatchSize}
                    FOR UPDATE SKIP LOCKED))
                RETURNING "Id"
                """)
            .ToListAsync(cancellationToken);

        if (deletedIds.Count == 0)
        {
            return;
        }

        _dbContext.OutboxMessages.AddRange(deletedIds.Select(userId => new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = nameof(UserAccountDeletedDomainEvent),
            Content = JsonSerializer.Serialize(new UserAccountDeletedDomainEvent(userId, Email: null)),
            OccurredOnUtc = utcNow
        }));

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Purged {Count} abandoned guest accounts older than {Cutoff:u}.", deletedIds.Count, cutoff);
        }
    }
}
