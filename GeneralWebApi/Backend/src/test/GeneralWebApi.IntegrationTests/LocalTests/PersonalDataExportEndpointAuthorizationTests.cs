using System.IO;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Application.Features.Employees.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Controllers.Business;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace GeneralWebApi.IntegrationTests.LocalTests;

/// <summary>
/// Calls the controller directly and needs no services
/// </summary>
public class PersonalDataExportEndpointAuthorizationTests
{
    [Theory]
    [InlineData("Admin", null, true)]
    [InlineData("Manager", 2, false)]
    [InlineData("Manager", 1, true)]
    [InlineData("User", 1, true)]
    [InlineData("User", null, false)]
    public async Task OnlyAdminsAndThePersonThemselves_CanExport(string role, int? ownEmployeeId, bool allowed)
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<ExportPersonalDataCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MemoryStream());
        var personalData = new Mock<IPersonalDataService>();
        personalData.Setup(p => p.GetOwnEmployeeIdAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync(ownEmployeeId);
        personalData.Setup(p => p.CanSeeEverybody(It.IsAny<ClaimsPrincipal>())).Returns(role != "User");
        var controller = new EmployeesController(mediator.Object, personalData.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"))
                }
            }
        };

        var result = await controller.ExportPersonalData(1, default);

        if (allowed)
            result.Should().BeOfType<FileStreamResult>();
        else
            result.Should().BeOfType<ObjectResult>().Which.StatusCode.Should().Be(403);
        mediator.Invocations.Count.Should().Be(allowed ? 1 : 0);
    }
}
