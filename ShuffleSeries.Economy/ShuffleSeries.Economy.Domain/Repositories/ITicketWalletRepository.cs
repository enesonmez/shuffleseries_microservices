using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Economy.Domain.Repositories;

public interface ITicketWalletRepository : IRepository
{
    Task<TicketWallet?> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    void Add(TicketWallet wallet);

    Task<bool> HasSpentAsync(Guid userId, Guid idempotencyKey, CancellationToken cancellationToken = default);

    void AddSpend(TicketSpend spend);

    Task RemoveSpendsBeforeAsync(Guid userId, DateTime cutoffUtc, CancellationToken cancellationToken = default);

    Task<bool> HasRatedAsync(Guid userId, Guid mediaId, CancellationToken cancellationToken = default);

    void AddRating(RatedMedia rating);

    /// <summary>Deletes the wallet for good, together with the spends and ratings of the user.</summary>
    Task RemoveAsync(Guid userId, CancellationToken cancellationToken = default);
}
