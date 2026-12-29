using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Domain.Entities.Policies;
using GeneralWebApi.Email.Configuration;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.Integration.Repository.PoliciesRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;

namespace GeneralWebApi.IntegrationTests.LocalTests;

/// <summary>
/// Runs the real HTTP pipeline against an unreachable database, so no data can be read or changed.
/// Requests that pass authorization may fail later; only 401/403 matter here.
/// </summary>
public sealed class NoDatabaseWebApplicationFactory : CustomWebApplicationFactory
{
    public const string UnreachableDatabase =
        "Server=127.0.0.1,1;Database=None;User Id=none;Password=none;Connect Timeout=1;TrustServerCertificate=True;";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Database:ConnectionString", UnreachableDatabase);
        builder.UseSetting("Database:RunMigrationsOnStartup", "false");
        builder.UseSetting("Database:EnableRetryOnFailure", "false");
        builder.UseSetting("Redis:ConnectionString", "127.0.0.1:1");
        builder.UseSetting("Redis:ConnectTimeout", "200");
        builder.UseSetting("Email:Enabled", "false");
        // Otherwise the test host would consume messages from the local development queue
        builder.UseSetting("RabbitMq:Enabled", "false");
        // The model for Vectors is not in git
        builder.UseSetting("Assistant:Search", "Keywords");
        builder.UseSetting("Assistant:Answers:Provider", "Simulated"); // Also when this computer uses a real model
        builder.ConfigureTestServices(services => services.AddScoped(_ => PoliciesOfTheEvaluation()));
    }

    private static ICompanyPolicyRepository PoliciesOfTheEvaluation()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "../../../../GeneralWebApi.RagEvaluation/Data/policies");
        var policies = PolicyParser.ReadFolder(folder)
            .Select((p, i) => new CompanyPolicy { Id = i + 1, Title = p.Title, Access = p.Access, ValidUntil = p.ValidUntil, Text = p.Text }).ToList();
        var repository = new Mock<ICompanyPolicyRepository>();
        repository.Setup(r => r.GetStampAsync(It.IsAny<CancellationToken>())).ReturnsAsync("1");
        repository.Setup(r => r.GetAllAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(policies);
        return repository.Object;
    }
}

public sealed class EndpointAuthorizationTests : IClassFixture<NoDatabaseWebApplicationFactory>
{
    private readonly NoDatabaseWebApplicationFactory _factory;

    public EndpointAuthorizationTests(NoDatabaseWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.Services.GetRequiredService<IConfiguration>()["Database:ConnectionString"]
            .Should().Be(NoDatabaseWebApplicationFactory.UnreachableDatabase);
    }

    private async Task<HttpStatusCode> SendAsync(string method, string path, string? role) =>
        (await SendAndReadAsync(method, path, role)).Status;

