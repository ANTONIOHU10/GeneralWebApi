using GeneralWebApi.Application.Features.Positions.Commands;
using GeneralWebApi.Application.Features.Positions.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Controllers.Base;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Position;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.Controllers.Business;

/// <summary>
/// Controller for managing positions
/// Requires appropriate authorization for different operations
/// </summary>
[Authorize] // Require authentication for all endpoints
public class PositionsController : BaseController
{
    private readonly IMediator _mediator;

    public PositionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view positions
    public async Task<ActionResult<ApiResponse<PagedResult<PositionListDto>>>> GetPositions([FromQuery] PositionSearchDto searchDto)
    {
        return await ValidateAndExecuteAsync(searchDto, async (validatedDto) =>
        {
            var query = new GetPositionsQuery { PositionSearchDto = validatedDto };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<PagedResult<PositionListDto>>.SuccessResult(result, "Positions retrieved successfully"));
        });
    }

    /// <summary>
    /// Search positions with advanced filters
    /// </summary>
    /// <param name="searchDto">Search criteria including title, code, description, department, level, and management status</param>
    /// <returns>Paged list of positions matching the search criteria</returns>
    [HttpGet("search")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view positions
    public async Task<ActionResult<ApiResponse<PagedResult<PositionDto>>>> SearchPositions([FromQuery] PositionSearchDto searchDto)
    {
        return await ValidateAndExecuteAsync(searchDto, async (validatedDto) =>
        {
            var query = new SearchPositionsQuery { PositionSearchDto = validatedDto };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<PagedResult<PositionDto>>.SuccessResult(result, "Positions retrieved successfully"));
        });
    }

    [HttpGet("{id}")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view positions
    public async Task<ActionResult<ApiResponse<PositionDto>>> GetPosition(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var query = new GetPositionByIdQuery { Id = validatedId };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<PositionDto>.SuccessResult(result, "Position retrieved successfully"));
        });
    }

    [HttpPost]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can create positions
    public async Task<ActionResult<ApiResponse<PositionDto>>> CreatePosition([FromBody] CreatePositionDto createDto)
    {
        return await ValidateAndExecuteAsync(createDto, async (validatedDto) =>
        {
            var command = new CreatePositionCommand { CreatePositionDto = validatedDto };
            var result = await _mediator.Send(command);
            return CreatedAtAction(nameof(GetPosition), new { id = result.Id },
                ApiResponse<PositionDto>.SuccessResult(result, "Position created successfully"));
        });
    }

    [HttpPut("{id}")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can update positions
    public async Task<ActionResult<ApiResponse<PositionDto>>> UpdatePosition([FromBody] UpdatePositionDto updateDto)
    {
        return await ValidateAndExecuteAsync(updateDto, async (validatedDto) =>
        {
            var command = new UpdatePositionCommand { UpdatePositionDto = validatedDto };
            var result = await _mediator.Send(command);
            return Ok(ApiResponse<PositionDto>.SuccessResult(result, "Position updated successfully"));
        });
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = "AdminOnly")] // Only admins can delete positions
    public async Task<ActionResult<ApiResponse<PositionDto>>> DeletePosition(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var command = new DeletePositionCommand { Id = validatedId };
            var result = await _mediator.Send(command);
            return Ok(ApiResponse<PositionDto>.SuccessResult(result, "Position deleted successfully"));
        });
    }

    [HttpGet("department/{departmentId}")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view positions
    public async Task<ActionResult<ApiResponse<List<PositionDto>>>> GetPositionsByDepartment(int departmentId)
    {
        return await ValidateAndExecuteAsync(departmentId, async (validatedId) =>
        {
            var query = new GetPositionsByDepartmentQuery { DepartmentId = validatedId };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<List<PositionDto>>.SuccessResult(result, "Department positions retrieved successfully"));
        });
    }
}





