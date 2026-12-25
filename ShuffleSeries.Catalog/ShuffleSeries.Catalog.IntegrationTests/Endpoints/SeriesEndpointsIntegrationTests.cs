using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Catalog.Api.Contracts.Requests.Series;
using ShuffleSeries.Catalog.Application.Features.Series.Commands.CreateSeries;
using ShuffleSeries.Catalog.Application.Features.Series.Responses;
using ShuffleSeries.Catalog.Domain.Enums;
using ShuffleSeries.Catalog.IntegrationTests.Infrastructure;

namespace ShuffleSeries.Catalog.IntegrationTests.Endpoints;

public class SeriesEndpointsIntegrationTests : CatalogIntegrationTestBase
{
    public SeriesEndpointsIntegrationTests(CatalogApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Database_ShouldContainSeededMoodsAndPlatforms_OnStartup()
    {
        await ExecuteDbContextAsync(async context =>
        {
            var moods = await context.Moods.Include(m => m.Translations).ToListAsync();
            moods.Count.Should().BeGreaterThanOrEqualTo(9);
            moods.Should().Contain(m => m.Code == "beyin-yakanlar");
            moods.Should().Contain(m => m.Code == "kafa-dagitmalik");
            moods.Should().Contain(m => m.Code == "icini-isitanlar");
            moods.Should().Contain(m => m.Code == "zeka-oyunlari");
            moods.Should().Contain(m => m.Code == "ufkunu-genislet");

            var platforms = await context.Platforms.ToListAsync();
            platforms.Count.Should().BeGreaterThanOrEqualTo(5);
            platforms.Should().Contain(p => p.Slug == "netflix");
            platforms.Should().Contain(p => p.Slug == "prime-video");
        });
    }

    [Fact]
    public async Task CreateSeries_WithValidPayload_ShouldPersistInRealPostgreSql_AndReturn201Created()
    {
        // Arrange
        var command = new CreateSeriesCommand(
            ReleaseYear: 2022,
            SeriesType: SeriesType.Standard,
            PosterUrl: "https://example.com/severance.jpg",
            BackdropUrl: "https://example.com/severance-bg.jpg",
            LanguageCode: "tr",
            Title: "Severance",
            Overview: "Lumos mystery sci-fi series",
            Tagline: "Please do not attempt to leave",
            TmdbId: 115746,
            ImdbId: "tt11280740",
            ImdbRating: 8.7,
            ImdbVotes: 180000,
            TotalSeasons: 2);

        // Act
        var response = await Client.PostAsJsonAsync("api/catalog/series", command);

        // Assert HTTP Response
        var contentString = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.Created, because: contentString);
        response.Headers.Location.Should().NotBeNull();

        var createdId = await response.Content.ReadFromJsonAsync<Guid>();
        createdId.Should().NotBeEmpty();

        // Assert Database State (Gerçek PostgreSQL sorgusu)
        await ExecuteDbContextAsync(async context =>
        {
            var seriesInDb = await context.Series
                .Include(s => s.Translations)
                .FirstOrDefaultAsync(s => s.Id == createdId);

            seriesInDb.Should().NotBeNull();
            seriesInDb!.ReleaseYear.Should().Be(2022);
            seriesInDb.SeriesType.Should().Be(SeriesType.Standard);
            seriesInDb.TmdbId.Should().Be(115746);
            seriesInDb.ImdbId.Should().Be("tt11280740");
            seriesInDb.IsDeleted.Should().BeFalse();
            seriesInDb.Translations.Should().ContainSingle(t => t.Title == "Severance");
            seriesInDb.Translations.First().Overview.Should().Be("Lumos mystery sci-fi series");

            // Outbox mesajının da gerçek veritabanına yazıldığını doğrula (PostgreSQL jsonb uyumlu)
            var messages = await context.OutboxMessages
                .Where(m => m.Type.Contains("MediaCreatedDomainEvent"))
                .ToListAsync();
            var outboxMessage = messages.FirstOrDefault(m => m.Content.Contains(createdId.ToString()));
            outboxMessage.Should().NotBeNull();
        });
    }

