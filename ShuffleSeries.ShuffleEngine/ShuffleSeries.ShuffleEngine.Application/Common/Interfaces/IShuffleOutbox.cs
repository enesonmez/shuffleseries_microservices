using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

/// <summary>The engine keeps its state in Redis and has no entity that could raise events, so handlers store them here.</summary>
public interface IShuffleOutbox
{
    /// <summary>Stores the event for publishing. Does nothing when <paramref name="eventId"/> is already stored.</summary>
    Task AddOnceAsync(Guid eventId, IDomainEvent domainEvent, CancellationToken cancellationToken = default);
}
