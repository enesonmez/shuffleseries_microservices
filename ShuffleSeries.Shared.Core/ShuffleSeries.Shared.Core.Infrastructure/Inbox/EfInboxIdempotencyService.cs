using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ShuffleSeries.Shared.Core.Application.Common.Interfaces;
using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.Shared.Core.Infrastructure.Inbox;

internal sealed class EfInboxIdempotencyService<TDbContext>(
    TDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<EfInboxIdempotencyService<TDbContext>> logger) : IInboxIdempotencyService
    where TDbContext : DbContext
{
    public Task<bool> ExecuteIdempotentAsync<TEvent>(
        TEvent integrationEvent,
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent =>
        InboxProcessor.ExecuteIdempotentAsync(
            dbContext,
            integrationEvent,
            timeProvider,
            logger,
            action,
            InboxOptions.Default,
            cancellationToken);
}
