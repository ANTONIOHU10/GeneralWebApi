using System.Security.Claims;
using GeneralWebApi.Application.Features.Employees.Commands;
using GeneralWebApi.Application.Features.Employees.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Controllers.Base;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Employee;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.Controllers.Business;

/// <summary>
/// Controller for managing employee data
/// Requires appropriate authorization for different operations
/// </summary>
[Authorize] // Require authentication for all endpoints
public class EmployeesController : BaseController
{
    private readonly IMediator _mediator;
    private readonly IPersonalDataService _personalData;

    public EmployeesController(IMediator mediator, IPersonalDataService personalData)
    {
        _mediator = mediator;
        _personalData = personalData;
    }

    /// <summary>
    /// Get paginated list of employees
    /// </summary>
    /// <param name="searchDto">Search criteria</param>
    /// <returns>Paginated employee list with complete employee data</returns>
    [HttpGet]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view employees
    public async Task<ActionResult<ApiResponse<PagedResult<EmployeeDto>>>> GetEmployees([FromQuery] EmployeeSearchDto searchDto)
    {
        return await ValidateAndExecuteAsync(searchDto, async (validatedDto) =>
        {
            var query = new GetEmployeesQuery { EmployeeSearchDto = validatedDto };
            var result = await _mediator.Send(query);
            await _personalData.HideAsync(User, result.Items);
            return Ok(ApiResponse<PagedResult<EmployeeDto>>.SuccessResult(result, "Employees retrieved successfully"));
        });
    }

    /// <summary>
    /// Search employees with advanced filters
    /// </summary>
    /// <param name="searchDto">Search criteria including department, position, status, dates, and individual field filters</param>
    /// <returns>Paged list of employees matching the search criteria with complete employee data</returns>
    [HttpGet("search")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can search employees
    public async Task<ActionResult<ApiResponse<PagedResult<EmployeeDto>>>> SearchEmployees([FromQuery] EmployeeSearchDto searchDto)
    {
        return await ValidateAndExecuteAsync(searchDto, async (validatedDto) =>
        {
            var query = new SearchEmployeesQuery { EmployeeSearchDto = validatedDto };
            var result = await _mediator.Send(query);
            await _personalData.HideAsync(User, result.Items);
            return Ok(ApiResponse<PagedResult<EmployeeDto>>.SuccessResult(result, "Employees retrieved successfully"));
        });
    }

    /// <summary>
    /// Get figures about all employees
    /// </summary>
    /// <returns>Counts by group, with salaries, places and contracts only for managers and admins</returns>
    [HttpGet("statistics")]
    [Authorize(Policy = "AllRoles")]
    public async Task<ActionResult<ApiResponse<EmployeeStatisticsDto>>> GetStatistics(CancellationToken cancellationToken)
    {
        var query = new GetEmployeeStatisticsQuery { IncludePersonal = _personalData.CanSeeEverybody(User) };
        var result = await _mediator.Send(query, cancellationToken);
        return Ok(ApiResponse<EmployeeStatisticsDto>.SuccessResult(result, "Employee statistics retrieved successfully"));
    }

    /// <summary>
    /// Get employee by ID
    /// </summary>
    /// <param name="id">Employee ID</param>
    /// <returns>Employee details</returns>
    [HttpGet("{id:int}")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view employee details
    public async Task<ActionResult<ApiResponse<EmployeeDto>>> GetEmployee(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var query = new GetEmployeeByIdQuery { Id = validatedId };
            var result = await _mediator.Send(query);
            await _personalData.HideAsync(User, [result]);
            return Ok(ApiResponse<EmployeeDto>.SuccessResult(result, "Employee retrieved successfully"));
        });
    }

    /// <summary>
    /// Get the jobs, salaries and statuses of an employee over time
    /// </summary>
    /// <param name="id">Employee ID</param>
    /// <returns>The changes, oldest first. Each is valid until the next one</returns>
    [HttpGet("{id:int}/history")]
    [Authorize(Policy = "AllRoles")] // Users only see their own
    public async Task<ActionResult<ApiResponse<List<EmploymentChangeDto>>>> GetEmploymentHistory(int id, CancellationToken cancellationToken)
    {
        if (!_personalData.CanSeeEverybody(User) && await _personalData.GetOwnEmployeeIdAsync(User, cancellationToken) != id)
            return StatusCode(403, ApiResponse<List<EmploymentChangeDto>>.Forbidden("You can only view your own history"));

        var result = await _mediator.Send(new GetEmploymentHistoryQuery { EmployeeId = id }, cancellationToken);
        return Ok(ApiResponse<List<EmploymentChangeDto>>.SuccessResult(result, "Employment history retrieved successfully"));
    }

