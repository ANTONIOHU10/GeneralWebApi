using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.SystemConsole.Themes;

namespace GeneralWebApi.Logging.Configuration;

/// <summary>
/// Serilog configuration: single readable format, error-focused.
/// Success-path logs use Debug level and are off by default.
/// </summary>
public static class SerilogConfiguration
{
    /// <summary>
    /// Single console format: [Time Level] SourceContext: Message, then Exception when present.
    /// </summary>
    private const string ConsoleOutputTemplate =
        "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    public static IHostBuilder ConfigureSerilog(this IHostBuilder builder)
    {
        return builder.UseSerilog((context, services, configuration) =>
        {
            configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Filter.ByExcluding(IsMassTransitStackTrace)
                .WriteTo.Console(
                    outputTemplate: ConsoleOutputTemplate,
                    theme: AnsiConsoleTheme.Code);
        });
    }

    /// <summary>
    /// MassTransit logs a full stack trace for every failed connection attempt and every message retry.
    /// RabbitMqConnectionObserver and EmailService already report the reason in one line.
    /// The final failure of a message (R-FAULT, an error) is still logged.
    /// </summary>
    private static bool IsMassTransitStackTrace(LogEvent logEvent) =>
        logEvent.Level == LogEventLevel.Warning
        && logEvent.Properties.TryGetValue("SourceContext", out var source)
        && source is ScalarValue { Value: string context }
        && context.StartsWith("MassTransit", StringComparison.Ordinal)
        && (logEvent.MessageTemplate.Text.StartsWith("Connection Failed", StringComparison.Ordinal)
            || logEvent.MessageTemplate.Text.StartsWith("R-RETRY", StringComparison.Ordinal));
}
