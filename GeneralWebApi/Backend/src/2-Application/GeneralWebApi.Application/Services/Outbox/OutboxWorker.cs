using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services.Outbox;

/// <summary>
/// Runs the outbox dispatcher every few seconds, as long as the application runs
/// </summary>
public class OutboxWorker : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxWorker> _logger;

    public OutboxWorker(IServiceScopeFactory scopeFactory, ILogger<OutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var failing = false;
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    // A new scope, and so a new DbContext, for every run
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>().DispatchAsync(stoppingToken);
                    failing = false;
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // An exception that leaves ExecuteAsync would stop the application. Only the first of a series is logged.
                    if (!failing)
                        _logger.LogError("The outbox could not be processed, trying again every {Seconds} s: {Error}", Interval.TotalSeconds, ex.GetBaseException().Message);
                    failing = true;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The application is shutting down
        }
    }
}
