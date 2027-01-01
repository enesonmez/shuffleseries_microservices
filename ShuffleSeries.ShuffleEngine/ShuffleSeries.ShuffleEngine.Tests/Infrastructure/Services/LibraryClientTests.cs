using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Polly;
using Polly.Registry;
using ShuffleSeries.ShuffleEngine.Infrastructure.Grpc.Library;
using ShuffleSeries.ShuffleEngine.Infrastructure.Services;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Infrastructure.Services;

public class LibraryClientTests
{
    private readonly Mock<LibraryGrpc.LibraryGrpcClient> _grpc = new();

    private readonly ResiliencePipelineProvider<string> _pipelines = new ServiceCollection()
        .AddResiliencePipeline(LibraryClient.PipelineName, LibraryClient.Configure)
        .BuildServiceProvider()
        .GetRequiredService<ResiliencePipelineProvider<string>>();

    private LibraryClient Client => new(
        _grpc.Object,
        Mock.Of<IAccessTokenContext>(x => x.AuthorizationHeader == "Bearer user-token"),
        _pipelines,
        TimeProvider.System,
        NullLogger<LibraryClient>.Instance);

    [Fact]
    public async Task GetSavedTitleIdsAsync_ShouldReturnBothLists_AskingInTheNameOfTheUser()
    {
        var (listed, watched) = (Guid.NewGuid(), Guid.NewGuid());
        Setup(TestGrpcCall.Answer(new GetSavedTitlesResponse
        {
            WatchlistIds = { listed.ToString() },
            WatchedIds = { watched.ToString() }
        }));

        (await Client.GetSavedTitleIdsAsync()).Should().BeEquivalentTo([listed, watched]);

        _grpc.Verify(c => c.GetSavedTitlesAsync(
            It.IsAny<GetSavedTitlesRequest>(),
            It.Is<Metadata>(headers => headers.GetValue("authorization") == "Bearer user-token"),
            It.Is<DateTime?>(deadline => deadline < DateTime.UtcNow.AddSeconds(2)),
            It.IsAny<CancellationToken>()));
    }

    [Theory]
    [InlineData(StatusCode.Unavailable)]
    [InlineData(StatusCode.DeadlineExceeded)]
    [InlineData(StatusCode.Internal)]
    public async Task GetSavedTitleIdsAsync_WhenTheLibraryFails_ShouldReturnNothingInsteadOfStoppingTheCards(StatusCode code)
    {
        Setup(TestGrpcCall.Failure<GetSavedTitlesResponse>(code));

        (await Client.GetSavedTitleIdsAsync()).Should().BeEmpty();
    }

    // A library that hangs runs into the deadline, and one error of its own must not switch the filter off for everybody
    [Theory]
    [InlineData(StatusCode.DeadlineExceeded, 5)]
    [InlineData(StatusCode.Unavailable, 5)]
    [InlineData(StatusCode.Internal, 20)]
    public async Task GetSavedTitleIdsAsync_AfterRepeatedOutages_ShouldStopCallingTheLibrary(StatusCode code, int expectedCalls)
    {
        for (var i = 0; i < 20; i++)
        {
            Setup(TestGrpcCall.Failure<GetSavedTitlesResponse>(code));
            (await Client.GetSavedTitleIdsAsync()).Should().BeEmpty();
        }

        _grpc.Invocations.Should().HaveCount(expectedCalls);
    }

    [Fact]
    public async Task GetSavedTitleIdsAsync_WhenTheUserLeaves_ShouldStop()
    {
        Setup(TestGrpcCall.Failure<GetSavedTitlesResponse>(StatusCode.Cancelled));

        var act = () => Client.GetSavedTitleIdsAsync(new CancellationToken(canceled: true));

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private void Setup(AsyncUnaryCall<GetSavedTitlesResponse> call) =>
        _grpc
            .Setup(c => c.GetSavedTitlesAsync(
                It.IsAny<GetSavedTitlesRequest>(), It.IsAny<Metadata>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns(call);
}
