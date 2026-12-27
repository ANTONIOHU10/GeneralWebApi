using System.Security.Claims;
using GeneralWebApi.Application.Features.Onboarding.Commands;
using GeneralWebApi.Application.Features.Onboarding.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Onboarding;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// Onboarding and offboarding. A direct manager can have any role, so everybody may read and complete items
/// here: the service checks whose.
/// </summary>
[ApiController]
[Route("api/v1/checklists")]
[Authorize(Policy = "AllRoles")]
public class ChecklistsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ChecklistsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    private int UserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private bool IsHr => User.IsInRole(nameof(Role.Admin)) || User.IsInRole(nameof(Role.Manager));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<ChecklistDto>>>> Search([FromQuery] ChecklistSearchDto searchDto)
    {
        var result = await _mediator.Send(new SearchChecklistsQuery { UserId = UserId, IsHr = IsHr, SearchDto = searchDto });
        return Ok(ApiResponse<PagedResult<ChecklistDto>>.SuccessResult(result, "Checklists retrieved successfully"));
    }

    [HttpPost]
    [Authorize(Policy = "ManagerOrAdmin")]
    public Task<ActionResult<ApiResponse<ChecklistChangedDto>>> Start([FromBody] StartChecklistDto startDto) =>
        SendAsync(new StartChecklistCommand { StartDto = startDto }, "Checklist created successfully");

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public Task<ActionResult<ApiResponse<ChecklistChangedDto>>> Delete(int id) =>
        SendAsync(new DeleteChecklistCommand { Id = id }, "Checklist deleted successfully");

    [HttpPost("{id:int}/items")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public Task<ActionResult<ApiResponse<ChecklistChangedDto>>> AddItem(int id, [FromBody] AddChecklistItemDto itemDto) =>
        SendAsync(new AddChecklistItemCommand { Id = id, ItemDto = itemDto }, "Item added successfully");

    [HttpPut("{id:int}/items/{itemId:int}")]
    public Task<ActionResult<ApiResponse<ChecklistChangedDto>>> CompleteItem(int id, int itemId, [FromBody] CompleteChecklistItemDto dto) =>
        SendAsync(new CompleteChecklistItemCommand { Id = id, ItemId = itemId, Done = dto.Done, UserId = UserId, IsHr = IsHr }, "Item saved successfully");

    [HttpDelete("{id:int}/items/{itemId:int}")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public Task<ActionResult<ApiResponse<ChecklistChangedDto>>> DeleteItem(int id, int itemId) =>
        SendAsync(new DeleteChecklistItemCommand { Id = id, ItemId = itemId }, "Item deleted successfully");

    private async Task<ActionResult<ApiResponse<ChecklistChangedDto>>> SendAsync(IRequest<ChecklistChangedDto> command, string message)
    {
        try
        {
            return Ok(ApiResponse<ChecklistChangedDto>.SuccessResult(await _mediator.Send(command), message));
        }
        catch (UnauthorizedAccessException ex)
        {
            // The middleware answers 401, which means "log in again" to the frontend
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
    }
}
