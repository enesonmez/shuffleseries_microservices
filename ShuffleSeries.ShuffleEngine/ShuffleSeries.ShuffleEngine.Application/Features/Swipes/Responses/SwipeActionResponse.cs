namespace ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;

/// <param name="Ticket">Only set when a new card was shown: whether it was paid for, and the balance after it.</param>
public sealed record SwipeActionResponse(SwipeTicketResponse? Ticket);
