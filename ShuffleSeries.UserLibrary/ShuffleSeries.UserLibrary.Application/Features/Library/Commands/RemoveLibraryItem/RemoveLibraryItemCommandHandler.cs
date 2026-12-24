using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Commands.RemoveLibraryItem;

public sealed class RemoveLibraryItemCommandHandler(ILibraryItemRepository items)
{
    public Task Handle(RemoveLibraryItemCommand request, CancellationToken cancellationToken) =>
        items.RemoveAsync(request.UserId, request.MediaId, request.Status, cancellationToken);
}
