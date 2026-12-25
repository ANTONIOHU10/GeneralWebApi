using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

    private async Task<HttpStatusCode> SendAsync(string method, string path, string? role)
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
            request.Content = JsonContent.Create(new { });
        }

        using var response = await client.SendAsync(request);
        return response.StatusCode;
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
    public async Task Anonymous_IsUnauthorized(string method, string path)
    {
        (await SendAsync(method, path, role: null)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("GET", "/api/v1/document/files", "User")]
    [InlineData("GET", "/api/v1/document/export/csv/users", "User")]
    [InlineData("POST", "/api/v1/document/files/1/content", "User")]
    [InlineData("DELETE", "/api/v1/document/files/1", "Manager")]
    [InlineData("GET", "/api/v1/externalapi", "Manager")]
    [InlineData("POST", "/api/v1/contracts/1/submit-approval", "User")]
    public async Task InsufficientRole_IsForbidden(string method, string path, string role)
    {
        (await SendAsync(method, path, role)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("GET", "/api/v1/document/files/download/1", "User")]
    [InlineData("GET", "/api/v1/document/export/csv/users", "Manager")]
    [InlineData("GET", "/api/v1/externalapi/1", "Admin")]
    [InlineData("GET", "/api/v1/auth/me", "Manager")]
    [InlineData("POST", "/api/v1/auth/logout", "Manager")]
    [InlineData("PUT", "/api/v1/auth/update-password", "Manager")]
    public async Task SufficientRole_PassesAuthorization(string method, string path, string role)
    {
        (await SendAsync(method, path, role)).Should()
            .NotBe(HttpStatusCode.Unauthorized).And.NotBe(HttpStatusCode.Forbidden);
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
