using GeneralWebApi.Logging.Services;
using GeneralWebApi.Caching.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace GeneralWebApi.Caching.Services;

/// <summary>
/// Service for monitoring and maintaining cache health
/// Provides automatic reconnection and health monitoring
/// </summary>
public class CacheHealthService : IHostedService, IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILoggingService _logger;
    private readonly CacheFallbackSettings _settings;
    private readonly Timer? _timer;
    private readonly TimeSpan _healthCheckInterval;
    private readonly TimeSpan _reconnectionInterval;
    private readonly string _redisAddress;
    private bool? _wasConnected;

    public CacheHealthService(IServiceProvider serviceProvider, ILoggingService logger, IOptions<CacheFallbackSettings> settings, IOptions<RedisConfiguration> redisOptions)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _settings = settings.Value;
        // Log only the address: the connection string may contain a password
        _redisAddress = string.Join(", ", ConfigurationOptions.Parse(redisOptions.Value.ConnectionString!)
            .EndPoints.Select(EndPointCollection.ToString));
        _healthCheckInterval = TimeSpan.FromMinutes(_settings.HealthCheckIntervalMinutes);
        _reconnectionInterval = TimeSpan.FromMinutes(_settings.ReconnectionIntervalMinutes);

        if (_settings.EnableAutoReconnection)
        {
            _timer = new Timer(PerformHealthCheck, null, TimeSpan.Zero, _healthCheckInterval);
        }
    }

    /// <summary>
    /// Start the cache health monitoring service
    /// </summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Cache health monitoring service started");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Stop the cache health monitoring service
    /// </summary>
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Cache health monitoring service stopped");
        _timer?.Change(Timeout.Infinite, 0);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Ping Redis periodically and log only when the connection state changes
    /// </summary>
    private async void PerformHealthCheck(object? state)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var cacheService = scope.ServiceProvider.GetRequiredService<IRedisCacheService>();

            var isConnected = await cacheService.TryRecoverCacheAsync();
            if (isConnected == _wasConnected)
                return;

            _wasConnected = isConnected;
            if (isConnected)
            {
                _logger.LogInformation("Redis connected at {Address}", _redisAddress);
                _timer?.Change(_healthCheckInterval, _healthCheckInterval);
            }
            else
            {
                _logger.LogWarning(
                    "Cannot connect to Redis at {Address}. Is it running? (docker compose up -d redis) The database is used instead; checking again every {Minutes} min.",
                    _redisAddress, _reconnectionInterval.TotalMinutes);
                _timer?.Change(_reconnectionInterval, _reconnectionInterval);
            }
        }
        catch (ObjectDisposedException)
        {
            // The application is shutting down
        }
        catch (Exception ex)
        {
            _logger.LogError("Error during cache health check: {Error}", ex.Message);
        }
    }

    /// <summary>
    /// Dispose resources
    /// </summary>
    public void Dispose()
    {
        _timer?.Dispose();
    }
}
