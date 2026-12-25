using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.UserLibrary.Application.Features.Library.Responses;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;
using Wolverine;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

[Collection(UserLibraryCollectionFixture.Name)]
public abstract class UserLibraryIntegrationTestBase : IAsyncLifetime
{
    protected UserLibraryIntegrationTestBase(UserLibraryApiFactory factory)
    {
        Factory = factory;
        Client = CreateClient(UserId);
    }

    protected UserLibraryApiFactory Factory { get; }

    protected FakeCatalogClient Catalog => Factory.Catalog;

    protected Guid UserId { get; } = Guid.NewGuid();

    protected HttpClient Client { get; }

    public Task InitializeAsync() => Factory.ResetStateAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected HttpClient CreateUnauthorizedClient() => Factory.CreateClient();

    protected HttpClient CreateClient(Guid userId, string role = SystemRoles.Standard)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtGenerator.GenerateToken(userId, role));
        return client;
    }

    protected static async Task SaveAsync(HttpClient client, string list, Guid mediaId, Guid? moodId = null)
    {
        var response = await client.PostAsJsonAsync($"/api/library/{list}", new { mediaId, moodId });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    protected static async Task RemoveAsync(HttpClient client, string list, Guid mediaId)
    {
        var response = await client.DeleteAsync($"/api/library/{list}/{mediaId}");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    protected static async Task<LibraryPageResponse> GetAsync(HttpClient client, string pathAndQuery, string country = "TR") =>
        (await client.GetFromJsonAsync<LibraryPageResponse>(
            $"/api/library/{pathAndQuery}{(pathAndQuery.Contains('?') ? '&' : '?')}country={country}"))!;

    protected static async Task<Guid[]> GetIdsAsync(HttpClient client, string pathAndQuery) =>
        [.. (await GetAsync(client, pathAndQuery)).Items.Select(i => i.MediaId)];

    protected async Task<T> QueryDbAsync<T>(Func<UserLibraryDbContext, Task<T>> query)
    {
        using var scope = Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<UserLibraryDbContext>());
    }

    /// <summary>Delivers the event the way other services do: through the RabbitMQ queue of this service.</summary>
    protected async Task DeliverAsync<T>(T integrationEvent)
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>()
            .EndpointFor(new Uri($"rabbitmq://queue/{UserLibrary.Infrastructure.DependencyInjection.InboundQueueName}"))
            .SendAsync(integrationEvent);
    }

    protected static async Task WaitUntilAsync(Func<Task<bool>> condition, string because)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.Elapsed < TimeSpan.FromSeconds(30))
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(100);
        }

        Assert.Fail(because);
    }
}
