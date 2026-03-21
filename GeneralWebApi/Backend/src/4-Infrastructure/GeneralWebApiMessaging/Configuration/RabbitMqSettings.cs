namespace GeneralWebApi.Messaging.Configuration;

/// <summary>
/// RabbitMQ connection settings (MassTransit).
/// </summary>
public class RabbitMqSettings
{
    public const string SectionName = "RabbitMq";

    /// <summary>
    /// When false, MassTransit is not registered and email publish is a no-op (API still starts without a broker).
    /// </summary>
    public bool Enabled { get; set; } = true;

    public string Host { get; set; } = "localhost";

    public ushort Port { get; set; } = 5672;

    public string VirtualHost { get; set; } = "/";

    public string Username { get; set; } = "guest";

    public string Password { get; set; } = "guest";
}
