using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Domain.Outbox;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;
using ShuffleSeries.ShuffleEngine.Infrastructure.Persistence;
using ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure;
using Seed = ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure.FakeCatalogSyncGrpcClient;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Endpoints;

public class SwipeActionIntegrationTests : ShuffleEngineIntegrationTestBase
{
    private const string Path = "/api/shuffle/swipe-action";

    private readonly string _token = TestJwtGenerator.GenerateToken(Guid.NewGuid(), SystemRoles.Guest, [SystemPermissions.ShuffleBasic], isGuest: true);
    private readonly HttpClient _user;

    public SwipeActionIntegrationTests(ShuffleEngineApiFactory factory) : base(factory)
    {
        _user = factory.CreateClient();
        _user.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
    }

    [Fact]
    public async Task ShouldRequireATokenWithTheBasicShufflePermission()
    {
        using var anonymous = CreateUnauthorizedClient();
        using var withoutPermission = CreateAuthorizedClient(SystemRoles.Standard, permissions: []);
        var spin = new { idempotencyKey = Guid.NewGuid(), newCardShown = true };

        (await anonymous.PostAsJsonAsync(Path, spin)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await withoutPermission.PostAsJsonAsync(Path, spin)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("""{ "newCardShown": true }""")]
    [InlineData("""{ "idempotencyKey": "0196c0de-0000-7000-8000-000000000001", "newCardShown": false }""")]
    [InlineData("""{ "idempotencyKey": "0196c0de-0000-7000-8000-000000000001", "action": 1, "newCardShown": true }""")]
    [InlineData("""{ "idempotencyKey": "0196c0de-0000-7000-8000-000000000001", "mediaId": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", "action": 9 }""")]
    public async Task InvalidBody_ShouldReturn400_AndChangeNothing(string json)
    {
        var response = await _user.PostAsync(Path, new StringContent(json, MediaTypeHeaderValue.Parse("application/json")));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Factory.FakeTickets.SpentKeys.Should().BeEmpty();
        (await GetOutboxAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Skipping_ShouldTakeATicketInTheNameOfTheUser_AndKeepTheCardAway()
    {
        await WarmAsync();

        var first = await SwipeAsync(Guid.NewGuid(), null, null, newCardShown: true);
        var second = await SwipeAsync(Guid.NewGuid(), Seed.SeedMovieInceptionId, 1, newCardShown: true);

        (first.Ticket!.Spent, first.Ticket.Total).Should().Be((true, 2));
        (second.Ticket!.Spent, second.Ticket.Total).Should().Be((true, 1));
        Factory.FakeTickets.LastAuthorizationHeader.Should().Be($"Bearer {_token}");
        (await DrawMoviesAsync()).Should().Equal(Seed.SeedMovieLowRatedId);
    }

    [Fact]
    public async Task ARepeatedRequest_ShouldTakeOneTicketAndStoreOneEvent()
    {
        var key = Guid.NewGuid();
        for (var i = 0; i < 3; i++)
        {
            (await SwipeAsync(key, Seed.SeedMovieInceptionId, 1, newCardShown: true)).Ticket!.Total.Should().Be(2);
        }

        var message = (await GetOutboxAsync()).Should().ContainSingle().Subject;
        message.Id.Should().Be(key);
        message.Type.Should().Be("CardSwipedDomainEvent");
    }

    [Fact]
    public async Task AddingToTheList_ShouldBeFree()
    {
        (await SwipeAsync(Guid.NewGuid(), Seed.SeedMovieInceptionId, 2, newCardShown: false)).Ticket.Should().BeNull();

        Factory.FakeTickets.SpentKeys.Should().BeEmpty();
        (await GetOutboxAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task WithoutTickets_TheSwipeShouldStillCount()
    {
        for (var i = 0; i < 3; i++)
        {
            await SwipeAsync(Guid.NewGuid(), null, null, newCardShown: true);
        }

        var refused = await SwipeAsync(Guid.NewGuid(), Seed.SeedMovieInceptionId, 1, newCardShown: true);

        (refused.Ticket!.Spent, refused.Ticket.Total).Should().Be((false, 0));
        (await GetOutboxAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task WhenTicketsAreUnavailable_ShouldReturn503_AndWorkWithTheSameKeyLater()
    {
        var key = Guid.NewGuid();
        Factory.FakeTickets.IsDown = true;

        var response = await PostAsync(key, Seed.SeedMovieInceptionId, 1, newCardShown: true);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("TICKETS_UNAVAILABLE");

        Factory.FakeTickets.IsDown = false;
        (await SwipeAsync(key, Seed.SeedMovieInceptionId, 1, newCardShown: true)).Ticket!.Total.Should().Be(2);
        (await GetOutboxAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task HeldBackCards_ShouldStayPackedInRedis_HoweverManyIdsAClientMakesUp()
    {
        var store = Factory.Services.GetRequiredService<IUserShuffleStateStore>();
        var (userId, newest) = (Guid.NewGuid(), Guid.NewGuid());

        await Task.WhenAll(Enumerable.Range(0, 300).Select(_ => store.AddToCooldownAsync(userId, Guid.NewGuid())));
        await Task.Delay(TimeSpan.FromSeconds(1.1)); // the order is kept in whole seconds
        await store.AddToCooldownAsync(userId, newest);

        var heldBack = await store.GetActiveCooldownIdsAsync(userId);
        heldBack.Should().HaveCount(128).And.Contain(newest);
        var key = $"shuffleseries:cooldown:user:{userId}";
        var redis = Factory.Redis.GetDatabase();
        (await redis.ExecuteAsync("OBJECT", "ENCODING", key)).ToString().Should().Be("listpack");
        (await redis.KeyTimeToLiveAsync(key)).Should().BeGreaterThan(TimeSpan.FromHours(23));
    }

    [Fact]
    public async Task SavedTitles_ShouldNotBeDealt()
    {
        await WarmAsync();
        Factory.FakeLibrary.SavedTitles = [Seed.SeedMovieInceptionId];

        (await DrawMoviesAsync()).Should().Equal(Seed.SeedMovieLowRatedId);

        Factory.FakeLibrary.SavedTitles = [];
        (await DrawMoviesAsync()).Should().HaveCount(2);
    }

    [Fact]
    public async Task DrawnAndShownCards_ShouldBeCounted()
    {
        await WarmAsync();
        var counts = new ConcurrentDictionary<string, long>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, l) =>
        {
            if (instrument.Meter.Name == ShuffleCardMetrics.MeterName)
            {
                l.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            counts.AddOrUpdate(tags.IsEmpty ? instrument.Name : $"{instrument.Name}:{tags[0].Value}", value, (_, sum) => sum + value));
        listener.Start();

        await DrawMoviesAsync();
        (await _user.GetAsync($"/api/shuffle/similar/{Seed.SeedMovieInceptionId}?count=5&country=TR")).EnsureSuccessStatusCode();
        for (var i = 0; i < 4; i++)
        {
            await SwipeAsync(Guid.NewGuid(), null, null, newCardShown: true);
        }

        await SwipeAsync(Guid.NewGuid(), Seed.SeedMovieInceptionId, 2, newCardShown: false);
        Factory.FakeTickets.IsDown = true;
        await PostAsync(Guid.NewGuid(), null, null, newCardShown: true);

        counts.Should().BeEquivalentTo(new Dictionary<string, long>
        {
            [ShuffleCardMetrics.DrawnName] = 3, // two movies and one similar title
            [$"{ShuffleCardMetrics.ShownName}:True"] = 3,
            [$"{ShuffleCardMetrics.ShownName}:False"] = 1
        });
    }

    private Task<HttpResponseMessage> PostAsync(Guid idempotencyKey, Guid? mediaId, int? action, bool newCardShown) =>
        _user.PostAsJsonAsync(Path, new { idempotencyKey, mediaId, action, newCardShown });

    private async Task<SwipeActionResponse> SwipeAsync(Guid idempotencyKey, Guid? mediaId, int? action, bool newCardShown)
    {
        var response = await PostAsync(idempotencyKey, mediaId, action, newCardShown);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<SwipeActionResponse>())!;
    }

    private async Task<Guid[]> DrawMoviesAsync() =>
        [.. (await _user.GetFromJsonAsync<ShuffleCardsResponse>("/api/shuffle/movies?count=5&country=TR"))!.Cards.Select(c => c.Id)];

    private async Task<List<OutboxMessage>> GetOutboxAsync()
    {
        using var scope = Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ShuffleEngineDbContext>().OutboxMessages.AsNoTracking().ToListAsync();
    }

    private async Task WarmAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IShuffleCacheWarmingService>().EnsureWarmedAsync();
    }
}
