using System.Security.Claims;
using GeneralWebApi.Application.Features.SelfService.Commands;
using GeneralWebApi.Application.Features.SelfService.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.DTOs.SelfService;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// Employees ask for a new phone number or address of their own, admins and managers decide
/// </summary>
[ApiController]
[Route("api/v1/contact-changes")]
[Authorize(Policy = "AllRoles")]
public class ContactChangesController : ControllerBase
{
    private readonly IMediator _mediator;

    public ContactChangesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    private int UserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

    [HttpGet("mine")]
    public async Task<ActionResult<ApiResponse<MyContactChangesDto>>> GetMine()
    {
        var result = await _mediator.Send(new GetMyContactChangesQuery { UserId = UserId });
        return Ok(ApiResponse<MyContactChangesDto>.SuccessResult(result, "Contact details retrieved successfully"));
    }

    [HttpGet("pending")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<ActionResult<ApiResponse<List<PendingContactChangeDto>>>> GetPending()
    {
        var result = await _mediator.Send(new GetPendingContactChangesQuery { UserId = UserId });
        return Ok(ApiResponse<List<PendingContactChangeDto>>.SuccessResult(result, "Pending requests retrieved successfully"));
    }

    [HttpPost]
    public Task<ActionResult<ApiResponse<ContactChangeSavedDto>>> Create([FromBody] ContactDetailsDto wanted) =>
        SendAsync(new CreateContactChangeCommand { UserId = UserId, Wanted = wanted }, "Request sent successfully");

    [HttpPut("{id:int}/withdraw")]
    public Task<ActionResult<ApiResponse<ContactChangeSavedDto>>> Withdraw(int id) =>
        SendAsync(new WithdrawContactChangeCommand { Id = id, UserId = UserId }, "Request withdrawn successfully");

    [HttpPut("{id:int}/approve")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public Task<ActionResult<ApiResponse<ContactChangeSavedDto>>> Approve(int id) =>
        SendAsync(new ApproveContactChangeCommand { Id = id, UserId = UserId }, "Request approved successfully");

    [HttpPut("{id:int}/reject")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public Task<ActionResult<ApiResponse<ContactChangeSavedDto>>> Reject(int id, [FromBody] RejectContactChangeDto rejectDto) =>
        SendAsync(new RejectContactChangeCommand { Id = id, UserId = UserId, Reason = rejectDto.Reason }, "Request rejected successfully");

    private async Task<ActionResult<ApiResponse<ContactChangeSavedDto>>> SendAsync(IRequest<ContactChangeSavedDto> command, string message)
    {
        try
        {
            return Ok(ApiResponse<ContactChangeSavedDto>.SuccessResult(await _mediator.Send(command), message));
        }
        catch (UnauthorizedAccessException ex)
        {
            // The middleware answers 401, which means "log in again" to the frontend
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
    }
}
