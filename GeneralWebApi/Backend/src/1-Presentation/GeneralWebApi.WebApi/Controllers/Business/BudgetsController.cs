using GeneralWebApi.Application.Features.Budgets.Commands;
using GeneralWebApi.Application.Features.Budgets.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.DTOs.Budgets;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// What the employees of each department may cost in a year, and what they do. Not for users: a small department shows a salary
/// </summary>
[ApiController]
[Route("api/v1/budgets")]
[Authorize(Policy = "ManagerOrAdmin")]
public class BudgetsController : ControllerBase
{
    private readonly IMediator _mediator;

    public BudgetsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("{year:int}")]
    public async Task<ActionResult<ApiResponse<BudgetDto>>> Get(int year, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetBudgetQuery(year), cancellationToken);
        return Ok(ApiResponse<BudgetDto>.SuccessResult(result, "Budget retrieved successfully"));
    }

    [HttpPut("{year:int}")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<ApiResponse<BudgetSavedDto>>> Save(int year, [FromBody] SaveBudgetDto dto, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new SaveBudgetCommand(year, dto), cancellationToken);
        return Ok(ApiResponse<BudgetSavedDto>.SuccessResult(result, "Budget saved successfully"));
    }
}
