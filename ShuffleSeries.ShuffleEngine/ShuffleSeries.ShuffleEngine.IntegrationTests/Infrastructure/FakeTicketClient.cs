using System.Collections.Concurrent;
using Grpc.Core;
using ShuffleSeries.Shared.Core.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure;

/// <summary>A wallet of three tickets that charges a key once, like the Economy service does.</summary>
public sealed class FakeTicketClient : ITicketClient
{
    private const int Tickets = 3;
    private readonly ConcurrentQueue<Guid> _spentKeys = new();

    public IAccessTokenContext? AccessToken { get; set; }

    public bool IsDown { get; set; }

    /// <summary>The header that the real client would have sent on.</summary>
    public string? LastAuthorizationHeader { get; private set; }

    public IReadOnlyCollection<Guid> SpentKeys => _spentKeys;

    public void Reset()
    {
        IsDown = false;
        LastAuthorizationHeader = null;
        _spentKeys.Clear();
    }

    public Task<SwipeTicketResponse> SpendAsync(Guid idempotencyKey, CancellationToken cancellationToken = default)
    {
        if (IsDown)
        {
            throw new TicketsUnavailableException(new RpcException(new Status(StatusCode.Unavailable, "down")));
        }

        LastAuthorizationHeader = AccessToken!.AuthorizationHeader;
        var spent = _spentKeys.Contains(idempotencyKey);
        if (!spent && _spentKeys.Count < Tickets)
        {
            _spentKeys.Enqueue(idempotencyKey);
            spent = true;
        }

        var left = Tickets - _spentKeys.Count;
        return Task.FromResult(new SwipeTicketResponse(spent, left, left, 0, false, null, null));
    }
}
