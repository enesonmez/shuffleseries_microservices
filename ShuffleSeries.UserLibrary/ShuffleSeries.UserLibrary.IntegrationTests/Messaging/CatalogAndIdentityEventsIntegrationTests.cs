using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.Shared.Core.Domain.Inbox;
using ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Messaging;

public class CatalogAndIdentityEventsIntegrationTests(UserLibraryApiFactory factory) : UserLibraryIntegrationTestBase(factory)
{
    private static MediaUpdatedEvent Updated(Guid mediaId) => new(Guid.NewGuid(), mediaId, "Movie", DateTime.UtcNow);

    private async Task<string> GetTurkishTitleAsync() => (await GetAsync(Client, "watchlist")).Items.Single().Title;

    private Task WaitUntilProcessedAsync(Guid eventId) =>
        WaitUntilAsync(
            () => QueryDbAsync(db => db.InboxMessages.AnyAsync(m => m.Id == eventId && m.ProcessedAtUtc != null)),
            "the event must be processed");

    [Fact]
    public async Task UpdatedTitle_ShouldAppearInTheList_AndTheSameEventShouldNotRunTwice()
    {
        var movie = Catalog.AddMovie("Old");
        await SaveAsync(Client, "watchlist", movie);
        var update = Updated(movie);

        Catalog.Rename(movie, "New");
        await DeliverAsync(update);
        await WaitUntilAsync(async () => await GetTurkishTitleAsync() == "New TR", "the new title must arrive");

        Catalog.Rename(movie, "Newer");
        await DeliverAsync(update);
        var marker = Updated(Guid.NewGuid());
        await DeliverAsync(marker);
        await WaitUntilProcessedAsync(marker.Id);
        (await GetTurkishTitleAsync()).Should().Be("New TR");
    }

    [Fact]
    public async Task DeletedAccount_ShouldBeErased_WhenThePodDiedAfterClaimingTheEvent()
    {
        await SaveAsync(Client, "watchlist", Catalog.AddMovie("Inception"));
        var deletion = new UserAccountDeletedEvent(Guid.NewGuid(), UserId, null, DateTime.UtcNow);
        await QueryDbAsync(async db =>
        {
            db.InboxMessages.Add(new InboxMessage(deletion.Id, deletion.EventType, "{}", deletion.OccurredOnUtc));
            return await db.SaveChangesAsync();
        });

        // RabbitMQ gives the message of the dead pod to the next one at once, while the claim still looks alive
        await DeliverAsync(deletion);
        await Task.Delay(TimeSpan.FromSeconds(1));
        (await GetIdsAsync(Client, "watchlist")).Should().ContainSingle();

        await QueryDbAsync(db => db.InboxMessages
            .Where(m => m.Id == deletion.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ModifiedAtUtc, DateTime.UtcNow.AddMinutes(-3))));
        await WaitUntilAsync(async () => (await GetIdsAsync(Client, "watchlist")).Length == 0, "the event must not be lost");
    }

    [Fact]
    public async Task UpdatedEpisode_ShouldAppearInTheList()
    {
        var episode = Catalog.AddEpisode(Catalog.AddSeries("Black Mirror"), "Old");
        await SaveAsync(Client, "watchlist", episode);

        Catalog.Rename(episode, "New");
        await DeliverAsync(new EpisodeUpdatedEvent(Guid.NewGuid(), episode, 1, true, 60, 8.5, DateTime.UtcNow));

        await WaitUntilAsync(async () => await GetTurkishTitleAsync() == "New TR", "the new title must arrive");
    }

    [Fact]
    public async Task DeletedSeries_ShouldDisappearWithItsEpisodes_WithoutErasingTheUsersRows()
    {
        var movie = Catalog.AddMovie("Inception");
        var series = Catalog.AddSeries("Black Mirror");
        var episode = Catalog.AddEpisode(series, "San Junipero");
        await SaveAsync(Client, "watchlist", movie);
        await SaveAsync(Client, "watchlist", series);
        await SaveAsync(Client, "watched", episode);

        Catalog.Remove(series);
        Catalog.Remove(episode);
        await DeliverAsync(new MediaDeletedEvent(Guid.NewGuid(), series, "Series", DateTime.UtcNow));

        await WaitUntilAsync(async () => (await GetAsync(Client, "watched")).TotalCount == 0, "the episode must disappear");
        var watchlist = await GetAsync(Client, "watchlist");
        watchlist.Items.Should().ContainSingle().Which.MediaId.Should().Be(movie);
        (watchlist.TotalCount, watchlist.ItemsNeededForShuffle).Should().Be((1, 2));
        (await QueryDbAsync(db => db.LibraryItems.CountAsync())).Should().Be(3);

        using var otherUser = CreateClient(Guid.NewGuid());
        var response = await otherUser.PostAsJsonAsync("/api/library/watchlist", new { mediaId = series });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeletedEpisode_ShouldDisappear_ButItsSeriesShouldStay()
    {
        var series = Catalog.AddSeries("Black Mirror");
        var episode = Catalog.AddEpisode(series, "San Junipero");
        await SaveAsync(Client, "watchlist", series);
        await SaveAsync(Client, "watchlist", episode);

        await DeliverAsync(new EpisodeDeletedEvent(Guid.NewGuid(), episode, DateTime.UtcNow));

        await WaitUntilAsync(async () => (await GetAsync(Client, "watchlist")).TotalCount == 1, "the episode must disappear");
        (await GetIdsAsync(Client, "watchlist")).Should().Equal(series);
    }

    [Fact]
    public async Task DeletedAccount_ShouldLoseItsLibraryPermanently_AndNobodyElseShould()
    {
        var movie = Catalog.AddMovie("Inception");
        using var otherUser = CreateClient(Guid.NewGuid());
        await SaveAsync(Client, "watchlist", movie);
        await SaveAsync(Client, "watched", Catalog.AddMovie("Heat"));
        await SaveAsync(otherUser, "watchlist", movie);

        await DeliverAsync(new UserAccountDeletedEvent(Guid.NewGuid(), UserId, null, DateTime.UtcNow));

        await WaitUntilAsync(
            () => QueryDbAsync(async db => !await db.LibraryItems.IgnoreQueryFilters().AnyAsync(i => i.UserId == UserId)),
            "every row of the user must be erased");
        (await GetIdsAsync(otherUser, "watchlist")).Should().Equal(movie);
    }

    [Fact]
    public async Task UpdateDuringACatalogOutage_ShouldBeAppliedWhenCatalogReturns()
    {
        var movie = Catalog.AddMovie("Old");
        await SaveAsync(Client, "watchlist", movie);
        Catalog.Rename(movie, "New");
        Catalog.IsDown = true;

        await DeliverAsync(Updated(movie));
        // Longer than all retries of a poison message together
        await Task.Delay(TimeSpan.FromSeconds(4));
        (await GetTurkishTitleAsync()).Should().Be("Old TR");
        Catalog.IsDown = false;

        await WaitUntilAsync(async () => await GetTurkishTitleAsync() == "New TR", "the update must not be lost");
    }
}
