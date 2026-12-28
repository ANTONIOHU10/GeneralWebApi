using GeneralWebApi.Application.Features.Contracts.Commands;
using GeneralWebApi.Application.Features.Contracts.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Controllers.Base;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Contract;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.Controllers.Business;

/// <summary>
/// Controller for managing contract data
/// Requires appropriate authorization for different operations
/// </summary>
[Authorize] // Require authentication for all endpoints
public class ContractsController : BaseController
{
    private readonly IMediator _mediator;
    private readonly IPersonalDataService _personalData;

    public ContractsController(IMediator mediator, IPersonalDataService personalData)
    {
        _mediator = mediator;
        _personalData = personalData;
    }

    private bool IsAdmin => User.IsInRole(nameof(Role.Admin));

    /// <summary>
    /// Get paginated list of contracts
    /// </summary>
    /// <param name="searchDto">Search criteria</param>
    /// <returns>Paginated contract list</returns>
    [HttpGet]
    [Authorize(Policy = "AllRoles")] // Employees get their own contracts
    public async Task<ActionResult<ApiResponse<PagedResult<ContractListDto>>>> GetContracts([FromQuery] ContractSearchDto searchDto)
    {
        return await ValidateAndExecuteAsync(searchDto, async (validatedDto) =>
        {
            if (!_personalData.CanSeeEverybody(User))
            {
                validatedDto.EmployeeId = await _personalData.GetOwnEmployeeIdAsync(User);
                if (validatedDto.EmployeeId == null)
                    return Ok(ApiResponse<PagedResult<ContractListDto>>.SuccessResult(
                        new PagedResult<ContractListDto>([], 0, validatedDto.PageNumber, validatedDto.PageSize), "Contracts retrieved successfully"));
            }

            var query = new GetContractsQuery { ContractSearchDto = validatedDto };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<PagedResult<ContractListDto>>.SuccessResult(result, "Contracts retrieved successfully"));
        });
    }

    /// <summary>
    /// Get contract by ID
    /// </summary>
    /// <param name="id">Contract ID</param>
    /// <returns>Contract details</returns>
    [HttpGet("{id}")]
    [Authorize(Policy = "AllRoles")] // Employees can view their own contracts and those they approve
    public async Task<ActionResult<ApiResponse<ContractDto>>> GetContract(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var query = new GetContractByIdQuery { Id = validatedId };
            var result = await _mediator.Send(query);
            if (!await _personalData.CanSeeContractAsync(User, result.Id, result.EmployeeId))
                return StatusCode(403, ApiResponse<ContractDto>.Forbidden("You can only view your own contracts"));
            return Ok(ApiResponse<ContractDto>.SuccessResult(result, "Contract retrieved successfully"));
        });
    }

    /// <summary>
    /// Create new contract
    /// </summary>
    /// <param name="createDto">Contract creation data</param>
    /// <returns>Created contract</returns>
    [HttpPost]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can create contracts
    public async Task<ActionResult<ApiResponse<ContractDto>>> CreateContract([FromBody] CreateContractDto createDto)
    {
        return await ValidateAndExecuteAsync(createDto, async (validatedDto) =>
        {
            var command = new CreateContractCommand { CreateContractDto = validatedDto };
            var result = await _mediator.Send(command);
            return CreatedAtAction(nameof(GetContract), new { id = result.Id },
                ApiResponse<ContractDto>.SuccessResult(result, "Contract created successfully"));
        });
    }

    /// <summary>
    /// Update contract information
    /// </summary>
    /// <param name="updateDto">Contract update data</param>
    /// <returns>Updated contract</returns>
    [HttpPut("{id}")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can update contracts
    public async Task<ActionResult<ApiResponse<ContractDto>>> UpdateContract([FromBody] UpdateContractDto updateDto)
    {
        return await ValidateAndExecuteAsync(updateDto, async (validatedDto) =>
        {
            var command = new UpdateContractCommand { UpdateContractDto = validatedDto, IsAdmin = IsAdmin };
            var result = await _mediator.Send(command);
            return Ok(ApiResponse<ContractDto>.SuccessResult(result, "Contract updated successfully"));
        });
    }

    /// <summary>
    /// Delete contract
    /// </summary>
    /// <param name="id">Contract ID</param>
    /// <returns>Deleted contract</returns>
    [HttpDelete("{id}")]
    [Authorize(Policy = "AdminOnly")] // Only admins can delete contracts
    public async Task<ActionResult<ApiResponse<ContractDto>>> DeleteContract(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var command = new DeleteContractCommand { Id = validatedId };
            var result = await _mediator.Send(command);
            return Ok(ApiResponse<ContractDto>.SuccessResult(result, "Contract deleted successfully"));
        });
    }

    /// <summary>
    /// Get contracts by employee
    /// </summary>
    /// <param name="employeeId">Employee ID</param>
    /// <returns>List of employee contracts</returns>
    [HttpGet("employee/{employeeId}")]
    [Authorize(Policy = "AllRoles")] // Employees can view their own contracts
    public async Task<ActionResult<ApiResponse<List<ContractDto>>>> GetContractsByEmployee(int employeeId)
    {
        return await ValidateAndExecuteAsync(employeeId, async (validatedId) =>
        {
            if (!_personalData.CanSeeEverybody(User) && await _personalData.GetOwnEmployeeIdAsync(User) != validatedId)
                return StatusCode(403, ApiResponse<List<ContractDto>>.Forbidden("You can only view your own contracts"));

            var query = new GetContractsByEmployeeQuery { EmployeeId = validatedId };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<List<ContractDto>>.SuccessResult(result, "Employee contracts retrieved successfully"));
        });
    }

    /// <summary>
    /// Get expiring contracts
    /// </summary>
    /// <param name="daysFromNow">Number of days from now to check for expiring contracts (default: 30)</param>
    /// <returns>List of expiring contracts</returns>
    [HttpGet("expiring")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can view expiring contracts
    public async Task<ActionResult<ApiResponse<List<ContractDto>>>> GetExpiringContracts([FromQuery] int daysFromNow = 30)
    {
        return await ValidateAndExecuteAsync(daysFromNow, async (validatedDays) =>
        {
            var query = new GetExpiringContractsQuery { DaysFromNow = validatedDays };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<List<ContractDto>>.SuccessResult(result, "Expiring contracts retrieved successfully"));
        });
    }

    /// <summary>
    /// Get expired contracts, by default first the ones that ended first
    /// </summary>
    /// <param name="pageNumber">Page, from 1</param>
    /// <param name="pageSize">Contracts per page, at most 100</param>
    /// <param name="sortBy">EndDate (default), EmployeeName, ContractType, StartDate, Status, Salary or CreatedAt</param>
    /// <param name="sortDescending">The other way round</param>
    /// <returns>Page of expired contracts</returns>
    [HttpGet("expired")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can view expired contracts
    public async Task<ActionResult<ApiResponse<PagedResult<ContractDto>>>> GetExpiredContracts(
        [FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10, [FromQuery] string? sortBy = null, [FromQuery] bool sortDescending = false)
    {
        return await ValidateAndExecuteAsync(new object(), async (_) =>
        {
            var query = new GetExpiredContractsQuery { PageNumber = pageNumber, PageSize = pageSize, SortBy = sortBy, SortDescending = sortDescending };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<PagedResult<ContractDto>>.SuccessResult(result, "Expired contracts retrieved successfully"));
        });
    }

    /// <summary>
    /// Get contracts by status
    /// </summary>
    /// <param name="status">Contract status</param>
    /// <returns>List of contracts by status</returns>
    [HttpGet("status/{status}")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can view the contracts of everybody
    public async Task<ActionResult<ApiResponse<List<ContractDto>>>> GetContractsByStatus(string status)
    {
        return await ValidateAndExecuteAsync(status, async validatedStatus =>
        {
            var query = new GetContractsByStatusQuery { Status = validatedStatus };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<List<ContractDto>>.SuccessResult(result, "Contracts by status retrieved successfully"));
        });
    }

    /// <summary>
    /// Renew contract by extending its end date and updating reminder
    /// </summary>
    /// <param name="id">Contract ID</param>
    /// <returns>Renewed contract</returns>
    [HttpPost("{id}/renew")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can renew contracts
    public async Task<ActionResult<ApiResponse<ContractDto>>> RenewContract(int id)
    {
        return await ValidateAndExecuteAsync(id, async validatedId =>
        {
            var command = new RenewContractCommand { Id = validatedId };
            var result = await _mediator.Send(command);
            return Ok(ApiResponse<ContractDto>.SuccessResult(result, "Contract renewed successfully"));
        });
    }

    /// <summary>
    /// Check terms against the limits of the law before they are saved
    /// </summary>
    [HttpGet("term-issues")]
    [Authorize(Policy = "ManagerOrAdmin")] // Who can write contracts
    public async Task<ActionResult<ApiResponse<List<ContractTermIssue>>>> CheckTerms([FromQuery] ContractTermsDto terms)
    {
        var issues = await _mediator.Send(new GetContractTermIssuesQuery { Terms = terms });
        return Ok(ApiResponse<List<ContractTermIssue>>.SuccessResult(issues, "Terms checked successfully"));
    }

    /// <summary>
    /// Check a saved contract against the limits of the law
    /// </summary>
    /// <param name="id">Contract ID</param>
    /// <param name="renewed">Check it as it would be after its renewal</param>
    [HttpGet("{id}/term-issues")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<ActionResult<ApiResponse<List<ContractTermIssue>>>> CheckContract(int id, [FromQuery] bool renewed = false)
    {
        var issues = await _mediator.Send(new GetContractTermIssuesQuery { ContractId = id, Renewed = renewed });
        return Ok(ApiResponse<List<ContractTermIssue>>.SuccessResult(issues, "Contract checked successfully"));
    }

    /// <summary>
    /// Get the PDF files of a contract
    /// </summary>
    [HttpGet("{id}/files")]
    [Authorize(Policy = "AllRoles")] // Who can view the contract
    public async Task<ActionResult<ApiResponse<List<ContractFileDto>>>> GetFiles(int id)
    {
        if (!await CanSeeAsync(id))
            return StatusCode(403, ApiResponse<List<ContractFileDto>>.Forbidden("You can only view your own contracts"));

        var files = await _mediator.Send(new GetContractFilesQuery { ContractId = id });
        return Ok(ApiResponse<List<ContractFileDto>>.SuccessResult(files, "Contract files retrieved successfully"));
    }

    /// <summary>
    /// Download a PDF file of a contract
    /// </summary>
    [HttpGet("{id}/files/{fileId}")]
    [Authorize(Policy = "AllRoles")] // Who can view the contract
    [Produces("application/pdf", "application/json")]
    public async Task<IActionResult> DownloadFile(int id, int fileId)
    {
        if (!await CanSeeAsync(id))
            return StatusCode(403, ApiResponse<object>.Forbidden("You can only view your own contracts"));

        var file = await _mediator.Send(new GetContractFileContentQuery { ContractId = id, Id = fileId });
        return File(file.Content, "application/pdf", file.FileName);
    }

    /// <summary>
    /// Add a PDF file to a contract
    /// </summary>
    [HttpPost("{id}/files")]
    [Authorize(Policy = "ManagerOrAdmin")] // Who can update the contract
    [RequestSizeLimit(ContractFileService.MaxSize + 64 * 1024)] // The file and the rest of the form
    public async Task<ActionResult<ApiResponse<ContractFileDto>>> AddFile(int id, IFormFile file)
    {
        await using var content = file.OpenReadStream();
        var result = await _mediator.Send(new AddContractFileCommand { ContractId = id, FileName = file.FileName, Content = content });
        return Ok(ApiResponse<ContractFileDto>.SuccessResult(result, "File added successfully"));
    }

    /// <summary>
    /// Delete a file of a contract
    /// </summary>
    [HttpDelete("{id}/files/{fileId}")]
    [Authorize(Policy = "AdminOnly")] // Who can delete the contract
    public async Task<ActionResult<ApiResponse<object>>> DeleteFile(int id, int fileId)
    {
        await _mediator.Send(new DeleteContractFileCommand { ContractId = id, Id = fileId });
        return Ok(ApiResponse<object>.SuccessResult(new { fileId }, "File deleted successfully"));
    }

    private async Task<bool> CanSeeAsync(int contractId)
    {
        var contract = await _mediator.Send(new GetContractByIdQuery { Id = contractId });
        return await _personalData.CanSeeContractAsync(User, contract.Id, contract.EmployeeId);
    }
}
