namespace GeneralWebApi.Messaging.Health;

/// <summary>
/// Result of a RabbitMQ broker connectivity check (used by health endpoints).
/// </summary>
public sealed class RabbitMqHealthCheckResult
{
    public required string Status { get; init; }

    public required bool Enabled { get; init; }

    public bool? BrokerReachable { get; init; }

    public string? Host { get; init; }

    public int? Port { get; init; }

    public long? ResponseTimeMs { get; init; }

    public string? Message { get; init; }

    public string? Error { get; init; }

    public required DateTime Timestamp { get; init; }
}
