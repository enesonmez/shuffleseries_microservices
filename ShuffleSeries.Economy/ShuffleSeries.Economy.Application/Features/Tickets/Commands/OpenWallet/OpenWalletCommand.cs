namespace ShuffleSeries.Economy.Application.Features.Tickets.Commands.OpenWallet;

/// <summary>Returns the balance. A command and not a query, because the first call opens the wallet and starts the honeymoon.</summary>
public sealed record OpenWalletCommand(Guid UserId, bool IsGuest, bool IsPremium);