    /// <summary>
    /// Download everything stored about an employee (GDPR art. 15 and 20)
    /// </summary>
    /// <param name="id">Employee ID</param>
    /// <returns>A ZIP with the data as JSON, the contract files and the photo</returns>
    [HttpGet("{id:int}/personal-data")]
    [Authorize(Policy = "AllRoles")] // Admins, and everybody for themselves. Not managers: it has identity documents and the account
    [Produces("application/zip", "application/json")]
    public async Task<IActionResult> ExportPersonalData(int id, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin") && await _personalData.GetOwnEmployeeIdAsync(User, cancellationToken) != id)
            return StatusCode(403, ApiResponse<object>.Forbidden("You can only export your own data"));

        var archive = await _mediator.Send(new ExportPersonalDataCommand
        {
            EmployeeId = id,
            UserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty,
            UserName = User.Identity?.Name ?? string.Empty,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
            RequestPath = Request.Path
        }, cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return File(archive, "application/zip", $"personal-data-{id}.zip");
    }

    /// <summary>
    /// Create new employee
    /// </summary>
    /// <param name="createDto">Employee creation data</param>
    /// <returns>Created employee</returns>
    [HttpPost]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can create employees
    public async Task<ActionResult<ApiResponse<EmployeeDto>>> CreateEmployee([FromBody] CreateEmployeeDto createDto)
    {
        return await ValidateAndExecuteAsync(createDto, async (validatedDto) =>
        {
            var command = new CreateEmployeeCommand { CreateEmployeeDto = validatedDto };
            var result = await _mediator.Send(command);
            return CreatedAtAction(nameof(GetEmployee), new { id = result.Id },
                ApiResponse<EmployeeDto>.SuccessResult(result, "Employee created successfully"));
        });
    }

    /// <summary>
    /// Update employee information
    /// </summary>
    /// <param name="updateDto">Employee update data</param>
    /// <returns>Updated employee</returns>
    [HttpPut("{id:int}")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can update employees
    public async Task<ActionResult<ApiResponse<EmployeeDto>>> UpdateEmployee([FromBody] UpdateEmployeeDto updateDto)
    {
        return await ValidateAndExecuteAsync(updateDto, async (validatedDto) =>
        {
            var command = new UpdateEmployeeCommand { UpdateEmployeeDto = validatedDto };
            var result = await _mediator.Send(command);
            return Ok(ApiResponse<EmployeeDto>.SuccessResult(result, "Employee updated successfully"));
        });
    }

    /// <summary>
    /// Delete employee
    /// </summary>
    /// <param name="id">Employee ID</param>
    /// <returns>Deleted employee</returns>
    [HttpDelete("{id:int}")]
    [Authorize(Policy = "AdminOnly")] // Only admins can delete employees
    public async Task<ActionResult<ApiResponse<EmployeeDto>>> DeleteEmployee(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var command = new DeleteEmployeeCommand { Id = validatedId };
            var result = await _mediator.Send(command);
            return Ok(ApiResponse<EmployeeDto>.SuccessResult(result, "Employee deleted successfully"));
        });
    }

    /// <summary>
    /// Get the managers, colleagues and direct reports of an employee
    /// </summary>
    /// <param name="id">Employee ID</param>
    /// <returns>The employee with the people around</returns>
    [HttpGet("{id:int}/hierarchy")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view employee hierarchy
    public async Task<ActionResult<ApiResponse<EmployeeHierarchyDto>>> GetEmployeeHierarchy(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var query = new GetEmployeeHierarchyQuery { EmployeeId = validatedId };
            var result = await _mediator.Send(query);
            
            if (result == null)
            {
                return NotFound(ApiResponse<EmployeeHierarchyDto>.ErrorResult(
                    "Employee not found",
                    404,
                    $"Employee with ID {validatedId} not found"));
            }
            
            return Ok(ApiResponse<EmployeeHierarchyDto>.SuccessResult(result, "Employee hierarchy retrieved successfully"));
        });
    }

    /// <summary>
    /// Get list of managers (employees with IsManager = true)
    /// </summary>
    /// <param name="searchTerm">Optional search term to filter managers by name</param>
    /// <param name="excludeEmployeeId">Optional employee ID to exclude from results (e.g., current employee being edited)</param>
    /// <returns>List of managers (lightweight lookup DTO)</returns>
    [HttpGet("managers")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view managers
    public async Task<ActionResult<ApiResponse<List<ManagerLookupDto>>>> GetManagers([FromQuery] string? searchTerm = null, [FromQuery] int? excludeEmployeeId = null)
    {
        return await ValidateAndExecuteAsync((searchTerm, excludeEmployeeId), async (validatedParams) =>
        {
            var query = new GetManagersLookupQuery
            {
                SearchTerm = validatedParams.searchTerm,
                ExcludeEmployeeId = validatedParams.excludeEmployeeId,
                MaxResults = 100
            };
            var managers = await _mediator.Send(query);
            
            return Ok(ApiResponse<List<ManagerLookupDto>>.SuccessResult(managers, "Managers retrieved successfully"));
        });
    }

}