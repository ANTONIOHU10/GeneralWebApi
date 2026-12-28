using GeneralWebApi.Application.Features.Benefits.Commands;
using GeneralWebApi.Application.Features.Benefits.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.DTOs.Benefits;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// What employees get besides the salary: bonuses, allowances, meal vouchers and what the company adds
/// </summary>
[ApiController]
[Route("api/v1/benefits")]
[Authorize(Policy = "ManagerOrAdmin")]
public class BenefitsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IPersonalDataService _personalData;

    public BenefitsController(IMediator mediator, IPersonalDataService personalData)
    {
        _mediator = mediator;
        _personalData = personalData;
    }

    [HttpGet("types")]
    public Task<ActionResult<ApiResponse<List<BenefitTypeDto>>>> GetTypes(CancellationToken cancellationToken) =>
        SendAsync(new GetBenefitTypesQuery(), "Benefit types retrieved successfully", cancellationToken);

    [HttpPost("types")]
    [Authorize(Policy = "AdminOnly")]
    public Task<ActionResult<ApiResponse<List<BenefitTypeDto>>>> CreateType([FromBody] CreateBenefitTypeDto dto, CancellationToken cancellationToken) =>
        SendAsync(new CreateBenefitTypeCommand(dto), "Benefit type created successfully", cancellationToken);

    [HttpPut("types/{id:int}")]
    [Authorize(Policy = "AdminOnly")]
    public Task<ActionResult<ApiResponse<List<BenefitTypeDto>>>> UpdateType(int id, [FromBody] UpdateBenefitTypeDto dto, CancellationToken cancellationToken) =>
        SendAsync(new UpdateBenefitTypeCommand(id, dto), "Benefit type saved successfully", cancellationToken);

    [HttpDelete("types/{id:int}")]
    [Authorize(Policy = "AdminOnly")]
    public Task<ActionResult<ApiResponse<List<BenefitTypeDto>>>> DeleteType(int id, CancellationToken cancellationToken) =>
        SendAsync(new DeleteBenefitTypeCommand(id), "Benefit type deleted successfully", cancellationToken);

    [HttpPost]
    public async Task<ActionResult<ApiResponse<EmployeeBenefitDto>>> Create([FromBody] SaveEmployeeBenefitDto dto, CancellationToken cancellationToken) =>
        await SendAsync(new SaveEmployeeBenefitCommand(null, dto, await GetNotAllowedAsync(cancellationToken)), "Benefit added successfully", cancellationToken);

    /// <summary>
    /// Who can get a benefit, to give it to many at once. Nothing is saved
    /// </summary>
    [HttpGet("batch")]
    public async Task<ActionResult<ApiResponse<BenefitBatchPreviewDto>>> PreviewBatch(
        CancellationToken cancellationToken, [FromQuery] int benefitTypeId, [FromQuery] DateOnly startDate, [FromQuery] DateOnly? endDate = null,
        [FromQuery] int? departmentId = null) =>
        await SendAsync(new GetBenefitBatchQuery(benefitTypeId, startDate, endDate, departmentId, await GetNotAllowedAsync(cancellationToken)),
            "Employees retrieved successfully", cancellationToken);

    [HttpPost("batch")]
    public async Task<ActionResult<ApiResponse<BenefitBatchSavedDto>>> SaveBatch([FromBody] SaveBenefitBatchDto dto, CancellationToken cancellationToken) =>
        await SendAsync(new SaveBenefitBatchCommand(dto, await GetNotAllowedAsync(cancellationToken)), "Benefits added successfully", cancellationToken);

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<EmployeeBenefitDto>>> Update(int id, [FromBody] SaveEmployeeBenefitDto dto, CancellationToken cancellationToken) =>
        await SendAsync(new SaveEmployeeBenefitCommand(id, dto, await GetNotAllowedAsync(cancellationToken)), "Benefit saved successfully", cancellationToken);

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(int id, CancellationToken cancellationToken)
    {
        try
        {
            await _mediator.Send(new DeleteEmployeeBenefitCommand(id, await GetNotAllowedAsync(cancellationToken)), cancellationToken);
            return Ok(ApiResponse<object>.SuccessResult(new { }, "Benefit deleted successfully"));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
    }

    /// <summary>
    /// Managers do not decide on their own pay
    /// </summary>
    private async Task<int?> GetNotAllowedAsync(CancellationToken cancellationToken) =>
        User.IsInRole("Admin") ? null : await _personalData.GetOwnEmployeeIdAsync(User, cancellationToken);

    private async Task<ActionResult<ApiResponse<T>>> SendAsync<T>(IRequest<T> request, string message, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(ApiResponse<T>.SuccessResult(await _mediator.Send(request, cancellationToken), message));
        }
        catch (UnauthorizedAccessException ex)
        {
            // The middleware answers 401, which means "log in again" to the frontend
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
    }
}
