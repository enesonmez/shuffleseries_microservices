using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Infrastructure.BackgroundJobs;
using ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure;
using Wolverine;
using Seed = ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure.FakeCatalogSyncGrpcClient;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Resilience;

public class RedisOutageIntegrationTests(ShuffleEngineApiFactory factory)
    : ShuffleEngineIntegrationTestBase(factory)
{
    [Fact]
    public async Task WhileRedisHangs_CardsKeepComing_AndNoMessageIsLost()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<EnsureShuffleCacheWarmJob>().Execute(null!);
        var subscriberId = Guid.NewGuid();

        await Factory.PauseRedisAsync();
        try
        {
            var expected = new Dictionary<string, Guid[]>
            {
                ["movies?count=5"] = [Seed.SeedMovieInceptionId, Seed.SeedMovieLowRatedId],
                ["movies?count=5&year=2010"] = [Seed.SeedMovieInceptionId],
                ["series"] = [Seed.SeedSeriesBlackMirrorId],
                ["episodes/roulette"] = [Seed.SeedEpisodeSanJuniperoId],
                [$"series/{Seed.SeedSeriesBlackMirrorId}/episodes"] = [Seed.SeedEpisodeSanJuniperoId],
                [$"similar/{Seed.SeedMovieInceptionId}?count=5"] = [Seed.SeedMovieLowRatedId],
                ["vip-weekend?count=5"] = [Seed.SeedMovieInceptionId, Seed.SeedSeriesBlackMirrorId]
            };
            foreach (var (path, ids) in expected)
            {
                var response = await DrawAsync(path);
                response.IsFallback.Should().BeTrue(path);
                response.Cards.Select(c => c.Id).Should().BeEquivalentTo(ids, path);
            }

            // By now the circuit is open, so nobody waits for the Redis timeout any more
            var stopwatch = Stopwatch.StartNew();
            await DrawAsync("movies");
            stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromMilliseconds(500));
            (await Client.GetAsync($"/api/shuffle/similar/{Guid.NewGuid()}?country=TR")).StatusCode.Should().Be(HttpStatusCode.NotFound);

            // The card cannot be held back now, but it still has to be paid for
            var swipe = new { idempotencyKey = Guid.NewGuid(), mediaId = Seed.SeedMovieInceptionId, action = 1, newCardShown = true };
            (await Client.PostAsJsonAsync("/api/shuffle/swipe-action", swipe)).StatusCode.Should().Be(HttpStatusCode.OK);
            Factory.FakeTickets.SpentKeys.Should().Equal(swipe.idempotencyKey);

            await scope.ServiceProvider.GetRequiredService<IMessageBus>()
                .EndpointFor(new Uri($"rabbitmq://queue/{ShuffleEngine.Infrastructure.DependencyInjection.InboundQueueName}"))
                .SendAsync(new UserSubscribedEvent(Guid.NewGuid(), subscriberId, "monthly", DateTime.UtcNow.AddDays(30), DateTime.UtcNow));
            // Longer than all retries of a poison message together
            await Task.Delay(TimeSpan.FromSeconds(8));
        }
        finally
        {
            await Factory.UnpauseRedisAsync();
        }

        await WaitUntilAsync(async () => !(await DrawAsync("movies")).IsFallback, "normal cards must return");
        var userState = Factory.Services.GetRequiredService<IUserShuffleStateStore>();
        await WaitUntilAsync(async () => await userState.GetEntitlementAsync(subscriberId) is { IsPremium: true }, "the message must be processed");
    }

    private async Task<ShuffleCardsResponse> DrawAsync(string path) =>
        (await Client.GetFromJsonAsync<ShuffleCardsResponse>($"/api/shuffle/{InTurkey(path)}"))!;

    private static string InTurkey(string path) =>
        path.Contains("country=") ? path : path + (path.Contains('?') ? '&' : '?') + "country=TR";
}
