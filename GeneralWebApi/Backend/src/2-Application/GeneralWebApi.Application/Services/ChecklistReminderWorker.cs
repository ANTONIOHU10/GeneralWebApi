using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// Looks for due items of onboarding and offboarding soon after the start of the application, then every hour
/// </summary>
public class ChecklistReminderWorker : BackgroundService
{
    private static readonly TimeSpan FirstRun = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ChecklistReminderWorker> _logger;

    public ChecklistReminderWorker(IServiceScopeFactory scopeFactory, ILogger<ChecklistReminderWorker> logger)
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
                    await scope.ServiceProvider.GetRequiredService<IChecklistService>().RemindAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // An exception that leaves ExecuteAsync would stop the application
                    _logger.LogError("Checklist reminders could not be sent, trying again in {Minutes} minutes: {Error}", Interval.TotalMinutes, ex.GetBaseException().Message);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The application is shutting down
        }
    }
}
