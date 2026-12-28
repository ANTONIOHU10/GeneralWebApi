using System.Security.Claims;
using GeneralWebApi.Application.Features.Settings.Commands;
using GeneralWebApi.Application.Features.Settings.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Settings;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// Rules of the company that an admin changes without a new release
/// </summary>
[ApiController]
[Route("api/v1/company-settings")]
[Authorize(Policy = "AdminOnly")]
public class CompanySettingsController : ControllerBase
{
    private readonly IMediator _mediator;

    public CompanySettingsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<CompanySettingsDto>>> Get()
    {
        var result = await _mediator.Send(new GetCompanySettingsQuery());
        return Ok(ApiResponse<CompanySettingsDto>.SuccessResult(result, "Settings retrieved successfully"));
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<CompanySettingsDto>>> Update([FromBody] CompanySettingsDto dto)
    {
        var userAgent = Request.Headers.UserAgent.ToString();
        var result = await _mediator.Send(new UpdateCompanySettingsCommand
        {
            Settings = dto,
            AuditLog = new AuditLog
            {
                UserId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value,
                UserName = User.Identity?.Name ?? string.Empty,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                UserAgent = userAgent[..Math.Min(userAgent.Length, 500)],
                RequestPath = Request.Path,
                HttpMethod = Request.Method
            }
        });
        return Ok(ApiResponse<CompanySettingsDto>.SuccessResult(result, "Settings saved successfully"));
    }
}
