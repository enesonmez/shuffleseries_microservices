using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Configuration;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.RabbitMq;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.RabbitMQ;

namespace ShuffleSeries.Shared.Core.Infrastructure.Messaging;

/// <summary>
/// Sends integration events to RabbitMQ so that the sender knows whether the broker has them.
/// </summary>
public static class IntegrationEventPublishingExtensions
{
    // Carries a send failure from Wolverine's sending agent back to the PublishConfirmedAsync call that caused it
    private static readonly AsyncLocal<StrongBox<Exception?>?> _sendFailure = new();

    /// <summary>
    /// Connects the service to RabbitMQ and routes every integration event to its exchange.
    /// </summary>
    public static void UseSharedRabbitMq(this WolverineOptions opts, IConfiguration configuration, string exchangeName)
    {
        opts.UseRabbitMq(factory => factory.ConfigureFrom(configuration))
            // Without both, a send returns before RabbitMQ has the message
            .ConfigureChannelCreation(channel =>
            {
                channel.PublisherConfirmationsEnabled = true;
                channel.PublisherConfirmationTrackingEnabled = true;
            })
            .AutoProvision();

        // Strictly IIntegrationEvent, so that domain events never leave the service
        opts.Publish(rule => rule.MessagesImplementing<IIntegrationEvent>()
            .ToRabbitExchange(exchangeName)
            .SendInline()
            // Wolverine marks inline messages as transient: RabbitMQ would confirm them and still lose them in a restart
            .UseInterop((_, mapper) => mapper.MapOutgoingProperty(e => e.Status, (_, properties) => properties.Persistent = true))
            // On its own, SendInline retries three times, drops the message and tells nobody
            .ConfigureSending(sending => sending.OnException<Exception>()
                .CustomActionIndefinitely((_, _, exception) => ReportSendFailure(exception), "Report to PublishConfirmedAsync")));
    }

    /// <summary>
    /// Returns once RabbitMQ has accepted the message. Needs <see cref="UseSharedRabbitMq"/>.
    /// </summary>
    /// <exception cref="BrokerUnavailableException">RabbitMQ is down, refused the message or did not answer in time.</exception>
    public static async Task PublishConfirmedAsync<T>(this IMessageBus messageBus, T message, CancellationToken cancellationToken)
    {
        var failure = new StrongBox<Exception?>();
        _sendFailure.Value = failure;

        try
        {
            await messageBus.PublishAsync(message).AsTask().WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            throw new BrokerUnavailableException(ex);
        }

        if (failure.Value is not null)
        {
            throw new BrokerUnavailableException(failure.Value);
        }
    }

    private static ValueTask ReportSendFailure(Exception exception)
    {
        if (_sendFailure.Value is not { } failure)
        {
            // Sent without PublishConfirmedAsync: a throw here hands the message back to Wolverine's own retries
            ExceptionDispatchInfo.Throw(exception);
            return ValueTask.CompletedTask;
        }

        failure.Value = exception;
        return ValueTask.CompletedTask;
    }
}
