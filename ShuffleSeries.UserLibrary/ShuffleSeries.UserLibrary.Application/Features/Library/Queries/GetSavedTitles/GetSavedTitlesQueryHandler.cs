using ShuffleSeries.UserLibrary.Application.Features.Library.Responses;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetSavedTitles;

public sealed class GetSavedTitlesQueryHandler(ILibraryItemRepository items)
{
    public async Task<SavedTitlesResponse> Handle(GetSavedTitlesQuery request, CancellationToken cancellationToken)
    {
        var lists = (await items.GetMediaIdsAsync(request.UserId, cancellationToken))
            .ToLookup(x => x.Status, x => x.MediaId);

        return new SavedTitlesResponse([.. lists[LibraryStatus.Watchlist]], [.. lists[LibraryStatus.Watched]]);
    }
}
