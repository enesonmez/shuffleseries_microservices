using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

/// <summary>In-process copy of the scoring data in the Redis pool, reloaded after one minute.</summary>
public interface IShuffleCandidateIndex
{
    /// <exception cref="Domain.Exceptions.ShufflePoolNotReadyException">The Redis pool has never been filled.</exception>
    Task<IReadOnlyList<ShuffleCandidate>> GetAsync(ShuffleMediaKind kind, CancellationToken cancellationToken = default);

    /// <summary>The last loaded data however old it is, without calling Redis.</summary>
    /// <exception cref="Domain.Exceptions.ShufflePoolNotReadyException">This pod has not loaded the pool yet.</exception>
    ShuffleShowcase GetShowcase(ShuffleMediaKind kind);

    void Invalidate();
}
