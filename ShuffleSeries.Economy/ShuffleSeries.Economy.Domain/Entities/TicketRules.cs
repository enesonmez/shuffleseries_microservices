using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.Economy.Domain.Entities;

/// <summary>
/// The numbers of the ticket economy from a given moment on. A change is a new row: old rows stay as the history.
/// </summary>
public sealed class TicketRules : BaseEntity
{
    private TicketRules()
    {
    }

    public DateTime EffectiveFromUtc { get; private init; }

    /// <summary>Tickets a guest gets once.</summary>
    public int GuestTickets { get; private init; }

    /// <summary>Days without a ticket limit after creating an account.</summary>
    public int HoneymoonDays { get; private init; }

    /// <summary>Tickets of an account per UTC day. What is left is lost at midnight.</summary>
    public int DailyTickets { get; private init; }

    /// <summary>Ratings needed for one reward.</summary>
    public int RatingsPerReward { get; private init; }

    public int TicketsPerReward { get; private init; }

    public int MaxRatingTicketsPerDay { get; private init; }

    internal static TicketRules Create(
        DateTime effectiveFromUtc,
        int guestTickets,
        int honeymoonDays,
        int dailyTickets,
        int ratingsPerReward,
        int ticketsPerReward,
        int maxRatingTicketsPerDay) => new()
        {
            Id = Guid.NewGuid(),
            EffectiveFromUtc = effectiveFromUtc,
            GuestTickets = guestTickets,
            HoneymoonDays = honeymoonDays,
            DailyTickets = dailyTickets,
            RatingsPerReward = ratingsPerReward,
            TicketsPerReward = ticketsPerReward,
            MaxRatingTicketsPerDay = maxRatingTicketsPerDay
        };
}