    [Fact]
    public async Task CreateSeries_WithDuplicateTmdbId_ShouldReturn409Conflict()
    {
        // Arrange
        var command1 = new CreateSeriesCommand(
            TmdbId: 1396,
            ImdbId: "tt0903747",
            ReleaseYear: 2008,
            SeriesType: SeriesType.Standard,
            PosterUrl: "https://example.com/bb.jpg",
            BackdropUrl: null,
            LanguageCode: "tr",
            Title: "Breaking Bad",
            Overview: "Chemistry teacher turns kingpin");

        var firstResponse = await Client.PostAsJsonAsync("api/catalog/series", command1);
        firstResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var command2 = new CreateSeriesCommand(
            TmdbId: 1396,
            ImdbId: "tt9999999",
            ReleaseYear: 2008,
            SeriesType: SeriesType.Standard,
            PosterUrl: "https://example.com/bb2.jpg",
            BackdropUrl: null,
            LanguageCode: "tr",
            Title: "Breaking Bad Remake",
            Overview: "Chemistry teacher turns kingpin");

        // Act (Aynı TmdbId ile ikinci kayıt)
        var secondResponse = await Client.PostAsJsonAsync("api/catalog/series", command2);

        // Assert (ConflictException -> 409 Conflict)
        secondResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GetSeriesById_WhenSeriesExists_ShouldReturn200Ok_AndCorrectData()
    {
        // Arrange
        var createCommand = new CreateSeriesCommand(
            TmdbId: 70523,
            ImdbId: "tt5753856",
            ReleaseYear: 2017,
            SeriesType: SeriesType.Standard,
            PosterUrl: "https://example.com/dark.jpg",
            BackdropUrl: null,
            LanguageCode: "tr",
            Title: "Dark",
            Overview: "Winden time travel puzzle");

        var createResponse = await Client.PostAsJsonAsync("api/catalog/series", createCommand);
        var seriesId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        // Act
        var getResponse = await Client.GetAsync($"api/catalog/series/{seriesId}?country=TR");

        // Assert
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var seriesDto = await getResponse.Content.ReadFromJsonAsync<SeriesDetailResponse>();
        seriesDto.Should().NotBeNull();
        seriesDto!.Id.Should().Be(seriesId);
        seriesDto.Translations.Should().ContainSingle(t => t.Title == "Dark");
        seriesDto.TmdbId.Should().Be(70523);
        seriesDto.ImdbId.Should().Be("tt5753856");
    }

    [Fact]
    public async Task GetSeriesById_WhenNotExists_ShouldReturn404NotFound()
    {
        // Act
        var response = await Client.GetAsync($"api/catalog/series/{Guid.NewGuid()}?country=TR");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteSeries_ShouldSoftDeleteInPostgreSql_AndHideFromGetEndpoint()
    {
        // Arrange
        var createCommand = new CreateSeriesCommand(
            TmdbId: 67744,
            ImdbId: "tt5290382",
            ReleaseYear: 2017,
            SeriesType: SeriesType.Standard,
            PosterUrl: "https://example.com/mindhunter.jpg",
            BackdropUrl: null,
            LanguageCode: "tr",
            Title: "Mindhunter",
            Overview: "FBI behavioral science unit");

        var createResponse = await Client.PostAsJsonAsync("api/catalog/series", createCommand);
        var seriesId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        // Act (Soft delete isteği)
        var deleteResponse = await Client.DeleteAsync($"api/catalog/series/{seriesId}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 1: Normal API üzerinden sorgulanamamalı (Global Query Filter)
        var getResponse = await Client.GetAsync($"api/catalog/series/{seriesId}?country=TR");
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Assert 2: Veritabanında fiziksel olarak silinmemiş, IsDeleted=true ve DeletedAtUtc dolu olmalı
        await ExecuteDbContextAsync(async context =>
        {
            var rawEntity = await context.Series
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == seriesId);

            rawEntity.Should().NotBeNull();
            rawEntity!.IsDeleted.Should().BeTrue();
            rawEntity.DeletedAtUtc.Should().NotBeNull();
        });
    }

    [Fact]
    public async Task CreateSeries_WithEmptyTitle_ShouldReturn400BadRequest_WhenValidationFails()
    {
        // Arrange
        var command = new CreateSeriesCommand(
            TmdbId: 99901,
            ImdbId: "tt9990001",
            ReleaseYear: 2020,
            SeriesType: SeriesType.Standard,
            PosterUrl: "https://example.com/poster.jpg",
            BackdropUrl: null,
            LanguageCode: "tr",
            Title: "",
            Overview: "Valid Description");

        // Act
        var response = await Client.PostAsJsonAsync("api/catalog/series", command);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateSeries_WithValidPayload_ShouldUpdateInPostgreSql_AndReturn204NoContent()
    {
        // Arrange
        var createCommand = new CreateSeriesCommand(
            TmdbId: 76331,
            ImdbId: "tt7660850",
            ReleaseYear: 2018,
            SeriesType: SeriesType.Standard,
            PosterUrl: "https://example.com/succession.jpg",
            BackdropUrl: null,
            LanguageCode: "tr",
            Title: "Succession",
            Overview: "Media dynasty satire");

        var createResponse = await Client.PostAsJsonAsync("api/catalog/series", createCommand);
        var seriesId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        var updateRequest = new UpdateSeriesRequest(
            TmdbId: 76331,
            ImdbId: "tt7660850",
            ReleaseYear: 2019,
            SeriesType: SeriesType.Standard,
            TotalSeasons: 4,
            ImdbRating: 8.9,
            ImdbVotes: 200000);

        // Act
        var updateResponse = await Client.PutAsJsonAsync($"api/catalog/series/{seriesId}", updateRequest);

        // Assert HTTP
        updateResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert Database State
        await ExecuteDbContextAsync(async context =>
        {
            var updated = await context.Series.FirstOrDefaultAsync(s => s.Id == seriesId);
            updated.Should().NotBeNull();
            updated!.ReleaseYear.Should().Be(2019);
            updated.TotalSeasons.Should().Be(4);
            updated.TmdbId.Should().Be(76331);
            updated.ImdbId.Should().Be("tt7660850");
            updated.ImdbRating.Should().Be(8.9);
            updated.ModifiedAtUtc.Should().NotBeNull();

            // Outbox mesajının yazıldığını doğrula
            var updateMessages = await context.OutboxMessages
                .Where(m => m.Type.Contains("MediaUpdatedDomainEvent"))
                .ToListAsync();
            var outboxMessage = updateMessages.FirstOrDefault(m => m.Content.Contains(seriesId.ToString()));
            outboxMessage.Should().NotBeNull();
        });
    }

    [Fact]
    public async Task UpdateSeries_WithInvalidPayload_ShouldReturn400BadRequest()
    {
        // Arrange (ReleaseYear < 1888 is invalid)
        var id = Guid.NewGuid();
        var request = new UpdateSeriesRequest(
            TmdbId: 10001,
            ImdbId: "tt1000001",
            ReleaseYear: 1800,
            SeriesType: SeriesType.Standard,
            TotalSeasons: 1);

        // Act
        var response = await Client.PutAsJsonAsync($"api/catalog/series/{id}", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateSeries_WhenNotFound_ShouldReturn404NotFound()
    {
        // Arrange
        var nonExistentId = Guid.NewGuid();
        var request = new UpdateSeriesRequest(
            TmdbId: 10002,
            ImdbId: "tt1000002",
            ReleaseYear: 2020,
            SeriesType: SeriesType.Standard,
            TotalSeasons: 1);

        // Act
        var response = await Client.PutAsJsonAsync($"api/catalog/series/{nonExistentId}", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteSeries_WhenNotFound_ShouldReturn404NotFound()
    {
        // Act
        var response = await Client.DeleteAsync($"api/catalog/series/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