    private async Task<(HttpStatusCode Status, string Body)> SendAndReadAsync(string method, string path, string? role, object? content = null)
    {
        using var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var request = new HttpRequestMessage(new HttpMethod(method), path);

        if (role != null)
        {
            using var scope = _factory.Services.CreateScope();
            var token = scope.ServiceProvider.GetRequiredService<IJwtService>().GenerateAccessToken(
            [
                new Claim(ClaimTypes.NameIdentifier, "42"),
                new Claim(ClaimTypes.Name, "test"),
                new Claim(ClaimTypes.Role, role)
            ]);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(content ?? new { });
        }

        using var response = await client.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("POST", "/api/v1/document/upload")]
    [InlineData("POST", "/api/v1/document/streamUpload")]
    [InlineData("GET", "/api/v1/document/files")]
    [InlineData("POST", "/api/v1/document/files/1/content")]
    [InlineData("GET", "/api/v1/document/files/download/1")]
    [InlineData("DELETE", "/api/v1/document/files/1")]
    [InlineData("GET", "/api/v1/document/export/csv/users")]
    [InlineData("GET", "/api/v1/externalapi")]
    [InlineData("GET", "/api/v1/externalapi/call-external-api")]
    [InlineData("POST", "/api/v1/externalapi")]
    [InlineData("PUT", "/api/v1/externalapi/1")]
    [InlineData("DELETE", "/api/v1/externalapi/1")]
    [InlineData("PUT", "/api/v1/contracts/approvals/1/reject")]
    [InlineData("GET", "/api/v1/identitydocuments")]
    [InlineData("GET", "/api/v1/identitydocuments/employee/1")]
    [InlineData("POST", "/api/v1/identitydocuments")]
    [InlineData("DELETE", "/api/v1/identitydocuments/1")]
    [InlineData("GET", "/api/v1/educations")]
    [InlineData("PUT", "/api/v1/educations/1")]
    [InlineData("DELETE", "/api/v1/educations/1")]
    [InlineData("GET", "/api/v1/certifications")]
    [InlineData("PUT", "/api/v1/certifications/1")]
    [InlineData("GET", "/api/v1/positions")]
    [InlineData("POST", "/api/v1/positions")]
    [InlineData("DELETE", "/api/v1/positions/1")]
    [InlineData("GET", "/api/v1/leave-requests/mine")]
    [InlineData("GET", "/api/v1/leave-requests/pending")]
    [InlineData("POST", "/api/v1/leave-requests")]
    [InlineData("PUT", "/api/v1/leave-requests/1/approve")]
    [InlineData("PUT", "/api/v1/leave-requests/1/cancel")]
    [InlineData("GET", "/api/v1/leave-requests/upcoming")]
    [InlineData("GET", "/api/v1/leave-requests/search")]
    [InlineData("GET", "/api/v1/leave-requests/balances/1")]
    [InlineData("GET", "/api/v1/employees/statistics")]
    [InlineData("GET", "/api/v1/employees/statistics/trend")]
    [InlineData("GET", "/api/v1/employees/1/benefits")]
    [InlineData("GET", "/api/v1/benefits/types")]
    [InlineData("GET", "/api/v1/budgets/2026")]
    [InlineData("GET", "/api/v1/policies")]
    [InlineData("POST", "/api/v1/leave-requests/assistant/1")]
    [InlineData("PUT", "/api/v1/leave-requests/1/withdraw/assistant")]
    [InlineData("POST", "/api/v1/tasks/assistant/1")]
    [InlineData("POST", "/api/v1/assistant/questions")]
    [InlineData("GET", "/api/v1/projects")]
    [InlineData("POST", "/api/v1/benefits")]
    [InlineData("GET", "/api/v1/employees/1/history")]
    [InlineData("GET", "/api/v1/employees/1/personal-data")]
    [InlineData("GET", "/api/v1/data-retention")]
    [InlineData("POST", "/api/v1/data-retention/1/clean-up")]
    [InlineData("POST", "/api/v1/data-retention/1/hold")]
    [InlineData("GET", "/api/v1/company-settings")]
    [InlineData("PUT", "/api/v1/company-settings")]
    [InlineData("GET", "/api/v1/contact-changes/mine")]
    [InlineData("POST", "/api/v1/contact-changes")]
    [InlineData("GET", "/api/v1/checklists")]
    [InlineData("PUT", "/api/v1/checklists/1/items/1")]
    [InlineData("GET", "/api/v1/contracts/1/files")]
    [InlineData("GET", "/api/v1/contracts/1/files/1")]
    [InlineData("GET", "/api/v1/auth/two-factor")]
    [InlineData("POST", "/api/v1/auth/two-factor/setup")]
    [InlineData("POST", "/api/v1/auth/two-factor/disable")]
    public async Task Anonymous_IsUnauthorized(string method, string path)
    {
        (await SendAsync(method, path, role: null)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("GET", "/api/v1/document/files", "User")]
    [InlineData("GET", "/api/v1/document/export/csv/users", "User")]
    [InlineData("GET", "/api/v1/employees/import/template", "User")]
    [InlineData("GET", "/api/v1/contact-changes/pending", "User")]
    [InlineData("PUT", "/api/v1/contact-changes/1/approve", "User")]
    [InlineData("PUT", "/api/v1/contact-changes/1/reject", "User")]
    [InlineData("POST", "/api/v1/checklists", "User")]
    [InlineData("DELETE", "/api/v1/checklists/1", "User")]
    [InlineData("POST", "/api/v1/checklists/1/items", "User")]
    [InlineData("DELETE", "/api/v1/checklists/1/items/1", "User")]
    [InlineData("POST", "/api/v1/document/files/1/content", "User")]
    [InlineData("DELETE", "/api/v1/document/files/1", "Manager")]
    [InlineData("GET", "/api/v1/externalapi", "Manager")]
    [InlineData("POST", "/api/v1/contracts/1/submit-approval", "User")]
    [InlineData("PUT", "/api/v1/contract-templates/1", "User")]
    [InlineData("GET", "/api/v1/health/details", "User")]
    [InlineData("GET", "/api/v1/health", "User")]
    [InlineData("GET", "/api/v1/health/cache", "User")]
    [InlineData("GET", "/api/v1/health/database", "User")]
    [InlineData("GET", "/api/v1/health/messaging", "User")]
    [InlineData("GET", "/api/v1/health/refresh-tokens", "User")]
    [InlineData("GET", "/api/v1/health/user-sessions", "User")]
    [InlineData("POST", "/api/v1/health/cache/recover", "User")]
    [InlineData("POST", "/api/v1/health/cleanup", "User")]
    [InlineData("POST", "/api/v1/health/cleanup", "Manager")]
    [InlineData("GET", "/api/v1/contracts/approvals", "User")]
    [InlineData("GET", "/api/v1/contracts/status/Active", "User")]
    [InlineData("GET", "/api/v1/contracts/approvals/status-counts", "User")]
    [InlineData("GET", "/api/v1/identitydocuments", "User")]
    [InlineData("DELETE", "/api/v1/identitydocuments/1", "Manager")]
    [InlineData("POST", "/api/v1/educations", "User")]
    [InlineData("DELETE", "/api/v1/educations/1", "Manager")]
    [InlineData("POST", "/api/v1/certifications", "User")]
    [InlineData("DELETE", "/api/v1/certifications/1", "Manager")]
    [InlineData("GET", "/api/v1/identitydocuments/1", "User")]
    [InlineData("POST", "/api/v1/positions", "User")]
    [InlineData("DELETE", "/api/v1/positions/1", "Manager")]
    [InlineData("DELETE", "/api/v1/contracts/1/files/1", "Manager")]
    [InlineData("GET", "/api/v1/data-retention", "Manager")]
    [InlineData("POST", "/api/v1/data-retention/1/clean-up", "Manager")]
    [InlineData("POST", "/api/v1/data-retention/1/hold", "Manager")]
    [InlineData("GET", "/api/v1/company-settings", "Manager")]
    [InlineData("PUT", "/api/v1/company-settings", "Manager")]
    [InlineData("GET", "/api/v1/policies/1", "Manager")]
    [InlineData("POST", "/api/v1/policies", "Manager")]
    [InlineData("DELETE", "/api/v1/policies/1", "Manager")]
    [InlineData("GET", "/api/v1/users/1/two-factor", "Manager")]
    [InlineData("GET", "/api/v1/contracts/term-issues", "User")]
    [InlineData("GET", "/api/v1/benefits/types", "User")]
    [InlineData("POST", "/api/v1/benefits", "User")]
    [InlineData("POST", "/api/v1/benefits/types", "Manager")]
    [InlineData("GET", "/api/v1/budgets/2026", "User")]
    [InlineData("GET", "/api/v1/projects/1", "User")]
    [InlineData("GET", "/api/v1/benefits/batch", "User")]
    [InlineData("POST", "/api/v1/benefits/batch", "User")]
    [InlineData("POST", "/api/v1/project-assignments", "User")]
    [InlineData("POST", "/api/v1/projects", "Manager")]
    [InlineData("PUT", "/api/v1/projects/1", "Manager")]
    [InlineData("DELETE", "/api/v1/projects/1", "Manager")]
    [InlineData("PUT", "/api/v1/budgets/2026", "Manager")]
    [InlineData("GET", "/api/v1/contracts/1/term-issues", "User")]
    [InlineData("POST", "/api/v1/users/1/two-factor/reset", "Manager")]
    public async Task InsufficientRole_IsForbidden(string method, string path, string role)
    {
        (await SendAsync(method, path, role)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("GET", "/api/v1/document/files/download/1", "User")]
    [InlineData("GET", "/api/v1/document/export/csv/users", "Manager")]
    [InlineData("GET", "/api/v1/externalapi/1", "Admin")]
    [InlineData("GET", "/api/v1/health/details", "Manager")]
    [InlineData("GET", "/api/v1/health", "Manager")]
    [InlineData("GET", "/api/v1/health/database", "Manager")]
    [InlineData("POST", "/api/v1/health/cache/recover", "Manager")]
    [InlineData("POST", "/api/v1/health/cleanup", "Admin")]
    [InlineData("GET", "/api/v1/auth/me", "Manager")]
    [InlineData("POST", "/api/v1/auth/logout", "Manager")]
    [InlineData("PUT", "/api/v1/auth/update-password", "Manager")]
    [InlineData("GET", "/api/v1/identitydocuments/1", "Manager")]
    [InlineData("GET", "/api/v1/educations/1", "User")]
    [InlineData("GET", "/api/v1/positions/1", "User")]
    [InlineData("GET", "/api/v1/leave-requests/mine", "User")]
    [InlineData("GET", "/api/v1/employees/statistics", "User")]
    [InlineData("GET", "/api/v1/employees/statistics/trend", "User")]
    [InlineData("GET", "/api/v1/benefits/types", "Manager")]
    [InlineData("GET", "/api/v1/budgets/2026", "Manager")]
    [InlineData("GET", "/api/v1/projects", "Manager")]
    [InlineData("PUT", "/api/v1/project-assignments/1", "Manager")]
    [InlineData("PUT", "/api/v1/budgets/2026", "Admin")]
    [InlineData("POST", "/api/v1/benefits", "Manager")]
    [InlineData("DELETE", "/api/v1/benefits/types/1", "Admin")]
    [InlineData("GET", "/api/v1/employees/1/history", "Manager")]
    [InlineData("GET", "/api/v1/employees/1/personal-data", "Admin")]
    [InlineData("GET", "/api/v1/employees/import/template", "Manager")]
    [InlineData("GET", "/api/v1/data-retention", "Admin")]
    [InlineData("GET", "/api/v1/company-settings", "Admin")]
    [InlineData("GET", "/api/v1/contracts/1/files/1", "User")]
    [InlineData("DELETE", "/api/v1/contracts/1/files/1", "Admin")]
    [InlineData("PUT", "/api/v1/leave-requests/1/approve", "User")]
    [InlineData("GET", "/api/v1/auth/two-factor", "User")]
    [InlineData("GET", "/api/v1/contracts/term-issues", "Manager")]
    [InlineData("POST", "/api/v1/auth/two-factor/setup", "User")]
    [InlineData("GET", "/api/v1/users/1/two-factor", "Admin")]
    public async Task SufficientRole_PassesAuthorization(string method, string path, string role)
    {
        (await SendAsync(method, path, role)).Should()
            .NotBe(HttpStatusCode.Unauthorized).And.NotBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("?split=City")]
    [InlineData("?split=BenefitType")]
    [InlineData("?city=Rome")]
    public async Task WorkforceTrend_ByCity_IsRefusedForUsers(string query)
    {
        (await SendAsync("GET", "/api/v1/employees/statistics/trend" + query, "User")).Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync("GET", "/api/v1/employees/statistics/trend" + query, "Manager")).Should().NotBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FailedChange_StillTellsWhatWentWrong()
    {
        // Fails without a database; the audit of changes must not swallow the message
        var (_, body) = await SendAndReadAsync("PUT", "/api/v1/leave-requests/1/approve", "User");
        body.Should().Contain("\"message\"").And.Contain("\"success\": false");
    }

    [Fact]
    public void EveryController_RequiresLoginOrAllowsAnonymousExplicitly()
    {
        var unprotected = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() != null)
            .Where(e => e.Metadata.GetMetadata<IAuthorizeData>() == null && e.Metadata.GetMetadata<IAllowAnonymous>() == null)
            .Select(e => e.DisplayName);

        unprotected.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]
    public async Task TestEndpoints_ExistOnlyInDevelopment(string environment, HttpStatusCode expected)
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        (await client.GetAsync("/api/v1/test/test")).StatusCode.Should().Be(expected);

        var userInfo = (await client.GetAsync("/api/v1/testexternalapi/user-info")).StatusCode;
        (userInfo == HttpStatusCode.NotFound).Should().Be(environment == "Production");
    }

