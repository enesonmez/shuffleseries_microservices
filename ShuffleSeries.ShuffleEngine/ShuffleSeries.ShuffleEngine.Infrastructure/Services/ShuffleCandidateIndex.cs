using System.Collections.Concurrent;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.Services;

internal sealed class ShuffleCandidateIndex(
    IShufflePoolStore poolStore,
    TimeProvider timeProvider) : IShuffleCandidateIndex
{
    // Per country: enough for every mood and platform to have cards, small enough to keep in every pod.
    private const int FeaturedTitles = 100;

    private static readonly TimeSpan _lifetime = TimeSpan.FromSeconds(60);
    private static readonly SemaphoreSlim _loadLock = new(1, 1);

    private readonly ConcurrentDictionary<ShuffleMediaKind, (ShuffleShowcase Showcase, DateTimeOffset ExpiresAt)> _pools = new();

    public async Task<IReadOnlyList<ShuffleCandidate>> GetAsync(
        ShuffleMediaKind kind,
        CancellationToken cancellationToken = default)
    {
        if (TryGetFresh(kind, out var fresh))
        {
            return fresh;
        }

        // One loader at a time. The others keep using the old data: queueing behind a loader that waits for a hanging
        // Redis would add its timeout once per queued request.
        var hasOldData = _pools.TryGetValue(kind, out var old);
        if (!await _loadLock.WaitAsync(hasOldData ? TimeSpan.Zero : Timeout.InfiniteTimeSpan, cancellationToken))
        {
            return old.Showcase.Titles;
        }

        try
        {
            if (TryGetFresh(kind, out fresh))
            {
                return fresh;
            }

            var titles = await poolStore.GetCandidatesAsync(kind, cancellationToken);
            if (titles.Count == 0 && !await poolStore.IsPoolWarmedAsync(cancellationToken))
            {
                throw new ShufflePoolNotReadyException();
            }

            // An empty pool expires at once, so new titles show up as soon as they are synced.
            var lifetime = titles.Count == 0 ? TimeSpan.Zero : _lifetime;
            _pools[kind] = (await LoadShowcaseAsync(kind, titles, cancellationToken), timeProvider.GetUtcNow() + lifetime);
            return titles;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    public ShuffleShowcase GetShowcase(ShuffleMediaKind kind) =>
        _pools.TryGetValue(kind, out var pool) ? pool.Showcase : throw new ShufflePoolNotReadyException();

    public void Invalidate()
    {
        foreach (var (kind, pool) in _pools)
        {
            _pools.TryUpdate(kind, (pool.Showcase, DateTimeOffset.MinValue), pool);
        }
    }

    /// <summary>Also drops the showcase. Only tests need a pod that has never seen the pool.</summary>
    internal void Clear() => _pools.Clear();

    private async Task<ShuffleShowcase> LoadShowcaseAsync(
        ShuffleMediaKind kind,
        IReadOnlyList<ShuffleCandidate> titles,
        CancellationToken cancellationToken)
    {
        var best = titles
            .SelectMany(t => t.Availability.Select(a => a.CountryCode).Distinct(), (title, country) => (title, country))
            .GroupBy(x => x.country, x => x.title)
            .SelectMany(g => g.OrderByDescending(t => t.BaseScore).Take(FeaturedTitles))
            .DistinctBy(t => t.Id)
            .ToList();
        var ids = best.ConvertAll(t => t.Id);

        var media = kind == ShuffleMediaKind.StandaloneEpisode ? [] : await poolStore.GetMediaByIdsAsync(ids, cancellationToken);
        var episodes = kind == ShuffleMediaKind.StandaloneEpisode ? await poolStore.GetEpisodesByIdsAsync(ids, cancellationToken) : [];
        var mediaById = media.ToDictionary(m => m.Id);
        var episodesById = episodes.ToDictionary(e => e.EpisodeId);

        return new ShuffleShowcase(
            titles,
            best.FindAll(t => mediaById.ContainsKey(t.Id) || episodesById.ContainsKey(t.Id)),
            mediaById,
            episodesById);
    }

    private bool TryGetFresh(ShuffleMediaKind kind, out IReadOnlyList<ShuffleCandidate> titles)
    {
        var isFresh = _pools.TryGetValue(kind, out var pool) && pool.ExpiresAt > timeProvider.GetUtcNow();
        titles = isFresh ? pool.Showcase.Titles : [];
        return isFresh;
    }
}
