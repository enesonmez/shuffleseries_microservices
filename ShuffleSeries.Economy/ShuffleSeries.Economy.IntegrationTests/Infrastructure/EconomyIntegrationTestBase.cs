using System.Net.Http.Headers;
using System.Net.Http.Json;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Economy.Api.Grpc;
using ShuffleSeries.Economy.Application.Features.Tickets.Responses;
using ShuffleSeries.Economy.Infrastructure.Persistence;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using SpendTicketResponse = ShuffleSeries.Economy.Api.Grpc.SpendTicketResponse;

namespace ShuffleSeries.Economy.IntegrationTests.Infrastructure;

[Collection(EconomyCollectionFixture.Name)]
public abstract class EconomyIntegrationTestBase(EconomyApiFactory factory) : IAsyncLifetime
{
    protected EconomyApiFactory Factory { get; } = factory;

    protected TestClock Clock => Factory.Clock;

    protected Guid UserId { get; } = Guid.NewGuid();

    protected string GuestToken => CreateGuestToken(UserId);

    protected string AccountToken => TestJwtGenerator.GenerateToken(UserId, SystemRoles.Standard, permissions: []);

    protected string PremiumToken => TestJwtGenerator.GenerateToken(UserId, SystemRoles.Premium, [SystemPermissions.ShuffleVip]);

    protected static string CreateGuestToken(Guid userId) =>
        TestJwtGenerator.GenerateToken(userId, SystemRoles.Guest, permissions: [], isGuest: true);

    public Task InitializeAsync() => Factory.ResetStateAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task<TicketBalanceResponse> GetBalanceAsync(string token) =>
        (await CreateClient(token).GetFromJsonAsync<TicketBalanceResponse>("/api/tickets/balance"))!;

    protected HttpClient CreateClient(string? token)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = token is null ? null : new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected Task<SpendTicketResponse> SpendAsync(string? token, Guid? key = null) =>
        SpendAsync(token, (key ?? Guid.NewGuid()).ToString());

    protected async Task<SpendTicketResponse> SpendAsync(string? token, string key)
    {
        using var channel = GrpcChannel.ForAddress(
            Factory.Server.BaseAddress,
            new GrpcChannelOptions { HttpHandler = Factory.Server.CreateHandler() });
        var headers = token is null ? new Metadata() : new Metadata { { "authorization", $"Bearer {token}" } };

        return await new TicketGrpc.TicketGrpcClient(channel)
            .SpendTicketAsync(new SpendTicketRequest { IdempotencyKey = key }, headers);
    }

    /// <summary>An account whose honeymoon is over, with a full quota of 15 tickets for today.</summary>
    protected async Task OpenAccountAfterHoneymoonAsync()
    {
        (await GetBalanceAsync(AccountToken)).IsUnlimited.Should().BeTrue();
        Clock.Advance(TimeSpan.FromDays(15));
        (await GetBalanceAsync(AccountToken)).Should().Match<TicketBalanceResponse>(b => b.Daily == 15 && !b.IsUnlimited);
    }

    protected async Task<T> QueryDbAsync<T>(Func<EconomyDbContext, Task<T>> query)
    {
        using var scope = Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<EconomyDbContext>());
    }

    protected Task DeliverAsync<TEvent>(TEvent integrationEvent) where TEvent : IIntegrationEvent =>
        Factory.Services.DeliverAsync(Economy.Infrastructure.DependencyInjection.InboundQueueName, integrationEvent);
}