    [Theory]
    [InlineData("upload")]
    [InlineData("streamUpload")]
    public async Task Upload_WithDisguisedFile_IsBadRequest(string action)
    {
        using var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var scope = _factory.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<IJwtService>().GenerateAccessToken(
            [new Claim(ClaimTypes.NameIdentifier, "42"), new Claim(ClaimTypes.Role, "User")]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var form = new MultipartFormDataContent
        {
            { new StringContent("<script>alert(1)</script>"), "file", "photo.png" }
        };
        var response = await client.PostAsync($"/api/v1/document/{action}", form);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("does not match its extension");
    }

    [Theory]
    [InlineData("User", 100, HttpStatusCode.Forbidden)]
    [InlineData("Manager", 100, HttpStatusCode.BadRequest)] // not a PDF
    [InlineData("Manager", 11 * 1024 * 1024, HttpStatusCode.BadRequest)]
    public async Task ContractFile_IsChecked(string role, int size, HttpStatusCode expected)
    {
        using var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var scope = _factory.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<IJwtService>().GenerateAccessToken(
            [new Claim(ClaimTypes.NameIdentifier, "42"), new Claim(ClaimTypes.Role, role)]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var form = new MultipartFormDataContent { { new ByteArrayContent(new byte[size]), "file", "contract.pdf" } };
        (await client.PostAsync("/api/v1/contracts/1/files", form)).StatusCode.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, "/preview", HttpStatusCode.Unauthorized)]
    [InlineData(null, "", HttpStatusCode.Unauthorized)]
    [InlineData("User", "/preview", HttpStatusCode.Forbidden)]
    [InlineData("User", "", HttpStatusCode.Forbidden)]
    [InlineData("Manager", "/preview", HttpStatusCode.OK)] // Tells that it is no Excel file
    [InlineData("Manager", "", HttpStatusCode.BadRequest)]
    public async Task EmployeeImport_IsOnlyForHr(string? role, string action, HttpStatusCode expected)
    {
        using var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        if (role != null)
        {
            using var scope = _factory.Services.CreateScope();
            var token = scope.ServiceProvider.GetRequiredService<IJwtService>().GenerateAccessToken(
                [new Claim(ClaimTypes.NameIdentifier, "42"), new Claim(ClaimTypes.Role, role)]);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(new byte[100]), "file", "employees.xlsx" },
            { new StringContent("2"), "rows" }
        };
        (await client.PostAsync($"/api/v1/employees/import{action}", form)).StatusCode.Should().Be(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApiKey_WorksOnlyWhenItIsTurnedOn(bool enabled)
    {
        using var factory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Authentication:EnableApiKey", enabled.ToString());
            builder.UseSetting("Authentication:ApiKey:ValidApiKeys:Test", "test-key");
        });
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-API-Key", "test-key");

        ((await client.GetAsync("/api/v1/positions")).StatusCode == HttpStatusCode.Unauthorized).Should().Be(!enabled);
    }

