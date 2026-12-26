using Microsoft.EntityFrameworkCore;
using ShuffleSeries.Economy.IntegrationTests.Infrastructure;
using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.Shared.Core.Domain.Events;

namespace ShuffleSeries.Economy.IntegrationTests.Messaging;

public class IdentityAndLibraryEventsIntegrationTests(EconomyApiFactory factory) : EconomyIntegrationTestBase(factory)
{
    private MediaRatedEvent Rating(Guid? mediaId = null) =>
        new(Guid.NewGuid(), UserId, mediaId ?? Guid.NewGuid(), MediaRatingTier.Liked, DateTime.UtcNow);

    private Task WaitUntilProcessedAsync(int count) => WaitUntilAsync(
        () => QueryDbAsync(async db => await db.InboxMessages.CountAsync(m => m.ProcessedAtUtc != null) == count),
        $"{count} events should have been processed");

    [Fact]
    public async Task TwelveRatingsInOneDay_ShouldEarnNineTickets()
    {
        await OpenAccountAfterHoneymoonAsync();

        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => DeliverAsync(Rating())));
        await WaitUntilProcessedAsync(12);

        var balance = await GetBalanceAsync(AccountToken);
        (balance.Earned, balance.Total).Should().Be((9, 24));
        (await QueryDbAsync(db => db.RatedMedia.CountAsync())).Should().Be(12);
    }

    [Fact]
    public async Task SameTitleRatedThreeTimes_ShouldCountOnce()
    {
        await OpenAccountAfterHoneymoonAsync();
        var title = Guid.NewGuid();

        for (var i = 0; i < 3; i++)
        {
            await DeliverAsync(Rating(title));
        }

        await WaitUntilProcessedAsync(3);

        (await QueryDbAsync(db => db.TicketWallets.SingleAsync())).Should()
            .Match<Domain.Entities.TicketWallet>(w => w.RatingProgress == 1 && w.EarnedTickets == 0);
    }

    [Fact]
    public async Task SameEventDeliveredTwice_ShouldCountOnce()
    {
        await OpenAccountAfterHoneymoonAsync();
        var rating = Rating();

        await DeliverAsync(rating);
        await DeliverAsync(rating);
        await DeliverAsync(Rating());
        await WaitUntilProcessedAsync(2);

        (await QueryDbAsync(db => db.TicketWallets.SingleAsync())).RatingProgress.Should().Be(2);
    }

    [Fact]
    public async Task TitleRatedInTheHoneymoon_ShouldNotEarnAnythingLater()
    {
        await GetBalanceAsync(AccountToken);
        var title = Guid.NewGuid();
        await DeliverAsync(Rating(title));
        await WaitUntilProcessedAsync(1);
        Clock.Advance(TimeSpan.FromDays(15));

        await DeliverAsync(Rating(title));
        await WaitUntilProcessedAsync(2);

        (await QueryDbAsync(db => db.TicketWallets.SingleAsync())).RatingProgress.Should().Be(0);
    }

    [Fact]
    public async Task DeletedAccount_ShouldLeaveNothing_EvenWhenARatingArrivesLater()
    {
        var other = CreateGuestToken(Guid.NewGuid());
        await SpendAsync(other);
        await OpenAccountAfterHoneymoonAsync();
        await SpendAsync(AccountToken);
        await DeliverAsync(Rating());
        await WaitUntilProcessedAsync(1);

        await DeliverAsync(new UserAccountDeletedEvent(Guid.NewGuid(), UserId, "deleted@example.invalid", DateTime.UtcNow));
        await WaitUntilProcessedAsync(2);
        await DeliverAsync(Rating());
        await WaitUntilProcessedAsync(3);

        (await QueryDbAsync(db => db.TicketWallets.CountAsync(x => x.Id == UserId))).Should().Be(0);
        (await QueryDbAsync(db => db.TicketSpends.CountAsync(x => x.UserId == UserId))).Should().Be(0);
        (await QueryDbAsync(db => db.RatedMedia.CountAsync())).Should().Be(0);
        (await GetBalanceAsync(other)).Total.Should().Be(2);
    }
}
