using System.Collections.Concurrent;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.Services;

internal sealed class ShuffleCandidateIndex(
    IShufflePoolStore poolStore,
    TimeProvider timeProvider) : IShuffleCandidateIndex
{
    private static readonly TimeSpan _lifetime = TimeSpan.FromSeconds(60);
    private static readonly SemaphoreSlim _loadLock = new(1, 1);

    private readonly ConcurrentDictionary<ShuffleMediaKind, (IReadOnlyList<ShuffleCandidate> Candidates, DateTimeOffset ExpiresAt)> _pools = new();

    public async Task<IReadOnlyList<ShuffleCandidate>> GetAsync(
        ShuffleMediaKind kind,
        CancellationToken cancellationToken = default)
    {
        if (TryGetFresh(kind, out var fresh))
        {
            return fresh;
        }

        // One loader at a time: concurrent requests must not read the whole pool from Redis together.
        await _loadLock.WaitAsync(cancellationToken);
        try
        {
            if (TryGetFresh(kind, out fresh))
            {
                return fresh;
            }

            var loaded = await poolStore.GetCandidatesAsync(kind, cancellationToken);
            if (loaded.Count == 0)
            {
                // Not cached, so the engine recovers as soon as the pool is filled.
                return await poolStore.IsPoolWarmedAsync(cancellationToken)
                    ? loaded
                    : throw new ShufflePoolNotReadyException();
            }

            _pools[kind] = (loaded, timeProvider.GetUtcNow() + _lifetime);
            return loaded;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    public void Invalidate() => _pools.Clear();

    private bool TryGetFresh(ShuffleMediaKind kind, out IReadOnlyList<ShuffleCandidate> candidates)
    {
        var isFresh = _pools.TryGetValue(kind, out var pool) && pool.ExpiresAt > timeProvider.GetUtcNow();
        candidates = isFresh ? pool.Candidates : [];
        return isFresh;
    }
}
