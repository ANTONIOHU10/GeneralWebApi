using System.Text.Json;
using StackExchange.Redis;
using GeneralWebApi.Logging.Services;

namespace GeneralWebApi.Caching.Services;

public class RedisCacheService : IRedisCacheService
{
    private readonly IDatabase _database;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILoggingService? _logger;
    private bool _isCacheAvailable = true;

    public RedisCacheService(IDatabase database, ILoggingService? logger = null)
    {
        _database = database;
        _logger = logger;
        _jsonOptions = new JsonSerializerOptions
        {
            // set the json naming policy: all the properties of the class will be converted to camel case
            // UserName -> userName
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            // do not format the json string
            WriteIndented = false
        };
    }

    public async Task<T?> GetAsync<T>(string key)
    {
        try
        {
            if (!_isCacheAvailable)
                return default;

            var value = await _database.StringGetAsync(key);
            if (!value.HasValue)
                return default;

            return JsonSerializer.Deserialize<T>(value!, _jsonOptions);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "GetAsync", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        try
        {
            if (!_isCacheAvailable)
                return;

            var serializedValue = JsonSerializer.Serialize(value, _jsonOptions);
            await _database.StringSetAsync(key, serializedValue, expiry);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "SetAsync", key);
        }
    }

    public async Task RemoveAsync(string key)
    {
        try
        {
            if (!_isCacheAvailable)
                return;

            await _database.KeyDeleteAsync(key);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "RemoveAsync", key);
        }
    }

    public async Task<bool> ExistsAsync(string key)
    {
        try
        {
            if (!_isCacheAvailable)
                return false;

            return await _database.KeyExistsAsync(key);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "ExistsAsync", key);
            return false;
        }
    }

    public async Task<TimeSpan?> GetTimeToLiveAsync(string key)
    {
        try
        {
            if (!_isCacheAvailable)
                return null;

            return await _database.KeyTimeToLiveAsync(key);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "GetTimeToLiveAsync", key);
            return null;
        }
    }

    public async Task<bool> SetExpiryAsync(string key, TimeSpan expiry)
    {
        try
        {
            if (!_isCacheAvailable)
                return false;

            return await _database.KeyExpireAsync(key, expiry);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "SetExpiryAsync", key);
            return false;
        }
    }

    public async Task<long> IncrementAsync(string key, long value = 1)
    {
        try
        {
            if (!_isCacheAvailable)
                return 0;

            return await _database.StringIncrementAsync(key, value);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "IncrementAsync", key);
            return 0;
        }
    }

    public async Task<double> IncrementAsync(string key, double value = 1)
    {
        try
        {
            if (!_isCacheAvailable)
                return 0;

            return await _database.StringIncrementAsync(key, value);
        }
        catch (Exception ex)
        {
            HandleFailure(ex, "IncrementAsync", key);
            return 0;
        }
    }

    public async Task<IDatabase> GetDatabase()
    {
        return await Task.FromResult(_database);
    }

    /// <summary>
    /// Check if cache is available
    /// </summary>
    public bool IsCacheAvailable()
    {
        return _isCacheAvailable;
    }

    /// <summary>
    /// Try to recover cache connection
    /// </summary>
    public async Task<bool> TryRecoverCacheAsync()
    {
        try
        {
            // Simple ping to test connection
            await _database.PingAsync();
            _isCacheAvailable = true;
            return true;
        }
        catch (Exception ex)
        {
            // Callers report the outcome; the details are only useful when debugging
            _isCacheAvailable = false;
            _logger?.LogDebug(ex, "Redis ping failed");
            return false;
        }
    }

    /// <summary>
    /// Stop using the cache for the rest of this scope and log the reason in one line
    /// </summary>
    private void HandleFailure(Exception ex, string operation, string key)
    {
        _isCacheAvailable = false;

        if (ex is RedisConnectionException or RedisTimeoutException)
        {
            // The driver message is a long dump of connection internals, so keep it at Debug level
            _logger?.LogWarning("Redis is unavailable, continuing without cache ({Operation} {Key})", operation, key);
            _logger?.LogDebug(ex, "Redis {Operation} failed for key {Key}", operation, key);
            return;
        }

        _logger?.LogError("Redis cache {Operation} failed for key {Key}: {Error}", operation, key, ex.Message);
    }
}
