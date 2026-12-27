using System.Security.Claims;
using GeneralWebApi.Application.Features.DataRetention.Commands;
using GeneralWebApi.Application.Features.DataRetention.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Employee;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// Data of former employees that need not be kept any more. An admin confirms every deletion
/// </summary>
[ApiController]
[Route("api/v1/data-retention")]
[Authorize(Policy = "AdminOnly")]
public class DataRetentionController : ControllerBase
{
    private readonly IMediator _mediator;

    public DataRetentionController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<DataRetentionRowDto>>>> GetDue([FromQuery] DataRetentionSearchDto searchDto)
    {
        var result = await _mediator.Send(new GetDataRetentionQuery { SearchDto = searchDto });
        return Ok(ApiResponse<PagedResult<DataRetentionRowDto>>.SuccessResult(result, "Data to delete retrieved successfully"));
    }

    /// <summary>
    /// Delete the data that is due. This cannot be undone
    /// </summary>
    // POST and not DELETE: before a DELETE the audit middleware saves a copy of what is deleted
    [HttpPost("{employeeId:int}/clean-up")]
    public async Task<ActionResult<ApiResponse<CleanUpResultDto>>> CleanUp(int employeeId, [FromBody] CleanUpDto dto)
    {
        var result = await _mediator.Send(new CleanUpPersonalDataCommand
        {
            EmployeeId = employeeId,
            Step = dto.Step,
            AuditLog = new AuditLog
            {
                UserId = User.FindFirst(ClaimTypes.NameIdentifier)!.Value,
                UserName = User.Identity?.Name ?? string.Empty,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                RequestPath = Request.Path,
                HttpMethod = Request.Method
            }
        });
        return Ok(ApiResponse<CleanUpResultDto>.SuccessResult(result, "Data deleted successfully"));
    }

    /// <summary>
    /// Keep the data for now, or end that
    /// </summary>
    [HttpPost("{employeeId:int}/hold")]
    public async Task<ActionResult<ApiResponse<object>>> SetHold(int employeeId, [FromBody] DataHoldDto dto)
    {
        await _mediator.Send(new SetDataHoldCommand { EmployeeId = employeeId, Reason = dto.Reason });
        return Ok(ApiResponse<object>.SuccessResult(new { }, "Hold saved successfully"));
    }
}
