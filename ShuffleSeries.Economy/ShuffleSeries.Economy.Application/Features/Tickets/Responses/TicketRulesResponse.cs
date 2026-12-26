namespace ShuffleSeries.Economy.Application.Features.Tickets.Responses;

public sealed record TicketRulesResponse(
    int GuestTickets,
    int HoneymoonDays,
    int DailyTickets,
    int RatingsPerReward,
    int TicketsPerReward,
    int MaxRatingTicketsPerDay);
