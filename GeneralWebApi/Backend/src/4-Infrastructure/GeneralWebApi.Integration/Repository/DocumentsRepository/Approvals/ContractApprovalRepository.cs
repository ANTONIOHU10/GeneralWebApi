using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;

public class ContractApprovalRepository : BaseRepository<ContractApproval>, IContractApprovalRepository
{
    public ContractApprovalRepository(ApplicationDbContext context, ILogger<BaseRepository<ContractApproval>> logger) : base(context, logger)
    {
    }

    public async Task<ContractApproval?> GetPendingByContractIdAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Include(a => a.ApprovalSteps)
            .Include(a => a.Contract)
                .ThenInclude(c => c.Employee)
            .FirstOrDefaultAsync(a => a.ContractId == contractId && a.Status == "Pending", cancellationToken);
    }

    public async Task<ContractApproval?> GetLatestByContractIdAsync(int contractId, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Include(a => a.ApprovalSteps)
            .Where(a => a.ContractId == contractId)
            .OrderByDescending(a => a.RequestedAt)
            .ThenByDescending(a => a.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ContractApproval?> GetByIdWithStepsAsync(int approvalId, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Include(a => a.ApprovalSteps)
            .Include(a => a.Contract)
                .ThenInclude(c => c.Employee)
            .FirstOrDefaultAsync(a => a.Id == approvalId, cancellationToken);
    }

    public async Task<List<ContractApprovalStep>> GetApprovalStepsAsync(int approvalId, CancellationToken cancellationToken = default)
    {
        return await _context.Set<ContractApprovalStep>()
            .Where(s => s.ContractApprovalId == approvalId && !s.IsDeleted)
            .OrderBy(s => s.StepOrder)
            .ToListAsync(cancellationToken);
    }

    public async Task<ContractApproval> SaveWithContractAsync(ContractApproval approval, Contract contract, CancellationToken cancellationToken = default)
    {
        if (approval.Id == 0)
        {
            SetAuditFieldsForCreation(approval);
            _dbSet.Add(approval);
        }
        else
        {
            SetAuditFieldsForUpdate(approval);
        }

        // Always a new version, also when no other field changes: two submissions of one contract, or a decision
        // and a change of the terms, must not both succeed
        contract.UpdatedAt = DateTime.UtcNow;
        contract.Version++;

        await _context.SaveChangesAsync(cancellationToken);
        return approval;
    }

    public async Task<PagedResult<ContractApproval>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, string? status = null, string? contractType = null, CancellationToken cancellationToken = default)
    {
        var query = ApplyFilters(GetActiveAndEnabledEntities()
            .Include(a => a.ApprovalSteps)
            .Include(a => a.Contract)
                .ThenInclude(c => c.Employee), searchTerm, contractType);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(a => a.Status == status);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.RequestedAt)
            .ThenByDescending(a => a.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ContractApproval>(items, totalCount, pageNumber, pageSize);
    }

    public async Task<Dictionary<string, int>> GetStatusCountsAsync(string? searchTerm = null, string? contractType = null, CancellationToken cancellationToken = default)
    {
        return await ApplyFilters(GetActiveAndEnabledEntities(), searchTerm, contractType)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, cancellationToken);
    }

    private static IQueryable<ContractApproval> ApplyFilters(IQueryable<ContractApproval> query, string? searchTerm, string? contractType)
    {
        query = query.Where(a => !a.Contract.IsDeleted && a.Contract.IsActive);

        if (!string.IsNullOrWhiteSpace(searchTerm))
            query = query.Where(a => a.Contract.ContractType.Contains(searchTerm) ||
                (a.Contract.Employee.FirstName + " " + a.Contract.Employee.LastName).Contains(searchTerm));
        if (!string.IsNullOrWhiteSpace(contractType))
            query = query.Where(a => a.Contract.ContractType == contractType);

        return query;
    }

    public Task<bool> IsApproverAsync(int contractId, string userId, string[] roles, CancellationToken cancellationToken = default) =>
        GetActiveAndEnabledEntities().AnyAsync(a => a.ContractId == contractId && a.ApprovalSteps.Any(s =>
            string.IsNullOrEmpty(s.ApproverUserId)
                ? !string.IsNullOrEmpty(s.ApproverRole) && roles.Contains(s.ApproverRole)
                : s.ApproverUserId == userId), cancellationToken);

    public async Task<PagedResult<ContractApproval>> GetPendingForApproverAsync(string approverUserId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = GetActiveAndEnabledEntities()
            .Include(a => a.ApprovalSteps)
            .Include(a => a.Contract)
                .ThenInclude(c => c.Employee)
            .Where(a => a.Status == "Pending" &&
                !a.Contract.IsDeleted && a.Contract.IsActive &&
                a.ApprovalSteps.Any(s => s.Status == "Pending" && s.StepOrder == a.CurrentApprovalLevel &&
                    (s.ApproverUserId == approverUserId ||
                     (string.IsNullOrEmpty(s.ApproverUserId) && !string.IsNullOrEmpty(s.ApproverRole)))))
            .AsQueryable();

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ContractApproval>(items, totalCount, pageNumber, pageSize);
    }

    public async Task<PagedResult<ContractApproval>> GetPendingForApproverAsync(string approverUserId, string[] approverRoles, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = GetActiveAndEnabledEntities()
            .Include(a => a.ApprovalSteps)
            .Include(a => a.Contract)
                .ThenInclude(c => c.Employee)
            .Where(a => a.Status == "Pending" &&
                !a.Contract.IsDeleted && a.Contract.IsActive &&
                a.ApprovalSteps.Any(s => s.Status == "Pending" && s.StepOrder == a.CurrentApprovalLevel &&
                    (s.ApproverUserId == approverUserId ||
                     (string.IsNullOrEmpty(s.ApproverUserId) && !string.IsNullOrEmpty(s.ApproverRole) && approverRoles.Contains(s.ApproverRole)))))
            .AsQueryable();

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ContractApproval>(items, totalCount, pageNumber, pageSize);
    }
}


