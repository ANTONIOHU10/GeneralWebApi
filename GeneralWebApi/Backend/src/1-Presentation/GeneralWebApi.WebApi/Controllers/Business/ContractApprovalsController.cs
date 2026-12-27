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
    private readonly ILogger<ContractApprovalsController> _logger;

    public ContractApprovalsController(IContractApprovalService approvalService, IMediator mediator, IPersonalDataService personalData, ILogger<ContractApprovalsController> logger)
    {
        _approvalService = approvalService ?? throw new ArgumentNullException(nameof(approvalService));
        _mediator = mediator;
        _personalData = personalData;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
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
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
            }

            var result = await _approvalService.SubmitForApprovalAsync(contractId, userId, request.Comments, request.ApprovalSteps);
            return Ok(ApiResponse<ContractApprovalDto>.SuccessResult(result, "Contract submitted for approval successfully"));
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogWarning(ex, "Contract {ContractId} not found for approval submission", contractId);
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation for contract {ContractId} approval submission", contractId);
            return BadRequest(ApiResponse<object>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting contract {ContractId} for approval", contractId);
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while submitting the contract for approval"));
        }
    }

    [HttpPut("approvals/{approvalId}/approve")]
    public async Task<IActionResult> Approve(int approvalId, [FromBody] ApprovalActionRequest request)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
            }

            var result = await _approvalService.ApproveAsync(approvalId, userId, GetUserRoles(), request.Comments);
            return Ok(ApiResponse<bool>.SuccessResult(result, "Contract approved successfully"));
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogWarning(ex, "Approval {ApprovalId} not found for approval", approvalId);
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation for approval {ApprovalId}", approvalId);
            return BadRequest(ApiResponse<object>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error approving approval {ApprovalId}", approvalId);
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while approving the contract"));
        }
    }

    [HttpPut("approvals/{approvalId}/reject")]
    public async Task<IActionResult> Reject(int approvalId, [FromBody] RejectionActionRequest request)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
            }

            var result = await _approvalService.RejectAsync(approvalId, userId, GetUserRoles(), request.Reason);
            return Ok(ApiResponse<bool>.SuccessResult(result, "Contract rejected successfully"));
        }
        catch (KeyNotFoundException ex)
        {
            _logger.LogWarning(ex, "Approval {ApprovalId} not found for rejection", approvalId);
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation for approval {ApprovalId}", approvalId);
            return BadRequest(ApiResponse<object>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rejecting approval {ApprovalId}", approvalId);
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while rejecting the contract"));
        }
    }

    [HttpGet("approvals")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> GetApprovals([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10, [FromQuery] string? searchTerm = null, [FromQuery] string? status = null, [FromQuery] string? contractType = null)
    {
        try
        {
            var result = await _approvalService.GetApprovalsAsync(pageNumber, pageSize, searchTerm, status, contractType);
            return Ok(ApiResponse<PagedResult<ContractApprovalDto>>.SuccessResult(result, "Approvals retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving approvals");
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while retrieving approvals"));
        }
    }

    [HttpGet("approvals/status-counts")]
    [Authorize(Policy = "ManagerOrAdmin")]
    public async Task<IActionResult> GetApprovalStatusCounts([FromQuery] string? searchTerm = null, [FromQuery] string? contractType = null)
    {
        try
        {
            var result = await _approvalService.GetStatusCountsAsync(searchTerm, contractType);
            return Ok(ApiResponse<Dictionary<string, int>>.SuccessResult(result, "Approval counts retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error counting approvals");
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while counting approvals"));
        }
    }

    [HttpGet("approvals/pending")]
    public async Task<IActionResult> GetPendingApprovals([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));
            }

            var result = await _approvalService.GetPendingApprovalsAsync(userId, GetUserRoles(), pageNumber, pageSize);
            return Ok(ApiResponse<PagedResult<ContractApprovalDto>>.SuccessResult(result, "Pending approvals retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving pending approvals for user");
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while retrieving pending approvals"));
        }
    }

    [HttpGet("approvals/{approvalId}")]
    public async Task<IActionResult> GetApprovalById(int approvalId)
    {
        try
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving approval {ApprovalId}", approvalId);
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while retrieving approval"));
        }
    }

    [HttpGet("{contractId}/approval-history")]
    public async Task<IActionResult> GetApprovalHistory(int contractId)
    {
        try
        {
            if (!await CanSeeContractAsync(contractId))
            {
                return StatusCode(403, ApiResponse<object>.Forbidden("You can only view the approvals of your own contracts"));
            }
            var result = await _approvalService.GetApprovalHistoryAsync(contractId);
            return Ok(ApiResponse<List<ContractApprovalStepDto>>.SuccessResult(result, "Approval history retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving approval history for contract {ContractId}", contractId);
            return StatusCode(500, ApiResponse<object>.InternalServerError("An error occurred while retrieving approval history"));
        }
    }
}


