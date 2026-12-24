using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Common.Services;

/// <summary>Brings the local copy of a title up to date. Does nothing for a title nobody has saved.</summary>
public sealed class MediaSnapshotRefresher(
    IMediaSnapshotRepository snapshots,
    ICatalogClient catalog,
    IUnitOfWork unitOfWork)
{
    public async Task RefreshAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        // Read before asking Catalog: if another message writes in between, the row version makes this one start over
        var saved = await snapshots.GetWithEpisodesAsync(mediaId, cancellationToken);
        if (saved.Count == 0)
        {
            return;
        }

        List<MediaSnapshot> current = [];
        if (saved.Any(s => s.Id == mediaId) && await catalog.FindAsync(mediaId, cancellationToken) is { } media)
        {
            current.Add(media);
        }

        if (saved.Any(s => s.SeriesId == mediaId))
        {
            current.AddRange(await catalog.GetStandaloneEpisodesAsync(mediaId, cancellationToken));
        }

        var currentById = current.ToDictionary(s => s.Id);
        foreach (var snapshot in saved)
        {
            // Not found means deleted, which has its own event, or an episode that left the roulette and stays saved
            if (currentById.TryGetValue(snapshot.Id, out var latest))
            {
                snapshot.Refresh(latest.Details);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
