using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Events;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Commands.RecordSwipe;

public sealed class RecordSwipeCommandHandler(
    IUserShuffleStateStore userStateStore,
    IShuffleStoreGuard storeGuard,
    IShuffleOutbox outbox,
    ITicketClient tickets)
{
    // Every step can be repeated with the same key, so a request that broke off halfway is simply sent again.
    public async Task<SwipeActionResponse> Handle(RecordSwipeCommand request, CancellationToken cancellationToken)
    {
        if (request is { MediaId: { } mediaId, Action: { } action })
        {
            await HoldBackAsync(request.UserId, mediaId, cancellationToken);
            await outbox.AddOnceAsync(
                request.IdempotencyKey,
                new CardSwipedDomainEvent(request.UserId, mediaId, action),
                cancellationToken);
        }

        if (!request.NewCardShown)
        {
            return new SwipeActionResponse(null);
        }

        var ticket = await tickets.SpendAsync(request.IdempotencyKey, cancellationToken);
        ShuffleCardMetrics.CountShown(ticket.Spent);
        return new SwipeActionResponse(ticket);
    }

    // Saved titles too: a deck that is drawn before the library has the title must not bring it back.
    // Without the store the swipe still counts. The client excludes its recent cards on its own.
    private Task HoldBackAsync(Guid userId, Guid mediaId, CancellationToken cancellationToken) =>
        storeGuard.ExecuteAsync(
            async token =>
            {
                await userStateStore.AddToCooldownAsync(userId, mediaId, token);
                return true;
            },
            () => false,
            cancellationToken);
}
