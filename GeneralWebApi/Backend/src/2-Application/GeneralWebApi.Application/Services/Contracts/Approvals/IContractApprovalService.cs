using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Contracts.Approvals;

namespace GeneralWebApi.Application.Services.Contracts.Approvals;

public interface IContractApprovalService
{
    Task<ContractApprovalDto> SubmitForApprovalAsync(int contractId, string requestedBy, string? comments, List<ApprovalStepRequest>? customSteps = null, CancellationToken cancellationToken = default);
    Task<bool> ApproveAsync(int approvalId, string approverId, IReadOnlyCollection<string> approverRoles, string? comments, CancellationToken cancellationToken = default);
    Task<bool> RejectAsync(int approvalId, string approverId, IReadOnlyCollection<string> approverRoles, string reason, CancellationToken cancellationToken = default);
    Task<PagedResult<ContractApprovalDto>> GetApprovalsAsync(int pageNumber, int pageSize, string? searchTerm = null, string? status = null, string? contractType = null, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetStatusCountsAsync(string? searchTerm = null, string? contractType = null, CancellationToken cancellationToken = default);
    Task<PagedResult<ContractApprovalDto>> GetPendingApprovalsAsync(string approverUserId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<PagedResult<ContractApprovalDto>> GetPendingApprovalsAsync(string approverUserId, string[] approverRoles, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<ContractApprovalDto?> GetApprovalByIdAsync(int approvalId, string userId, IReadOnlyCollection<string> userRoles, CancellationToken cancellationToken = default);
    Task<List<ContractApprovalStepDto>> GetApprovalHistoryAsync(int contractId, CancellationToken cancellationToken = default);
}


