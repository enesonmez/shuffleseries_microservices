using Moq;
using ShuffleSeries.Shared.Core.Infrastructure.Messaging;
using Wolverine;

namespace ShuffleSeries.Shared.Core.Tests.Infrastructure.Messaging;

public class IntegrationEventPublishingExtensionsTests
{
    private readonly Mock<IMessageBus> _messageBus = new();

    [Fact]
    public async Task PublishConfirmedAsync_WhenBrokerNeverAnswers_ShouldReportAnOutage()
    {
        _messageBus.Setup(b => b.PublishAsync("event", null)).Returns(new ValueTask(new TaskCompletionSource().Task));
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));

        var act = () => _messageBus.Object.PublishConfirmedAsync("event", timeout.Token);

        await act.Should().ThrowAsync<BrokerUnavailableException>();
    }

    [Fact]
    public async Task PublishConfirmedAsync_WhenTheMessageIsAtFault_ShouldNotReportAnOutage()
    {
        _messageBus.Setup(b => b.PublishAsync("event", null)).Throws(new InvalidOperationException("The message cannot be serialized"));

        var act = () => _messageBus.Object.PublishConfirmedAsync("event", CancellationToken.None);

        await act.Should().ThrowExactlyAsync<InvalidOperationException>();
    }
}
