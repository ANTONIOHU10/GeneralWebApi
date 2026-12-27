using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// Looks for contracts to remind of soon after the start of the application, then every hour
/// </summary>
public class ContractReminderWorker : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ContractReminderWorker> _logger;

    public ContractReminderWorker(IServiceScopeFactory scopeFactory, ILogger<ContractReminderWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(FirstRun);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                timer.Period = Interval;
                try
                {
                    // A new scope, and so a new DbContext, for every run
                    await using var scope = _scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IContractReminderService>().SendDueAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // An exception that leaves ExecuteAsync would stop the application
                    _logger.LogError("Contract reminders could not be sent, trying again in {Minutes} minutes: {Error}", Interval.TotalMinutes, ex.GetBaseException().Message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The application is shutting down
        }
    }
}
