using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Economy.Domain.Repositories;

namespace ShuffleSeries.Economy.Infrastructure.Persistence.Repositories;

internal sealed class TicketWalletRepository(EconomyDbContext context) : ITicketWalletRepository
{
    public Task<TicketWallet?> GetAsync(Guid userId, CancellationToken cancellationToken = default) =>
        context.TicketWallets.FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

    public void Add(TicketWallet wallet) => context.TicketWallets.Add(wallet);

    public Task<bool> HasSpentAsync(Guid userId, Guid idempotencyKey, CancellationToken cancellationToken = default) =>
        context.TicketSpends.AnyAsync(x => x.UserId == userId && x.IdempotencyKey == idempotencyKey, cancellationToken);

    public void AddSpend(TicketSpend spend) => context.TicketSpends.Add(spend);

    public Task RemoveSpendsBeforeAsync(Guid userId, DateTime cutoffUtc, CancellationToken cancellationToken = default) =>
        context.TicketSpends
            .Where(x => x.UserId == userId && x.SpentAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);

    public Task<bool> HasRatedAsync(Guid userId, Guid mediaId, CancellationToken cancellationToken = default) =>
        context.RatedMedia.AnyAsync(x => x.UserId == userId && x.MediaId == mediaId, cancellationToken);

    public void AddRating(RatedMedia rating) => context.RatedMedia.Add(rating);

    // The foreign keys delete the spends and ratings in the same statement
    public Task RemoveAsync(Guid userId, CancellationToken cancellationToken = default) =>
        context.TicketWallets
            .Where(x => x.Id == userId)
            .ExecuteDeleteAsync(cancellationToken);
}
