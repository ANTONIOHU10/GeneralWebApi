using GeneralWebApi.Application.Features.Projects.Commands;
using GeneralWebApi.Application.Features.Projects.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Projects;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// Projects with a budget, and the part of each employee in them. Not for users: the costs show the salaries
/// </summary>
[ApiController]
[Route("api/v1/projects")]
[Authorize(Policy = "ManagerOrAdmin")]
public class ProjectsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ProjectsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet]
    public Task<ActionResult<ApiResponse<PagedResult<ProjectDto>>>> Search(
        CancellationToken cancellationToken, [FromQuery] string? searchTerm = null, [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10) =>
        SendAsync(new SearchProjectsQuery(searchTerm, pageNumber, pageSize), "Projects retrieved successfully", cancellationToken);

    [HttpGet("{id:int}")]
    public Task<ActionResult<ApiResponse<ProjectDetailDto>>> Get(int id, CancellationToken cancellationToken) =>
        SendAsync(new GetProjectQuery(id), "Project retrieved successfully", cancellationToken);

    [HttpPost]
    [Authorize(Policy = "AdminOnly")]
    public Task<ActionResult<ApiResponse<ProjectSavedDto>>> Create([FromBody] SaveProjectDto dto, CancellationToken cancellationToken) =>
        SendAsync(new SaveProjectCommand(null, dto), "Project created successfully", cancellationToken);

    [HttpPut("{id:int}")]
    [Authorize(Policy = "AdminOnly")]
    public Task<ActionResult<ApiResponse<ProjectSavedDto>>> Update(int id, [FromBody] SaveProjectDto dto, CancellationToken cancellationToken) =>
        SendAsync(new SaveProjectCommand(id, dto), "Project saved successfully", cancellationToken);

    [HttpDelete("{id:int}")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<ApiResponse<object>>> Delete(int id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteProjectCommand(id), cancellationToken);
        return Ok(ApiResponse<object>.SuccessResult(new { }, "Project deleted successfully"));
    }

    // With an address of their own, by which the audit log and the deletion of personal data find them

    [HttpPost("/api/v1/project-assignments")]
    public Task<ActionResult<ApiResponse<ProjectSavedDto>>> CreateAssignment([FromBody] SaveProjectAssignmentDto dto, CancellationToken cancellationToken) =>
        SendAsync(new SaveProjectAssignmentCommand(null, dto), "Employee assigned successfully", cancellationToken);

    [HttpPut("/api/v1/project-assignments/{id:int}")]
    public Task<ActionResult<ApiResponse<ProjectSavedDto>>> UpdateAssignment(int id, [FromBody] SaveProjectAssignmentDto dto, CancellationToken cancellationToken) =>
        SendAsync(new SaveProjectAssignmentCommand(id, dto), "Assignment saved successfully", cancellationToken);

    [HttpDelete("/api/v1/project-assignments/{id:int}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAssignment(int id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteProjectAssignmentCommand(id), cancellationToken);
        return Ok(ApiResponse<object>.SuccessResult(new { }, "Assignment deleted successfully"));
    }

    private async Task<ActionResult<ApiResponse<T>>> SendAsync<T>(IRequest<T> request, string message, CancellationToken cancellationToken) =>
        Ok(ApiResponse<T>.SuccessResult(await _mediator.Send(request, cancellationToken), message));
}
