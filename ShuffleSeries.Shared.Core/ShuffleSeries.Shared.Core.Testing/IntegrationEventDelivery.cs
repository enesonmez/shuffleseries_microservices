using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using Wolverine;

namespace ShuffleSeries.Shared.Core.Testing;

public static class IntegrationEventDelivery
{
    /// <summary>Delivers the event the way other services do: through the RabbitMQ queue of the service under test.</summary>
    public static async Task DeliverAsync<TEvent>(this IServiceProvider services, string queueName, TEvent integrationEvent)
        where TEvent : IIntegrationEvent
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>()
            .EndpointFor(new Uri($"rabbitmq://queue/{queueName}"))
            .SendAsync(integrationEvent);
    }
}
