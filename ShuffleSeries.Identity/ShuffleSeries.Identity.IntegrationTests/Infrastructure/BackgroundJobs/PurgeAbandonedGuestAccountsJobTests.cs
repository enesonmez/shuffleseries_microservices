using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Domain.Events;
using ShuffleSeries.Identity.Infrastructure.BackgroundJobs;
using ShuffleSeries.Identity.Infrastructure.Persistence;

namespace ShuffleSeries.Identity.IntegrationTests.Infrastructure.BackgroundJobs;

public class PurgeAbandonedGuestAccountsJobTests(IdentityApiFactory factory) : IdentityIntegrationTestBase(factory)
{
    private static readonly DateTime _abandonedAt = DateTime.UtcNow.AddDays(-(PurgeAbandonedGuestAccountsJob.InactiveDaysThreshold + 5));

    // Boş veritabanı: bu testler kendi verisini kurar, tohum (seed) verisine dayanmaz.
    public override Task InitializeAsync() => Factory.ResetStateAsync();

    [Fact]
    public async Task ExecuteAsync_ShouldDeleteOnlyAbandonedGuestAndPublishItsDeletion()
    {
        var abandonedGuest = User.CreateGuest();
        abandonedGuest.AddRefreshToken("expired-token", _abandonedAt.AddDays(1));
        var guestWithSession = User.CreateGuest();
        guestWithSession.AddRefreshToken("active-token", DateTime.UtcNow.AddDays(1));
        var alreadyDeletedGuest = User.CreateGuest();
        alreadyDeletedGuest.DeleteAccount(DateTime.UtcNow);
        var registeredUser = User.CreateStandard("keep.standard@shuffleseries.com", "hashed_pw");
        await AddUsersAsync(_abandonedAt, abandonedGuest, guestWithSession, alreadyDeletedGuest, registeredUser);
        var recentGuest = User.CreateGuest();
        await AddUsersAsync(DateTime.UtcNow, recentGuest);

        await RunJobAsync();

        await using var db = Factory.CreateDbContext();
        (await db.Users.IgnoreQueryFilters().Select(u => u.Id).ToListAsync())
            .Should().BeEquivalentTo([guestWithSession.Id, alreadyDeletedGuest.Id, registeredUser.Id, recentGuest.Id]);
        (await db.RefreshTokens.Select(rt => rt.TokenHash).ToListAsync()).Should().Equal("active-token");
        (await GetPublishedUserIdsAsync()).Should().Equal(abandonedGuest.Id);

        await TriggerOutboxJobAsync();

        var message = await db.OutboxMessages.SingleAsync();
        message.Error.Should().BeNull();
        message.ProcessedOnUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_WhenBacklogExceedsBatchSize_ShouldFinishInNextRun()
    {
        var guests = Enumerable.Range(0, PurgeAbandonedGuestAccountsJob.BatchSize + 1).Select(_ => User.CreateGuest()).ToArray();
        await AddUsersAsync(_abandonedAt, guests);

        await RunJobAsync();

        await using var db = Factory.CreateDbContext();
        (await db.Users.CountAsync()).Should().Be(1);
        (await db.OutboxMessages.CountAsync()).Should().Be(PurgeAbandonedGuestAccountsJob.BatchSize);

        await RunJobAsync();

        (await db.Users.CountAsync()).Should().Be(0);
        (await GetPublishedUserIdsAsync()).Should().BeEquivalentTo(guests.Select(g => g.Id));
    }

    [Fact]
    public async Task ExecuteAsync_WhenOutboxWriteFails_ShouldKeepGuestForNextRun()
    {
        var guest = User.CreateGuest();
        await AddUsersAsync(_abandonedAt, guest);

        var act = () => RunJobAsync(db => db.SavingChanges += (_, _) => throw new InvalidOperationException("crash after delete"));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("crash after delete");
        await using var db = Factory.CreateDbContext();
        (await db.Users.Select(u => u.Id).ToListAsync()).Should().Equal(guest.Id);
        (await db.OutboxMessages.AnyAsync()).Should().BeFalse();

        await RunJobAsync();

        (await db.Users.AnyAsync()).Should().BeFalse();
        (await GetPublishedUserIdsAsync()).Should().Equal(guest.Id);
    }

    [Fact]
    public async Task ExecuteAsync_WhenAnotherPodHoldsGuest_ShouldSkipItWithoutWaiting()
    {
        var heldGuest = User.CreateGuest();
        var freeGuest = User.CreateGuest();
        await AddUsersAsync(_abandonedAt, heldGuest, freeGuest);

        await using var otherPod = Factory.CreateDbContext();
        await using var otherTransaction = await otherPod.Database.BeginTransactionAsync();
        await otherPod.Users.FromSql($"""SELECT * FROM "Users" WHERE "Id" = {heldGuest.Id} FOR UPDATE""").AsNoTracking().ToListAsync();

        await RunJobAsync(db => db.Database.SetCommandTimeout(TimeSpan.FromSeconds(5)));

        await using var db = Factory.CreateDbContext();
        (await db.Users.Select(u => u.Id).ToListAsync()).Should().Equal(heldGuest.Id);
        (await GetPublishedUserIdsAsync()).Should().Equal(freeGuest.Id);
    }

    // Interceptor'sız context kayıt olaylarını outbox'a yazmaz; tabloda yalnız temizlik işinin satırları kalır.
    private async Task AddUsersAsync(DateTime createdAtUtc, params User[] users)
    {
        await using var db = Factory.CreateDbContext();
        db.Users.AddRange(users);
        foreach (var user in users)
        {
            db.Entry(user).Property(u => u.CreatedAtUtc).CurrentValue = createdAtUtc;
        }

        await db.SaveChangesAsync();
    }

    private async Task RunJobAsync(Action<IdentityDbContext>? configure = null)
    {
        await using var db = Factory.CreateDbContext();
        configure?.Invoke(db);
        await new PurgeAbandonedGuestAccountsJob(db, TimeProvider.System, NullLogger<PurgeAbandonedGuestAccountsJob>.Instance)
            .ExecuteAsync();
    }

    private async Task<List<Guid>> GetPublishedUserIdsAsync()
    {
        await using var db = Factory.CreateDbContext();
        var messages = await db.OutboxMessages.AsNoTracking().ToListAsync();
        messages.Should().OnlyContain(m => m.Type == nameof(UserAccountDeletedDomainEvent));
        return messages.ConvertAll(m => JsonSerializer.Deserialize<UserAccountDeletedDomainEvent>(m.Content)!.UserId);
    }
}