    [Fact]
    public async Task Login_IsLimitedForEachAddress()
    {
        using var factory = _factory.WithWebHostBuilder(_ => { }); // Its own counters
        async Task<HttpStatusCode> LoginAsync(string address)
        {
            var context = await factory.Server.SendAsync(c =>
            {
                c.Connection.RemoteIpAddress = IPAddress.Parse(address);
                (c.Request.Scheme, c.Request.Host) = ("https", new("localhost"));
                (c.Request.Method, c.Request.Path, c.Request.ContentType) = ("POST", "/api/v1/auth/login/two-factor", "application/json");
                c.Request.Body = new MemoryStream("{}"u8.ToArray()); // Refused before the database is asked
            });
            return (HttpStatusCode)context.Response.StatusCode;
        }

        for (var i = 0; i < 10; i++)
            (await LoginAsync("192.0.2.1")).Should().Be(HttpStatusCode.Unauthorized);
        (await LoginAsync("192.0.2.1")).Should().Be(HttpStatusCode.TooManyRequests);
        (await LoginAsync("192.0.2.2")).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("User", false)]
    [InlineData("Manager", true)]
    [InlineData("Admin", true)]
    public async Task Assistant_FindsTheHandbookForManagersOnlyForThem(string role, bool expected)
    {
        var (status, body) = await SendAndReadAsync("POST", "/api/v1/assistant/questions", role, new { question = "yearly pay review raises" });

        status.Should().Be(HttpStatusCode.OK);
        body.Contains("between 2% and 4%").Should().Be(expected);
    }

