using GeneralWebApi.Integration.Configuration;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.BenefitsRepository;
using GeneralWebApi.Integration.Repository.BudgetsRepository;
using GeneralWebApi.Integration.Repository.ProjectsRepository;
using GeneralWebApi.Integration.Repository.DocumentRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using GeneralWebApi.Integration.Repository.AuditRepository;
using GeneralWebApi.Integration.Repository.TaskRepository;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using GeneralWebApi.Integration.Repository.SettingsRepository;
using GeneralWebApi.Integration.Repository.PoliciesRepository;
using GeneralWebApi.Integration.Repository.OnboardingRepository;
using GeneralWebApi.Integration.Repository.SelfServiceRepository;
using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.Integration.Repository.NotificationRepository;
using GeneralWebApi.Integration.Repository.NotificationReadStatusRepository;
using GeneralWebApi.Integration.Repository.Interfaces;
using GeneralWebApi.Integration.Seeds;
using GeneralWebApi.Integration.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GeneralWebApi.Integration.Extensions;

/// <summary>
/// This class is used to register the database service
/// to register a service, we need to add the service into the ServiceCollection
/// and then we can register it in the Program.cs file
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    ///
    /// </summary>
    /// <param name="services"> the services container, that will be used to register the services</param>
    /// <param name="configuration">the configuration to be registered into the services container</param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    public static IServiceCollection AddDatabaseService(this IServiceCollection services, IConfiguration configuration)
    {
        // Register configuration : the database settings for other usages
        services.Configure<DatabaseSettings>(configuration.GetSection(DatabaseSettings.SectionName));

        // get the database settings from the configuration
        var databaseSettings = configuration.GetSection(DatabaseSettings.SectionName).Get<DatabaseSettings>();

        if (databaseSettings == null)
        {
            throw new InvalidOperationException("Database settings are not configured");
        }


        // the default lifecycles of the DbContext are Scoped - one for each request
        services.AddDbContext<ApplicationDbContext>
        (
            options =>
            {
                //configure the sql server options
                options
                .UseSqlServer
                (
                    databaseSettings.ConnectionString, sqlOptions =>
                    {
                        sqlOptions.CommandTimeout(databaseSettings.CommandTimeout);

                        if (databaseSettings.EnableRetryOnFailure)
                        {
                            sqlOptions.EnableRetryOnFailure(
                                maxRetryCount: databaseSettings.MaxRetryCount,
                                maxRetryDelay: TimeSpan.FromSeconds(databaseSettings.RetryDelaySeconds),
                                // specific error numbers to add to the retry
                                // example: 4060, 40199, 40501, 40603, 49918, 49919, 49920
                                errorNumbersToAdd: null
                            );
                        }
                    }
                )
                // EF Core 9: sync and async seed delegates are both required when using async seeding with MigrateAsync.
                .UseSeeding((context, _) =>
                {
                    SeedDataAsync((ApplicationDbContext)context, databaseSettings).GetAwaiter().GetResult();
                })
                .UseAsyncSeeding(async (context, _, cancellationToken) =>
                {
                    await SeedDataAsync((ApplicationDbContext)context, databaseSettings);
                });


                if (databaseSettings.EnableSensitiveDataLogging)
                {
                    options.EnableSensitiveDataLogging();
                }

                if (databaseSettings.EnableDetailedErrors)
                {
                    options.EnableDetailedErrors();
                }
            }
        );

        // register the database service, with all the basic methods to interact with the database

        // register the migration service, to be used to migrate the database
        services.AddScoped<IDatabaseMigrationService, DatabaseMigrationService>();


        return services;
    }


    private static async Task SeedDataAsync(ApplicationDbContext context, DatabaseSettings settings)
    {
        await PermissionSeedData.SeedAsync(context);

        if (settings.SeedDefaultUsers)
        {
            await UserSeeder.SeedAsync(context);
            if (settings.SeedDemoData)
                await DemoDataSeeder.SeedAsync(context);
            if (settings.SeedPerformanceEmployees > 0)
                await PerformanceDataSeeder.SeedAsync(context, settings.SeedPerformanceEmployees);
        }
        else if (!string.IsNullOrWhiteSpace(settings.InitialAdminPassword))
        {
            await UserSeeder.SeedInitialAdminAsync(context, settings.InitialAdminPassword);
        }
    }

    public static IServiceCollection AddDatabaseHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        var databaseSettings = configuration.GetSection(DatabaseSettings.SectionName).Get<DatabaseSettings>();

        if (databaseSettings != null)
        {
            services.AddHealthChecks()
            .AddSqlServer
            (
                databaseSettings.ConnectionString,
                name: "Database",
                timeout: TimeSpan.FromSeconds(5),
                tags: new[] { "database", "sql" }
            );
        }

        return services;
    }

    /// <summary>
    /// Register the repositories, to be used in the services
    /// we prefer to seperate the repositories registration from the base services
    /// </summary>
    /// <param name="services"> the services container, that will be used to register the services</param>
    /// <returns></returns>
    public static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IFileDocumentRepository, FileRepository>();
        services.AddScoped<IExternalApiConfigRepository, ExternalApiConfigRepository>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IEmployeeImportRepository, EmployeeImportRepository>();
        services.AddScoped<IPersonalDataExportRepository, PersonalDataExportRepository>();
        services.AddScoped<IDataRetentionRepository, DataRetentionRepository>();
        services.AddScoped<IWorkforceTrendRepository, WorkforceTrendRepository>();
        services.AddScoped<IEmployeeDirectoryRepository, EmployeeDirectoryRepository>();
        services.AddScoped<IBenefitRepository, BenefitRepository>();
        services.AddScoped<IBudgetRepository, BudgetRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        services.AddScoped<IEducationRepository, EducationRepository>();
        services.AddScoped<IIdentityDocumentRepository, IdentityDocumentRepository>();
        services.AddScoped<IPositionRepository, PositionRepository>();
        services.AddScoped<IDepartmentRepository, DepartmentRepository>();
        services.AddScoped<ICertificationRepository, CertificationRepository>();
        services.AddScoped<IContractRepository, ContractRepository>();
        services.AddScoped<IContractFileRepository, ContractFileRepository>();
        services.AddScoped<IContractApprovalRepository, ContractApprovalRepository>();
        services.AddScoped<IContractTemplateRepository, ContractTemplateRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        services.AddScoped<IUserSessionRepository, UserSessionRepository>();
        services.AddScoped<IUserTwoFactorRepository, UserTwoFactorRepository>();

        // Permission repositories
        services.AddScoped<IRoleRepository, RoleRepository>();
        services.AddScoped<IPermissionRepository, PermissionRepository>();
        services.AddScoped<IEmployeeRoleRepository, EmployeeRoleRepository>();
        services.AddScoped<IRolePermissionRepository, RolePermissionRepository>();

        // Audit repositories
        services.AddScoped<IAuditLogRepository, AuditLogRepository>();
        services.AddScoped<IEmployeeAuditLogRepository, EmployeeAuditLogRepository>();

        // Task repositories
        services.AddScoped<ITaskRepository, TaskRepository>();

        // Leave repositories
        services.AddScoped<ILeaveRequestRepository, LeaveRequestRepository>();
        services.AddScoped<IChecklistRepository, ChecklistRepository>();
        services.AddScoped<IContactChangeRepository, ContactChangeRepository>();
        services.AddScoped<ILeaveBalanceRepository, LeaveBalanceRepository>();
        services.AddScoped<ICompanySettingsRepository, CompanySettingsRepository>();
        services.AddScoped<ICompanyPolicyRepository, CompanyPolicyRepository>();

        // Outbox
        services.AddScoped<IOutboxRepository, OutboxRepository>();
        services.AddScoped<IEmailDeliveryRepository, EmailDeliveryRepository>();

        // Notification repositories
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationReadStatusRepository, NotificationReadStatusRepository>();

        return services;
    }




}
