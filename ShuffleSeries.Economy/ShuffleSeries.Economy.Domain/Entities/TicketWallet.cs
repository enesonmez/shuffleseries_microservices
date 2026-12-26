using ShuffleSeries.Economy.Domain.Enums;
using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.Economy.Domain.Entities;

/// <summary>The tickets of one user. Its Id is the UserId, which stays the same when a guest creates an account.</summary>
public sealed class TicketWallet : AggregateRoot
{
    private TicketWallet()
    {
    }

    private TicketWallet(Guid userId) : base(userId)
    {
    }

    public bool IsGuest { get; private set; }

    /// <summary>As the last token of the user said. Ratings arrive without a token and need it.</summary>
    public bool IsPremium { get; private set; }

    /// <summary>Empty for a guest. Fixed when the honeymoon starts, so a later rule change cannot shorten it.</summary>
    public DateTime? HoneymoonEndsAtUtc { get; private set; }

    /// <summary>Tickets of <see cref="QuotaDate"/> for an account, the one-time tickets for a guest.</summary>
    public int QuotaRemaining { get; private set; }

    public DateOnly QuotaDate { get; private set; }

    /// <summary>Tickets won by rating. They do not expire.</summary>
    public int EarnedTickets { get; private set; }

    /// <summary>Ratings counted towards the next reward.</summary>
    public int RatingProgress { get; private set; }

    public int RatingTicketsToday { get; private set; }

    public static TicketWallet Open(Guid userId, bool isGuest, bool isPremium, TicketRules rules, DateTime nowUtc)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        var wallet = new TicketWallet(userId) { IsGuest = isGuest, IsPremium = isPremium };
        if (isGuest)
        {
            wallet.QuotaRemaining = rules.GuestTickets;
            wallet.QuotaDate = DateOnly.FromDateTime(nowUtc);
        }
        else
        {
            wallet.StartAccount(rules, nowUtc);
        }

        return wallet;
    }

    public bool IsUnlimitedAt(DateTime nowUtc) => IsPremium || nowUtc < HoneymoonEndsAtUtc;

    /// <summary>Applies what the user's token says and renews the daily quota.</summary>
    /// <returns>True when a new quota started.</returns>
    public bool Sync(bool isGuest, bool isPremium, TicketRules rules, DateTime nowUtc)
    {
        IsPremium = isPremium;

        // The token knows about a new account seconds before the event of Identity does. An account never becomes a guest again.
        if (IsGuest && !isGuest)
        {
            IsGuest = false;
            StartAccount(rules, nowUtc);
            return true;
        }

        return RenewQuota(rules, nowUtc);
    }

    public TicketSpendResult TrySpend(DateTime nowUtc)
    {
        if (IsUnlimitedAt(nowUtc))
            return TicketSpendResult.Free;

        // The quota first: it is lost at midnight, earned tickets are not
        if (QuotaRemaining > 0)
        {
            QuotaRemaining--;
            return TicketSpendResult.Charged;
        }

        if (EarnedTickets > 0)
        {
            EarnedTickets--;
            return TicketSpendResult.Charged;
        }

        return TicketSpendResult.Insufficient;
    }

    /// <summary>Counts a title rated for the first time. Guests and users without a ticket limit earn nothing.</summary>
    public void CountRating(TicketRules rules, DateTime nowUtc)
    {
        if (IsGuest || IsUnlimitedAt(nowUtc))
            return;

        RenewQuota(rules, nowUtc);

        if (RatingTicketsToday + rules.TicketsPerReward > rules.MaxRatingTicketsPerDay)
            return;

        RatingProgress++;
        if (RatingProgress < rules.RatingsPerReward)
            return;

        RatingProgress = 0;
        EarnedTickets += rules.TicketsPerReward;
        RatingTicketsToday += rules.TicketsPerReward;
    }

    private void StartAccount(TicketRules rules, DateTime nowUtc)
    {
        // Whole microseconds, as PostgreSQL stores them: otherwise the first answer differs from all later ones
        var startUtc = nowUtc.AddTicks(-(nowUtc.Ticks % TimeSpan.TicksPerMicrosecond));
        HoneymoonEndsAtUtc = startUtc.AddDays(rules.HoneymoonDays);
        StartQuota(rules, DateOnly.FromDateTime(nowUtc));
    }

    private bool RenewQuota(TicketRules rules, DateTime nowUtc)
    {
        // "<" and not "!=": around midnight a pod with a slower clock must not renew the quota a second time
        var today = DateOnly.FromDateTime(nowUtc);
        if (IsGuest || QuotaDate >= today)
            return false;

        StartQuota(rules, today);
        return true;
    }

    private void StartQuota(TicketRules rules, DateOnly today)
    {
        QuotaRemaining = rules.DailyTickets;
        QuotaDate = today;
        RatingTicketsToday = 0;
    }
}
