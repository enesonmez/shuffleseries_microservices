using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using ShuffleSeries.ApiGateway.Api.RateLimiting;
using ShuffleSeries.Shared.Core.Testing;

namespace ShuffleSeries.ApiGateway.IntegrationTests;

public class GatewayIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public GatewayIntegrationTests(WebApplicationFactory<Program> factory)
    {
        TestJwtGenerator.ConfigureEnvironment();
        _factory = factory;
    }

    [Fact]
    public async Task RateLimiting_StrictLimiter_ShouldReturn429_WhenLimitExceeded()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.10");

        // All at once: one by one, the waits for the unreachable service give the limiter time to refill
        var responses = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => client.PostAsync("/api/auth/login", content: null)));

        // 20 pass at once; a slow machine can add a few refills of 5
        var rejected = responses.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests).ToList();
        rejected.Should().HaveCountGreaterThan(0).And.HaveCountLessThanOrEqualTo(20);
        rejected.Should().OnlyContain(r => r.Headers.RetryAfter != null && r.Headers.RetryAfter.Delta >= TimeSpan.FromSeconds(1));
    }

    [Theory]
    [InlineData("/api/auth/refresh", "198.51.100.11", false)]
    [InlineData("/api/auth/revoke", "198.51.100.12", false)]
    [InlineData("/api/auth/me", "198.51.100.13", false)]
    [InlineData("/api/auth/account", "198.51.100.14", false)]
    [InlineData("/api/auth/guest", "198.51.100.15", true)]
    [InlineData("/api/auth/change-password", "198.51.100.16", true)]
    [InlineData("/api/auth/refresh/anything", "198.51.100.17", true)]
    public async Task RateLimiting_ShouldBeStrict_ExceptForRunningSessions(string path, string ip, bool strict)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", ip);

        var responses = await Task.WhenAll(Enumerable.Range(0, 40).Select(_ => client.PostAsync(path, content: null)));

        responses.Any(r => r.StatusCode == HttpStatusCode.TooManyRequests).Should().Be(strict);
    }

    [Theory]
    [InlineData("/api/shuffle/movies", true)]
    [InlineData("/api/shuffle/series/0196c0de-0000-7000-8000-000000000001/episodes", true)]
    [InlineData("/api/shuffle/a-later-card-endpoint", true)]
    [InlineData("/api/shuffle/swipe-action", false)]
    [InlineData("/api/shuffle/admin/pool-status", false)]
    public async Task RateLimiting_ShouldLimitCardDraws_PerUser(string path, bool limited)
    {
        using var user = CreateSignedInClient();

        // Below the general limit of 100 per second, so only the card limit can refuse
        var responses = await Task.WhenAll(Enumerable.Range(0, 45).Select(_ => user.GetAsync(path)));

        // One token comes back every 2 seconds; a slow machine can add a few
        var rejected = responses.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests).ToList();
        rejected.Count.Should().BeInRange(limited ? 1 : 0, limited ? 45 - CardDrawLimiter.Burst : 0);
        rejected.Should().OnlyContain(r => r.Headers.RetryAfter != null);

        using var someoneElse = CreateSignedInClient();
        (await someoneElse.GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task CorrelationId_ShouldBePreserved_WhenHeaderProvided()
    {
        var client = _factory.CreateClient();
        const string expectedCorrelationId = "custom-test-correlation-id-98765";
        client.DefaultRequestHeaders.Add("X-Correlation-ID", expectedCorrelationId);

        var response = await client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Correlation-ID", out var values).Should().BeTrue();
        values.Should().Contain(expectedCorrelationId);
    }

    [Fact]
    public async Task CorrelationId_ShouldBeGenerated_WhenHeaderMissing()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Correlation-ID", out var values).Should().BeTrue();
        var generatedId = values!.FirstOrDefault();
        generatedId.Should().NotBeNullOrWhiteSpace();
        Guid.TryParse(generatedId, out _).Should().BeTrue("Otomatik üretilen CorrelationId geçerli bir GUID olmalıdır.");
    }

    [Fact]
    public async Task HealthProbes_LivenessAndReadiness_ShouldReturn200AndValidJson()
    {
        var client = _factory.CreateClient();

        var liveResponse = await client.GetAsync("/health/live");
        liveResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var liveContent = await liveResponse.Content.ReadAsStringAsync();
        liveContent.Should().Contain("Healthy");
        liveContent.Should().Contain("Liveness");

        var readyResponse = await client.GetAsync("/health/ready");
        readyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var readyContent = await readyResponse.Content.ReadAsStringAsync();
        readyContent.Should().Contain("Readiness");
    }

    [Fact]
    public async Task SwaggerUI_ShouldReturn200OK()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/swagger/index.html");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
    }

    [Fact]
    public async Task DownstreamUnreachable_ShouldReturnProblemDetails_WithDownstreamServiceUnavailableCode()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.30");

        // Catalog cluster downstream'i yerel birimde kapalı olduğu için proxy error handler devreye girer
        var response = await client.GetAsync("/catalog-api/openapi/unreachable-test");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.BadGateway, HttpStatusCode.ServiceUnavailable, HttpStatusCode.GatewayTimeout);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Extensions.Should().ContainKey("code");
        problem.Extensions["code"]?.ToString().Should().Be("DOWNSTREAM_SERVICE_UNAVAILABLE");
    }

    [Fact]
    public async Task CatalogRoute_WithoutAuthToken_ShouldReturn401Unauthorized_AtGatewayEdge()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.40");

        var response = await client.GetAsync("/api/catalog/movies");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Extensions.Should().ContainKey("code");
        problem.Extensions["code"]?.ToString().Should().Be("AUTH_UNAUTHORIZED");
    }

    [Fact]
    public async Task AssetsRoute_ShouldBePublic_AndReadOnly()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.46");

        // 502 means the request passed the Gateway without a token; the service behind it is not running here
        (await client.GetAsync("/assets/moods/any.webp")).StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await client.PostAsync("/assets/moods/any.webp", content: null)).StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
    }

    [Theory]
    [InlineData("/api/shuffle/admin/pool-status")]
    [InlineData("/api/library/watchlist")]
    [InlineData("/api/tickets/balance")]
    public async Task ServiceRoute_WithoutAuthToken_ShouldReturn401Unauthorized_AtGatewayEdge(string path)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.45");

        var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Extensions.Should().ContainKey("code");
        problem.Extensions["code"]?.ToString().Should().Be("AUTH_UNAUTHORIZED");
    }

    [Theory]
    [InlineData("/catalog-api/swagger/index.html")]
    [InlineData("/catalog-api/scalar/v1")]
    [InlineData("/identity-api/swagger/index.html")]
    [InlineData("/identity-api/scalar/v1")]
    [InlineData("/shuffle-api/swagger/index.html")]
    [InlineData("/shuffle-api/scalar/v1")]
    [InlineData("/library-api/swagger/index.html")]
    [InlineData("/library-api/scalar/v1")]
    [InlineData("/economy-api/swagger/index.html")]
    [InlineData("/economy-api/scalar/v1")]
    [InlineData("/economy.v1.TicketGrpc/SpendTicket")]
    [InlineData("/library.v1.LibraryGrpc/GetSavedTitles")]
    [InlineData("/api/search/anything")]
    public async Task RemovedSubServiceUiRoutes_ShouldReturn404NotFound(string removedPath)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.50");

        var response = await client.GetAsync(removedPath);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private HttpClient CreateSignedInClient()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtGenerator.GenerateToken());
        return client;
    }
}
