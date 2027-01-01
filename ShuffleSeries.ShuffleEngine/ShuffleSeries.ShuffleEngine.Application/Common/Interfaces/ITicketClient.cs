using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

public interface ITicketClient
{
    /// <summary>Takes one ticket from the user who sent the current request. Safe to repeat with the same key.</summary>
    /// <exception cref="Domain.Exceptions.TicketsUnavailableException">Nobody knows whether the ticket was taken, so repeat it with the same key.</exception>
    Task<SwipeTicketResponse> SpendAsync(Guid idempotencyKey, CancellationToken cancellationToken = default);
}
