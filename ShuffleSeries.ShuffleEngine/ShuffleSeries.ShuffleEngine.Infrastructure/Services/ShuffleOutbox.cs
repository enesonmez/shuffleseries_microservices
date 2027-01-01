using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Infrastructure.Persistence;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.Services;

internal sealed class ShuffleOutbox(ShuffleEngineDbContext context, TimeProvider timeProvider) : IShuffleOutbox
{
    public Task AddOnceAsync(Guid eventId, IDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var type = domainEvent.GetType();
        var content = JsonSerializer.Serialize(domainEvent, type);

        return context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "OutboxMessages" ("Id", "Type", "Content", "OccurredOnUtc")
            VALUES ({eventId}, {type.Name}, {content}::jsonb, {timeProvider.GetUtcNow().UtcDateTime})
            ON CONFLICT ("Id") DO NOTHING
            """,
            cancellationToken);
    }
}
