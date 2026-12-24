using System.Text.Json.Serialization;
using ShuffleSeries.Shared.Core.Application.Responses;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Responses;

/// <summary>One page of the watchlist or of the watched list.</summary>
[method: JsonConstructor]
public sealed class LibraryPageResponse(
    IReadOnlyCollection<LibraryItemResponse> items,
    int totalCount,
    int pageNumber,
    int pageSize,
    int? itemsNeededForShuffle)
    : PaginatedList<LibraryItemResponse>(items, totalCount, pageNumber, pageSize)
{
    /// <summary>
    /// How many more titles the watchlist needs before "Shuffle from my list" can start, for the requested type;
    /// 0 when it can. Only set for the watchlist.
    /// </summary>
    public int? ItemsNeededForShuffle { get; } = itemsNeededForShuffle;
}
