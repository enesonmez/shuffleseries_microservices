using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.RabbitMq;

namespace ShuffleSeries.Shared.Core.Infrastructure.Health;

/// <summary>
/// RabbitMQ broker bağlantı durumunu ve kanal yanıt süresini (latency) denetleyen ASP.NET Core Health Check bileşeni.
/// Soket tükenmesini (Socket Exhaustion) ve bağlantı izdihamını (Connection Stampede) önlemek için
/// SemaphoreSlim korumalı kalıcı IConnection havuzu kullanır.
/// </summary>
public sealed class RabbitMqHealthCheck : IHealthCheck, IAsyncDisposable, IDisposable
{
    private readonly IConnectionFactory? _connectionFactory;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private readonly IConfiguration? _configuration;
    private readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private IConnection? _connection;

    public RabbitMqHealthCheck(IConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public RabbitMqHealthCheck(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        _configuration = configuration;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var connection = await GetOrCreateConnectionAsync(cancellationToken).ConfigureAwait(false);
            if (!connection.IsOpen)
            {
                return new HealthCheckResult(
                    context.Registration.FailureStatus,
                    description: "RabbitMQ bağlantısı aktif değil (Not Open).");
            }

            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
            if (!channel.IsOpen)
            {
                return new HealthCheckResult(
                    context.Registration.FailureStatus,
                    description: "RabbitMQ kanalı oluşturulamadı veya aktif değil.");
            }

            stopwatch.Stop();
            var latencyMs = Math.Round(stopwatch.Elapsed.TotalMilliseconds, 2);

            var data = new Dictionary<string, object>
            {
                ["host"] = Host,
                ["port"] = Port,
                ["virtualHost"] = _configuration?["MessageBroker:VirtualHost"] ?? "/",
                ["latencyMs"] = latencyMs
            };

            return HealthCheckResult.Healthy(
                $"RabbitMQ broker bağlantısı sağlıklı. Gecikme: {latencyMs.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}ms",
                data);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new HealthCheckResult(
                context.Registration.FailureStatus,
                description: $"RabbitMQ broker sağlık kontrolü sırasında hata oluştu ({Host}:{Port}).",
                exception: ex);
        }
    }

    private string Host => _configuration?["MessageBroker:Host"] ?? "custom-factory";

    private string Port => _configuration?["MessageBroker:Port"] ?? "5672";

    private ConnectionFactory CreateFactory()
    {
        var factory = new ConnectionFactory { RequestedConnectionTimeout = _timeout };
        factory.ConfigureFrom(_configuration!);
        return factory;
    }

    private async Task<IConnection> GetOrCreateConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _connectionLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync().ConfigureAwait(false);
                _connection = null;
            }

            var factory = _connectionFactory ?? CreateFactory();

            _connection = await factory.CreateConnectionAsync(cancellationToken).ConfigureAwait(false);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync().ConfigureAwait(false);
            _connection = null;
        }

        _connectionLock.Dispose();
    }

    public void Dispose()
    {
        _connection?.Dispose();
        _connection = null;
        _connectionLock.Dispose();
    }
}
