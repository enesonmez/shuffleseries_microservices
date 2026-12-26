using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Economy.Application.Features.Tickets.Commands.SpendTicket;
using ShuffleSeries.Shared.Core.Domain.Constants;
using ShuffleSeries.Shared.Core.Web.Extensions;
using Wolverine;
using Responses = ShuffleSeries.Economy.Application.Features.Tickets.Responses;

namespace ShuffleSeries.Economy.Api.Grpc;

public sealed class TicketGrpcService(IMessageBus bus, ILogger<TicketGrpcService> logger) : TicketGrpc.TicketGrpcBase
{
    public override async Task<SpendTicketResponse> SpendTicket(SpendTicketRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.IdempotencyKey, out var idempotencyKey) || idempotencyKey == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "Invalid idempotency_key. A non-empty GUID is required."));
        }

        var user = context.GetHttpContext().User;
        if (user.TryGetUserId() is not { } userId || userId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.Unauthenticated, "The token does not name a user."));
        }

        var command = new SpendTicketCommand(userId, user.IsGuest(), user.HasPermission(SystemPermissions.ShuffleVip), idempotencyKey);
        try
        {
            var result = await bus.InvokeAsync<Responses.SpendTicketResponse>(command, context.CancellationToken);
            return new SpendTicketResponse { Spent = result.Spent, Balance = ToGrpcModel(result.Balance) };
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Request was cancelled by the client."));
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "A ticket could not be spent because too many requests of one user ran at once");
            throw new RpcException(new Status(StatusCode.Aborted, "Too many requests at once. Repeat it with the same key."));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while spending a ticket");
            throw new RpcException(new Status(StatusCode.Internal, "An unexpected error occurred while spending the ticket."));
        }
    }

    private static TicketBalance ToGrpcModel(Responses.TicketBalanceResponse balance) => new()
    {
        Total = balance.Total,
        Daily = balance.Daily,
        Earned = balance.Earned,
        IsUnlimited = balance.IsUnlimited,
        HoneymoonEndsAt = balance.HoneymoonEndsAtUtc is { } end ? Timestamp.FromDateTime(end) : null,
        RenewsAt = balance.RenewsAtUtc is { } renewal ? Timestamp.FromDateTime(renewal) : null
    };
}
