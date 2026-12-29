using System.Security.Claims;
using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Leave;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// Leave of the current user, and the requests that wait for the user's decision.
/// Every role is allowed: a direct manager can have any of them, the service checks who may decide.
/// </summary>
[ApiController]
[Route("api/v1/leave-requests")]
[Authorize(Policy = "AllRoles")]
public class LeaveRequestsController : ControllerBase
{
    private readonly IMediator _mediator;

    public LeaveRequestsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    private int UserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private bool IsAdmin => User.IsInRole(nameof(Role.Admin));

    [HttpGet("mine")]
    public async Task<ActionResult<ApiResponse<MyLeaveDto>>> GetMine()
    {
        var result = await _mediator.Send(new GetMyLeaveQuery { UserId = UserId });
        return Ok(ApiResponse<MyLeaveDto>.SuccessResult(result, "Leave requests retrieved successfully"));
    }

    [HttpGet("pending")]
    public async Task<ActionResult<ApiResponse<PagedResult<LeaveRequestDto>>>> GetPending([FromQuery] LeaveListDto listDto)
    {
        var result = await _mediator.Send(new GetPendingLeaveQuery { UserId = UserId, IsAdmin = IsAdmin, ListDto = listDto });
        return Ok(ApiResponse<PagedResult<LeaveRequestDto>>.SuccessResult(result, "Pending leave requests retrieved successfully"));
    }

    [HttpGet("upcoming")]
    public async Task<ActionResult<ApiResponse<PagedResult<LeaveRequestDto>>>> GetUpcoming([FromQuery] LeaveListDto listDto)
    {
        var result = await _mediator.Send(new GetUpcomingLeaveQuery { UserId = UserId, IsAdmin = IsAdmin, ListDto = listDto });
        return Ok(ApiResponse<PagedResult<LeaveRequestDto>>.SuccessResult(result, "Upcoming leave retrieved successfully"));
    }

    [HttpGet("search")]
    public async Task<ActionResult<ApiResponse<PagedResult<LeaveSearchRowDto>>>> Search([FromQuery] LeaveSearchDto searchDto)
    {
        var result = await _mediator.Send(new SearchLeaveQuery { UserId = UserId, IsAdmin = IsAdmin, SearchDto = searchDto });
        return Ok(ApiResponse<PagedResult<LeaveSearchRowDto>>.SuccessResult(result, "Leave retrieved successfully"));
    }

    [HttpGet("balances/{employeeId:int}")]
    public async Task<ActionResult<ApiResponse<List<LeaveBalanceDto>>>> GetBalances(int employeeId)
    {
        var result = await _mediator.Send(new GetLeaveBalancesQuery { EmployeeId = employeeId, UserId = UserId, IsAdmin = IsAdmin });
        return Ok(ApiResponse<List<LeaveBalanceDto>>.SuccessResult(result, "Leave balances retrieved successfully"));
    }

    [HttpPost]
    public Task<ActionResult<ApiResponse<LeaveRequestDto>>> Create([FromBody] CreateLeaveRequestDto createDto) =>
        SendAsync(new CreateLeaveRequestCommand { UserId = UserId, CreateDto = createDto }, "Leave requested successfully");

    /// <summary>
    /// Requests what the assistant has prepared. An address of its own, so that the audit log shows where it came from.
    /// </summary>
    [HttpPost("assistant/{proposalId}")]
    public Task<ActionResult<ApiResponse<LeaveRequestDto>>> ConfirmProposal(string proposalId) =>
        SendAsync(new ConfirmLeaveProposalCommand { UserId = UserId, ProposalId = proposalId }, "Leave requested successfully");

    [HttpPut("{id:int}/withdraw")]
    public Task<ActionResult<ApiResponse<LeaveRequestDto>>> Withdraw(int id) =>
        SendAsync(new WithdrawLeaveRequestCommand { Id = id, UserId = UserId }, "Leave request withdrawn successfully");

    /// <summary>
    /// Withdraws a request that the assistant has shown. An address of its own, like that of a new request.
    /// </summary>
    [HttpPut("{id:int}/withdraw/assistant")]
    public Task<ActionResult<ApiResponse<LeaveRequestDto>>> WithdrawFromAssistant(int id) => Withdraw(id);

    [HttpPut("{id:int}/approve")]
    public Task<ActionResult<ApiResponse<LeaveRequestDto>>> Approve(int id) =>
        SendAsync(new ApproveLeaveRequestCommand { Id = id, UserId = UserId, IsAdmin = IsAdmin }, "Leave request approved successfully");

    [HttpPut("{id:int}/reject")]
    public Task<ActionResult<ApiResponse<LeaveRequestDto>>> Reject(int id, [FromBody] RejectLeaveRequestDto rejectDto) =>
        SendAsync(new RejectLeaveRequestCommand { Id = id, UserId = UserId, IsAdmin = IsAdmin, Reason = rejectDto.Reason }, "Leave request rejected successfully");

    [HttpPut("{id:int}/cancel")]
    public Task<ActionResult<ApiResponse<LeaveRequestDto>>> Cancel(int id) =>
        SendAsync(new CancelLeaveRequestCommand { Id = id, UserId = UserId, IsAdmin = IsAdmin }, "Leave cancelled successfully");

    private async Task<ActionResult<ApiResponse<LeaveRequestDto>>> SendAsync(IRequest<LeaveRequestDto> command, string message)
    {
        try
        {
            return Ok(ApiResponse<LeaveRequestDto>.SuccessResult(await _mediator.Send(command), message));
        }
        catch (UnauthorizedAccessException ex)
        {
            // The middleware answers 401, which means "log in again" to the frontend
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
    }
}
