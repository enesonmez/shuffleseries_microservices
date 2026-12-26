using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Economy.Domain.Repositories;

namespace ShuffleSeries.Economy.Application.Common.Services;

/// <summary>Loads a wallet as it is right now: opened on first use, matched with the token, with today's quota.</summary>
public sealed class TicketWalletProvider(ITicketWalletRepository wallets, ITicketRulesRepository rulesRepository)
{
    // A phone may send its waiting requests on the next start, days later
    private static readonly TimeSpan _idempotencyKeyLifetime = TimeSpan.FromDays(30);

    /// <summary>The caller saves the changes.</summary>
    public async Task<TicketWallet> GetCurrentAsync(
        Guid userId,
        bool isGuest,
        bool isPremium,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var rules = await rulesRepository.GetCurrentAsync(cancellationToken);
        var wallet = await wallets.GetAsync(userId, cancellationToken);
        if (wallet is null)
        {
            wallet = TicketWallet.Open(userId, isGuest, isPremium, rules, nowUtc);
            wallets.Add(wallet);
        }
        else if (wallet.Sync(isGuest, isPremium, rules, nowUtc))
        {
            await wallets.RemoveSpendsBeforeAsync(userId, nowUtc - _idempotencyKeyLifetime, cancellationToken);
        }

        return wallet;
    }
}
