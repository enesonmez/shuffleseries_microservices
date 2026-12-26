using ShuffleSeries.Economy.Domain.Entities;

namespace ShuffleSeries.Economy.Application.Features.Tickets.Responses;

/// <param name="Total">Tickets the user can spend now: <paramref name="Daily"/> plus <paramref name="Earned"/>.</param>
/// <param name="Daily">What is left of today's tickets. For a guest: what is left of the one-time tickets.</param>
/// <param name="Earned">Tickets won by rating. They do not expire and are spent last.</param>
/// <param name="IsUnlimited">True in the honeymoon and with Premium: cards cost nothing.</param>
/// <param name="HoneymoonEndsAtUtc">Set only while the honeymoon runs.</param>
/// <param name="RenewsAtUtc">The next UTC midnight. Empty for a guest, whose tickets are not renewed.</param>
public sealed record TicketBalanceResponse(
    int Total,
    int Daily,
    int Earned,
    bool IsUnlimited,
    DateTime? HoneymoonEndsAtUtc,
    DateTime? RenewsAtUtc)
{
    internal static TicketBalanceResponse From(TicketWallet wallet, DateTime nowUtc) => new(
        wallet.QuotaRemaining + wallet.EarnedTickets,
        wallet.QuotaRemaining,
        wallet.EarnedTickets,
        wallet.IsUnlimitedAt(nowUtc),
        nowUtc < wallet.HoneymoonEndsAtUtc ? wallet.HoneymoonEndsAtUtc : null,
        wallet.IsGuest ? null : nowUtc.Date.AddDays(1));
}
