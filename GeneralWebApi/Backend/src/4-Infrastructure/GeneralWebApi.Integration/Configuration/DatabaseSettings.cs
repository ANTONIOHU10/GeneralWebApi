namespace GeneralWebApi.Integration.Configuration;
//appsettings.json → DatabaseSettings → ServiceCollectionExtensions -> DI container
public class DatabaseSettings
{
    public const string SectionName = "Database";

    // for the appsettings.json properties
    public string ConnectionString { get; set; } = string.Empty;
    public string Provider { get; set; } = "SqlServer";
    public int CommandTimeout { get; set; } = 30;
    public bool EnableRetryOnFailure { get; set; } = true;
    public int MaxRetryCount { get; set; } = 3;
    public int RetryDelaySeconds { get; set; } = 5;
    public bool EnableSensitiveDataLogging { get; set; } = false;
    public bool EnableDetailedErrors { get; set; } = false;
    public int PoolSize { get; set; } = 128;

    // Seeds the admin/manager/user accounts with well-known passwords: development only
    public bool SeedDefaultUsers { get; set; } = false;

    // Fills an empty database with an invented company, linked to the default users: for demonstrations
    public bool SeedDemoData { get; set; } = false;

    // Fills an empty database with this many employees and the rest in proportion: to measure the speed
    public int SeedPerformanceEmployees { get; set; }

    // When default users are not seeded, creates a single "admin" in an empty database
    public string? InitialAdminPassword { get; set; }
}
