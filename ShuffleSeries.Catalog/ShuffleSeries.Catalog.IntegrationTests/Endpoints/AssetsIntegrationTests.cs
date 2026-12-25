using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Catalog.Application.Features.Moods.Responses;
using ShuffleSeries.Catalog.IntegrationTests.Infrastructure;

namespace ShuffleSeries.Catalog.IntegrationTests.Endpoints;

public class AssetsIntegrationTests(CatalogApiFactory factory) : CatalogIntegrationTestBase(factory)
{
    [Fact]
    public async Task EverySeededMood_ShouldPointToAnExistingImage()
    {
        var moods = await Client.GetFromJsonAsync<MoodResponse[]>("api/catalog/moods");
        using var anonymous = CreateUnauthorizedClient();

        moods.Should().HaveCount(9);
        foreach (var mood in moods!)
        {
            var response = await anonymous.GetAsync(mood.ImageUrl);
            response.StatusCode.Should().Be(HttpStatusCode.OK, mood.Code);
            response.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
        }
    }

    [Fact]
    public async Task MoodArtwork_ShouldBeServedWithoutAToken_AndCachedForGood()
    {
        var folder = Path.Combine(Factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath, "assets", "moods");
        var name = $"test-{Guid.NewGuid():N}.webp";
        await File.WriteAllBytesAsync(Path.Combine(folder, name), [1, 2, 3]);
        try
        {
            using var anonymous = CreateUnauthorizedClient();
            var response = await anonymous.GetAsync($"assets/moods/{name}");

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Content.Headers.ContentType!.MediaType.Should().Be("image/webp");
            response.Headers.CacheControl!.ToString().Should().Contain("immutable");
            (await anonymous.GetAsync("assets/moods/missing.webp")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await anonymous.GetAsync("assets/%2e%2e/%2e%2e/appsettings.json")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        finally
        {
            File.Delete(Path.Combine(folder, name));
        }
    }
}
