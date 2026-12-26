using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Economy.Domain.Repositories;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Economy.Application.Consumers;

public sealed class MediaRatedEventHandler(
    IInboxIdempotencyService inboxService,
    ITicketWalletRepository wallets,
    ITicketRulesRepository rulesRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task Handle(MediaRatedEvent integrationEvent, CancellationToken cancellationToken)
    {
        await inboxService.ExecuteIdempotentAsync(
            integrationEvent,
            ct => CountAsync(integrationEvent, ct),
            cancellationToken);
    }

    private async Task CountAsync(MediaRatedEvent integrationEvent, CancellationToken cancellationToken)
    {
        // No wallet: the account was deleted, or the user has never opened the tickets
        var wallet = await wallets.GetAsync(integrationEvent.UserId, cancellationToken);
        if (wallet is null || await wallets.HasRatedAsync(integrationEvent.UserId, integrationEvent.MediaId, cancellationToken))
        {
            return;
        }

        // Remembered even when it earns nothing, so a title rated in the honeymoon cannot be rated again for tickets.
        // Saved together with the reward: the inbox may run this again after a crash, and then finds the title.
        wallets.AddRating(new RatedMedia(integrationEvent.UserId, integrationEvent.MediaId));
        wallet.CountRating(await rulesRepository.GetCurrentAsync(cancellationToken), timeProvider.GetUtcNow().UtcDateTime);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
