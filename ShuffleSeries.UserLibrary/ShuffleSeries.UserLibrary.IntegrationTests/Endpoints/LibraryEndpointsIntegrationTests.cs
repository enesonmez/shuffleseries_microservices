using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Endpoints;

public class LibraryEndpointsIntegrationTests(UserLibraryApiFactory factory) : UserLibraryIntegrationTestBase(factory)
{
    private const string Watchlist = "watchlist";
    private const string Watched = "watched";

    [Theory]
    [InlineData(Watchlist, Watched)]
    [InlineData(Watched, Watchlist)]
    public async Task Title_ShouldMoveBetweenTheLists_AndNeverBeInBoth(string from, string to)
    {
        var movie = Catalog.AddMovie("Inception");

        await SaveAsync(Client, from, movie);
        (await GetIdsAsync(Client, from)).Should().Equal(movie);
        (await GetIdsAsync(Client, to)).Should().BeEmpty();

        await SaveAsync(Client, to, movie);
        (await GetIdsAsync(Client, from)).Should().BeEmpty();
        (await GetIdsAsync(Client, to)).Should().Equal(movie);
    }

    [Fact]
    public async Task List_ShouldShowNewestFirst_AndARepeatedAddShouldNotReorderIt()
    {
        var (first, second) = (Catalog.AddMovie("First"), Catalog.AddMovie("Second"));
        await SaveAsync(Client, Watchlist, first);
        await SaveAsync(Client, Watchlist, second);

        await SaveAsync(Client, Watchlist, first);

        (await GetIdsAsync(Client, Watchlist)).Should().Equal(second, first);
    }

