using GeneralWebApi.Caching.Services;
using GeneralWebApi.Caching.Configuration;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Messaging.Configuration;
using GeneralWebApi.Messaging.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using System.Diagnostics;
using System.Reflection;

namespace GeneralWebApi.WebApi.Controllers.v1;

/// <summary>
/// Health check controller for monitoring system status
/// Provides endpoints to check cache, database, messaging (RabbitMQ), and overall system health
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
[Authorize] // Require authentication for health checks
public class HealthController : ControllerBase
{
    private readonly IRedisCacheService _cacheService;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IUserSessionRepository _userSessionRepository;
    private readonly ApplicationDbContext _dbContext;
    private readonly CacheFallbackSettings _cacheFallbackSettings;
    private readonly HealthCheckSettings _healthCheckSettings;
    private readonly IRabbitMqHealthService _rabbitMqHealthService;
    private readonly RabbitMqSettings _rabbitMqSettings;
    private readonly RedisConfiguration _redisConfiguration;
    private readonly IWebHostEnvironment _environment;

    public HealthController(
        IRedisCacheService cacheService,
        IRefreshTokenRepository refreshTokenRepository,
        IUserSessionRepository userSessionRepository,
        ApplicationDbContext dbContext,
        IOptions<CacheFallbackSettings> cacheFallbackOptions,
        IOptions<HealthCheckSettings> healthCheckOptions,
        IRabbitMqHealthService rabbitMqHealthService,
        IOptions<RabbitMqSettings> rabbitMqOptions,
        IOptions<RedisConfiguration> redisOptions,
        IWebHostEnvironment environment)
    {
        _cacheService = cacheService;
        _refreshTokenRepository = refreshTokenRepository;
        _userSessionRepository = userSessionRepository;
        _dbContext = dbContext;
        _cacheFallbackSettings = cacheFallbackOptions.Value;
        _healthCheckSettings = healthCheckOptions.Value;
        _rabbitMqHealthService = rabbitMqHealthService;
        _rabbitMqSettings = rabbitMqOptions.Value;
        _redisConfiguration = redisOptions.Value;
        _environment = environment;
    }

