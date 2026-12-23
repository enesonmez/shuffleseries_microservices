using Serilog.Core;
using Serilog.Events;

namespace ShuffleSeries.Shared.Core.Web.Logging;

/// <summary>
/// Wolverine logs a failed command with its <c>ToString()</c>, and a record prints every property there, passwords and
/// tokens included. Destructuring policies never see that text, so only the type name is kept.
/// </summary>
internal sealed class WolverineFailedMessageEnricher : ILogEventEnricher
{
    private const string FailedInvocationTemplate = "Invocation of {Message} failed!";

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (logEvent.MessageTemplate.Text == FailedInvocationTemplate)
        {
            // Wolverine uses the message type as the logger category.
            var messageType = logEvent.Properties.GetValueOrDefault(Constants.SourceContextPropertyName)
                              ?? new ScalarValue("***MASKED***");
            logEvent.AddOrUpdateProperty(new LogEventProperty("Message", messageType));
        }
    }
}
