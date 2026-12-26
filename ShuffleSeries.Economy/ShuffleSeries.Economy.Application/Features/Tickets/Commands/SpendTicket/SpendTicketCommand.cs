namespace ShuffleSeries.Economy.Application.Features.Tickets.Commands.SpendTicket;

/// <summary>
/// Takes one ticket for one shown card. The idempotency key belongs to that card: repeating the request with it takes no
/// second ticket.
/// </summary>
public sealed record SpendTicketCommand(Guid UserId, bool IsGuest, bool IsPremium, Guid IdempotencyKey);
