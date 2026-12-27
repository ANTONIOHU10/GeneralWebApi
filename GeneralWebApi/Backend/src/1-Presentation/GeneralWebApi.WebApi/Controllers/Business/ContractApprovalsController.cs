using System.Security.Claims;
using GeneralWebApi.Application.Features.Contracts.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Application.Services.Contracts.Approvals;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Contracts.Approvals;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.WebApi.Controllers.Business;

[ApiController]
[Route("api/v1/contracts")]
[Authorize(Policy = "AllRoles")]
public class ContractApprovalsController : ControllerBase
{
    private readonly IContractApprovalService _approvalService;
    private readonly IMediator _mediator;
    private readonly IPersonalDataService _personalData;

    public ContractApprovalsController(IContractApprovalService approvalService, IMediator mediator, IPersonalDataService personalData)
    {
        _approvalService = approvalService ?? throw new ArgumentNullException(nameof(approvalService));
        _mediator = mediator;
        _personalData = personalData;
    }

    private string[] GetUserRoles() =>
        User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray();

    /// <summary>
    /// An approval belongs to its contract: who may not see that one may not see the approval either
    /// </summary>
    private async Task<bool> CanSeeContractAsync(int contractId)
    {
        if (_personalData.CanSeeEverybody(User))
            return true; // Also approvals of deleted contracts
        try
        {
            var contract = await _mediator.Send(new GetContractByIdQuery { Id = contractId });
            return await _personalData.CanSeeContractAsync(User, contract.Id, contract.EmployeeId);
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    [HttpPost("{contractId}/submit-approval")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> SubmitForApproval(int contractId, [FromBody] SubmitApprovalRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
        }

        var result = await _approvalService.SubmitForApprovalAsync(contractId, userId, request.Comments, request.ApprovalSteps);
        return Ok(ApiResponse<ContractApprovalDto>.SuccessResult(result, "Contract submitted for approval successfully"));
    }

    [HttpPut("approvals/{approvalId}/approve")]
    public async Task<IActionResult> Approve(int approvalId, [FromBody] ApprovalActionRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
        }

        return await DecideAsync(() => _approvalService.ApproveAsync(approvalId, userId, GetUserRoles(), request.Comments), "Contract approved successfully");
    }

    [HttpPut("approvals/{approvalId}/reject")]
    public async Task<IActionResult> Reject(int approvalId, [FromBody] RejectionActionRequest request)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
        }

        return await DecideAsync(() => _approvalService.RejectAsync(approvalId, userId, GetUserRoles(), request.Reason), "Contract rejected successfully");
    }

    private async Task<IActionResult> DecideAsync(Func<Task<bool>> decide, string message)
    {
        try
        {
            return Ok(ApiResponse<bool>.SuccessResult(await decide(), message));
        }
        catch (UnauthorizedAccessException ex)
        {
            // The middleware answers 401, which means "log in again" to the frontend
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
    }

    [HttpGet("approvals")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> GetApprovals([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10, [FromQuery] string? searchTerm = null, [FromQuery] string? status = null, [FromQuery] string? contractType = null)
    {
        var result = await _approvalService.GetApprovalsAsync(pageNumber, pageSize, searchTerm, status, contractType);
        return Ok(ApiResponse<PagedResult<ContractApprovalDto>>.SuccessResult(result, "Approvals retrieved successfully"));
    }

    [HttpGet("approvals/status-counts")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> GetApprovalStatusCounts([FromQuery] string? searchTerm = null, [FromQuery] string? contractType = null)
    {
        var result = await _approvalService.GetStatusCountsAsync(searchTerm, contractType);
        return Ok(ApiResponse<Dictionary<string, int>>.SuccessResult(result, "Approval counts retrieved successfully"));
    }

    [HttpGet("approvals/pending")]
    public async Task<IActionResult> GetPendingApprovals([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
        }

        var result = await _approvalService.GetPendingApprovalsAsync(userId, GetUserRoles(), pageNumber, pageSize);
        return Ok(ApiResponse<PagedResult<ContractApprovalDto>>.SuccessResult(result, "Pending approvals retrieved successfully"));
    }

    [HttpGet("approvals/{approvalId}")]
    public async Task<IActionResult> GetApprovalById(int approvalId)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
        var result = await _approvalService.GetApprovalByIdAsync(approvalId, userId, GetUserRoles());
        if (result == null)
        {
            return NotFound(ApiResponse<object>.NotFound($"Approval with ID {approvalId} not found"));
        }
        if (!await CanSeeContractAsync(result.ContractId))
        {
            return StatusCode(403, ApiResponse<object>.Forbidden("You can only view the approvals of your own contracts"));
        }
        return Ok(ApiResponse<ContractApprovalDto>.SuccessResult(result, "Approval retrieved successfully"));
    }

    [HttpGet("{contractId}/approval-history")]
    public async Task<IActionResult> GetApprovalHistory(int contractId)
    {
        if (!await CanSeeContractAsync(contractId))
        {
            return StatusCode(403, ApiResponse<object>.Forbidden("You can only view the approvals of your own contracts"));
        }
        var result = await _approvalService.GetApprovalHistoryAsync(contractId);
        return Ok(ApiResponse<List<ContractApprovalStepDto>>.SuccessResult(result, "Approval history retrieved successfully"));
    }
}


