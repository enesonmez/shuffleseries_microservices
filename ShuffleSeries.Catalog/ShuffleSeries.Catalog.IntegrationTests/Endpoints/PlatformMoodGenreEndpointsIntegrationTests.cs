using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Catalog.Api.Contracts.Requests.Genres;
using ShuffleSeries.Catalog.Api.Contracts.Requests.Moods;
using ShuffleSeries.Catalog.Api.Contracts.Requests.Platforms;
using ShuffleSeries.Catalog.Application.Features.Genres.Responses;
using ShuffleSeries.Catalog.Application.Features.Moods.Responses;
using ShuffleSeries.Catalog.Application.Features.Platforms.Responses;
using ShuffleSeries.Catalog.IntegrationTests.Infrastructure;

namespace ShuffleSeries.Catalog.IntegrationTests.Endpoints;

public class PlatformMoodGenreEndpointsIntegrationTests : CatalogIntegrationTestBase
{
    public PlatformMoodGenreEndpointsIntegrationTests(CatalogApiFactory factory) : base(factory)
    {
    }

    // --- PLATFORMS ---

    [Fact]
    public async Task GetActivePlatforms_ShouldReturnSeededPlatforms_AndServeFromCache()
    {
        // Act 1: Initial call (populates cache)
        var response1 = await Client.GetAsync("api/catalog/platforms?country=TR");
        response1.StatusCode.Should().Be(HttpStatusCode.OK);
        var platforms1 = await response1.Content.ReadFromJsonAsync<IReadOnlyList<PlatformResponse>>();
        platforms1.Should().NotBeNull();
        platforms1!.Count.Should().BeGreaterThanOrEqualTo(5);
        platforms1.Should().ContainSingle(p => p.Slug == "hbo-max")
            .Which.Should().Match<PlatformResponse>(p => p.Name == "HBO Max" && p.BaseWebUrl == "https://www.hbomax.com");
        platforms1.Should().NotContain(p => p.Slug == "blutv");

        // Act 2: Second call (served from memory cache)
        var response2 = await Client.GetAsync("api/catalog/platforms?country=TR");
        response2.StatusCode.Should().Be(HttpStatusCode.OK);
        var platforms2 = await response2.Content.ReadFromJsonAsync<IReadOnlyList<PlatformResponse>>();
        platforms2!.Count.Should().Be(platforms1.Count);
    }

    [Fact]
    public async Task Platforms_ShouldDependOnTheCountry_AndDefineTheCountryList()
    {
        (await Client.GetFromJsonAsync<string[]>("api/catalog/countries")).Should().Equal("DE", "GB", "TR", "US");
        var hulu = new CreatePlatformRequest("Hulu", "hulu", "https://img/h.svg", "https://img/hi.svg", "https://www.hulu.com", ["us", "JP"]);
        (await Client.PostAsJsonAsync("api/catalog/platforms", hulu)).StatusCode.Should().Be(HttpStatusCode.Created);

        (await SlugsAsync("US")).Should().Contain(["hulu", "netflix"]);
        (await SlugsAsync("tr")).Should().Contain("netflix").And.NotContain("hulu");
        (await SlugsAsync("FR")).Should().BeEmpty();
        (await Client.GetFromJsonAsync<string[]>("api/catalog/countries")).Should().Contain("JP");

        async Task<IEnumerable<string>> SlugsAsync(string country) =>
            (await Client.GetFromJsonAsync<PlatformResponse[]>($"api/catalog/platforms?country={country}"))!.Select(p => p.Slug);
    }

    [Fact]
    public async Task PlatformColorAndMoodImage_ShouldComeWithTheLists()
    {
        var platforms = await Client.GetFromJsonAsync<PlatformResponse[]>("api/catalog/platforms?country=TR");
        platforms!.Single(p => p.Slug == "netflix").BrandColorHex.Should().Be("#E50914");
        platforms!.Should().OnlyContain(p => p.BrandColorHex != null);

        const string image = "/assets/moods/chill-v1.webp";
        var mood = new CreateMoodRequest("chill-image", "#112233", "Chill", "Calm", "en", ImageUrl: image);
        (await Client.PostAsJsonAsync("api/catalog/moods", mood)).StatusCode.Should().Be(HttpStatusCode.Created);

        var moods = await Client.GetFromJsonAsync<MoodResponse[]>("api/catalog/moods");
        moods!.Single(m => m.Code == "chill-image").ImageUrl.Should().Be(image);
        moods!.Single(m => m.Code == "beyin-yakanlar").ImageUrl.Should().BeNull("the artwork is not ready yet");
    }

