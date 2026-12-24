namespace ShuffleSeries.Shared.Core.Infrastructure.Messaging;

/// <summary>
/// RabbitMQ did not accept a message. The message itself is fine, so sending it again later can work.
/// </summary>
public sealed class BrokerUnavailableException(Exception innerException)
    : Exception($"RabbitMQ did not accept the message: {innerException.Message}", innerException);
