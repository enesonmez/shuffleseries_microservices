using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.Shared.Core.Domain.Events;

/// <summary>
/// Published when a user swipes a shuffle card away. It feeds analytics only: the ticket and the library are changed by direct calls.
/// Consumers:
/// - History &amp; Analytics: Records swipe telemetry (planned, Task 9.1).
/// </summary>
public sealed record ShuffleSwipedEvent(
    Guid Id,
    Guid UserId,
    Guid MediaId,
    CardSwipeAction Action,
    DateTime OccurredOnUtc,
    string? CorrelationId = null) : IIntegrationEvent
{
    public string EventType => nameof(ShuffleSwipedEvent);
}
