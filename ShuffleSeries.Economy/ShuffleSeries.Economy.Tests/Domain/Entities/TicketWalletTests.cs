using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Economy.Domain.Enums;

namespace ShuffleSeries.Economy.Tests.Domain.Entities;

public class TicketWalletTests
{
    private static readonly DateTime _now = new(2026, 12, 26, 15, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime _midnight = new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);
    private static readonly TicketRules _rules = CreateRules();

    private static TicketRules CreateRules(int dailyTickets = 15, int honeymoonDays = 14) =>
        TicketRules.Create(_now.AddYears(-1), guestTickets: 3, honeymoonDays, dailyTickets, ratingsPerReward: 3, ticketsPerReward: 3, maxRatingTicketsPerDay: 9);

    private static TicketWallet OpenGuest() => TicketWallet.Open(Guid.NewGuid(), isGuest: true, isPremium: false, _rules, _now);

    private static TicketWallet OpenAccount(DateTime? nowUtc = null) =>
        TicketWallet.Open(Guid.NewGuid(), isGuest: false, isPremium: false, _rules, nowUtc ?? _now);

    /// <summary>An account whose honeymoon ended yesterday, with today's quota.</summary>
    private static TicketWallet OpenAccountAfterHoneymoon()
    {
        var wallet = OpenAccount(_now.AddDays(-15));
        wallet.Sync(isGuest: false, isPremium: false, _rules, _now);
        return wallet;
    }

    private static void Spend(TicketWallet wallet, int times, DateTime nowUtc)
    {
        for (var i = 0; i < times; i++)
            wallet.TrySpend(nowUtc).Should().Be(TicketSpendResult.Charged);
    }

    private static void Rate(TicketWallet wallet, int times, DateTime nowUtc)
    {
        for (var i = 0; i < times; i++)
            wallet.CountRating(_rules, nowUtc);
    }

