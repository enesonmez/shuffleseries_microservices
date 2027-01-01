using Grpc.Core;
using ShuffleSeries.Shared.Core.Web.Extensions;
using ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetSavedTitles;
using Wolverine;
using Responses = ShuffleSeries.UserLibrary.Application.Features.Library.Responses;

namespace ShuffleSeries.UserLibrary.Api.Grpc;

public sealed class LibraryGrpcService(IMessageBus bus, ILogger<LibraryGrpcService> logger) : LibraryGrpc.LibraryGrpcBase
{
    public override async Task<GetSavedTitlesResponse> GetSavedTitles(GetSavedTitlesRequest request, ServerCallContext context)
    {
        if (context.GetHttpContext().User.TryGetUserId() is not { } userId || userId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.Unauthenticated, "The token does not name a user."));
        }

        try
        {
            var saved = await bus.InvokeAsync<Responses.SavedTitlesResponse>(new GetSavedTitlesQuery(userId), context.CancellationToken);

            var response = new GetSavedTitlesResponse();
            response.WatchlistIds.AddRange(saved.WatchlistIds.Select(id => id.ToString()));
            response.WatchedIds.AddRange(saved.WatchedIds.Select(id => id.ToString()));
            return response;
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Request was cancelled by the client."));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error while reading saved titles");
            throw new RpcException(new Status(StatusCode.Internal, "An unexpected error occurred while reading the saved titles."));
        }
    }
}
