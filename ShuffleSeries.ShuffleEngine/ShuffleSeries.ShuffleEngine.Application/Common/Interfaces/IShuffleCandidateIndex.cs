using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

/// <summary>In-process copy of the scoring data in the Redis pool, at most one minute old.</summary>
public interface IShuffleCandidateIndex
{
    /// <exception cref="Domain.Exceptions.ShufflePoolNotReadyException">The Redis pool has never been filled.</exception>
    Task<IReadOnlyList<ShuffleCandidate>> GetAsync(ShuffleMediaKind kind, CancellationToken cancellationToken = default);

    void Invalidate();
}
