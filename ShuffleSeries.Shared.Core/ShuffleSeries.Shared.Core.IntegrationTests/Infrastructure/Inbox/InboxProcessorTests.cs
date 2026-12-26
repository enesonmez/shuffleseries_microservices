using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.Shared.Core.Domain.Inbox;
using ShuffleSeries.Shared.Core.Infrastructure.Inbox;
using ShuffleSeries.Shared.Core.Infrastructure.Persistence.Configurations;

namespace ShuffleSeries.Shared.Core.IntegrationTests.Infrastructure.Inbox;

[Collection(PostgresCollection.Name)]
public class InboxProcessorTests(PostgresFixture postgres)
{
    private sealed class TestInboxDbContext(DbContextOptions<TestInboxDbContext> options) : DbContext(options)
    {
        public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());
    }

    private TestInboxDbContext CreateContext() =>
        postgres.CreateContext<TestInboxDbContext>(o => new TestInboxDbContext(o));

    [Fact]
    public async Task ExecuteIdempotentAsync_WhenNewEvent_ShouldInvokeActionAndMarkProcessed_AndSkipSecondCall()
    {
        await using var context = CreateContext();
        var evt = new MediaDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), "Movie", DateTime.UtcNow, "corr-1");
        var callCount = 0;

        var firstProcessed = await InboxProcessor.ExecuteIdempotentAsync(
            context,
            evt,
            TimeProvider.System,
            NullLogger.Instance,
            _ =>
            {
                callCount++;
                return Task.CompletedTask;
            });

        var secondProcessed = await InboxProcessor.ExecuteIdempotentAsync(
            context,
            evt,
            TimeProvider.System,
            NullLogger.Instance,
            _ =>
            {
                callCount++;
                return Task.CompletedTask;
            });

        firstProcessed.Should().BeTrue();
        secondProcessed.Should().BeFalse();
        callCount.Should().Be(1);

        var stored = await context.InboxMessages.AsNoTracking().SingleAsync(x => x.Id == evt.Id);
        stored.IsProcessed.Should().BeTrue();
        stored.Error.Should().BeNull();
    }

    [Fact]
    public async Task ExecuteIdempotentAsync_WhenActionThrows_ShouldRecordErrorAndAllowRetryToSucceed()
    {
        await using var context = CreateContext();
        var evt = new EpisodeDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);

        var act = async () => await InboxProcessor.ExecuteIdempotentAsync(
            context,
            evt,
            TimeProvider.System,
            NullLogger.Instance,
            _ => throw new InvalidOperationException("Transient Redis timeout"));

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Transient Redis timeout*");

        var failedRecord = await context.InboxMessages.AsNoTracking().SingleAsync(x => x.Id == evt.Id);
        failedRecord.IsProcessed.Should().BeFalse();
        failedRecord.Error.Should().Contain("Transient Redis timeout");

        var retrySucceeded = await InboxProcessor.ExecuteIdempotentAsync(
            context,
            evt,
            TimeProvider.System,
            NullLogger.Instance,
            _ => Task.CompletedTask);

        retrySucceeded.Should().BeTrue();
        var recoveredRecord = await context.InboxMessages.AsNoTracking().SingleAsync(x => x.Id == evt.Id);
        recoveredRecord.IsProcessed.Should().BeTrue();
        recoveredRecord.Error.Should().BeNull();
    }

    [Fact]
    public async Task ExecuteIdempotentAsync_WhenAnotherPodHoldsTheClaim_ShouldThrow_InsteadOfReportingADuplicate()
    {
        await using var context = CreateContext();
        await using var otherPod = new TestInboxDbContext(new DbContextOptionsBuilder<TestInboxDbContext>()
            .UseNpgsql(context.Database.GetConnectionString())
            .Options);
        var evt = new EpisodeDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);
        var redelivered = () => InboxProcessor.ExecuteIdempotentAsync(
            otherPod, evt, TimeProvider.System, NullLogger.Instance, _ => Task.CompletedTask);

        await InboxProcessor.ExecuteIdempotentAsync(
            context, evt, TimeProvider.System, NullLogger.Instance, async _ => await redelivered.Should().ThrowAsync<EventInProgressException>());

        (await redelivered()).Should().BeFalse("the first pod has finished the event");
    }

    [Fact]
    public async Task ExecuteIdempotentAsync_WhenThePodDiedAfterItsClaim_ShouldRunTheEvent_OnceTheClaimIsStale()
    {
        await using var context = CreateContext();
        var evt = new EpisodeDeletedEvent(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);
        await InboxProcessor.ExecuteIdempotentAsync(context, evt, TimeProvider.System, NullLogger.Instance, _ => Task.CompletedTask);
        Task<int> LeaveClaimAsync(TimeSpan age) => context.InboxMessages
            .Where(x => x.Id == evt.Id)
            .ExecuteUpdateAsync(x => x
                .SetProperty(m => m.ProcessedAtUtc, (DateTime?)null)
                .SetProperty(m => m.ModifiedAtUtc, DateTime.UtcNow - age));
        var runs = 0;
        var redelivered = () => InboxProcessor.ExecuteIdempotentAsync(
            context, evt, TimeProvider.System, NullLogger.Instance, _ => Task.FromResult(runs++));

        await LeaveClaimAsync(age: TimeSpan.FromSeconds(1));
        await redelivered.Should().ThrowAsync<EventInProgressException>();
        runs.Should().Be(0);

        await LeaveClaimAsync(age: InboxProcessor.DefaultStaleClaimTimeout + TimeSpan.FromSeconds(1));
        (await redelivered()).Should().BeTrue();
        runs.Should().Be(1);
    }

    [Fact]
    public async Task PurgeProcessedMessagesAsync_WhenNothingIsOldEnough_ShouldReturnSafely()
    {
        await using var context = CreateContext();
        var act = async () => await InboxProcessor.PurgeProcessedMessagesAsync(
            context,
            TimeProvider.System,
            retentionDays: 7,
            NullLogger.Instance);

        await act.Should().NotThrowAsync();
    }
}
