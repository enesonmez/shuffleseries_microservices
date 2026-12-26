namespace ShuffleSeries.Economy.Application.Features.Tickets.Responses;

/// <summary><c>Spent</c> is false when no ticket was left. The same key can be tried again later.</summary>
public sealed record SpendTicketResponse(bool Spent, TicketBalanceResponse Balance);
