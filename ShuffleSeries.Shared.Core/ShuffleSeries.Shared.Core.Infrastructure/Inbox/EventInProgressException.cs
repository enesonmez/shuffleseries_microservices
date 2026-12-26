namespace ShuffleSeries.Shared.Core.Infrastructure.Inbox;

/// <summary>
/// The event is claimed but not finished: another pod is running it, or died while running it. The message must go back to
/// the queue, because acknowledging it would lose the event when that pod is dead.
/// </summary>
public sealed class EventInProgressException(Guid eventId)
    : Exception($"Integration event {eventId} is claimed by another consumer and not finished yet.");
