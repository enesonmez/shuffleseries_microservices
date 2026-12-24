using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.UserLibrary.Application.Common.Services;

namespace ShuffleSeries.UserLibrary.Application.Consumers;

public sealed class EpisodeUpdatedEventHandler(IInboxIdempotencyService inboxService, MediaSnapshotRefresher refresher)
{
    public async Task Handle(EpisodeUpdatedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            ct => refresher.RefreshAsync(integrationEvent.EpisodeId, ct),
            cancellationToken);
    }
}
