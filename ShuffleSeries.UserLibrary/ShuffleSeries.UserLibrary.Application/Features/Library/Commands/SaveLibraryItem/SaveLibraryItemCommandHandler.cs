using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Exceptions;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Commands.SaveLibraryItem;

public sealed class SaveLibraryItemCommandHandler(
    ILibraryItemRepository items,
    IMediaSnapshotRepository snapshots,
    ICatalogClient catalog,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task Handle(SaveLibraryItemCommand request, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var item = await items.GetAsync(request.UserId, request.MediaId, cancellationToken);
        if (item is not null)
        {
            item.MoveTo(request.Status, nowUtc);
        }
        else
        {
            var media = await GetOrCopyMediaAsync(request.MediaId, cancellationToken);

            // The mood is only a label. One that no longer fits the title is dropped instead of refusing the title.
            var moodId = request.MoodId is { } id && media.Details.MoodIds.Contains(id) ? id : (Guid?)null;
            items.Add(LibraryItem.Create(request.UserId, request.MediaId, request.Status, moodId, nowUtc));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<MediaSnapshot> GetOrCopyMediaAsync(Guid mediaId, CancellationToken cancellationToken)
    {
        var saved = await snapshots.GetByIdAsync(mediaId, cancellationToken);
        if (saved is not null)
        {
            return saved;
        }

        var media = await catalog.FindAsync(mediaId, cancellationToken)
            ?? throw new LibraryMediaNotFoundException(mediaId);

        snapshots.Add(media);
        return media;
    }
}
