using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Domain.Repositories;

public interface ILibraryItemRepository : IRepository
{
    void Add(LibraryItem item);

    Task<LibraryItem?> GetAsync(Guid userId, Guid mediaId, CancellationToken cancellationToken = default);

    /// <summary>One page of a list, newest first. Titles that left Catalog are neither returned nor counted.</summary>
    Task<(IReadOnlyList<LibraryEntry> Entries, int TotalCount)> GetPageAsync(
        Guid userId,
        LibraryStatus status,
        LibraryMediaKind? kind,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>The ids of everything the user has saved, in no particular order.</summary>
    Task<IReadOnlyList<(Guid MediaId, LibraryStatus Status)>> GetMediaIdsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Permanently deletes the row, but only while it is in the given list.</summary>
    Task RemoveAsync(Guid userId, Guid mediaId, LibraryStatus status, CancellationToken cancellationToken = default);

    /// <summary>Permanently deletes everything the user has saved.</summary>
    Task RemoveAllAsync(Guid userId, CancellationToken cancellationToken = default);
}
