using System.Security.Claims;
using GeneralWebApi.Application.Features.Policies;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.DTOs.Policies;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// The policies from which the assistant answers. Not under /assistant, which is left out of the audit log
/// </summary>
[ApiController]
[Route("api/v1/policies")]
[Authorize(Policy = "AdminOnly")]
public class PoliciesController : ControllerBase
{
    private readonly IMediator _mediator;

    public PoliciesController(IMediator mediator)
    {
        _mediator = mediator;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<CompanyPolicyRowDto>>>> GetAll(CancellationToken cancellationToken) =>
        Ok(ApiResponse<List<CompanyPolicyRowDto>>.SuccessResult(await _mediator.Send(new GetPoliciesQuery(), cancellationToken), "Policies retrieved successfully"));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<CompanyPolicyDto>>> Get(int id, CancellationToken cancellationToken) =>
        Ok(ApiResponse<CompanyPolicyDto>.SuccessResult(await _mediator.Send(new GetPolicyQuery(id), cancellationToken), "Policy retrieved successfully"));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CompanyPolicyDto>>> Create([FromBody] SaveCompanyPolicyDto dto, CancellationToken cancellationToken) =>
        Ok(ApiResponse<CompanyPolicyDto>.SuccessResult(await _mediator.Send(new SavePolicyCommand(null, dto, UserId), cancellationToken), "Policy created successfully"));

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ApiResponse<CompanyPolicyDto>>> Update(int id, [FromBody] SaveCompanyPolicyDto dto, CancellationToken cancellationToken) =>
        Ok(ApiResponse<CompanyPolicyDto>.SuccessResult(await _mediator.Send(new SavePolicyCommand(id, dto, UserId), cancellationToken), "Policy saved successfully"));

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(int id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeletePolicyCommand(id, UserId), cancellationToken);
        return Ok(ApiResponse<object>.SuccessResult(new { }, "Policy deleted successfully"));
    }
}
