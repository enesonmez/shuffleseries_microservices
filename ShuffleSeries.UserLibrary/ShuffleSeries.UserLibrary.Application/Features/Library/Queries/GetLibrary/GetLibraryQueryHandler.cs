using ShuffleSeries.Shared.Core.Domain.ValueObjects;
using ShuffleSeries.UserLibrary.Application.Features.Library.Responses;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetLibrary;

public sealed class GetLibraryQueryHandler(ILibraryItemRepository items)
{
    public async Task<LibraryPageResponse> Handle(GetLibraryQuery request, CancellationToken cancellationToken)
    {
        var country = CountryCode.Normalize(request.Country);
        var (entries, totalCount) = await items.GetPageAsync(
            request.UserId,
            request.Status,
            request.Kind,
            request.PageNumber,
            request.PageSize,
            cancellationToken);

        return new LibraryPageResponse(
            [.. entries.Select(entry => LibraryItemResponse.FromEntry(entry, request.Language, country))],
            totalCount,
            request.PageNumber,
            request.PageSize,
            request.Status == LibraryStatus.Watchlist ? Math.Max(0, LibraryItem.MinimumForShuffle - totalCount) : null);
    }
}
