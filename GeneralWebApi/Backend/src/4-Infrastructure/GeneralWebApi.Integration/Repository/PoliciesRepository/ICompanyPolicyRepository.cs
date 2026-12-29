using GeneralWebApi.Domain.Entities.Policies;

namespace GeneralWebApi.Integration.Repository.PoliciesRepository;

public interface ICompanyPolicyRepository
{
    /// <summary>Changes with every added, changed or deleted policy, and is quick to ask before every question</summary>
    Task<string> GetStampAsync(CancellationToken cancellationToken = default);

    /// <param name="withVectors">Also the passages, which are otherwise empty</param>
    Task<List<CompanyPolicy>> GetAllAsync(bool withVectors, CancellationToken cancellationToken = default);

    Task<CompanyPolicy?> FindAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Also deleted ones</summary>
    Task<bool> HasEverHadAnyAsync(CancellationToken cancellationToken = default);

    Task AddAsync(IEnumerable<CompanyPolicy> policies, CancellationToken cancellationToken = default);

    /// <summary>False when somebody else has changed it since this version</summary>
    Task<bool> TrySaveAsync(CompanyPolicy policy, int version, CancellationToken cancellationToken = default);

    /// <summary>Instead of the present passages. False when another instance of the API has just done it.</summary>
    Task<bool> TryReplacePassagesAsync(int policyId, IReadOnlyCollection<PolicyPassage> passages, CancellationToken cancellationToken = default);
}
