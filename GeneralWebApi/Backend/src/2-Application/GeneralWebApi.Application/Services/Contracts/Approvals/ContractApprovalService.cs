using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Contracts.Approvals;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using GeneralWebApi.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services.Contracts.Approvals;

public class ContractApprovalService : IContractApprovalService
{
    private readonly IContractRepository _contractRepository;
    private readonly IContractApprovalRepository _approvalRepository;
    private readonly IUserRepository _userRepository;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ContractApprovalService> _logger;

    public ContractApprovalService(
        IContractRepository contractRepository,
        IContractApprovalRepository approvalRepository,
        IUserRepository userRepository,
        INotificationService notificationService,
        ILogger<ContractApprovalService> logger)
    {
        _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        _approvalRepository = approvalRepository ?? throw new ArgumentNullException(nameof(approvalRepository));
        _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ContractApprovalDto> SubmitForApprovalAsync(int contractId, string requestedBy, string? comments, List<ApprovalStepRequest>? customSteps = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Submitting contract {ContractId} for approval by {RequestedBy}", contractId, requestedBy);

        var contract = await _contractRepository.GetByIdAsync(contractId, cancellationToken);
        if (contract == null)
        {
            _logger.LogWarning("Contract with ID {ContractId} not found", contractId);
            throw new KeyNotFoundException($"Contract with ID {contractId} not found");
        }

        var existing = await _approvalRepository.GetPendingByContractIdAsync(contractId, cancellationToken);
        if (existing != null)
        {
            _logger.LogWarning("Contract {ContractId} already has pending approval", contractId);
            throw new InvalidOperationException("Contract already has pending approval");
        }

        var approval = new ContractApproval
        {
            ContractId = contractId,
            Status = "Pending",
            Comments = comments,
            RequestedBy = requestedBy,
            RequestedAt = DateTime.UtcNow,
            CurrentApprovalLevel = 1
        };

        // Use custom steps if provided, otherwise use default two-level workflow
        if (customSteps != null && customSteps.Any())
        {
            approval.MaxApprovalLevel = customSteps.Count;
            foreach (var step in customSteps.OrderBy(s => s.StepOrder))
            {
                approval.ApprovalSteps.Add(new ContractApprovalStep
                {
                    StepOrder = step.StepOrder,
                    StepName = step.StepName,
                    ApproverRole = step.ApproverRole ?? string.Empty,
                    ApproverUserId = step.ApproverUserId,
                    ApproverUserName = step.ApproverUserName,
                    Status = "Pending"
                });
            }
        }
        else
        {
            // Default two-level workflow
            approval.MaxApprovalLevel = 2;
            approval.ApprovalSteps.Add(new ContractApprovalStep
            {
                StepOrder = 1,
                StepName = "Department Manager Approval",
                ApproverRole = nameof(Role.Manager),
                Status = "Pending"
            });

            approval.ApprovalSteps.Add(new ContractApprovalStep
            {
                StepOrder = 2,
                StepName = "HR Approval",
                ApproverRole = nameof(Role.Admin),
                Status = "Pending"
            });
        }

        // Update contract status to Pending when submitted for approval
        contract.Status = "Pending";
        var saved = await SaveAsync(approval, contract, cancellationToken);

        _logger.LogInformation("Successfully submitted contract {ContractId} for approval with approval ID {ApprovalId}", contractId, saved.Id);

        // Reload with Contract and Employee to get EmployeeId
        var savedWithContract = await _approvalRepository.GetByIdWithStepsAsync(saved.Id, cancellationToken);

        // Reload contract with Employee navigation property for notification
        var contractWithEmployee = await _contractRepository.GetByIdAsync(contractId, cancellationToken);

        // Create notifications for approvers
        await CreateNotificationsForApproversAsync(savedWithContract, contractWithEmployee, cancellationToken);

        return MapToDto(savedWithContract);
    }

    public async Task<bool> ApproveAsync(int approvalId, string approverId, IReadOnlyCollection<string> approverRoles, string? comments, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Approving approval {ApprovalId} by {ApproverId}", approvalId, approverId);

        var approval = await _approvalRepository.GetByIdWithStepsAsync(approvalId, cancellationToken);
        if (approval == null)
        {
            _logger.LogWarning("Approval with ID {ApprovalId} not found", approvalId);
            throw new KeyNotFoundException($"Approval with ID {approvalId} not found");
        }

        var current = approval.ApprovalSteps.FirstOrDefault(s => s.StepOrder == approval.CurrentApprovalLevel && s.Status == "Pending");
        if (approval.Status != "Pending" || current == null)
        {
            _logger.LogWarning("No pending step found for approval {ApprovalId}", approvalId);
            throw new InvalidOperationException("No pending step found for approval");
        }

        EnsureCanProcessStep(approval, current, approverId, approverRoles);

        if (IsOwnRequest(approval, approverId, approverRoles))
        {
            _logger.LogWarning("User {ApproverId} tried to approve their own request {ApprovalId}", approverId, approvalId);
            throw new UnauthorizedAccessException("You cannot approve your own request");
        }

        current.Status = "Approved";
        current.Comments = comments;
        current.ProcessedAt = DateTime.UtcNow;
        current.ProcessedBy = approverId;

        var contract = await _contractRepository.GetByIdAsync(approval.ContractId, cancellationToken);
        var completed = approval.CurrentApprovalLevel >= approval.MaxApprovalLevel;
        if (completed)
        {
            approval.Status = "Approved";
            approval.ApprovedBy = approverId;
            approval.ApprovedAt = DateTime.UtcNow;
            contract.Status = "Active";
        }
        else
        {
            approval.CurrentApprovalLevel++;
        }

        // Notifications save too, so they come after: nobody is told about a decision that was not saved
        await SaveAsync(approval, contract, cancellationToken);

        if (completed)
        {
            _logger.LogInformation("Approval {ApprovalId} completed, contract {ContractId} is now Active", approvalId, contract.Id);

            // Create notification for requester that approval is completed
            await CreateApprovalCompletedNotificationAsync(approval, contract, cancellationToken);
        }
        else
        {
            _logger.LogInformation("Approval {ApprovalId} moved to level {Level}", approvalId, approval.CurrentApprovalLevel);

            // Create notification for next level approver
            await CreateNotificationForNextApproverAsync(approval, contract, cancellationToken);
        }

        return true;
    }

    public async Task<bool> RejectAsync(int approvalId, string approverId, IReadOnlyCollection<string> approverRoles, string reason, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Rejecting approval {ApprovalId} by {ApproverId}", approvalId, approverId);

        var approval = await _approvalRepository.GetByIdWithStepsAsync(approvalId, cancellationToken);
        if (approval == null)
        {
            _logger.LogWarning("Approval with ID {ApprovalId} not found", approvalId);
            throw new KeyNotFoundException($"Approval with ID {approvalId} not found");
        }

        var current = approval.ApprovalSteps.FirstOrDefault(s => s.StepOrder == approval.CurrentApprovalLevel && s.Status == "Pending");
        if (approval.Status != "Pending" || current == null)
        {
            _logger.LogWarning("No pending step found for approval {ApprovalId}", approvalId);
            throw new InvalidOperationException("No pending step found for approval");
        }

        EnsureCanProcessStep(approval, current, approverId, approverRoles);

        approval.Status = "Rejected";
        approval.RejectedBy = approverId;
        approval.RejectedAt = DateTime.UtcNow;
        approval.RejectionReason = reason;

        current.Status = "Rejected";
        current.Comments = reason;
        current.ProcessedAt = DateTime.UtcNow;
        current.ProcessedBy = approverId;

        // Update contract status to Pending when approval is rejected
        var contract = await _contractRepository.GetByIdAsync(approval.ContractId, cancellationToken);
        contract.Status = "Pending";
        await SaveAsync(approval, contract, cancellationToken);
        _logger.LogInformation("Approval {ApprovalId} rejected", approvalId);
        
        // Create notification for requester that approval is rejected
        await CreateApprovalRejectedNotificationAsync(approval, contract, cancellationToken);
        
        return true;
    }
    
    /// <summary>
    /// Save the approval and its contract together
    /// </summary>
    private async Task<ContractApproval> SaveAsync(ContractApproval approval, Domain.Entities.Documents.Contract contract, CancellationToken cancellationToken)
    {
        try
        {
            return await _approvalRepository.SaveWithContractAsync(approval, contract, cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Someone else saved the approval or the contract after it was read here: nothing of this change is saved
            throw new InvalidOperationException("The contract or its approval was changed by someone else. Please refresh the page", ex);
        }
    }

    /// <summary>
    /// A step assigned to a user can only be processed by that user. Otherwise the caller needs
    /// the step's role; admins can process any step that is not assigned to a specific user.
    /// </summary>
    private static bool CanProcessStep(ContractApprovalStep step, string userId, IReadOnlyCollection<string> roles) =>
        !string.IsNullOrEmpty(step.ApproverUserId)
            ? step.ApproverUserId == userId
            : roles.Contains(nameof(Role.Admin)) ||
              (!string.IsNullOrEmpty(step.ApproverRole) && roles.Contains(step.ApproverRole));

    /// <summary>
    /// Requesters choose the approvers, so they must not be able to approve their own request
    /// </summary>
    private static bool IsOwnRequest(ContractApproval approval, string userId, IReadOnlyCollection<string> roles) =>
        approval.RequestedBy == userId && !roles.Contains(nameof(Role.Admin));

    private void EnsureCanProcessStep(ContractApproval approval, ContractApprovalStep step, string userId, IReadOnlyCollection<string> roles)
    {
        if (CanProcessStep(step, userId, roles))
        {
            return;
        }

        _logger.LogWarning("User {UserId} is not authorized to process step {StepOrder} of approval {ApprovalId}",
            userId, step.StepOrder, approval.Id);
        throw new UnauthorizedAccessException("You are not authorized to process this approval step");
    }

    /// <summary>
    /// Create notifications for all approvers in the first step
    /// </summary>
    private async System.Threading.Tasks.Task CreateNotificationsForApproversAsync(
        ContractApproval approval,
        Domain.Entities.Documents.Contract? contract,
        CancellationToken cancellationToken)
    {
        if (approval == null || contract == null)
        {
            return;
        }

        // Get employee name for notification
        var employeeName = GetEmployeeName(contract);
        
        // Get first step approvers
        var firstStep = approval.ApprovalSteps
            .Where(s => s.StepOrder == approval.CurrentApprovalLevel && s.Status == "Pending")
            .FirstOrDefault();

        if (firstStep == null)
        {
            _logger.LogWarning("No pending step found for approval {ApprovalId} to create notifications", approval.Id);
            return;
        }

        // If ApproverUserId is specified, create notification for that user
        if (!string.IsNullOrEmpty(firstStep.ApproverUserId))
        {
            var priority = CalculatePriority(firstStep.DueDate);
            
            try
            {
                await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    UserId = firstStep.ApproverUserId,
                    Type = "approval",
                    Priority = priority,
                    Title = $"Contract Approval Required: {employeeName}",
                    Message = $"You have a pending contract approval for {employeeName}. Current step: {approval.CurrentApprovalLevel}/{approval.MaxApprovalLevel}",
                    Icon = "check_circle",
                    ActionUrl = $"/contract-approvals/{approval.Id}",
                    ActionLabel = "Review Approval",
                    SourceType = "ContractApproval",
                    SourceId = approval.Id.ToString(),
                    Metadata = new Dictionary<string, object>
                    {
                        { "contractId", approval.ContractId },
                        { "employeeName", employeeName },
                        { "currentStep", approval.CurrentApprovalLevel },
                        { "totalSteps", approval.MaxApprovalLevel },
                        { "stepName", firstStep.StepName }
                    },
                    ExpiresAt = firstStep.DueDate
                }, cancellationToken);
                
                _logger.LogInformation("Created notification for approver {ApproverId} for approval {ApprovalId}", 
                    firstStep.ApproverUserId, approval.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to create notification for approver {ApproverId} for approval {ApprovalId}", 
                    firstStep.ApproverUserId, approval.Id);
            }
        }
        else
        {
            _logger.LogWarning("No ApproverUserId specified for step {StepOrder} of approval {ApprovalId}", 
                firstStep.StepOrder, approval.Id);
        }
    }
    
