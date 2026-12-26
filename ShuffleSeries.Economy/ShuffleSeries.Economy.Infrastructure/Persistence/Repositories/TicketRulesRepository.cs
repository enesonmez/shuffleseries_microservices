using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Economy.Domain.Repositories;

namespace ShuffleSeries.Economy.Infrastructure.Persistence.Repositories;

internal sealed class TicketRulesRepository(EconomyDbContext context, IMemoryCache cache, TimeProvider timeProvider) : ITicketRulesRepository
{
    // Read by every balance and spend, changed a few times a year. New rules are in force on every pod after at most this long.
    private static readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(1);

    public async Task<TicketRules> GetCurrentAsync(CancellationToken cancellationToken = default) =>
        (await cache.GetOrCreateAsync(nameof(TicketRules), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheDuration;

            var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
            return await context.TicketRules.AsNoTracking()
                .Where(x => x.EffectiveFromUtc <= nowUtc)
                .OrderByDescending(x => x.EffectiveFromUtc)
                .FirstAsync(cancellationToken);
        }))!;
}
