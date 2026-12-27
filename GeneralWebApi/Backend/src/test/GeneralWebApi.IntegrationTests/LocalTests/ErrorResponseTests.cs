using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Application.Services.Contracts.Approvals;
using GeneralWebApi.DTOs.Contracts.Approvals;
using GeneralWebApi.Middleware;
using GeneralWebApi.WebApi.Controllers.Business;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GeneralWebApi.IntegrationTests.LocalTests;

/// <summary>
/// What the user gets to read when a request fails. Needs no services.
/// </summary>
public sealed class ErrorResponseTests
{
    public static TheoryData<Exception, int> UnknownErrors => new()
    {
        { new FileNotFoundException(@"File not found: C:\secret\a.pdf"), 404 },
        { new DirectoryNotFoundException(@"Could not find C:\secret"), 404 },
        { new HttpRequestException("Connection refused (secret:443)"), 502 },
        { new IOException(@"C:\secret is in use"), 500 },
        { new NullReferenceException("secret"), 500 }
    };

    [Theory]
    [MemberData(nameof(UnknownErrors))]
    public async Task UnknownError_IsAnsweredWithoutDetails(Exception error, int status)
    {
        var (code, body) = await HandleAsync(error);
        code.Should().Be(status);
        body.Should().NotContain("secret");
    }

    [Theory]
    [InlineData(typeof(InvalidOperationException), 400)]
    [InlineData(typeof(KeyNotFoundException), 404)]
    public async Task BusinessError_KeepsItsMessage(Type type, int status)
    {
        var (code, body) = await HandleAsync((Exception)Activator.CreateInstance(type, "The contract is already pending")!);
        code.Should().Be(status);
        body.Should().Contain("The contract is already pending");
    }

    [Fact]
    public async Task DecidingAnApprovalOfSomebodyElse_IsForbidden_AndDoesNotSignOut()
    {
        var approvals = new Mock<IContractApprovalService>();
        approvals.Setup(a => a.ApproveAsync(1, "7", It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UnauthorizedAccessException("Not yours"));
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")], "test"));
        var controller = new ContractApprovalsController(approvals.Object, Mock.Of<IMediator>(), Mock.Of<IPersonalDataService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
        };

        var result = await controller.Approve(1, new ApprovalActionRequest());

        result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
    }

    private static async Task<(int Status, string Body)> HandleAsync(Exception error)
    {
        var context = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await new GlobalExceptionMiddleware(_ => throw error, NullLogger<GlobalExceptionMiddleware>.Instance).InvokeAsync(context);
        context.Response.Body.Position = 0;
        return (context.Response.StatusCode, await new StreamReader(context.Response.Body).ReadToEndAsync());
    }
}
