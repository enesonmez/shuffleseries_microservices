using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using ShuffleSeries.Identity.Domain.Events;
using ShuffleSeries.Identity.Infrastructure.BackgroundJobs;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.Shared.Core.Domain.Outbox;

namespace ShuffleSeries.Identity.IntegrationTests.Infrastructure.BackgroundJobs;

/// <summary>
/// Real RabbitMQ, really stopped. The queue stands in for another service that must hear about deleted accounts.
/// </summary>
public class ProcessOutboxMessagesJobBrokerOutageTests(IdentityApiFactory factory) : IdentityIntegrationTestBase(factory)
{
    private const string QueueName = "test.identity.outage";

    public override async Task InitializeAsync()
    {
        await Factory.ResetStateAsync();
        await WithBrokerAsync(async channel =>
        {
            await channel.QueueDeclareAsync(QueueName, durable: true, exclusive: false, autoDelete: false);
            await channel.QueueBindAsync(QueueName, "shuffleseries.identity", routingKey: string.Empty);
            await channel.QueuePurgeAsync(QueueName);
        });
    }

    public override Task DisposeAsync() => WithBrokerAsync(channel => channel.QueueDeleteAsync(QueueName));

    [Fact]
    public async Task Execute_WhenServiceStopsDuringOutage_ShouldStillDeliverTheEventOnce()
    {
        var messageId = await AddDeletedAccountMessageAsync();

        await using (var stoppingService = Factory.WithWebHostBuilder(_ => { }))
        {
            var services = stoppingService.Services;
            await Factory.StopBrokerAsync();
            await RunJobAsync(services);
        }

        await Factory.StartBrokerAsync();
        await RunJobUntilNothingIsPendingAsync();

        (await ReadDeliveredEventIdsAsync()).Should().Equal(messageId);
    }

    [Fact]
    public async Task Execute_WhileBrokerIsDown_ShouldKeepRowsAndRetries_ThenDeliverEachOnce()
    {
        Guid[] messageIds =
        [
            await AddDeletedAccountMessageAsync(),
            await AddDeletedAccountMessageAsync(),
            await AddDeletedAccountMessageAsync()
        ];

        await Factory.StopBrokerAsync();
        for (var run = 0; run <= ProcessOutboxMessagesJob.MaxRetries; run++)
        {
            await RunJobAsync(Factory.Services);
        }

        (await ReadOutboxAsync()).Should().HaveCount(3)
            .And.OnlyContain(m => m.ProcessedOnUtc == null && m.RetryCount == 0);

        await Factory.StartBrokerAsync();
        await RunJobUntilNothingIsPendingAsync();

        (await ReadDeliveredEventIdsAsync()).Should().BeEquivalentTo(messageIds);
    }

    [Fact]
    public async Task Execute_WhenContentIsBroken_ShouldQuarantineAfterThreeTries_AndDeliverTheRest()
    {
        var brokenId = await AddDeletedAccountMessageAsync(content: "[1, 2, 3]");
        var goodId = await AddDeletedAccountMessageAsync();

        for (var run = 0; run <= ProcessOutboxMessagesJob.MaxRetries; run++)
        {
            await RunJobAsync(Factory.Services);
        }

        var broken = (await ReadOutboxAsync()).Single(m => m.Id == brokenId);
        broken.ProcessedOnUtc.Should().BeNull();
        broken.RetryCount.Should().Be(ProcessOutboxMessagesJob.MaxRetries);
        broken.Error.Should().NotBeNullOrWhiteSpace();
        (await ReadDeliveredEventIdsAsync()).Should().Equal(goodId);
    }

    [Fact]
    public async Task Execute_WhenBrokerRestartsBeforeTheEventIsRead_ShouldNotLoseIt()
    {
        var messageId = await AddDeletedAccountMessageAsync();
        await RunJobUntilNothingIsPendingAsync();

        await Factory.StopBrokerAsync();
        await Factory.StartBrokerAsync();

        (await ReadDeliveredEventIdsAsync()).Should().Equal(messageId);
    }

    private async Task<Guid> AddDeletedAccountMessageAsync(string? content = null)
    {
        var message = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = nameof(UserAccountDeletedDomainEvent),
            Content = content ?? JsonSerializer.Serialize(new UserAccountDeletedDomainEvent(Guid.NewGuid(), "deleted@shuffleseries.com")),
            OccurredOnUtc = DateTime.UtcNow
        };

        await using var dbContext = Factory.CreateDbContext();
        dbContext.OutboxMessages.Add(message);
        await dbContext.SaveChangesAsync();
        return message.Id;
    }

    private async Task<List<OutboxMessage>> ReadOutboxAsync()
    {
        await using var dbContext = Factory.CreateDbContext();
        return await dbContext.OutboxMessages.AsNoTracking().ToListAsync();
    }

    private static async Task RunJobAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ProcessOutboxMessagesJob>().Execute(null!);
    }

    // The client needs a few seconds to notice that the broker is back
    private async Task RunJobUntilNothingIsPendingAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var dbContext = Factory.CreateDbContext();
        while (await dbContext.OutboxMessages.AnyAsync(m => m.ProcessedOnUtc == null, timeout.Token))
        {
            await RunJobAsync(Factory.Services);
            await Task.Delay(TimeSpan.FromMilliseconds(500), timeout.Token);
        }
    }

    private async Task<List<Guid>> ReadDeliveredEventIdsAsync()
    {
        // Longer than Wolverine's own retries, so a second copy would be seen
        await Task.Delay(TimeSpan.FromSeconds(2));

        List<Guid> ids = [];
        await WithBrokerAsync(async channel =>
        {
            while (await channel.BasicGetAsync(QueueName, autoAck: true) is { } delivery)
            {
                ids.Add(JsonSerializer.Deserialize<UserAccountDeletedEvent>(delivery.Body.Span, JsonSerializerOptions.Web)!.Id);
            }
        });
        return ids;
    }

    private async Task WithBrokerAsync(Func<IChannel, Task> action)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(Factory.BrokerConnectionString) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await action(channel);
    }
}