    /// <summary>
    /// Create notification for next level approver
    /// </summary>
    private async System.Threading.Tasks.Task CreateNotificationForNextApproverAsync(
        ContractApproval approval,
        Domain.Entities.Documents.Contract? contract,
        CancellationToken cancellationToken)
    {
        if (approval == null || contract == null)
        {
            return;
        }

        var nextStep = approval.ApprovalSteps
            .FirstOrDefault(s => s.StepOrder == approval.CurrentApprovalLevel && s.Status == "Pending");

        if (nextStep == null || string.IsNullOrEmpty(nextStep.ApproverUserId))
        {
            _logger.LogWarning("No next step approver found for approval {ApprovalId}", approval.Id);
            return;
        }

        var employeeName = GetEmployeeName(contract);
        var priority = CalculatePriority(nextStep.DueDate);

        try
        {
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = nextStep.ApproverUserId,
                Type = "approval",
                Priority = priority,
                Title = $"Contract Approval Required: {employeeName}",
                Message = $"Contract approval moved to your level. Step: {nextStep.StepOrder}/{approval.MaxApprovalLevel}",
                Icon = "check_circle",
                ActionUrl = $"/contract-approvals/{approval.Id}",
                ActionLabel = "Review Approval",
                SourceType = "ContractApproval",
                SourceId = approval.Id.ToString(),
                Metadata = new Dictionary<string, object>
                {
                    { "contractId", approval.ContractId },
                    { "employeeName", employeeName },
                    { "currentStep", nextStep.StepOrder },
                    { "totalSteps", approval.MaxApprovalLevel },
                    { "stepName", nextStep.StepName }
                },
                ExpiresAt = nextStep.DueDate
            }, cancellationToken);
            
