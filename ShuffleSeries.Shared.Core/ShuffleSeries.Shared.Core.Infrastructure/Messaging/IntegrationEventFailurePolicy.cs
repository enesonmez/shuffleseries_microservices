using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.Core;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Infrastructure.Inbox;
using Wolverine;
using Wolverine.Configuration;
using Wolverine.ErrorHandling;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace ShuffleSeries.Shared.Core.Infrastructure.Messaging;

/// <summary>
/// Retry rules for messages from the queue. They must not be global: Wolverine would also apply them to queries sent
/// from HTTP endpoints, and a 404 would then be tried four times before the client sees it.
/// </summary>
/// <param name="isOutage">
/// Recognizes a dependency that is down. Such a message goes back to the queue until the dependency returns.
/// </param>
public sealed class IntegrationEventFailurePolicy(Func<Exception, bool> isOutage) : IHandlerPolicy
{
    private static readonly TimeSpan _requeueDelay = TimeSpan.FromSeconds(5);

    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        foreach (var chain in chains.Where(c => typeof(IIntegrationEvent).IsAssignableFrom(c.MessageType)))
        {
            // Its claim is finished or goes stale within minutes. Until then the message stays on the queue.
            chain.OnException<EventInProgressException>()
                .CustomActionIndefinitely(WaitAndRequeueAsync, "Wait, then put the message back on the queue");

            // An outage is not the message's fault. Dead-lettering it would lose a subscription or a rating.
            chain.OnException(ex => isOutage(ex), "A dependency is unavailable")
                .CustomActionIndefinitely(WaitAndRequeueAsync, "Wait, then put the message back on the queue");

            // Poison messages: 3 retries, then the dead letter queue
            chain.OnException<Exception>()
                .RetryWithCooldown(100.Milliseconds(), 500.Milliseconds(), 2.Seconds());
        }
    }

    // Not RequeueIndefinitely().AndPauseProcessing(): pausing waits for the running message, which is the one that asks
    // for the pause. In the outage test the listener never came back.
    private static async ValueTask WaitAndRequeueAsync(IWolverineRuntime runtime, IEnvelopeLifecycle lifecycle, Exception _)
    {
        await Task.Delay(_requeueDelay, runtime.Cancellation);
        await lifecycle.DeferAsync();
    }
}
