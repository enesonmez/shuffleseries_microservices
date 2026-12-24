using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Consumers;

public sealed class EpisodeDeletedEventHandler(IInboxIdempotencyService inboxService, IMediaSnapshotRepository snapshots)
{
    public async Task Handle(EpisodeDeletedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            ct => snapshots.HideWithEpisodesAsync(integrationEvent.EpisodeId, ct),
            cancellationToken);
    }
}
