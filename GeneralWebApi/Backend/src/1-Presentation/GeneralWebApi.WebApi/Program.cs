using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Identity.Extensions;
using GeneralWebApi.Integration.Extensions;
using GeneralWebApi.Logging.Configuration;
using GeneralWebApi.Logging.Extensions;
using GeneralWebApi.Logging.Middleware;
using Microsoft.AspNetCore.Mvc;
using GeneralWebApi.Common.Extensions;

using Scalar.AspNetCore;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Http.Features;
using GeneralWebApi.Extensions;
using GeneralWebApi.FileOperation.Extensions;
using GeneralWebApi.Contracts.Extensions;
using GeneralWebApi.Application.Extensions;
using GeneralWebApi.Caching.Extensions;
using GeneralWebApi.HttpClient.Extensions;
using GeneralWebApi.Email.Extensions;
using GeneralWebApi.AnswerModels.Extensions;
using GeneralWebApi.Embeddings.Extensions;
using GeneralWebApi.Messaging.Extensions;
using GeneralWebApi.Middleware;
using GeneralWebApi.Integration.Services;

// from dotnet6+, the WebApplication will create a ConfigurationBuilder to read the appsettings.json file
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.



//Add custom Serilog logging
builder.Host.ConfigureSerilog();
builder.Services.AddCustomLogging();

//Add IIS server options
// set the max request body size to 1GB
builder.Services.Configure<IISServerOptions>(options =>
{
    options.MaxRequestBodySize = 1024 * 1024 * 1024; // 1GB
});

// configure the kestrel server options
// set the max request body size to 1GB
builder.Services.Configure<KestrelServerOptions>(options =>
{
    options.Limits.MaxRequestBodySize = 1024 * 1024 * 1024; // 1GB
    options.Limits.MaxConcurrentConnections = 100;
    options.Limits.MaxConcurrentUpgradedConnections = 100;
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(10);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(5);
});

// configure the form options
// set the max request body size to 1GB
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 1024 * 1024 * 1024; // 1GB
    options.ValueLengthLimit = int.MaxValue;
    options.MemoryBufferThreshold = int.MaxValue;
});

//Add custom authentication

builder.Services.AddCustomAuthentication(builder.Configuration);

//Add database integration
builder.Services.AddDatabaseService(builder.Configuration);
builder.Services.AddDatabaseHealthChecks(builder.Configuration);
builder.Services.AddRepositories();

builder.Services.AddControllers();
// Add HttpContextAccessor for accessing HttpContext in services/handlers
builder.Services.AddHttpContextAccessor();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddRouting(options =>
{
    // make the urls lowercase
    options.LowercaseUrls = true;
});

builder.Services.AddCSVExport();
builder.Services.AddExternalApiMapper();

// add rate limiter
builder.Services.AddCustomRateLimiter();

// add custom openapi documentation registration
builder.Services.AddCustomOpenApi();

// add document controller checks
builder.Services.AddCustomDocumentHelper();

// add signalr service
builder.Services.AddSignalRService();

// add cors
builder.Services.AddCORS(builder.Configuration);

// add validators
builder.Services.AddValidators();

// add file operation services
builder.Services.AddFileOperationServices();

// add redis
builder.Services.AddRedis(builder.Configuration);

// add API versioning services
builder.Services.AddApiVersioningServices();

// add external http client
builder.Services.AddExternalHttpClient(builder.Configuration);

// add email service
builder.Services.AddEmailService(builder.Configuration);

// add RabbitMQ (MassTransit) for async email; requires broker when RabbitMq:Enabled is true
builder.Services.AddRabbitMqMessaging(builder.Configuration);

// add the embedding model of the assistant, which runs on this computer
builder.Services.AddEmbeddings();
builder.Services.AddAnswerModels();

// add global exception handling
builder.Services.AddGlobalExceptionHandling();

var app = builder.Build();

// run database migrations on startup when enabled in configuration
var runMigrations = builder.Configuration.GetSection("Database").GetValue<bool>("RunMigrationsOnStartup");
if (runMigrations)
{
    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILogger<Program>>();

        try
        {
            var migrationService = services.GetRequiredService<IDatabaseMigrationService>();
            var migrated = await migrationService.MigrateAsync();

            if (!migrated)
            {
                logger.LogError("Database migration on startup failed. Check logs for details.");
            }
            else if (builder.Configuration["Assistant:DocumentsFolder"] is { Length: > 0 } folder)
            {
                await services.GetRequiredService<ICompanyPolicyService>().ImportAsync(Path.Combine(app.Environment.ContentRootPath, folder));
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while running database migrations on startup.");
            throw;
        }
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    //open api expose document only for development: https://localhost:7297/openapi/v1.json
    app.MapOpenApi();

    //scalar api reference: https://localhost:7297/scalar/v1
    app.MapScalarApiReference();

    app.UseCors("DevelopmentPolicy");
}
else
{
    app.UseCors("ProductionPolicy");
}

app.UseMiddleware<LoggingMiddleware>();

// Add global exception handling middleware (should be early in the pipeline)
app.UseGlobalExceptionHandling();

app.UseHttpsRedirection();

app.UseDefaultFiles();  // let the browser request the index.html file as the default file


// enable serving static files from wwwroot (Angular frontend)
var staticFileOptions = StaticFilesExtension.CreateOptions();
app.UseStaticFiles(staticFileOptions);


app.UseCustomAuthentication();

// Add audit middleware to log CREATE, UPDATE, DELETE operations
// Must be after authentication so we can get user information
app.UseMiddleware<AuditMiddleware>();
// Endpoints without an explicit [Authorize] or [AllowAnonymous] still require a login
app.MapControllers().RequireAuthorization();

// Runtime frontend config (served before SPA fallback).
// Override via environment variables: AppName, Frontend__ApiUrl
app.MapGet("/app-config", (IConfiguration configuration) =>
{
    var apiUrl = configuration["Frontend:ApiUrl"];
    if (string.IsNullOrWhiteSpace(apiUrl))
    {
        apiUrl = "/api/v1";
    }

    return Results.Ok(new
    {
        appName = configuration["AppName"],
        apiUrl,
        environment = app.Environment.EnvironmentName,
        timestampUtc = DateTime.UtcNow,
    });
});

// SPA fallback: serve index.html for non-API routes (e.g. /login)
app.MapFallbackToFile("index.html", staticFileOptions);
app.UseRateLimiter();

app.Run();

// exposure the default Program for test project
public partial class Program
{
}
