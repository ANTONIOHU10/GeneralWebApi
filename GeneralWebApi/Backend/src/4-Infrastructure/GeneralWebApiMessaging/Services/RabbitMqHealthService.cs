using System.Diagnostics;
using GeneralWebApi.Messaging.Configuration;
using GeneralWebApi.Messaging.Health;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace GeneralWebApi.Messaging.Services;

/// <inheritdoc />
public sealed class RabbitMqHealthService : IRabbitMqHealthService
{
    private readonly IOptions<RabbitMqSettings> _options;

    public RabbitMqHealthService(IOptions<RabbitMqSettings> options)
    {
        _options = options;
    }

    /// <inheritdoc />
    public async Task<RabbitMqHealthCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        var settings = _options.Value;
        if (!settings.Enabled)
        {
            return new RabbitMqHealthCheckResult
            {
                Status = "Disabled",
                Enabled = false,
                BrokerReachable = null,
                Message = "RabbitMQ messaging is disabled in configuration (MassTransit is not registered).",
                Timestamp = DateTime.UtcNow,
            };
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var factory = new ConnectionFactory
            {
                HostName = settings.Host,
                Port = settings.Port,
                VirtualHost = string.IsNullOrEmpty(settings.VirtualHost) ? "/" : settings.VirtualHost,
                UserName = settings.Username,
                Password = settings.Password,
                RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
                RequestedHeartbeat = TimeSpan.FromSeconds(10),
            };

            await using var connection = await factory.CreateConnectionAsync(cancellationToken).ConfigureAwait(false);

            if (!connection.IsOpen)
            {
                sw.Stop();
                return new RabbitMqHealthCheckResult
                {
                    Status = "Unhealthy",
                    Enabled = true,
                    BrokerReachable = false,
                    Host = settings.Host,
                    Port = settings.Port,
                    ResponseTimeMs = sw.ElapsedMilliseconds,
                    Error = "Connection was created but is not open.",
                    Timestamp = DateTime.UtcNow,
                };
            }

            sw.Stop();
            return new RabbitMqHealthCheckResult
            {
                Status = "Healthy",
                Enabled = true,
                BrokerReachable = true,
                Host = settings.Host,
                Port = settings.Port,
                ResponseTimeMs = sw.ElapsedMilliseconds,
                Timestamp = DateTime.UtcNow,
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new RabbitMqHealthCheckResult
            {
                Status = "Unhealthy",
                Enabled = true,
                BrokerReachable = false,
                Host = settings.Host,
                Port = settings.Port,
                ResponseTimeMs = sw.ElapsedMilliseconds,
                Error = RabbitMqConnectionError.Describe(ex, settings),
                Timestamp = DateTime.UtcNow,
            };
        }
    }
}
