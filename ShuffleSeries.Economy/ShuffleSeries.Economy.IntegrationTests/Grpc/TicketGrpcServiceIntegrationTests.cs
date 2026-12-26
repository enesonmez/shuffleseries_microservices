using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Economy.IntegrationTests.Infrastructure;

namespace ShuffleSeries.Economy.IntegrationTests.Grpc;

public class TicketGrpcServiceIntegrationTests(EconomyApiFactory factory) : EconomyIntegrationTestBase(factory)
{
    private const int Rounds = 5; // a race test can pass once by luck

    private Task SetWalletAsync(int quota, int earned) => QueryDbAsync(db => db.TicketWallets
        .Where(x => x.Id == UserId)
        .ExecuteUpdateAsync(s => s.SetProperty(x => x.QuotaRemaining, quota).SetProperty(x => x.EarnedTickets, earned)));

    [Fact]
    public async Task SpendTicket_WithoutToken_ShouldBeUnauthenticated()
    {
        var act = () => SpendAsync(token: null);

        (await act.Should().ThrowAsync<RpcException>()).Which.StatusCode.Should().Be(StatusCode.Unauthenticated);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task SpendTicket_WithInvalidKey_ShouldBeInvalidArgument(string key)
    {
        var act = () => SpendAsync(GuestToken, key);

        (await act.Should().ThrowAsync<RpcException>()).Which.StatusCode.Should().Be(StatusCode.InvalidArgument);
        (await QueryDbAsync(db => db.TicketWallets.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task SpendTicket_ShouldAnswerWithTheNewBalance()
    {
        await OpenAccountAfterHoneymoonAsync();
        await SetWalletAsync(quota: 1, earned: 1);

        var fromQuota = await SpendAsync(AccountToken);
        var fromEarned = await SpendAsync(AccountToken);
        var refused = await SpendAsync(AccountToken);

        (fromQuota.Spent, fromQuota.Balance.Daily, fromQuota.Balance.Earned, fromQuota.Balance.Total).Should().Be((true, 0, 1, 1));
        (fromEarned.Spent, fromEarned.Balance.Total).Should().Be((true, 0));
        (refused.Spent, refused.Balance.Total).Should().Be((false, 0));
        refused.Balance.RenewsAt.ToDateTime().Should().Be(Clock.UtcNow.Date.AddDays(1));
        refused.Balance.HoneymoonEndsAt.Should().BeNull();
    }

    [Fact]
    public async Task HoneymoonAndPremium_ShouldSpendNothing_AndStoreNoKey()
    {
        (await SpendAsync(AccountToken)).Balance.IsUnlimited.Should().BeTrue();
        Clock.Advance(TimeSpan.FromDays(15));

        var premium = await SpendAsync(PremiumToken);

        (premium.Spent, premium.Balance.IsUnlimited, premium.Balance.Daily).Should().Be((true, true, 15));
        (await QueryDbAsync(db => db.TicketSpends.CountAsync())).Should().Be(0);
    }

    [Fact]
    public async Task SameKeyAtOnce_ShouldTakeOneTicket()
    {
        await OpenAccountAfterHoneymoonAsync();

        for (var round = 1; round <= Rounds; round++)
        {
            var key = Guid.NewGuid();

            var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => SpendAsync(AccountToken, key)));

            answers.Should().OnlyContain(a => a.Spent);
            (await GetBalanceAsync(AccountToken)).Daily.Should().Be(15 - round);
        }
    }

    [Fact]
    public async Task FiveCardsAtOnce_WithThreeTickets_ShouldSpendExactlyThree()
    {
        await OpenAccountAfterHoneymoonAsync();

        for (var round = 0; round < Rounds; round++)
        {
            await SetWalletAsync(quota: 2, earned: 1);

            var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SpendAsync(AccountToken)));

            answers.Count(a => a.Spent).Should().Be(3);
            (await GetBalanceAsync(AccountToken)).Total.Should().Be(0);
        }
    }

    [Fact]
    public async Task RefusedKey_ShouldWork_OnceThereIsATicket()
    {
        await OpenAccountAfterHoneymoonAsync();
        await SetWalletAsync(quota: 0, earned: 0);
        var key = Guid.NewGuid();
        (await SpendAsync(AccountToken, key)).Spent.Should().BeFalse();

        await SetWalletAsync(quota: 0, earned: 1);

        (await SpendAsync(AccountToken, key)).Spent.Should().BeTrue();
        (await GetBalanceAsync(AccountToken)).Total.Should().Be(0);
    }

    [Fact]
    public async Task OldKeys_ShouldBeDeletedWithANewQuota_ButRecentOnesStay()
    {
        await OpenAccountAfterHoneymoonAsync();
        await SpendAsync(AccountToken);
        Clock.Advance(TimeSpan.FromDays(29));
        var recentKey = Guid.NewGuid();
        await SpendAsync(AccountToken, recentKey);
        (await QueryDbAsync(db => db.TicketSpends.CountAsync())).Should().Be(2);

        Clock.Advance(TimeSpan.FromDays(2));
        var repeated = await SpendAsync(AccountToken, recentKey);

        (repeated.Spent, repeated.Balance.Daily).Should().Be((true, 15));
        (await QueryDbAsync(db => db.TicketSpends.SingleAsync())).IdempotencyKey.Should().Be(recentKey);
    }

    [Fact]
    public async Task SameKeyOfAnotherUser_ShouldNotCountAsARepeat()
    {
        var key = Guid.NewGuid();
        await SpendAsync(GuestToken, key);

        var other = await SpendAsync(CreateGuestToken(Guid.NewGuid()), key);

        other.Balance.Total.Should().Be(2);
        (await GetBalanceAsync(GuestToken)).Total.Should().Be(2);
    }
}
