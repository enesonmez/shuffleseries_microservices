using Microsoft.EntityFrameworkCore;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Infrastructure.Persistence.Repositories;

internal sealed class MediaSnapshotRepository(UserLibraryDbContext context, TimeProvider timeProvider) : IMediaSnapshotRepository
{
    public void Add(MediaSnapshot snapshot) => context.MediaSnapshots.Add(snapshot);

    public Task<MediaSnapshot?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.MediaSnapshots.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<MediaSnapshot>> GetWithEpisodesAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.MediaSnapshots
            .Where(x => x.Id == id || x.SeriesId == id)
            .ToListAsync(cancellationToken);

    public Task HideWithEpisodesAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        return context.MediaSnapshots
            .Where(x => x.Id == id || x.SeriesId == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.IsDeleted, true)
                    .SetProperty(x => x.DeletedAtUtc, nowUtc),
                cancellationToken);
    }
}