    [Fact]
    public async Task HugeCountryList_ShouldGetOneError_NotOnePerItem()
    {
        var request = new CreatePlatformRequest(
            "Big", "big", "https://img/b", "https://img/bi", "https://big.tv", [.. Enumerable.Repeat(string.Empty, 5_000)]);

        var response = await Client.PostAsJsonAsync("api/catalog/platforms", request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Length.Should().BeLessThan(2_000);
    }

    [Theory]
    [InlineData("api/catalog/moods", "imageUrl", "javascript:alert(1)")]
    [InlineData("api/catalog/moods", "imageUrl", "//evil.example/x.webp")]
    [InlineData("api/catalog/platforms", "brandColorHex", "#FFF")]
    public async Task InvalidImageOrColor_ShouldReturn400(string path, string field, string value)
    {
        var body = new Dictionary<string, object>
        {
            ["code"] = "bad", ["ambientColorHex"] = "#112233", ["description"] = "d", ["languageCode"] = "en",
            ["name"] = "Bad", ["slug"] = "bad", ["logoUrl"] = "https://img/l", ["inactiveLogoUrl"] = "https://img/i",
            ["baseWebUrl"] = "https://bad.tv", ["countryCodes"] = new[] { "TR" }, [field] = value
        };

        var response = await Client.PostAsJsonAsync(path, body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().ContainEquivalentOf(field);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?country=")]
    [InlineData("?country=TUR")]
    public async Task GetActivePlatforms_WithoutAValidCountry_ShouldReturn400(string query) =>
        (await Client.GetAsync("api/catalog/platforms" + query)).StatusCode.Should().Be(HttpStatusCode.BadRequest);

    [Fact]
    public async Task CreatePlatform_ShouldPersist_AndInvalidateCache()
    {
        // Arrange
        var request = new CreatePlatformRequest(
            Name: "Apple TV+",
            Slug: "apple-tv-plus",
            LogoUrl: "https://example.com/appletv.svg",
            InactiveLogoUrl: "https://example.com/appletv-dark.svg",
            BaseWebUrl: "https://tv.apple.com",
            CountryCodes: ["TR"],
            DisplayOrder: 10,
            IsActive: true);

        // Act - Create platform
        var postResponse = await Client.PostAsJsonAsync("api/catalog/platforms", request);
        postResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var platformId = await postResponse.Content.ReadFromJsonAsync<Guid>();
        platformId.Should().NotBeEmpty();

        // Assert - Subsequent GET retrieves newly created platform (cache was evicted)
        var getResponse = await Client.GetAsync("api/catalog/platforms?country=TR");
        var platforms = await getResponse.Content.ReadFromJsonAsync<IReadOnlyList<PlatformResponse>>();
        platforms.Should().Contain(p => p.Slug == "apple-tv-plus" && p.Name == "Apple TV+");
    }

    [Fact]
    public async Task UpdatePlatform_ShouldPersist_AndInvalidateCache()
    {
        // Arrange - Create a platform first
        var createRequest = new CreatePlatformRequest(
            Name: "Mubi Original",
            Slug: "mubi-orig",
            LogoUrl: "https://example.com/mubi.svg",
            InactiveLogoUrl: "https://example.com/mubi-dark.svg",
            BaseWebUrl: "https://mubi.com",
            CountryCodes: ["TR"],
            DisplayOrder: 20,
            IsActive: true);

        var postResponse = await Client.PostAsJsonAsync("api/catalog/platforms", createRequest);
        postResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var platformId = await postResponse.Content.ReadFromJsonAsync<Guid>();

        // Act - Update platform details
        var updateRequest = new UpdatePlatformRequest(
            Name: "MUBI Global",
            Slug: "mubi-global",
            LogoUrl: "https://example.com/mubi-v2.svg",
            InactiveLogoUrl: "https://example.com/mubi-dark-v2.svg",
            BaseWebUrl: "https://mubi.com/global",
            CountryCodes: ["TR"],
            BaseAppSchemeUrl: "mubi://",
            DisplayOrder: 25);

        var putResponse = await Client.PutAsJsonAsync($"api/catalog/platforms/{platformId}", updateRequest);
        putResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert - Verify updated values in GET
        var getResponse = await Client.GetAsync("api/catalog/platforms?country=TR");
        var platforms = await getResponse.Content.ReadFromJsonAsync<IReadOnlyList<PlatformResponse>>();
        var updated = platforms!.FirstOrDefault(p => p.Id == platformId);
        updated.Should().NotBeNull();
        updated!.Name.Should().Be("MUBI Global");
        updated.Slug.Should().Be("mubi-global");
        updated.LogoUrl.Should().Be("https://example.com/mubi-v2.svg");
        updated.BaseAppSchemeUrl.Should().Be("mubi://");
        updated.DisplayOrder.Should().Be(25);
    }

    [Fact]
    public async Task UpdatePlatform_WhenSlugConflict_ShouldReturn409()
    {
        // Arrange - Create first platform
        var p1 = new CreatePlatformRequest("Conflict Test 1", "conflict-slug-1", "https://example.com/1.svg", "https://example.com/1-d.svg", "https://example.com/1", ["TR"]);
        var postRes1 = await Client.PostAsJsonAsync("api/catalog/platforms", p1);
        postRes1.StatusCode.Should().Be(HttpStatusCode.Created);

        // Create second platform
        var p2 = new CreatePlatformRequest("Conflict Test 2", "conflict-slug-2", "https://example.com/2.svg", "https://example.com/2-d.svg", "https://example.com/2", ["TR"]);
        var postRes2 = await Client.PostAsJsonAsync("api/catalog/platforms", p2);
        postRes2.StatusCode.Should().Be(HttpStatusCode.Created);
        var p2Id = await postRes2.Content.ReadFromJsonAsync<Guid>();

        // Act - Try updating p2 to use p1's slug
        var updateRequest = new UpdatePlatformRequest("Conflict Test 2", "conflict-slug-1", "https://example.com/2.svg", "https://example.com/2-d.svg", "https://example.com/2", ["TR"]);
        var putResponse = await Client.PutAsJsonAsync($"api/catalog/platforms/{p2Id}", updateRequest);

        // Assert
        putResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task DeletePlatform_ShouldSoftDelete_AndEvictFromActiveList()
    {
        // Arrange - Create platform to delete
        var createRequest = new CreatePlatformRequest(
            Name: "BluTV Temp",
            Slug: "blutv-temp",
            LogoUrl: "https://example.com/blu.svg",
            InactiveLogoUrl: "https://example.com/blu-dark.svg",
            BaseWebUrl: "https://blutv.com",
            CountryCodes: ["TR"]);

        var postResponse = await Client.PostAsJsonAsync("api/catalog/platforms", createRequest);
        postResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var platformId = await postResponse.Content.ReadFromJsonAsync<Guid>();

        // Act - Delete platform
        var deleteResponse = await Client.DeleteAsync($"api/catalog/platforms/{platformId}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 1 - Subsequent GET does not contain deleted platform
        var getResponse = await Client.GetAsync("api/catalog/platforms?country=TR");
        var platforms = await getResponse.Content.ReadFromJsonAsync<IReadOnlyList<PlatformResponse>>();
        platforms.Should().NotContain(p => p.Id == platformId);

        // Assert 2 - Directly check DB with IgnoreQueryFilters to verify soft-delete
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ShuffleSeries.Catalog.Infrastructure.Persistence.CatalogDbContext>();
        var deletedEntity = await dbContext.Platforms
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == platformId);

        deletedEntity.Should().NotBeNull();
        deletedEntity!.IsDeleted.Should().BeTrue();
        deletedEntity.DeletedAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task DeletePlatform_WhenNotFound_ShouldReturn404()
    {
        // Act
        var deleteResponse = await Client.DeleteAsync($"api/catalog/platforms/{Guid.NewGuid()}");

        // Assert
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // --- MOODS ---

    [Fact]
    public async Task GetActiveMoods_WithContentNegotiation_ShouldReturnLocalizedMoods()
    {
        // Act
        var response = await Client.GetAsync("api/catalog/moods?lang=tr");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var moods = await response.Content.ReadFromJsonAsync<IReadOnlyList<MoodResponse>>();

        // Assert
        moods.Should().NotBeNull();
        moods!.Count.Should().BeGreaterThanOrEqualTo(9);
        moods.Should().Contain(m => m.Code == "beyin-yakanlar");
    }

    [Fact]
    public async Task CreateMood_ShouldPersist_AndInvalidateCache()
    {
        // Arrange
        var request = new CreateMoodRequest(
            Code: "korku-gerilim",
            AmbientColorHex: "#1a0000",
            Name: "Korku ve Gerilim",
            Description: "Tüyleri diken diken eden yapımlar.",
            LanguageCode: "tr",
            DisplayOrder: 20,
            IsActive: true);

        // Act
        var postResponse = await Client.PostAsJsonAsync("api/catalog/moods", request);
        postResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var moodId = await postResponse.Content.ReadFromJsonAsync<Guid>();
        moodId.Should().NotBeEmpty();

        // Assert - Cached list contains newly created mood
        var getResponse = await Client.GetAsync("api/catalog/moods?lang=tr");
        var moods = await getResponse.Content.ReadFromJsonAsync<IReadOnlyList<MoodResponse>>();
        moods.Should().Contain(m => m.Code == "korku-gerilim" && m.Name == "Korku ve Gerilim");
    }

    [Fact]
    public async Task DeleteMood_ShouldCascadeSoftDeleteMoodAndTranslations()
    {
        // Arrange - Create a mood with translation
        var request = new CreateMoodRequest(
            Code: "huzurlu-anlar",
            AmbientColorHex: "#00FF00",
            Name: "Huzurlu Anlar",
            Description: "Sakin ve dinlendirici içerikler.",
            LanguageCode: "tr");

        var postResponse = await Client.PostAsJsonAsync("api/catalog/moods", request);
        postResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var moodId = await postResponse.Content.ReadFromJsonAsync<Guid>();

        // Act - Delete mood
        var deleteResponse = await Client.DeleteAsync($"api/catalog/moods/{moodId}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 1 - Active moods no longer contains deleted mood
        var getResponse = await Client.GetAsync("api/catalog/moods?lang=tr");
        var moods = await getResponse.Content.ReadFromJsonAsync<IReadOnlyList<MoodResponse>>();
        moods.Should().NotContain(m => m.Id == moodId);

        // Assert 2 - Directly inspect PostgreSQL DB with IgnoreQueryFilters to verify CASCADE soft-delete
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ShuffleSeries.Catalog.Infrastructure.Persistence.CatalogDbContext>();

        var moodEntity = await dbContext.Moods
            .IgnoreQueryFilters()
            .Include(m => m.Translations)
            .FirstOrDefaultAsync(m => m.Id == moodId);

        moodEntity.Should().NotBeNull();
        moodEntity!.IsDeleted.Should().BeTrue();
        moodEntity.DeletedAtUtc.Should().NotBeNull();
        moodEntity.Translations.Should().NotBeEmpty();
        moodEntity.Translations.Should().AllSatisfy(t =>
        {
            t.IsDeleted.Should().BeTrue();
            t.DeletedAtUtc.Should().NotBeNull();
        });
    }

    // --- GENRES ---

    [Fact]
    public async Task GetActiveGenres_WithContentNegotiation_ShouldReturnLocalizedGenres()
    {
        // Act
        var response = await Client.GetAsync("api/catalog/genres?lang=tr");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var genres = await response.Content.ReadFromJsonAsync<IReadOnlyList<GenreResponse>>();

        // Assert
        genres.Should().NotBeNull();
        genres!.Count.Should().BeGreaterThanOrEqualTo(10);
        genres.Should().Contain(g => g.Code == "science-fiction");
    }

    [Fact]
    public async Task CreateGenre_ShouldPersist_AndInvalidateCache()
    {
        // Arrange
        var request = new CreateGenreRequest(
            Code: "anime",
            Name: "Anime",
            LanguageCode: "tr",
            Description: "Japon animasyon yapımları.",
            DisplayOrder: 30,
            IsActive: true);

        // Act
        var postResponse = await Client.PostAsJsonAsync("api/catalog/genres", request);
        postResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var genreId = await postResponse.Content.ReadFromJsonAsync<Guid>();
        genreId.Should().NotBeEmpty();

        // Assert - Cached list contains newly created genre
        var getResponse = await Client.GetAsync("api/catalog/genres?lang=tr");
        var genres = await getResponse.Content.ReadFromJsonAsync<IReadOnlyList<GenreResponse>>();
        genres.Should().Contain(g => g.Code == "anime" && g.Name == "Anime");
    }

    [Fact]
    public async Task DeleteGenre_ShouldCascadeSoftDeleteGenreAndTranslations()
    {
        // Arrange - Create a genre with translation
        var request = new CreateGenreRequest(
            Code: "cyberpunk",
            Name: "Cyberpunk",
            LanguageCode: "tr",
            Description: "Distopik gelecek ve ileri teknoloji temalı yapımlar.");

        var postResponse = await Client.PostAsJsonAsync("api/catalog/genres", request);
        postResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var genreId = await postResponse.Content.ReadFromJsonAsync<Guid>();

        // Act - Delete genre
        var deleteResponse = await Client.DeleteAsync($"api/catalog/genres/{genreId}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 1 - Active genres no longer contains deleted genre
        var getResponse = await Client.GetAsync("api/catalog/genres?lang=tr");
        var genres = await getResponse.Content.ReadFromJsonAsync<IReadOnlyList<GenreResponse>>();
        genres.Should().NotContain(g => g.Id == genreId);

        // Assert 2 - Directly inspect PostgreSQL DB with IgnoreQueryFilters to verify CASCADE soft-delete
        using var scope = Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ShuffleSeries.Catalog.Infrastructure.Persistence.CatalogDbContext>();

        var genreEntity = await dbContext.Genres
            .IgnoreQueryFilters()
            .Include(g => g.Translations)
            .FirstOrDefaultAsync(g => g.Id == genreId);

        genreEntity.Should().NotBeNull();
        genreEntity!.IsDeleted.Should().BeTrue();
        genreEntity.DeletedAtUtc.Should().NotBeNull();
        genreEntity.Translations.Should().NotBeEmpty();
        genreEntity.Translations.Should().AllSatisfy(t =>
        {
            t.IsDeleted.Should().BeTrue();
            t.DeletedAtUtc.Should().NotBeNull();
        });
    }

    [Fact]
    public async Task AddAndRemoveMoodTranslation_ShouldPersist_AndInvalidateCache()
    {
        // Arrange - Create a mood with default TR translation
        var createRequest = new CreateMoodRequest(
            Code: "retro-wave",
            AmbientColorHex: "#9900ff",
            Name: "Retro Dalgası",
            Description: "80'ler synthwave ve neon atmosferi.",
            LanguageCode: "tr",
            VibeTags: "neon,synth,80s");

        var createResponse = await Client.PostAsJsonAsync("api/catalog/moods", createRequest);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var moodId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        // Act 1 - Add English Translation
        var addTransRequest = new AddOrUpdateMoodTranslationRequest(
            LanguageCode: "en",
            Name: "Retro Wave",
            Description: "80s synthwave and neon atmosphere.",
            VibeTags: "neon,synthwave,retro");

        var addResponse = await Client.PostAsJsonAsync($"api/catalog/moods/{moodId}/translations", addTransRequest);
        addResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 1 - Active moods with lang=en returns English name
        var getEnResponse = await Client.GetAsync("api/catalog/moods?lang=en");
        var moodsEn = await getEnResponse.Content.ReadFromJsonAsync<IReadOnlyList<MoodResponse>>();
        var moodEn = moodsEn!.FirstOrDefault(m => m.Id == moodId);
        moodEn.Should().NotBeNull();
        moodEn!.Name.Should().Be("Retro Wave");

        // Act 2 - Remove English Translation
        var deleteResponse = await Client.DeleteAsync($"api/catalog/moods/{moodId}/translations/en");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 2 - Subsequent GET with lang=en falls back to Turkish (since EN is removed)
        var getFallbackResponse = await Client.GetAsync("api/catalog/moods?lang=en");
        var moodsFallback = await getFallbackResponse.Content.ReadFromJsonAsync<IReadOnlyList<MoodResponse>>();
        var moodFallback = moodsFallback!.FirstOrDefault(m => m.Id == moodId);
        moodFallback.Should().NotBeNull();
        moodFallback!.Name.Should().Be("Retro Dalgası");
    }

    [Fact]
    public async Task AddAndRemoveGenreTranslation_ShouldPersist_AndInvalidateCache()
    {
        // Arrange - Create a genre with default TR translation
        var createRequest = new CreateGenreRequest(
            Code: "post-apocalyptic",
            Name: "Kıyamet Sonrası",
            LanguageCode: "tr",
            Description: "Medeniyetin çöktüğü distopik dünyalar.");

        var createResponse = await Client.PostAsJsonAsync("api/catalog/genres", createRequest);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var genreId = await createResponse.Content.ReadFromJsonAsync<Guid>();

        // Act 1 - Add English Translation
        var addTransRequest = new AddOrUpdateGenreTranslationRequest(
            LanguageCode: "en",
            Name: "Post-Apocalyptic",
            Description: "Dystopian worlds after civilization collapse.");

        var addResponse = await Client.PostAsJsonAsync($"api/catalog/genres/{genreId}/translations", addTransRequest);
        addResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 1 - Active genres with lang=en returns English name
        var getEnResponse = await Client.GetAsync("api/catalog/genres?lang=en");
        var genresEn = await getEnResponse.Content.ReadFromJsonAsync<IReadOnlyList<GenreResponse>>();
        var genreEn = genresEn!.FirstOrDefault(g => g.Id == genreId);
        genreEn.Should().NotBeNull();
        genreEn!.Name.Should().Be("Post-Apocalyptic");

        // Act 1.5 - Upsert (Update) existing English Translation on tracked aggregate
        var updateTransRequest = new AddOrUpdateGenreTranslationRequest(
            LanguageCode: "en",
            Name: "Post-Apocalyptic Sci-Fi",
            Description: "Updated dystopian worlds description.");

        var updateResponse = await Client.PostAsJsonAsync($"api/catalog/genres/{genreId}/translations", updateTransRequest);
        updateResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var getUpdatedEnResponse = await Client.GetAsync("api/catalog/genres?lang=en");
        var genresUpdatedEn = await getUpdatedEnResponse.Content.ReadFromJsonAsync<IReadOnlyList<GenreResponse>>();
        genresUpdatedEn!.First(g => g.Id == genreId).Name.Should().Be("Post-Apocalyptic Sci-Fi");

        // Act 2 - Remove English Translation
        var deleteResponse = await Client.DeleteAsync($"api/catalog/genres/{genreId}/translations/en");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert 2 - Subsequent GET with lang=en falls back to Turkish (since EN is removed)
        var getFallbackResponse = await Client.GetAsync("api/catalog/genres?lang=en");
        var genresFallback = await getFallbackResponse.Content.ReadFromJsonAsync<IReadOnlyList<GenreResponse>>();
        var genreFallback = genresFallback!.FirstOrDefault(g => g.Id == genreId);
        genreFallback.Should().NotBeNull();
        genreFallback!.Name.Should().Be("Kıyamet Sonrası");
    }
}
