using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure;
using Seed = ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure.FakeCatalogSyncGrpcClient;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Endpoints;

public class ShuffleEndpointsIntegrationTests(ShuffleEngineApiFactory factory)
    : ShuffleEngineIntegrationTestBase(factory)
{
    private readonly Guid _userId = Guid.NewGuid();

    [Fact]
    public async Task EveryEndpoint_ShouldRequireATokenWithTheBasicShufflePermission()
    {
        using var anonymous = CreateUnauthorizedClient();
        using var withoutPermission = CreateAuthorizedClient(SystemRoles.Standard, permissions: []);

        foreach (var path in new[]
                 {
                     "movies", "series", "episodes/roulette", "vip-weekend",
                     $"series/{Seed.SeedSeriesBlackMirrorId}/episodes", $"similar/{Seed.SeedMovieInceptionId}"
                 })
        {
            (await anonymous.GetAsync($"/api/shuffle/{InTurkey(path)}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized, path);
            (await withoutPermission.GetAsync($"/api/shuffle/{InTurkey(path)}")).StatusCode.Should().Be(HttpStatusCode.Forbidden, path);
        }
    }

    [Fact]
    public async Task Movies_BeforeThePoolIsFilled_ShouldReturn503_AndWorkRightAfterWarming()
    {
        using var client = CreateUserClient();

        await AssertProblemAsync(await client.GetAsync("/api/shuffle/movies?country=TR"), HttpStatusCode.ServiceUnavailable, "SHUFFLE_POOL_NOT_READY");

        await WarmAsync();
        (await DrawAsync(client, "movies")).Cards.Should().ContainSingle();
    }

    [Fact]
    public async Task Movies_ShouldDealALocalizedCardThatMayNotBeCached()
    {
        await WarmAsync();
        using var client = CreateUserClient();

        // First deck of a new user: only Inception is in the safety net
        var response = await client.GetAsync("/api/shuffle/movies?lang=tr&country=TR");
        var card = (await response.Content.ReadFromJsonAsync<ShuffleCardsResponse>())!.Cards.Should().ContainSingle().Subject;

        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        card.Id.Should().Be(Seed.SeedMovieInceptionId);
        card.Title.Should().Be("Başlangıç");
        card.ResolvedLanguage.Should().Be("tr");
        card.MoodIds.Should().Equal(Seed.SeedMoodMindBendingId);
        card.Platforms.Select(p => p.WebUrl).Should().Equal("https://netflix.com/title/1", "https://primevideo.com/detail/1");
        card.Platforms[0].AppSchemeUrl.Should().Be("netflix://title/1");

        (await DrawAsync(client, "movies?lang=en")).Cards.Single().Title.Should().Be("Inception");
    }

    [Fact]
    public async Task Movies_ShouldApplyFilters_ExcludeIds_AndCooldown()
    {
        await WarmAsync();
        using var client = CreateUserClient();

        (await DrawAsync(client, "movies?count=5")).Cards.Should().HaveCount(2);
        (await DrawAsync(client, $"movies?count=5&platformIds={Seed.SeedPlatformPrimeId}&platformIds={Guid.NewGuid()}"))
            .Cards.Should().ContainSingle().Which.Id.Should().Be(Seed.SeedMovieInceptionId);
        (await DrawAsync(client, "movies?count=5&year=2021"))
            .Cards.Should().ContainSingle().Which.Id.Should().Be(Seed.SeedMovieLowRatedId);
        (await DrawAsync(client, $"movies?count=5&excludeIds={Seed.SeedMovieInceptionId}"))
            .Cards.Should().ContainSingle().Which.Id.Should().Be(Seed.SeedMovieLowRatedId);

        await UserState.AddToCooldownAsync(_userId, Seed.SeedMovieLowRatedId);
        (await DrawAsync(client, "movies?count=5"))
            .Cards.Should().ContainSingle().Which.Id.Should().Be(Seed.SeedMovieInceptionId);
    }

    [Fact]
    public async Task Movies_ShouldDependOnTheCountry()
    {
        await WarmAsync();
        using var client = CreateUserClient();

        // Both films are in Türkiye, only Inception is in the US and only on Netflix
        (await DrawAsync(client, "movies?count=5&country=TR")).Cards.Should().HaveCount(2);

        var card = (await DrawAsync(client, "movies?count=5&country=us")).Cards.Should().ContainSingle().Subject;
        card.Id.Should().Be(Seed.SeedMovieInceptionId);
        card.Platforms.Should().ContainSingle().Which.WebUrl.Should().Be("https://netflix.com/us/title/1");

        (await DrawAsync(client, $"movies?country=US&platformIds={Seed.SeedPlatformPrimeId}")).Cards.Should().BeEmpty();
        (await DrawAsync(client, "movies?country=JP")).Exhausted!.OtherPlatformsCardCount.Should().Be(0);
    }

    [Fact]
    public async Task ADamagedRecord_ShouldNotTakeThePoolDown()
    {
        await WarmAsync();
        await Factory.Redis.GetDatabase().HashSetAsync(
            $"shuffleseries:shuffle:media:{Seed.SeedMovieLowRatedId}", "availability", "TR,:,TR:not-a-guid,TUR:x");
        Factory.Services.GetRequiredService<IShuffleCandidateIndex>().Invalidate();
        using var client = CreateUserClient();

        (await DrawAsync(client, "movies?count=5")).Cards.Should().ContainSingle().Which.Id.Should().Be(Seed.SeedMovieInceptionId);
    }

    [Theory]
    [InlineData("movies")]
    [InlineData("vip-weekend?country=")]
    [InlineData("series?country=TUR")]
    public async Task MissingOrInvalidCountry_ShouldReturn400(string path)
    {
        using var client = CreateUserClient(isPremium: true);

        (await client.GetAsync("/api/shuffle/" + path)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Movies_WhenNothingIsLeft_ShouldReturn200WithSuggestions()
    {
        await WarmAsync();
        using var client = CreateUserClient();

        var response = await DrawAsync(
            client,
            $"movies?moodId={Seed.SeedMoodMindBendingId}&platformIds={Seed.SeedPlatformPrimeId}&excludeIds={Seed.SeedMovieInceptionId}");

        response.Cards.Should().BeEmpty();
        response.Exhausted.Should().Be(new ShuffleExhaustedResponse(null, 0, OtherPlatformsCardCount: 1));
    }

    [Fact]
    public async Task Movies_WhenATitleIsDeletedAfterTheIndexWasRead_ShouldNotDealIt()
    {
        await WarmAsync();
        using var client = CreateUserClient();
        (await DrawAsync(client, "movies?count=5")).Cards.Should().HaveCount(2);

        await Factory.Services.GetRequiredService<IShufflePoolStore>().RemoveMediaAsync(Seed.SeedMovieInceptionId);

        (await DrawAsync(client, "movies?count=5")).Cards.Should().ContainSingle().Which.Id.Should().Be(Seed.SeedMovieLowRatedId);
    }

    [Theory]
    [InlineData("movies?count=0")]
    [InlineData("movies?count=6")]
    [InlineData("movies?platformIds=not-a-guid")]
    [InlineData("series?minRating=11")]
    [InlineData("episodes/roulette?count=abc")]
    public async Task InvalidParameters_ShouldReturn400ProblemDetails(string path)
    {
        using var client = CreateUserClient(isPremium: true);

        var response = await client.GetAsync($"/api/shuffle/{InTurkey(path)}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task PremiumOptions_ShouldFollowTheStoredEntitlementBeforeTheTokenClaim()
    {
        await WarmAsync();
        using var standard = CreateUserClient();
        using var premium = CreateUserClient(isPremium: true);

        await AssertProblemAsync(await standard.GetAsync("/api/shuffle/vip-weekend?country=TR"), HttpStatusCode.Forbidden, "PREMIUM_REQUIRED");
        await AssertProblemAsync(await standard.GetAsync("/api/shuffle/movies?minRating=8&country=TR"), HttpStatusCode.Forbidden, "PREMIUM_REQUIRED");
        (await DrawAsync(premium, "movies?count=5&minRating=8")).Cards.Should().ContainSingle();

        // Just subscribed: the token has no VIP permission yet
        await SetEntitlementAsync(isPremium: true, ticks: 1);
        var vip = await DrawAsync(standard, "vip-weekend?count=5");
        vip.Cards.Select(c => c.Id).Should().BeEquivalentTo([Seed.SeedMovieInceptionId, Seed.SeedSeriesBlackMirrorId]);

        // Cancelled: the token still carries the VIP permission
        await SetEntitlementAsync(isPremium: false, ticks: 2);
        await AssertProblemAsync(await premium.GetAsync("/api/shuffle/vip-weekend?country=TR"), HttpStatusCode.Forbidden, "PREMIUM_REQUIRED");
    }

    [Fact]
    public async Task EpisodeEndpoints_ShouldDealStandaloneEpisodesWithTheirSeries()
    {
        await WarmAsync();
        using var client = CreateUserClient();

        foreach (var path in new[] { "episodes/roulette?lang=en", $"series/{Seed.SeedSeriesBlackMirrorId}/episodes?lang=en" })
        {
            var card = (await DrawAsync(client, path)).Cards.Should().ContainSingle().Subject;
            card.Id.Should().Be(Seed.SeedEpisodeSanJuniperoId);
            card.Episode.Should().Be(new ShuffleEpisodeInfoResponse(Seed.SeedSeriesBlackMirrorId, "Black Mirror", 3, 4));
        }

        await AssertProblemAsync(
            await client.GetAsync($"/api/shuffle/series/{Guid.NewGuid()}/episodes?country=TR"), HttpStatusCode.NotFound, "SHUFFLE_ITEM_NOT_FOUND");
    }

    [Fact]
    public async Task Similar_ShouldDealTitlesSharingAMood_AndReturn404ForUnknownTitles()
    {
        await WarmAsync();
        using var client = CreateUserClient();

        (await DrawAsync(client, $"similar/{Seed.SeedMovieInceptionId}?count=5"))
            .Cards.Should().ContainSingle().Which.Id.Should().Be(Seed.SeedMovieLowRatedId);

        await AssertProblemAsync(
            await client.GetAsync($"/api/shuffle/similar/{Guid.NewGuid()}?country=TR"), HttpStatusCode.NotFound, "SHUFFLE_ITEM_NOT_FOUND");
    }

    [Fact]
    public async Task ClientErrors_ShouldBeAnsweredAtOnce_NotRetriedLikeQueueMessages()
    {
        await WarmAsync();
        using var client = CreateUserClient();
        await client.GetAsync("/api/shuffle/movies?country=TR");

        foreach (var path in new[] { "movies?count=9", "vip-weekend", $"similar/{Guid.NewGuid()}" })
        {
            var stopwatch = Stopwatch.StartNew();
            var response = await client.GetAsync($"/api/shuffle/{InTurkey(path)}");

            ((int)response.StatusCode).Should().BeInRange(400, 404);
            stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1), path);
        }
    }

    private IUserShuffleStateStore UserState => Factory.Services.GetRequiredService<IUserShuffleStateStore>();

    private HttpClient CreateUserClient(bool isPremium = false)
    {
        string[] permissions = isPremium
            ? [SystemPermissions.ShuffleBasic, SystemPermissions.ShuffleVip]
            : [SystemPermissions.ShuffleBasic];
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", TestJwtGenerator.GenerateToken(_userId, SystemRoles.Standard, permissions));
        return client;
    }

    private async Task WarmAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IShuffleCacheWarmingService>().EnsureWarmedAsync();
    }

    private Task<bool> SetEntitlementAsync(bool isPremium, long ticks) =>
        UserState.SetEntitlementAsync(new UserShuffleEntitlement(_userId, isPremium, "monthly", null, ticks, DateTime.UtcNow));

    private static async Task<ShuffleCardsResponse> DrawAsync(HttpClient client, string path) =>
        (await client.GetFromJsonAsync<ShuffleCardsResponse>($"/api/shuffle/{InTurkey(path)}"))!;

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be(code);
    }

    private static string InTurkey(string path) =>
        path.Contains("country=") ? path : path + (path.Contains('?') ? '&' : '?') + "country=TR";
}