    [Fact]
    public void Open_ShouldRefuseEmptyUserId()
    {
        var act = () => TicketWallet.Open(Guid.Empty, isGuest: true, isPremium: false, _rules, _now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Guest_ShouldSpendThreeTickets_AndNeverGetNewOnes()
    {
        var wallet = OpenGuest();

        Spend(wallet, 3, _now);

        wallet.TrySpend(_now).Should().Be(TicketSpendResult.Insufficient);
        wallet.Sync(isGuest: true, isPremium: false, _rules, _now.AddDays(5)).Should().BeFalse();
        wallet.TrySpend(_now.AddDays(5)).Should().Be(TicketSpendResult.Insufficient);
        wallet.HoneymoonEndsAtUtc.Should().BeNull();
    }

    [Fact]
    public void Account_ShouldSpendNothing_UntilTheExactEndOfTheHoneymoon()
    {
        var wallet = OpenAccount();
        var end = _now.AddDays(14);

        wallet.HoneymoonEndsAtUtc.Should().Be(end);
        wallet.TrySpend(end.AddTicks(-1)).Should().Be(TicketSpendResult.Free);
        wallet.TrySpend(end).Should().Be(TicketSpendResult.Charged);
        wallet.QuotaRemaining.Should().Be(14);
    }

    [Fact]
    public void GuestWhoCreatesAnAccount_ShouldStartTheHoneymoon_Once()
    {
        var wallet = OpenGuest();
        Spend(wallet, 3, _now);

        wallet.Sync(isGuest: false, isPremium: false, _rules, _now.AddHours(1)).Should().BeTrue();
        wallet.Sync(isGuest: false, isPremium: false, _rules, _now.AddDays(3));

        wallet.IsGuest.Should().BeFalse();
        wallet.HoneymoonEndsAtUtc.Should().Be(_now.AddHours(1).AddDays(14));
        wallet.QuotaRemaining.Should().Be(15);
    }

    [Fact]
    public void Account_ShouldNotBecomeAGuestAgain_WhenAnOldTokenArrives()
    {
        var wallet = OpenAccount();

        wallet.Sync(isGuest: true, isPremium: false, _rules, _now);

        wallet.IsGuest.Should().BeFalse();
        wallet.TrySpend(_now).Should().Be(TicketSpendResult.Free);
    }

    [Fact]
    public void Quota_ShouldRenewAtUtcMidnight_WithoutAddingWhatWasLeft()
    {
        var wallet = OpenAccountAfterHoneymoon();
        Spend(wallet, 5, _now);

        wallet.Sync(isGuest: false, isPremium: false, _rules, _midnight.AddTicks(-1)).Should().BeFalse();
        wallet.QuotaRemaining.Should().Be(10);

        wallet.Sync(isGuest: false, isPremium: false, _rules, _midnight).Should().BeTrue();
        wallet.QuotaRemaining.Should().Be(15);
    }

    [Fact]
    public void Quota_ShouldNotRenewAgain_WhenAPodWithASlowerClockAnswers()
    {
        var wallet = OpenAccountAfterHoneymoon();
        wallet.Sync(isGuest: false, isPremium: false, _rules, _midnight);
        Spend(wallet, 1, _midnight);

        wallet.Sync(isGuest: false, isPremium: false, _rules, _midnight.AddSeconds(-1)).Should().BeFalse();
        wallet.Sync(isGuest: false, isPremium: false, _rules, _midnight.AddSeconds(1)).Should().BeFalse();

        wallet.QuotaRemaining.Should().Be(14);
    }

    [Fact]
    public void NewRules_ShouldChangeTheNextQuota_ButNotTodaysQuotaOrARunningHoneymoon()
    {
        var newRules = CreateRules(dailyTickets: 12, honeymoonDays: 7);
        var inHoneymoon = OpenAccount();
        var wallet = OpenAccountAfterHoneymoon();

        inHoneymoon.Sync(isGuest: false, isPremium: false, newRules, _now);
        wallet.Sync(isGuest: false, isPremium: false, newRules, _now);
        inHoneymoon.HoneymoonEndsAtUtc.Should().Be(_now.AddDays(14));
        wallet.QuotaRemaining.Should().Be(15);

        wallet.Sync(isGuest: false, isPremium: false, newRules, _midnight);
        wallet.QuotaRemaining.Should().Be(12);
    }

    [Fact]
    public void EarnedTickets_ShouldBeSpentAfterTheQuota_AndSurviveMidnight()
    {
        var wallet = OpenAccountAfterHoneymoon();
        Rate(wallet, 3, _now);

        Spend(wallet, 16, _now);
        (wallet.QuotaRemaining, wallet.EarnedTickets).Should().Be((0, 2));

        wallet.Sync(isGuest: false, isPremium: false, _rules, _midnight);
        (wallet.QuotaRemaining, wallet.EarnedTickets).Should().Be((15, 2));
    }

    [Fact]
    public void Rating_ShouldPayOnEveryThird_AndStopAtNineTicketsADay()
    {
        var wallet = OpenAccountAfterHoneymoon();

        Rate(wallet, 2, _now);
        wallet.EarnedTickets.Should().Be(0);
        Rate(wallet, 1, _now);
        wallet.EarnedTickets.Should().Be(3);
        Rate(wallet, 20, _now);
        (wallet.EarnedTickets, wallet.RatingProgress).Should().Be((9, 0));

        // No request came in between: the rating itself has to notice the new day
        Rate(wallet, 3, _midnight);
        wallet.EarnedTickets.Should().Be(12);
        wallet.QuotaRemaining.Should().Be(15);
    }

    [Fact]
    public void Rating_ShouldPayNothing_ToGuestsAndUsersWithoutALimit()
    {
        var guest = OpenGuest();
        var inHoneymoon = OpenAccount();
        var premium = OpenAccountAfterHoneymoon();
        premium.Sync(isGuest: false, isPremium: true, _rules, _now);

        foreach (var wallet in new[] { guest, inHoneymoon, premium })
        {
            Rate(wallet, 6, _now);
            (wallet.EarnedTickets, wallet.RatingProgress).Should().Be((0, 0));
        }
    }

    [Fact]
    public void Premium_ShouldSpendNothing_AndKeepEarnedTicketsForLater()
    {
        var wallet = OpenAccountAfterHoneymoon();
        Rate(wallet, 3, _now);

        wallet.Sync(isGuest: false, isPremium: true, _rules, _now);
        wallet.TrySpend(_now).Should().Be(TicketSpendResult.Free);

        wallet.Sync(isGuest: false, isPremium: false, _rules, _now);
        wallet.TrySpend(_now).Should().Be(TicketSpendResult.Charged);
        wallet.EarnedTickets.Should().Be(3);
    }
}
