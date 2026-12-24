using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Consumers;

public sealed class UserAccountDeletedEventHandler(IInboxIdempotencyService inboxService, ILibraryItemRepository items)
{
    public async Task Handle(UserAccountDeletedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            ct => items.RemoveAllAsync(integrationEvent.UserId, ct),
            cancellationToken);
    }
}
