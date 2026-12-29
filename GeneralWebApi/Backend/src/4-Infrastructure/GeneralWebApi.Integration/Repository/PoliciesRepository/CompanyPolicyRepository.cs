using GeneralWebApi.Domain.Entities.Policies;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.PoliciesRepository;

public class CompanyPolicyRepository : ICompanyPolicyRepository
{
    private readonly ApplicationDbContext _context;

    public CompanyPolicyRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<CompanyPolicy> Active => _context.CompanyPolicies.Where(p => !p.IsDeleted);

    public async Task<string> GetStampAsync(CancellationToken cancellationToken = default)
    {
        var stamp = await Active.GroupBy(p => 1)
            .Select(g => new { Count = g.Count(), Newest = g.Max(p => p.Id), Changes = g.Sum(p => p.Version) })
            .FirstOrDefaultAsync(cancellationToken);
        return $"{stamp?.Count}-{stamp?.Newest}-{stamp?.Changes}";
    }

    public Task<List<CompanyPolicy>> GetAllAsync(bool withVectors, CancellationToken cancellationToken = default)
    {
        var policies = Active.AsNoTracking().OrderBy(p => p.Title).ThenBy(p => p.Id);
        return (withVectors ? policies.Include(p => p.Passages).AsSplitQuery() : policies.AsQueryable()).ToListAsync(cancellationToken);
    }

    public Task<CompanyPolicy?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Active.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<bool> HasEverHadAnyAsync(CancellationToken cancellationToken = default) =>
        _context.CompanyPolicies.AnyAsync(cancellationToken);

    public async Task AddAsync(IEnumerable<CompanyPolicy> policies, CancellationToken cancellationToken = default)
    {
        _context.AddRange(policies);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TrySaveAsync(CompanyPolicy policy, int version, CancellationToken cancellationToken = default)
    {
        _context.Entry(policy).Property(p => p.Version).OriginalValue = version;
        policy.Version = version + 1;
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> TryReplacePassagesAsync(int policyId, IReadOnlyCollection<PolicyPassage> passages, CancellationToken cancellationToken = default)
    {
        var old = await _context.PolicyPassages.Where(p => p.PolicyId == policyId).ToListAsync(cancellationToken);
        var keys = passages.Select(p => p.VectorKey).ToHashSet();
        _context.RemoveRange(old.Where(p => !keys.Contains(p.VectorKey)));
        _context.AddRange(passages.Where(p => old.All(o => o.VectorKey != p.VectorKey)));
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Added or removed by the other one in the meantime
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}
