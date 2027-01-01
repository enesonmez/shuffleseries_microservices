using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Infrastructure.Grpc.Tickets;
using ShuffleSeries.ShuffleEngine.Infrastructure.Services;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Infrastructure.Services;

public class TicketClientTests
{
    private readonly Mock<TicketGrpc.TicketGrpcClient> _grpc = new();

    private TicketClient Client => new(
        _grpc.Object,
        Mock.Of<IAccessTokenContext>(x => x.AuthorizationHeader == "Bearer user-token"),
        TimeProvider.System,
        NullLogger<TicketClient>.Instance);

    [Fact]
    public async Task SpendAsync_ShouldMapTheBalance_AskingInTheNameOfTheUser()
    {
        var key = Guid.NewGuid();
        var renewal = new DateTime(2027, 1, 2, 0, 0, 0, DateTimeKind.Utc);
        Setup(TestGrpcCall.Answer(new SpendTicketResponse
        {
            Spent = true,
            Balance = new TicketBalance { Total = 17, Daily = 14, Earned = 3, RenewsAt = Timestamp.FromDateTime(renewal) }
        }));

        (await Client.SpendAsync(key)).Should().Be(new SwipeTicketResponse(true, 17, 14, 3, false, null, renewal));

        _grpc.Verify(c => c.SpendTicketAsync(
            new SpendTicketRequest { IdempotencyKey = key.ToString() },
            It.Is<Metadata>(headers => headers.GetValue("authorization") == "Bearer user-token"),
            It.Is<DateTime?>(deadline => deadline < DateTime.UtcNow.AddSeconds(4)),
            It.IsAny<CancellationToken>()));
    }

    [Theory]
    [InlineData(StatusCode.Unavailable)]
    [InlineData(StatusCode.DeadlineExceeded)]
    [InlineData(StatusCode.Aborted)]
    [InlineData(StatusCode.Internal)]
    public async Task SpendAsync_WhenTheAnswerIsUnknown_ShouldNotPretendTheTicketWasTaken(StatusCode code)
    {
        Setup(TestGrpcCall.Failure<SpendTicketResponse>(code));

        var act = () => Client.SpendAsync(Guid.NewGuid());

        (await act.Should().ThrowAsync<TicketsUnavailableException>()).Which.StatusCode.Should().Be(System.Net.HttpStatusCode.ServiceUnavailable);
    }

    private void Setup(AsyncUnaryCall<SpendTicketResponse> call) =>
        _grpc
            .Setup(c => c.SpendTicketAsync(
                It.IsAny<SpendTicketRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(call);
}
