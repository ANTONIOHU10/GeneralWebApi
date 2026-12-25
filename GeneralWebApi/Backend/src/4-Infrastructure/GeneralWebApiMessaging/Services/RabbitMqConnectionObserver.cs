using GeneralWebApi.Logging.Services;
using GeneralWebApi.Messaging.Configuration;
using GeneralWebApi.Messaging.Health;
using MassTransit;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Messaging.Services;

/// <summary>
/// Logs one line when the broker connection is lost or restored. It replaces MassTransit's own
/// entries (a full stack trace per attempt), which are silenced by the "MassTransit" level
/// override in appsettings.json and the filter in SerilogConfiguration.
/// </summary>
public sealed class RabbitMqConnectionObserver : IReceiveEndpointObserver
{
    private const int Unknown = 0;
    private const int Connected = 1;
    private const int Disconnected = 2;

    private readonly RabbitMqSettings _settings;
    private readonly ILoggingService _logger;
    private int _state = Unknown;

    public RabbitMqConnectionObserver(IOptions<RabbitMqSettings> options, ILoggingService logger)
    {
        _settings = options.Value;
        _logger = logger;
    }

    public Task Ready(ReceiveEndpointReady ready)
    {
        if (Interlocked.Exchange(ref _state, Connected) != Connected)
        {
            _logger.LogInformation("RabbitMQ connected at {Host}:{Port}", _settings.Host, _settings.Port);
        }

        return Task.CompletedTask;
    }

    public Task Faulted(ReceiveEndpointFaulted faulted)
    {
        // Every endpoint reports every failed attempt: only the first one is worth a warning
        if (Interlocked.Exchange(ref _state, Disconnected) != Disconnected)
        {
            _logger.LogWarning(
                "{Reason} Retrying in the background; password reset emails are delayed until it is back.",
                RabbitMqConnectionError.Describe(faulted.Exception, _settings));
        }

        _logger.LogDebug(faulted.Exception, "RabbitMQ endpoint {Address} faulted", faulted.InputAddress);
        return Task.CompletedTask;
    }

    public Task Stopping(ReceiveEndpointStopping stopping) => Task.CompletedTask;

    public Task Completed(ReceiveEndpointCompleted completed) => Task.CompletedTask;
}
