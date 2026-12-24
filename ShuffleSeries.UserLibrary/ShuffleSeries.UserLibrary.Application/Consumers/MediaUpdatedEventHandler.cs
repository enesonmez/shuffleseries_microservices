using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.UserLibrary.Application.Common.Services;

namespace ShuffleSeries.UserLibrary.Application.Consumers;

public sealed class MediaUpdatedEventHandler(IInboxIdempotencyService inboxService, MediaSnapshotRefresher refresher)
{
    public async Task Handle(MediaUpdatedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            ct => refresher.RefreshAsync(integrationEvent.MediaId, ct),
            cancellationToken);
    }
}
