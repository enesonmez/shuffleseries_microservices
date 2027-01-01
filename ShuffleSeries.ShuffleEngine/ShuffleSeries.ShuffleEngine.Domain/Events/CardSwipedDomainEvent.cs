using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.ShuffleEngine.Domain.Events;

public sealed record CardSwipedDomainEvent(Guid UserId, Guid MediaId, CardSwipeAction Action) : IDomainEvent;
