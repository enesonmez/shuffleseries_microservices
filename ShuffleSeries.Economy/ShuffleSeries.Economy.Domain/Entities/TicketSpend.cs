namespace ShuffleSeries.Economy.Domain.Entities;

/// <summary>Remembers that a request already took its ticket, so a repeated request does not take another one.</summary>
public sealed class TicketSpend(Guid userId, Guid idempotencyKey, DateTime spentAtUtc)
{
    public Guid UserId { get; private set; } = userId;

    public Guid IdempotencyKey { get; private set; } = idempotencyKey;

    public DateTime SpentAtUtc { get; private set; } = spentAtUtc;
}