    [Theory]
    [InlineData("User", "Keywords", HttpStatusCode.Forbidden)]
    [InlineData("Admin", "Keywords", HttpStatusCode.OK)]
    [InlineData("Admin", "Best", HttpStatusCode.BadRequest)]
    public async Task Assistant_OnlyAnAdminChoosesTheSearch(string role, string search, HttpStatusCode expected) =>
        (await SendAndReadAsync("POST", "/api/v1/assistant/questions", role, new { question = "parking", search })).Status.Should().Be(expected);

    [Fact]
    public async Task AppName_IsUsedByTheFrontendAndTheEmails()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("AppName", "Renamed"));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

        var config = await client.GetFromJsonAsync<Dictionary<string, object>>("/app-config");

        config!["appName"].ToString().Should().Be("Renamed");
        factory.Services.GetRequiredService<IOptions<EmailSettings>>().Value.FromName.Should().Be("Renamed");
    }

    [Theory]
    [InlineData("/main-A4F7HFA3.js", "public, max-age=31536000, immutable")]
    [InlineData("/assets/i18n/it.json?v=1", "no-cache")]
    [InlineData("/index.html", "no-cache")]
    [InlineData("/", "no-cache")]
    [InlineData("/login", "no-cache")]
    public async Task FrontendFiles_AreCachedForLong_OnlyWhenTheirNameHasAHash(string path, string expected)
    {
        var webRoot = Directory.CreateTempSubdirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(webRoot.FullName, "assets", "i18n"));
            foreach (var file in new[] { "index.html", "main-A4F7HFA3.js", "assets/i18n/it.json" })
            {
                await File.WriteAllTextAsync(Path.Combine(webRoot.FullName, file), "{}");
            }

            using var factory = _factory.WithWebHostBuilder(builder => builder.UseWebRoot(webRoot.FullName));
            using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });

            var response = await client.GetAsync(path);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            response.Headers.GetValues("Cache-Control").Should().Equal(expected);
        }
        finally
        {
            webRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Manager_CreatingAdmin_GetsForbidden()
    {
        using var client = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        using var scope = _factory.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<IJwtService>().GenerateAccessToken(
            [new Claim(ClaimTypes.NameIdentifier, "42"), new Claim(ClaimTypes.Role, "Manager")]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync("/api/v1/users",
            new { username = "x", email = "x@example.com", password = "P@ssw0rd!", role = "Admin" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