            _logger.LogInformation("Created notification for next approver {ApproverId} for approval {ApprovalId}", 
                nextStep.ApproverUserId, approval.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create notification for next approver {ApproverId} for approval {ApprovalId}", 
                nextStep.ApproverUserId, approval.Id);
        }
    }
    
    /// <summary>
    /// Create notification when approval is completed
    /// </summary>
    private async System.Threading.Tasks.Task CreateApprovalCompletedNotificationAsync(
        ContractApproval approval,
        Domain.Entities.Documents.Contract? contract,
        CancellationToken cancellationToken)
    {
        if (approval == null || string.IsNullOrEmpty(approval.RequestedBy))
        {
            return;
        }

        var employeeName = contract != null ? GetEmployeeName(contract) : $"Contract #{approval.ContractId}";

        try
        {
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = approval.RequestedBy,
                Type = "approval",
                Priority = "medium",
                Title = $"Contract Approved: {employeeName}",
                Message = $"Your contract approval request has been approved successfully.",
                Icon = "check_circle",
                ActionUrl = $"/contracts/{approval.ContractId}",
                ActionLabel = "View Contract",
                SourceType = "ContractApproval",
                SourceId = approval.Id.ToString(),
                Metadata = new Dictionary<string, object>
                {
                    { "contractId", approval.ContractId },
                    { "employeeName", employeeName },
                    { "approvedAt", approval.ApprovedAt?.ToString("O") ?? DateTime.UtcNow.ToString("O") }
                }
            }, cancellationToken);
            
            _logger.LogInformation("Created approval completed notification for requester {RequesterId} for approval {ApprovalId}", 
                approval.RequestedBy, approval.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create approval completed notification for requester {RequesterId} for approval {ApprovalId}", 
                approval.RequestedBy, approval.Id);
        }
    }
    
    /// <summary>
    /// Create notification when approval is rejected
    /// </summary>
    private async System.Threading.Tasks.Task CreateApprovalRejectedNotificationAsync(
        ContractApproval approval,
        Domain.Entities.Documents.Contract? contract,
        CancellationToken cancellationToken)
    {
        if (approval == null || string.IsNullOrEmpty(approval.RequestedBy))
        {
            return;
        }

        var employeeName = contract != null ? GetEmployeeName(contract) : $"Contract #{approval.ContractId}";

        try
        {
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = approval.RequestedBy,
                Type = "approval",
                Priority = "high",
                Title = $"Contract Approval Rejected: {employeeName}",
                Message = $"Your contract approval request has been rejected. Reason: {approval.RejectionReason ?? "No reason provided"}",
                Icon = "cancel",
                ActionUrl = $"/contracts/{approval.ContractId}",
                ActionLabel = "View Contract",
                SourceType = "ContractApproval",
                SourceId = approval.Id.ToString(),
                Metadata = new Dictionary<string, object>
                {
                    { "contractId", approval.ContractId },
                    { "employeeName", employeeName },
                    { "rejectionReason", approval.RejectionReason ?? "" },
                    { "rejectedAt", approval.RejectedAt?.ToString("O") ?? DateTime.UtcNow.ToString("O") }
                }
            }, cancellationToken);
            
            _logger.LogInformation("Created approval rejected notification for requester {RequesterId} for approval {ApprovalId}", 
                approval.RequestedBy, approval.Id);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create approval rejected notification for requester {RequesterId} for approval {ApprovalId}", 
                approval.RequestedBy, approval.Id);
        }
    }
    
    private ContractApprovalDto MapToDto(ContractApproval approval) => new()
    {
        Id = approval.Id,
        ContractId = approval.ContractId,
        EmployeeId = approval.Contract?.EmployeeId ?? 0,
        EmployeeName = approval.Contract != null ? GetEmployeeName(approval.Contract) : null,
        ContractType = approval.Contract?.ContractType,
        Status = approval.Status,
        Comments = approval.Comments,
        RequestedBy = approval.RequestedBy,
        RequestedAt = approval.RequestedAt,
        ApprovedBy = approval.ApprovedBy,
        ApprovedAt = approval.ApprovedAt,
        RejectedBy = approval.RejectedBy,
        RejectedAt = approval.RejectedAt,
        RejectionReason = approval.RejectionReason,
        CurrentApprovalLevel = approval.CurrentApprovalLevel,
        MaxApprovalLevel = approval.MaxApprovalLevel,
        ApprovalSteps = approval.ApprovalSteps.OrderBy(s => s.StepOrder).Select(MapToStepDto).ToList()
    };

    private static ContractApprovalStepDto MapToStepDto(ContractApprovalStep step) => new()
    {
        Id = step.Id,
        ContractApprovalId = step.ContractApprovalId,
        StepOrder = step.StepOrder,
        StepName = step.StepName,
        ApproverRole = step.ApproverRole,
        ApproverUserId = step.ApproverUserId,
        ApproverUserName = step.ApproverUserName,
        Status = step.Status,
        Comments = step.Comments,
        ProcessedAt = step.ProcessedAt,
        ProcessedBy = step.ProcessedBy,
        DueDate = step.DueDate
    };

    /// <summary>
    /// Get employee name from contract
    /// </summary>
    private string GetEmployeeName(Domain.Entities.Documents.Contract contract)
    {
        // Try to get employee name from contract navigation property
        if (contract.Employee != null)
        {
            var firstName = contract.Employee.FirstName ?? "";
            var lastName = contract.Employee.LastName ?? "";
            return $"{firstName} {lastName}".Trim();
        }
        
        // Fallback to contract ID if employee info not available
        return $"Contract #{contract.Id}";
    }
    
    /// <summary>
    /// Calculate notification priority based on due date
    /// </summary>
    private string CalculatePriority(DateTime? dueDate)
    {
        if (!dueDate.HasValue)
        {
            return "medium";
        }

        var daysUntilDue = (dueDate.Value - DateTime.UtcNow).TotalDays;
        
        if (daysUntilDue < 1)
        {
            return "urgent";
        }
        else if (daysUntilDue < 3)
        {
            return "high";
        }
        else if (daysUntilDue < 7)
        {
            return "medium";
        }
        else
        {
            return "low";
        }
    }

    public async Task<PagedResult<ContractApprovalDto>> GetApprovalsAsync(int pageNumber, int pageSize, string? searchTerm = null, string? status = null, string? contractType = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting approvals with status {Status}, page {PageNumber}", status, pageNumber);

        var paged = await _approvalRepository.GetPagedAsync(pageNumber, pageSize, searchTerm, status, contractType, cancellationToken);
        return new PagedResult<ContractApprovalDto>(
            paged.Items.Select(MapToDto).ToList(),
            paged.TotalCount,
            paged.PageNumber,
            paged.PageSize
        );
    }

    public async Task<Dictionary<string, int>> GetStatusCountsAsync(string? searchTerm = null, string? contractType = null, CancellationToken cancellationToken = default)
    {
        return await _approvalRepository.GetStatusCountsAsync(searchTerm, contractType, cancellationToken);
    }

    public async Task<PagedResult<ContractApprovalDto>> GetPendingApprovalsAsync(string approverUserId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        return await GetPendingApprovalsAsync(approverUserId, Array.Empty<string>(), pageNumber, pageSize, cancellationToken);
    }

    public async Task<PagedResult<ContractApprovalDto>> GetPendingApprovalsAsync(string approverUserId, string[] approverRoles, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting pending approvals for user {UserId} with roles {Roles}, page {PageNumber}", approverUserId, string.Join(", ", approverRoles), pageNumber);

        // Admins can process every role-based step, so they are not filtered by role
        var paged = approverRoles.Length > 0 && !approverRoles.Contains(nameof(Role.Admin))
            ? await _approvalRepository.GetPendingForApproverAsync(approverUserId, approverRoles, pageNumber, pageSize, cancellationToken)
            : await _approvalRepository.GetPendingForApproverAsync(approverUserId, pageNumber, pageSize, cancellationToken);
        var mapped = new PagedResult<ContractApprovalDto>(
            paged.Items.Select(MapToDto).ToList(),
            paged.TotalCount,
            paged.PageNumber,
            paged.PageSize
        );

        _logger.LogInformation("Found {Count} pending approvals for user {UserId}", mapped.TotalCount, approverUserId);
        return mapped;
    }

    public async Task<ContractApprovalDto?> GetApprovalByIdAsync(int approvalId, string userId, IReadOnlyCollection<string> userRoles, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting approval by ID {ApprovalId}", approvalId);

        var approval = await _approvalRepository.GetByIdWithStepsAsync(approvalId, cancellationToken);
        if (approval == null)
        {
            _logger.LogInformation("Approval with ID {ApprovalId} not found", approvalId);
            return null;
        }

        var current = approval.ApprovalSteps.FirstOrDefault(s => s.StepOrder == approval.CurrentApprovalLevel && s.Status == "Pending");

        var result = MapToDto(approval);
        result.ContractStartDate = approval.Contract?.StartDate;
        result.ContractEndDate = approval.Contract?.EndDate;
        // A deleted contract can no longer be approved or rejected
        result.CanReject = approval.Status == "Pending" && approval.Contract is { IsDeleted: false } &&
            current != null && CanProcessStep(current, userId, userRoles);
        result.CanApprove = result.CanReject && !IsOwnRequest(approval, userId, userRoles);

        var names = await GetUserNamesAsync(approval.ApprovalSteps.Select(s => s.ProcessedBy).Append(approval.RequestedBy), cancellationToken);
        result.RequestedByName = names.GetValueOrDefault(approval.RequestedBy);
        foreach (var step in result.ApprovalSteps.Where(s => s.ProcessedBy != null))
        {
            step.ProcessedByName = names.GetValueOrDefault(step.ProcessedBy!);
        }

        _logger.LogInformation("Successfully retrieved approval {ApprovalId}", approvalId);
        return result;
    }

    /// <summary>
    /// Names of the users with these IDs, deleted users included. Unknown IDs are left out.
    /// </summary>
    private async Task<Dictionary<string, string>> GetUserNamesAsync(IEnumerable<string?> userIds, CancellationToken cancellationToken)
    {
        var names = new Dictionary<string, string>();
        foreach (var userId in userIds.Distinct())
        {
            if (!int.TryParse(userId, out var id))
            {
                continue;
            }

            try
            {
                names[userId] = (await _userRepository.GetByIdAsync(id, cancellationToken)).Name;
            }
            catch (KeyNotFoundException)
            {
                _logger.LogWarning("User {UserId} of an approval not found", userId);
            }
        }
        return names;
    }

    public async Task<List<ContractApprovalStepDto>> GetApprovalHistoryAsync(int contractId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting approval history for contract {ContractId}", contractId);

        var latest = await _approvalRepository.GetLatestByContractIdAsync(contractId, cancellationToken);
        if (latest == null)
        {
            _logger.LogInformation("No approval found for contract {ContractId}", contractId);
            return new List<ContractApprovalStepDto>();
        }

        var steps = latest.ApprovalSteps
            .OrderBy(s => s.StepOrder)
            .Select(MapToStepDto)
            .ToList();

        _logger.LogInformation("Found {Count} approval steps for contract {ContractId}", steps.Count, contractId);
        return steps;
    }
}


