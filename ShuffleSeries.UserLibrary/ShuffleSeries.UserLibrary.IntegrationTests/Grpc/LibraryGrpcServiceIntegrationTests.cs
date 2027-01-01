using Grpc.Core;
using Grpc.Net.Client;
using ShuffleSeries.UserLibrary.Api.Grpc;
using ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Grpc;

public class LibraryGrpcServiceIntegrationTests(UserLibraryApiFactory factory) : UserLibraryIntegrationTestBase(factory)
{
    [Fact]
    public async Task GetSavedTitles_WithoutToken_ShouldBeUnauthenticated()
    {
        var act = () => GetSavedAsync(token: null);

        (await act.Should().ThrowAsync<RpcException>()).Which.StatusCode.Should().Be(StatusCode.Unauthenticated);
    }

    [Fact]
    public async Task GetSavedTitles_ShouldFollowBothLists_AndShowNobodyElsesTitles()
    {
        var (listed, watched, removed, ofSomeoneElse) = (Catalog.AddMovie("A"), Catalog.AddMovie("B"), Catalog.AddMovie("C"), Catalog.AddMovie("D"));
        await SaveAsync(Client, "watchlist", listed);
        await SaveAsync(Client, "watchlist", watched);
        await SaveAsync(Client, "watched", watched);
        await SaveAsync(Client, "watchlist", removed);
        await RemoveAsync(Client, "watchlist", removed);
        await SaveAsync(CreateClient(Guid.NewGuid()), "watchlist", ofSomeoneElse);

        var saved = await GetSavedAsync(TestJwtGenerator.GenerateToken(UserId, SystemRoles.Standard, permissions: []));

        saved.WatchlistIds.Should().Equal(listed.ToString());
        saved.WatchedIds.Should().Equal(watched.ToString());
    }

    private async Task<GetSavedTitlesResponse> GetSavedAsync(string? token)
    {
        using var channel = GrpcChannel.ForAddress(
            Factory.Server.BaseAddress,
            new GrpcChannelOptions { HttpHandler = Factory.Server.CreateHandler() });
        var headers = token is null ? new Metadata() : new Metadata { { "authorization", $"Bearer {token}" } };

        return await new LibraryGrpc.LibraryGrpcClient(channel).GetSavedTitlesAsync(new GetSavedTitlesRequest(), headers);
    }
}
