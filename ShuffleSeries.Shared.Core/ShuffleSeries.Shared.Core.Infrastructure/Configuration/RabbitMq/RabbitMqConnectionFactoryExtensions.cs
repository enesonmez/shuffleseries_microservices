using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace ShuffleSeries.Shared.Core.Infrastructure.Configuration.RabbitMq;

/// <summary>
/// <c>MessageBroker</c> konfigürasyon bölümünün tek okuma noktası (Wolverine transport + sağlık kontrolü).
/// </summary>
public static class RabbitMqConnectionFactoryExtensions
{
    public static void ConfigureFrom(this ConnectionFactory factory, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(configuration);

        factory.HostName = configuration["MessageBroker:Host"] ?? "localhost";
        factory.Port = int.TryParse(configuration["MessageBroker:Port"], out var port) ? port : 5672;
        factory.UserName = Required(configuration, "MessageBroker:Username");
        factory.Password = Required(configuration, "MessageBroker:Password");
        factory.VirtualHost = configuration["MessageBroker:VirtualHost"] ?? "/";
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"'{key}' must be configured; no default credentials are used.");
}
