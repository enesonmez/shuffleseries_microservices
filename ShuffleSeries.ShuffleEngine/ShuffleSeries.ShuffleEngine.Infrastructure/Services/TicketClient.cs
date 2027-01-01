using Grpc.Core;
using Microsoft.Extensions.Logging;
using ShuffleSeries.Shared.Core.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Infrastructure.Grpc.Tickets;

namespace ShuffleSeries.ShuffleEngine.Infrastructure.Services;

internal sealed class TicketClient(
    TicketGrpc.TicketGrpcClient grpcClient,
    IAccessTokenContext accessToken,
    TimeProvider timeProvider,
    ILogger<TicketClient> logger) : ITicketClient
{
    private static readonly TimeSpan _maxWait = TimeSpan.FromSeconds(3);

    public async Task<SwipeTicketResponse> SpendAsync(Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await grpcClient.SpendTicketAsync(
                new SpendTicketRequest { IdempotencyKey = idempotencyKey.ToString() },
                new Metadata { { "authorization", accessToken.AuthorizationHeader } },
                timeProvider.GetUtcNow().UtcDateTime.Add(_maxWait),
                cancellationToken);

            var balance = result.Balance;
            return new SwipeTicketResponse(
                result.Spent,
                balance.Total,
                balance.Daily,
                balance.Earned,
                balance.IsUnlimited,
                balance.HoneymoonEndsAt?.ToDateTime(),
                balance.RenewsAt?.ToDateTime());
        }
        catch (RpcException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogError(ex, "A ticket could not be spent ({StatusCode}).", ex.StatusCode);
            throw new TicketsUnavailableException(ex);
        }
    }
}