    [Fact]
    public async Task Delete_ShouldAffectOnlyItsOwnList_ErasePermanently_AndBeRepeatable()
    {
        var movie = Catalog.AddMovie("Inception");
        await SaveAsync(Client, Watched, movie);

        await RemoveAsync(Client, Watchlist, movie);
        (await GetIdsAsync(Client, Watched)).Should().Equal([movie], "a late 'remove from watchlist' must not erase a watched title");

        await RemoveAsync(Client, Watched, movie);
        await RemoveAsync(Client, Watched, movie);
        (await QueryDbAsync(db => db.LibraryItems.IgnoreQueryFilters().CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task Users_ShouldNeitherSeeNorDeleteEachOthersTitles()
    {
        var movie = Catalog.AddMovie("Inception");
        await SaveAsync(Client, Watchlist, movie);
        using var stranger = CreateClient(Guid.NewGuid(), SystemRoles.Admin);

        (await GetIdsAsync(stranger, Watchlist)).Should().BeEmpty();
        await RemoveAsync(stranger, Watchlist, movie);

        (await GetIdsAsync(Client, Watchlist)).Should().Equal(movie);
    }

    [Fact]
    public async Task Guest_ShouldKeepALibraryToo()
    {
        var movie = Catalog.AddMovie("Inception");
        using var guest = CreateClient(Guid.NewGuid(), SystemRoles.Guest);

        await SaveAsync(guest, Watchlist, movie);

        (await GetIdsAsync(guest, Watchlist)).Should().Equal(movie);
    }

    [Fact]
    public async Task TypeFilterAndPaging_ShouldCountOnlyMatchingTitles()
    {
        var movies = Enumerable.Range(1, 5).Select(i => Catalog.AddMovie($"Movie {i}")).ToArray();
        var series = Catalog.AddSeries("Black Mirror");
        var episode = Catalog.AddEpisode(series, "San Junipero");
        foreach (var id in (Guid[])[.. movies, series, episode])
        {
            await SaveAsync(Client, Watchlist, id);
        }

        var page = await GetAsync(Client, "watchlist?type=movies&page=2&pageSize=2");
        page.Items.Select(i => i.MediaId).Should().Equal(movies[2], movies[1]);
        (page.TotalCount, page.TotalPages, page.HasNextPage, page.ItemsNeededForShuffle).Should().Be((5, 3, true, 0));

        var seriesPage = await GetAsync(Client, "watchlist?type=series");
        seriesPage.Items.Should().ContainSingle().Which.Kind.Should().Be(LibraryMediaKind.Series);
        seriesPage.ItemsNeededForShuffle.Should().Be(2);

        var episodeRow = (await GetAsync(Client, "watchlist?type=episodes")).Items.Should().ContainSingle().Subject;
        episodeRow.Episode!.SeriesId.Should().Be(series);

        (await GetAsync(Client, "watchlist?type=all")).TotalCount.Should().Be(7);
        (await GetAsync(Client, "watchlist?pageSize=5000")).PageSize.Should().Be(100);

        var watched = await GetAsync(Client, Watched);
        (watched.TotalCount, watched.ItemsNeededForShuffle).Should().Be((0, null));
    }

    [Fact]
    public async Task Title_ShouldComeInTheRequestedLanguage()
    {
        await SaveAsync(Client, Watchlist, Catalog.AddMovie("Inception"));

        foreach (var (language, title) in new[] { ("tr", "Inception TR"), ("en", "Inception") })
        {
            Client.DefaultRequestHeaders.AcceptLanguage.Clear();
            Client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

            var row = (await GetAsync(Client, Watchlist)).Items.Single();

            (row.Title, row.ResolvedLanguage).Should().Be((title, language));
        }
    }

    [Fact]
    public async Task Title_ShouldStayListedAbroad_WithoutLinksThatDoNotWorkThere()
    {
        var netflix = Guid.NewGuid();
        await SaveAsync(Client, Watchlist, Catalog.AddMovieIn("TR", netflix));

        (await GetAsync(Client, Watchlist, "tr")).Items.Single().Platforms.Should().ContainSingle().Which.PlatformId.Should().Be(netflix);
        (await GetAsync(Client, Watchlist, "US")).Items.Single().Platforms.Should().BeEmpty();
    }

    [Fact]
    public async Task Mood_ShouldSurviveTheMoveToWatched()
    {
        var moodId = Guid.NewGuid();
        var movie = Catalog.AddMovie("Inception", moodId);

        await SaveAsync(Client, Watchlist, movie, moodId);
        await SaveAsync(Client, Watched, movie);

        (await GetAsync(Client, Watched)).Items.Single().MoodId.Should().Be(moodId);
    }

    [Fact]
    public async Task SimultaneousAdds_ShouldAllSucceed_AndLeaveOneRowPerUser()
    {
        const int titles = 20; // one title does not always hit both races
        using var otherUser = CreateClient(Guid.NewGuid());

        for (var i = 0; i < titles; i++)
        {
            var movie = Catalog.AddMovie($"Movie {i}");

            // The first copy of the title and the first row of each user are all created in the same moment
            await Task.WhenAll(Enumerable.Range(0, 5).SelectMany(_ =>
                (Task[])[SaveAsync(Client, Watchlist, movie), SaveAsync(otherUser, Watchlist, movie)]));
        }

        (await QueryDbAsync(db => db.LibraryItems.CountAsync())).Should().Be(2 * titles);
        (await QueryDbAsync(db => db.MediaSnapshots.CountAsync())).Should().Be(titles);
    }

    [Fact]
    public async Task ClientErrors_ShouldBeAnsweredAtOnce()
    {
        using var anonymous = CreateUnauthorizedClient();
        await Client.GetAsync("/api/library/watchlist?country=TR"); // warm-up, so that start-up work is not measured
        var newTitle = new { mediaId = Guid.NewGuid() };

        var cases = new (Func<Task<HttpResponseMessage>> Send, HttpStatusCode Expected)[]
        {
            (() => Client.PostAsJsonAsync("/api/library/watchlist", newTitle), HttpStatusCode.NotFound),
            (() => Client.PostAsJsonAsync("/api/library/watched", newTitle), HttpStatusCode.NotFound),
            (() => Client.PostAsJsonAsync("/api/library/watchlist", new { mediaId = Guid.Empty }), HttpStatusCode.BadRequest),
            (() => Client.PostAsJsonAsync("/api/library/watchlist", new { mediaId = "not-a-guid" }), HttpStatusCode.BadRequest),
            (() => Client.GetAsync("/api/library/watchlist?type=7&country=TR"), HttpStatusCode.BadRequest),
            (() => Client.GetAsync("/api/library/watchlist?type=books&country=TR"), HttpStatusCode.BadRequest),
            (() => Client.GetAsync("/api/library/watchlist"), HttpStatusCode.BadRequest),
            (() => Client.GetAsync("/api/library/watched?country=TUR"), HttpStatusCode.BadRequest),
            (() => anonymous.GetAsync("/api/library/watchlist?country=TR"), HttpStatusCode.Unauthorized),
            (() => anonymous.PostAsJsonAsync("/api/library/watched", newTitle), HttpStatusCode.Unauthorized),
            (() => anonymous.DeleteAsync($"/api/library/watchlist/{Guid.NewGuid()}"), HttpStatusCode.Unauthorized)
        };

        foreach (var (send, expected) in cases)
        {
            var stopwatch = Stopwatch.StartNew();
            var response = await send();

            response.StatusCode.Should().Be(expected, response.RequestMessage!.RequestUri!.PathAndQuery);
            stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1), "a retry rule meant for the queue must not slow down HTTP errors");
        }
    }

    [Fact]
    public async Task WhileCatalogIsDown_OnlyATitleNobodySavedShouldFail()
    {
        var (known, unknown) = (Catalog.AddMovie("Known"), Catalog.AddMovie("Unknown"));
        await SaveAsync(Client, Watchlist, known);
        Catalog.IsDown = true;

        await SaveAsync(Client, Watched, known);
        (await GetIdsAsync(Client, Watched)).Should().Equal(known);
        using var otherUser = CreateClient(Guid.NewGuid());
        await SaveAsync(otherUser, Watchlist, known);
        await RemoveAsync(Client, Watched, known);

        var response = await Client.PostAsJsonAsync("/api/library/watchlist", new { mediaId = unknown });
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Extensions["code"]!.ToString().Should().Be("CATALOG_UNAVAILABLE");
    }
}
