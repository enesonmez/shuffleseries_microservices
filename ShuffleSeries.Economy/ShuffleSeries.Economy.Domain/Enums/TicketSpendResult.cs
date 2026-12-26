namespace ShuffleSeries.Economy.Domain.Enums;

public enum TicketSpendResult
{
    /// <summary>No ticket is left; nothing changed.</summary>
    Insufficient,

    /// <summary>One ticket was taken from the wallet.</summary>
    Charged,

    /// <summary>The user is in the honeymoon or has Premium, so the card costs nothing.</summary>
    Free
}