    /// <summary>
    /// Check overall system health
    /// </summary>
    /// <returns>System health status</returns>
    [HttpGet]
    [Authorize(Policy = "AllRoles")] // All authenticated users can check system health
    public async Task<IActionResult> GetHealth()
    {
        try
        {
            var healthStatus = new
            {
                Status = "Healthy",
                Timestamp = DateTime.UtcNow,
                Services = new
                {
                    Cache = await CheckCacheHealthAsync(),
                    Database = await CheckDatabaseHealthAsync(),
                    Messaging = await _rabbitMqHealthService.CheckAsync(),
                    RefreshTokens = await CheckRefreshTokenHealthAsync(),
                    UserSessions = await CheckUserSessionHealthAsync()
                }
            };

            return Ok(healthStatus);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Unhealthy",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Get the service addresses and information about the running application
    /// </summary>
    /// <returns>Addresses, application and resources</returns>
    [HttpGet("details")]
    [Authorize(Policy = "ManagerOrAdmin")] // Shows internal addresses
    public async Task<IActionResult> GetDetails()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            var connectionString = new SqlConnectionStringBuilder(_dbContext.Database.GetConnectionString());

            return Ok(new
            {
                // Only the addresses: the connection strings may contain a password
                Addresses = new
                {
                    Database = connectionString.DataSource.Replace(',', ':'),
                    Cache = string.Join(", ", ConfigurationOptions.Parse(_redisConfiguration.ConnectionString ?? string.Empty)
                        .EndPoints.Select(EndPointCollection.ToString)),
                    Messaging = $"{_rabbitMqSettings.Host}:{_rabbitMqSettings.Port}"
                },
                Application = new
                {
                    // Without the commit after the plus sign
                    Version = Assembly.GetExecutingAssembly()
                        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0],
                    Environment = _environment.EnvironmentName,
                    StartedAt = process.StartTime.ToUniversalTime(),
                    ServerTime = DateTime.UtcNow
                },
                Resources = new
                {
                    CpuPercent = await MeasureCpuPercentAsync(process),
                    MemoryMB = process.WorkingSet64 / 1024 / 1024,
                    DatabaseConnections = await CountDatabaseConnectionsAsync(),
                    MaxDatabaseConnections = connectionString.MaxPoolSize,
                    CachedKeys = await CountCachedKeysAsync()
                }
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Unhealthy",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Check cache health specifically
    /// </summary>
    /// <returns>Cache health status</returns>
    [HttpGet("cache")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can check cache health
    public async Task<IActionResult> GetCacheHealth()
    {
        try
        {
            var cacheHealth = await CheckCacheHealthAsync();
            return Ok(cacheHealth);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Unhealthy",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Check RabbitMQ / messaging health (broker reachability when enabled)
    /// </summary>
    /// <returns>Messaging health status</returns>
    [HttpGet("messaging")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> GetMessagingHealth()
    {
        try
        {
            var messagingHealth = await _rabbitMqHealthService.CheckAsync();
            return Ok(messagingHealth);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Unhealthy",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Check database health specifically
    /// </summary>
    /// <returns>Database health status</returns>
    [HttpGet("database")]
    public async Task<IActionResult> GetDatabaseHealth()
    {
        try
        {
            var databaseHealth = await CheckDatabaseHealthAsync();
            return Ok(databaseHealth);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Unhealthy",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Check refresh token system health
    /// </summary>
    /// <returns>Refresh token system health status</returns>
    [HttpGet("refresh-tokens")]
    public async Task<IActionResult> GetRefreshTokenHealth()
    {
        try
        {
            var refreshTokenHealth = await CheckRefreshTokenHealthAsync();
            return Ok(refreshTokenHealth);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Unhealthy",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Check user session system health
    /// </summary>
    /// <returns>User session system health status</returns>
    [HttpGet("user-sessions")]
    public async Task<IActionResult> GetUserSessionHealth()
    {
        try
        {
            var userSessionHealth = await CheckUserSessionHealthAsync();
            return Ok(userSessionHealth);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Unhealthy",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Try to recover cache connection
    /// </summary>
    /// <returns>Cache recovery status</returns>
    [HttpPost("cache/recover")]
    public async Task<IActionResult> RecoverCache()
    {
        try
        {
            var recoveryResult = await _cacheService.TryRecoverCacheAsync();
            return Ok(new
            {
                Status = recoveryResult ? "Recovered" : "Failed",
                Timestamp = DateTime.UtcNow,
                CacheAvailable = _cacheService.IsCacheAvailable()
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Failed",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Clean up expired tokens and sessions
    /// </summary>
    /// <returns>Cleanup results</returns>
    [HttpPost("cleanup")]
    public async Task<IActionResult> Cleanup()
    {
        try
        {
            var expiredRefreshTokens = await _refreshTokenRepository.DeleteExpiredTokensAsync();
            var expiredSessions = await _userSessionRepository.CleanupExpiredSessionsAsync();

            return Ok(new
            {
                Status = "Completed",
                Timestamp = DateTime.UtcNow,
                CleanupResults = new
                {
                    ExpiredRefreshTokensRemoved = expiredRefreshTokens,
                    ExpiredSessionsRemoved = expiredSessions
                }
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new
            {
                Status = "Failed",
                Timestamp = DateTime.UtcNow,
                Error = ex.Message
            });
        }
    }

    /// <summary>
    /// Check cache health with detailed information
    /// </summary>
    private async Task<object> CheckCacheHealthAsync()
    {
        var isAvailable = _cacheService.IsCacheAvailable();

        if (isAvailable)
        {
            try
            {
                // Test cache operations and measure performance
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                var testKey = $"health_check_{Guid.NewGuid()}";
                var testValue = "test";

                await _cacheService.SetAsync(testKey, testValue, TimeSpan.FromMinutes(1));
                var setTime = stopwatch.ElapsedMilliseconds;

                stopwatch.Restart();
                var retrievedValue = await _cacheService.GetAsync<string>(testKey);
                var getTime = stopwatch.ElapsedMilliseconds;

                stopwatch.Restart();
                await _cacheService.RemoveAsync(testKey);
                var removeTime = stopwatch.ElapsedMilliseconds;
                stopwatch.Stop();

                var testPassed = retrievedValue == testValue;
                return new
                {
                    Status = testPassed ? "Healthy" : "Unhealthy",
                    Available = testPassed,
                    TestResult = testPassed ? "Passed" : "Failed",
                    Error = testPassed ? null : "Cannot read from or write to Redis. Is it running? (docker compose up -d redis)",
                    Performance = new
                    {
                        SetOperationMs = setTime,
                        GetOperationMs = getTime,
                        RemoveOperationMs = removeTime,
                        TotalMs = setTime + getTime + removeTime
                    },
                    Timestamp = DateTime.UtcNow
                };
            }
            catch (Exception ex)
            {
                return new
                {
                    Status = "Unhealthy",
                    Available = false,
                    Error = ex.Message,
                    Timestamp = DateTime.UtcNow
                };
            }
        }

        return new
        {
            Status = "Unavailable",
            Available = false,
            Message = "Cache service is not available",
            FallbackEnabled = _cacheFallbackSettings?.EnableDatabaseFallback ?? false,
            Timestamp = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Check database health with detailed information
    /// </summary>
    private async Task<object> CheckDatabaseHealthAsync()
    {
        try
        {
            // Test database connection by counting the users (simple test)
            var userCount = await _dbContext.Users.CountAsync(u => !u.IsDeleted);

            // Get database statistics
            var dbStats = await GetDatabaseStatisticsAsync();

            // Get database connection info
            var connectionInfo = new
            {
                Status = "Connected",
                ResponseTime = await MeasureDatabaseResponseTimeAsync(),
                UserCount = userCount
            };

            return new
            {
                Status = "Healthy",
                Available = true,
                Connection = connectionInfo,
                Statistics = dbStats,
                Timestamp = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            return new
            {
                Status = "Unhealthy",
                Available = false,
                Error = ex.Message,
                Timestamp = DateTime.UtcNow
            };
        }
    }

    /// <summary>
    /// Get database statistics including table count, sizes, and other information
    /// </summary>
    private async Task<object> GetDatabaseStatisticsAsync()
    {
        try
        {
            // Use connection directly to execute raw SQL queries
            var connection = _dbContext.Database.GetDbConnection();
            var wasOpen = connection.State == System.Data.ConnectionState.Open;
            if (!wasOpen)
            {
                await connection.OpenAsync();
            }
            try
            {
                using var command = connection.CreateCommand();

                // Get table count
                command.CommandText = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'";
                var tableCountObj = await command.ExecuteScalarAsync();
                var tableCount = Convert.ToInt32(tableCountObj);

                // Get database size information
                command.CommandText = @"
                    SELECT 
                        SUM(size) * 8 / 1024.0 as TotalSizeMB,
                        SUM(CASE WHEN type = 0 THEN size ELSE 0 END) * 8 / 1024.0 as DataSizeMB,
                        SUM(CASE WHEN type = 1 THEN size ELSE 0 END) * 8 / 1024.0 as LogSizeMB
                    FROM sys.database_files";

                DatabaseSizeInfo? dbSizeResult = null;
                using (var reader = await command.ExecuteReaderAsync())
                {
                    if (await reader.ReadAsync())
                    {
                        dbSizeResult = new DatabaseSizeInfo
                        {
                            TotalSizeMB = reader.GetDecimal(0),
                            DataSizeMB = reader.GetDecimal(1),
                            LogSizeMB = reader.GetDecimal(2)
                        };
                    }
                }

                // Get table sizes and row counts (top 10 largest tables)
                command.CommandText = @"
                    SELECT TOP 10
                        t.NAME AS TableName,
                        SUM(p.[rows]) AS [RowCount],
                        SUM(a.total_pages) * 8 / 1024.0 AS TotalSizeMB,
                        SUM(a.used_pages) * 8 / 1024.0 AS UsedSizeMB,
                        SUM(a.data_pages) * 8 / 1024.0 AS DataSizeMB
                    FROM sys.tables t
                    INNER JOIN sys.indexes i ON t.OBJECT_ID = i.object_id
                    INNER JOIN sys.partitions p ON i.object_id = p.OBJECT_ID AND i.index_id = p.index_id
                    INNER JOIN sys.allocation_units a ON p.partition_id = a.container_id
                    WHERE t.NAME NOT LIKE 'dt%' 
                        AND t.is_ms_shipped = 0
                        AND i.OBJECT_ID > 255
                        AND i.index_id IN (0, 1)
                    GROUP BY t.NAME
                    ORDER BY SUM(a.total_pages) DESC";

                var tableSizes = new List<TableSizeInfo>();
                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        tableSizes.Add(new TableSizeInfo
                        {
                            TableName = reader.GetString(0),
                            RowCount = reader.GetInt64(1),
                            TotalSizeMB = reader.GetDecimal(2),
                            UsedSizeMB = reader.GetDecimal(3),
                            DataSizeMB = reader.GetDecimal(4)
                        });
                    }
                }

                // Get total row count across all tables
                var totalRowCount = tableSizes.Sum(t => t.RowCount);

                return new
                {
                    TableCount = tableCount,
                    TotalSizeMB = dbSizeResult?.TotalSizeMB ?? 0,
                    DataSizeMB = dbSizeResult?.DataSizeMB ?? 0,
                    LogSizeMB = dbSizeResult?.LogSizeMB ?? 0,
                    TotalRowCount = totalRowCount,
                    LargestTables = tableSizes.Select(t => new
                    {
                        TableName = t.TableName,
                        RowCount = t.RowCount,
                        TotalSizeMB = Math.Round(t.TotalSizeMB, 2),
                        UsedSizeMB = Math.Round(t.UsedSizeMB, 2),
                        DataSizeMB = Math.Round(t.DataSizeMB, 2)
                    }).ToList()
                };
            }
            finally
            {
                if (!wasOpen && connection.State == System.Data.ConnectionState.Open)
                {
                    await connection.CloseAsync();
                }
            }
        }
        catch (Exception ex)
        {
            // Return minimal info if statistics query fails
            return new
            {
                TableCount = 0,
                TotalSizeMB = 0,
                DataSizeMB = 0,
                LogSizeMB = 0,
                TotalRowCount = 0,
                LargestTables = new List<object>(),
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// Helper class for database size query result
    /// </summary>
    private class DatabaseSizeInfo
    {
        public decimal TotalSizeMB { get; set; }
        public decimal DataSizeMB { get; set; }
        public decimal LogSizeMB { get; set; }
    }

    /// <summary>
    /// Helper class for table size query result
    /// </summary>
    private class TableSizeInfo
    {
        public string TableName { get; set; } = string.Empty;
        public long RowCount { get; set; }
        public decimal TotalSizeMB { get; set; }
        public decimal UsedSizeMB { get; set; }
        public decimal DataSizeMB { get; set; }
    }

    /// <summary>
    /// Measure database response time
    /// </summary>
    private async Task<long> MeasureDatabaseResponseTimeAsync()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await _dbContext.Database.ExecuteSqlRawAsync("SELECT 1");
            stopwatch.Stop();
            return stopwatch.ElapsedMilliseconds;
        }
        catch
        {
            stopwatch.Stop();
            return -1; // Indicates error
        }
    }

    /// <summary>
    /// Measure how much of all processor cores this process uses
    /// </summary>
    private static async Task<int> MeasureCpuPercentAsync(Process process)
    {
        var usedBefore = process.TotalProcessorTime;
        var stopwatch = Stopwatch.StartNew();
        await Task.Delay(250);
        process.Refresh();

        var used = process.TotalProcessorTime - usedBefore;
        return (int)Math.Round(used / stopwatch.Elapsed / Environment.ProcessorCount * 100);
    }

    /// <summary>
    /// Count the open database connections of this process, null if that is not possible
    /// </summary>
    private async Task<int?> CountDatabaseConnectionsAsync()
    {
        try
        {
            // Without the permission SQL Server would only show the current connection
            return await _dbContext.Database.SqlQuery<int?>($@"
                SELECT CASE WHEN HAS_PERMS_BY_NAME(NULL, NULL, 'VIEW SERVER STATE') = 1 THEN (
                    SELECT COUNT(*) FROM sys.dm_exec_sessions
                    WHERE host_process_id = {Environment.ProcessId} AND host_name = {Environment.MachineName}
                ) END AS [Value]").SingleAsync();
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Count the keys in the cache, null if the cache is not available
    /// </summary>
    private async Task<long?> CountCachedKeysAsync()
    {
        try
        {
            var database = await _cacheService.GetDatabase();
            return (long)await database.ExecuteAsync("DBSIZE");
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Check refresh token system health
    /// </summary>
    private async Task<object> CheckRefreshTokenHealthAsync()
    {
        try
        {
            // Test refresh token repository
            var expiredTokens = await _refreshTokenRepository.DeleteExpiredTokensAsync();

            return new
            {
                Status = "Healthy",
                Available = true,
                ExpiredTokensCleaned = expiredTokens
            };
        }
        catch (Exception ex)
        {
            return new
            {
                Status = "Unhealthy",
                Available = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// Check user session system health
    /// </summary>
    private async Task<object> CheckUserSessionHealthAsync()
    {
        try
        {
            // Test user session repository
            var expiredSessions = await _userSessionRepository.CleanupExpiredSessionsAsync();

            return new
            {
                Status = "Healthy",
                Available = true,
                ExpiredSessionsCleaned = expiredSessions
            };
        }
        catch (Exception ex)
        {
            return new
            {
                Status = "Unhealthy",
                Available = false,
                Error = ex.Message
            };
        }
    }
}
