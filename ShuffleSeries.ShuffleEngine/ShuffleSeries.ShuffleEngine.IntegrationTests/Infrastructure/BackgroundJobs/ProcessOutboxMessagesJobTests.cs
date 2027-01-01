using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.Shared.Core.Domain.Outbox;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.RabbitMq;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Domain.Events;
using ShuffleSeries.ShuffleEngine.Infrastructure.BackgroundJobs;
using ShuffleSeries.ShuffleEngine.Infrastructure.Persistence;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure.BackgroundJobs;

public class ProcessOutboxMessagesJobTests(ShuffleEngineApiFactory factory) : ShuffleEngineIntegrationTestBase(factory)
{
    [Fact]
    public async Task Execute_ShouldDeliverTheSwipeToRabbitMq_AndSendItOnce()
    {
        // A queue like the one History & Analytics will bind
        var connectionFactory = new ConnectionFactory();
        connectionFactory.ConfigureFrom(Factory.Services.GetRequiredService<IConfiguration>());
        await using var connection = await connectionFactory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        var queue = (await channel.QueueDeclareAsync()).QueueName;
        await channel.QueueBindAsync(queue, "shuffleseries.shuffleengine", routingKey: string.Empty);

        var (key, swiped) = (Guid.NewGuid(), new CardSwipedDomainEvent(Guid.NewGuid(), Guid.NewGuid(), CardSwipeAction.Watched));
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IShuffleOutbox>().AddOnceAsync(key, swiped);
        var job = scope.ServiceProvider.GetRequiredService<ProcessOutboxMessagesJob>();

        await job.Execute(null!);
        await job.Execute(null!);

        var message = await scope.ServiceProvider.GetRequiredService<ShuffleEngineDbContext>().OutboxMessages.AsNoTracking().SingleAsync();
        (message.ProcessedOnUtc is not null, message.Error, message.RetryCount).Should().Be((true, null, 0));

        var delivery = await channel.BasicGetAsync(queue, autoAck: true);
        var sent = JsonSerializer.Deserialize<ShuffleSwipedEvent>(delivery!.Body.Span, JsonSerializerOptions.Web)!;
        (sent.Id, sent.UserId, sent.MediaId, sent.Action).Should().Be((key, swiped.UserId, swiped.MediaId, swiped.Action));
        (await channel.BasicGetAsync(queue, autoAck: true)).Should().BeNull();
    }

    [Fact]
    public async Task Execute_ShouldPublishEverythingThatWaits_NotOnlyOneBatch()
    {
        using var scope = Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ShuffleEngineDbContext>();
        await AddSwipesAsync(context, 250);

        await scope.ServiceProvider.GetRequiredService<ProcessOutboxMessagesJob>().Execute(null!);

        (await context.OutboxMessages.CountAsync(m => m.ProcessedOnUtc == null)).Should().Be(0);
    }

    [Fact]
    public async Task Execute_WhenAMessageFails_ShouldWaitForTheNextRun_InsteadOfUsingUpItsRetries()
    {
        using var scope = Factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ShuffleEngineDbContext>();
        var broken = new OutboxMessage { Id = Guid.NewGuid(), Type = "NoSuchEvent", Content = "{}", OccurredOnUtc = DateTime.UtcNow.AddHours(-1) };
        context.OutboxMessages.Add(broken);
        await AddSwipesAsync(context, 250);
        var job = scope.ServiceProvider.GetRequiredService<ProcessOutboxMessagesJob>();

        await job.Execute(null!);

        (await context.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == broken.Id)).RetryCount.Should().Be(1);
        (await context.OutboxMessages.CountAsync(m => m.ProcessedOnUtc != null)).Should().Be(99);

        await job.Execute(null!);
        await job.Execute(null!);
        await job.Execute(null!);
        (await context.OutboxMessages.AsNoTracking().SingleAsync(m => m.ProcessedOnUtc == null)).Id.Should().Be(broken.Id);
    }

    private static async Task AddSwipesAsync(ShuffleEngineDbContext context, int count)
    {
        var content = JsonSerializer.Serialize(new CardSwipedDomainEvent(Guid.NewGuid(), Guid.NewGuid(), CardSwipeAction.Skipped));
        context.OutboxMessages.AddRange(Enumerable.Range(0, count).Select(_ => new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Type = nameof(CardSwipedDomainEvent),
            Content = content,
            OccurredOnUtc = DateTime.UtcNow
        }));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }
}
