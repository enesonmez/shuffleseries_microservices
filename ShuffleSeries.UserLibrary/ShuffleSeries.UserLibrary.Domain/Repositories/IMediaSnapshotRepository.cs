using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.UserLibrary.Domain.Entities;

namespace ShuffleSeries.UserLibrary.Domain.Repositories;

public interface IMediaSnapshotRepository : IRepository
{
    void Add(MediaSnapshot snapshot);

    Task<MediaSnapshot?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>The title itself and, for a series, its saved episodes.</summary>
    Task<IReadOnlyList<MediaSnapshot>> GetWithEpisodesAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Hides the title and, for a series, its episodes from every list.</summary>
    Task HideWithEpisodesAsync(Guid id, CancellationToken cancellationToken = default);
}
