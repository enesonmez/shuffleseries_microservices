using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Consumers;

public sealed class MediaDeletedEventHandler(IInboxIdempotencyService inboxService, IMediaSnapshotRepository snapshots)
{
    public async Task Handle(MediaDeletedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            ct => snapshots.HideWithEpisodesAsync(integrationEvent.MediaId, ct),
            cancellationToken);
    }
}
