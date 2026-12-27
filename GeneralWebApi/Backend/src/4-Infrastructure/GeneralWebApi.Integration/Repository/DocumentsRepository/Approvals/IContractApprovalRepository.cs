using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;

public interface IContractApprovalRepository : IBaseRepository<ContractApproval>
{
    Task<ContractApproval?> GetPendingByContractIdAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ContractApproval?> GetLatestByContractIdAsync(int contractId, CancellationToken cancellationToken = default);
    Task<ContractApproval?> GetByIdWithStepsAsync(int approvalId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Whether the user, or one of the roles, is an approver of the contract, now or in the past
    /// </summary>
    Task<bool> IsApproverAsync(int contractId, string userId, string[] roles, CancellationToken cancellationToken = default);
    Task<List<ContractApprovalStep>> GetApprovalStepsAsync(int approvalId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Save a new or changed approval and its contract together, or neither of them. Both must be loaded by this
    /// context. Fails with DbUpdateConcurrencyException when someone else changed one of them in the meantime
    /// </summary>
    Task<ContractApproval> SaveWithContractAsync(ContractApproval approval, Contract contract, CancellationToken cancellationToken = default);
    Task<PagedResult<ContractApproval>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, string? status = null, string? contractType = null, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetStatusCountsAsync(string? searchTerm = null, string? contractType = null, CancellationToken cancellationToken = default);
    Task<PagedResult<ContractApproval>> GetPendingForApproverAsync(string approverUserId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<PagedResult<ContractApproval>> GetPendingForApproverAsync(string approverUserId, string[] approverRoles, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
}


