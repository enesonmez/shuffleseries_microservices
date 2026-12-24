using ShuffleSeries.UserLibrary.Domain.Entities;

namespace ShuffleSeries.UserLibrary.Application.Common.Interfaces;

/// <summary>Every method throws <c>CatalogUnavailableException</c> when Catalog does not answer.</summary>
public interface ICatalogClient
{
    /// <summary>A movie, a series or a standalone episode; <c>null</c> when Catalog has none with this identifier.</summary>
    Task<MediaSnapshot?> FindAsync(Guid mediaId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaSnapshot>> GetStandaloneEpisodesAsync(Guid seriesId, CancellationToken cancellationToken = default);
}
