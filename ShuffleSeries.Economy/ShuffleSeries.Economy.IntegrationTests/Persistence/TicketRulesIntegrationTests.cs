using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShuffleSeries.Economy.Application.Features.Tickets.Responses;
using ShuffleSeries.Economy.IntegrationTests.Infrastructure;

namespace ShuffleSeries.Economy.IntegrationTests.Persistence;

public class TicketRulesIntegrationTests(EconomyApiFactory factory) : EconomyIntegrationTestBase(factory)
{
    /// <summary>The way rules are changed until there is a back office (docs/db-design.md).</summary>
    private Task<int> InsertRulesAsync(DateTime effectiveFromUtc, int dailyTickets = 12, int ratingsPerReward = 3, int ticketsPerReward = 3) => QueryDbAsync(db =>
        db.Database.ExecuteSqlAsync($"""
            INSERT INTO "TicketRules" ("Id", "EffectiveFromUtc", "GuestTickets", "HoneymoonDays", "DailyTickets", "RatingsPerReward",
                "TicketsPerReward", "MaxRatingTicketsPerDay", "CreatedAtUtc", "CreatedBy", "IsDeleted")
            VALUES (gen_random_uuid(), {effectiveFromUtc}, 3, 14, {dailyTickets}, {ratingsPerReward}, {ticketsPerReward}, 9, now(), 'test', false)
            """));

    private async Task<int> GetDailyTicketsAsync() =>
        (await CreateClient(AccountToken).GetFromJsonAsync<TicketRulesResponse>("/api/tickets/rules"))!.DailyTickets;

    [Fact]
    public async Task NewRules_ShouldApplyFromTheirDate_AndOnlyAfterTheCacheExpires()
    {
        await OpenAccountAfterHoneymoonAsync();
        await InsertRulesAsync(Clock.UtcNow.AddDays(1));

        Factory.ForgetCachedRules();
        (await GetDailyTicketsAsync()).Should().Be(15, "the new rules start tomorrow");

        Clock.Advance(TimeSpan.FromDays(1));
        (await GetDailyTicketsAsync()).Should().Be(15, "the cached rules answer without asking the database");

        Factory.ForgetCachedRules();
        (await GetDailyTicketsAsync()).Should().Be(12);
        (await GetBalanceAsync(AccountToken)).Daily.Should().Be(12);
    }

    [Theory]
    [InlineData(-1, 3, 3)]
    [InlineData(15, 0, 3)]
    [InlineData(15, 3, 10)] // more than the daily limit of 9: nobody could ever get the reward
    public async Task InvalidRules_ShouldBeRefusedByTheDatabase(int dailyTickets, int ratingsPerReward, int ticketsPerReward)
    {
        var act = () => InsertRulesAsync(Clock.UtcNow, dailyTickets, ratingsPerReward, ticketsPerReward);

        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task NegativeBalance_ShouldBeRefusedByTheDatabase()
    {
        await GetBalanceAsync(GuestToken);

        var act = () => QueryDbAsync(db => db.TicketWallets.ExecuteUpdateAsync(s => s.SetProperty(x => x.QuotaRemaining, -1)));

        (await act.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
    }
}
