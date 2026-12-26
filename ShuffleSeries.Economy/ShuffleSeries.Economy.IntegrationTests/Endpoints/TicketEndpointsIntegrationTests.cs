using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Economy.Application.Features.Tickets.Responses;
using ShuffleSeries.Economy.IntegrationTests.Infrastructure;

namespace ShuffleSeries.Economy.IntegrationTests.Endpoints;

public class TicketEndpointsIntegrationTests(EconomyApiFactory factory) : EconomyIntegrationTestBase(factory)
{
    [Theory]
    [InlineData("balance")]
    [InlineData("rules")]
    public async Task WithoutToken_ShouldReturn401(string path)
    {
        var response = await CreateClient(token: null).GetAsync($"/api/tickets/{path}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task NewGuest_ShouldHaveThreeTickets_ThatAreNotRenewed()
    {
        (await GetBalanceAsync(GuestToken)).Should().Be(new TicketBalanceResponse(3, 3, 0, false, null, null));

        await SpendAsync(GuestToken);
        Clock.Advance(TimeSpan.FromDays(1));

        (await GetBalanceAsync(GuestToken)).Should().Be(new TicketBalanceResponse(2, 2, 0, false, null, null));
    }

    [Fact]
    public async Task NewAccount_ShouldBeUnlimited_ForFourteenDays()
    {
        var end = Clock.UtcNow.AddDays(14);

        (await GetBalanceAsync(AccountToken)).Should().Be(
            new TicketBalanceResponse(15, 15, 0, true, end, Clock.UtcNow.Date.AddDays(1)));

        Clock.Advance(TimeSpan.FromDays(14));
        (await GetBalanceAsync(AccountToken)).Should().Be(
            new TicketBalanceResponse(15, 15, 0, false, null, Clock.UtcNow.Date.AddDays(1)));
    }

    [Fact]
    public async Task FirstAnswer_ShouldEqualTheStoredOne()
    {
        // The clock counts in 0.1 microseconds, PostgreSQL stores whole microseconds
        Clock.Advance(TimeSpan.FromTicks(7));

        var first = await GetBalanceAsync(AccountToken);

        (await GetBalanceAsync(AccountToken)).Should().Be(first);
    }

    [Fact]
    public async Task GuestWhoCreatedAnAccount_ShouldBeUnlimited_BeforeAnyEventArrives()
    {
        for (var i = 0; i < 3; i++)
        {
            (await SpendAsync(GuestToken)).Spent.Should().BeTrue();
        }

        (await SpendAsync(GuestToken)).Spent.Should().BeFalse();

        var balance = await GetBalanceAsync(AccountToken);

        balance.IsUnlimited.Should().BeTrue();
        balance.HoneymoonEndsAtUtc.Should().Be(Clock.UtcNow.AddDays(14));
    }

    [Fact]
    public async Task FirstRequestsAtOnce_ShouldOpenOneWallet()
    {
        for (var round = 0; round < 5; round++)
        {
            await Factory.ResetStateAsync();

            var balances = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => GetBalanceAsync(AccountToken)));

            balances.Distinct().Should().ContainSingle();
            (await QueryDbAsync(db => db.TicketWallets.CountAsync())).Should().Be(1);
        }
    }

    [Fact]
    public async Task Rules_ShouldComeFromTheMigration()
    {
        var rules = await CreateClient(GuestToken).GetFromJsonAsync<TicketRulesResponse>("/api/tickets/rules");

        rules.Should().Be(new TicketRulesResponse(3, 14, 15, 3, 3, 9));
    }
}
