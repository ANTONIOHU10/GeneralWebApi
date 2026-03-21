using GeneralWebApi.Messaging.Health;

namespace GeneralWebApi.Messaging.Services;

/// <summary>
/// Checks RabbitMQ configuration and broker reachability for health monitoring.
/// </summary>
public interface IRabbitMqHealthService
{
    /// <summary>
    /// When messaging is disabled in configuration, returns <see cref="RabbitMqHealthCheckResult.Status"/> <c>Disabled</c>.
    /// When enabled, opens a short-lived AMQP connection to validate credentials and broker availability.
    /// </summary>
    Task<RabbitMqHealthCheckResult> CheckAsync(CancellationToken cancellationToken = default);
}
