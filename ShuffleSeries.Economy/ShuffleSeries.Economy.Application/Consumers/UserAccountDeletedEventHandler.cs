using ShuffleSeries.Economy.Domain.Repositories;
using ShuffleSeries.Shared.Core.Domain.Events;

namespace ShuffleSeries.Economy.Application.Consumers;

public sealed class UserAccountDeletedEventHandler(IInboxIdempotencyService inboxService, ITicketWalletRepository wallets)
{
    public async Task Handle(UserAccountDeletedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            ct => wallets.RemoveAsync(integrationEvent.UserId, ct),
            cancellationToken);
    }
}
