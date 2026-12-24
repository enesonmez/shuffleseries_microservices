using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Models;

namespace ShuffleSeries.UserLibrary.Domain.Entities;

/// <summary>
/// Local copy of a title that at least one user has saved. Its <c>Id</c> is the Catalog identifier. Soft-deleted when the
/// title leaves Catalog, which hides it from every list without touching the users' own rows.
/// </summary>
public sealed class MediaSnapshot : BaseEntity
{
    private MediaSnapshot()
    {
    }

    public MediaSnapshot(Guid id, LibraryMediaKind kind, Guid? seriesId, MediaDetails details)
        : base(id)
    {
        Kind = kind;
        SeriesId = seriesId;
        Details = details;
    }

    public LibraryMediaKind Kind { get; private set; }

    /// <summary>Set only for an episode: it takes its poster, moods and genres from this series.</summary>
    public Guid? SeriesId { get; private set; }

    public MediaDetails Details { get; private set; } = default!;

    public void Refresh(MediaDetails details) => Details = details;
}
