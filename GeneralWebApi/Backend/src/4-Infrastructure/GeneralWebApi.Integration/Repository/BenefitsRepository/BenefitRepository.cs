using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.DTOs.Benefits;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BudgetsRepository;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.BenefitsRepository;

public class BenefitRepository : IBenefitRepository
{
    private const int DuplicateKey = 2601;

    private readonly ApplicationDbContext _context;

    public BenefitRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<EmployeeBenefit> Active => _context.EmployeeBenefits.Where(b => !b.IsDeleted && !b.Employee.IsDeleted);

    public Task<List<BenefitTypeDto>> GetTypesAsync(CancellationToken cancellationToken = default) =>
        _context.BenefitTypes.Where(t => !t.IsDeleted)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new BenefitTypeDto
            {
                Id = t.Id,
                Name = t.Name,
                Key = t.Key,
                Kind = t.Kind,
                IsActive = t.IsActive,
                IsUsed = _context.EmployeeBenefits.Any(b => b.BenefitTypeId == t.Id && !b.IsDeleted)
            })
            .ToListAsync(cancellationToken);

    public Task<BenefitType?> FindTypeAsync(int id, CancellationToken cancellationToken = default) =>
        _context.BenefitTypes.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, cancellationToken);

    public Task<bool> IsTypeUsedAsync(int id, CancellationToken cancellationToken = default) =>
        _context.EmployeeBenefits.AnyAsync(b => b.BenefitTypeId == id && !b.IsDeleted, cancellationToken);

    public Task<List<EmployeeBenefitDto>> GetByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default) =>
        Active.Where(b => b.EmployeeId == employeeId)
            .OrderByDescending(b => b.StartDate).ThenByDescending(b => b.Id)
            .Select(b => new EmployeeBenefitDto
            {
                Id = b.Id,
                EmployeeId = b.EmployeeId,
                BenefitTypeId = b.BenefitTypeId,
                TypeName = b.BenefitType.Name,
                TypeKey = b.BenefitType.Key,
                Kind = b.BenefitType.Kind,
                Amount = b.Amount,
                Quantity = b.Quantity,
                Currency = b.Currency,
                StartDate = b.StartDate,
                EndDate = b.EndDate,
                Note = b.Note,
                Version = b.Version
            })
            .ToListAsync(cancellationToken);

    public Task<EmployeeBenefit?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Active.Include(b => b.BenefitType).FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<Employee?> FindEmployeeAsync(int id, CancellationToken cancellationToken = default) =>
        _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, cancellationToken);

    public Task<List<BenefitCandidate>> GetCandidatesAsync(
        BenefitPeriod period, int max, int? departmentId, List<int>? employeeIds, CancellationToken cancellationToken = default)
    {
        var from = period.FirstDayOfMonth.ToDateTime(TimeOnly.MinValue);
        var after = from.AddMonths(1);
        var given = GetGiven(period);
        var query = _context.Employees.AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsActive && e.AnonymizedAt == null && e.HireDate < after
                && (e.TerminationDate == null ? !EmploymentCosts.LeftStatuses.Contains(e.EmploymentStatus) : e.TerminationDate >= from));
        if (departmentId != null)
            query = query.Where(e => e.DepartmentId == departmentId);
        if (employeeIds != null)
            query = query.Where(e => employeeIds.Contains(e.Id));
        return query
            .OrderBy(e => e.LastName).ThenBy(e => e.FirstName).ThenBy(e => e.Id)
            .Take(max)
            .Select(e => new BenefitCandidate(
                e.Id, e.FirstName + " " + e.LastName, e.Department!.Name, e.EmploymentType, e.SalaryCurrency, e.HireDate, e.TerminationDate,
                given.Any(b => b.EmployeeId == e.Id)))
            .ToListAsync(cancellationToken);
    }

    public Task<List<LeavePeriod>> GetApprovedLeaveAsync(List<int> employeeIds, DateOnly from, DateOnly until, CancellationToken cancellationToken = default) =>
        _context.LeaveRequests
            .Where(l => employeeIds.Contains(l.EmployeeId) && !l.IsDeleted && l.Status == LeaveStatuses.Approved && l.StartDate <= until && l.EndDate >= from)
            .Select(l => new LeavePeriod(l.EmployeeId, l.StartDate, l.EndDate))
            .ToListAsync(cancellationToken);

    public Task<decimal?> GetLastAmountAsync(int typeId, CancellationToken cancellationToken = default) =>
        _context.EmployeeBenefits.Where(b => b.BenefitTypeId == typeId && !b.IsDeleted)
            .OrderByDescending(b => b.Id).Select(b => (decimal?)b.Amount).FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> TrySaveBatchAsync(
        BenefitPeriod period, List<EmployeeBenefit> benefits, HashSet<int> expected, CancellationToken cancellationToken = default)
    {
        var ids = benefits.ConvertAll(b => b.EmployeeId);
        var (firstId, createdAt) = (benefits[0].EmployeeId, benefits[0].CreatedAt);
        var isFree = true;
        _context.EmployeeBenefits.AddRange(benefits);
        await _context.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(async token =>
        {
            // The row stays locked until the end of the transaction
            await _context.Database.ExecuteSqlAsync($"SELECT Id FROM BenefitTypes WITH (UPDLOCK, HOLDLOCK) WHERE Id = {period.TypeId}", token);
            var given = await GetGiven(period).Where(b => ids.Contains(b.EmployeeId)).Select(b => b.EmployeeId).Distinct().ToListAsync(token);
            isFree = given.TrueForAll(expected.Contains);
            if (isFree)
                await _context.SaveChangesAsync(acceptAllChangesOnSuccess: false, token);
        }, token => _context.EmployeeBenefits.AnyAsync(b => b.BenefitTypeId == period.TypeId && b.EmployeeId == firstId && b.CreatedAt == createdAt, token),
        cancellationToken);
        if (isFree)
            _context.ChangeTracker.AcceptAllChanges();
        else
            _context.ChangeTracker.Clear();
        return isFree;
    }

    /// <summary>
    /// Benefits of the same type in the same month, or for a monthly one with a day in common
    /// </summary>
    private IQueryable<EmployeeBenefit> GetGiven(BenefitPeriod period)
    {
        var query = _context.EmployeeBenefits.Where(b => b.BenefitTypeId == period.TypeId && !b.IsDeleted);
        var (from, until) = (period.FirstDayOfMonth, period.LastDayOfMonth);
        if (period.Kind != BenefitKinds.Monthly)
            return query.Where(b => b.StartDate >= from && b.StartDate <= until);
        var end = period.End ?? DateOnly.MaxValue;
        return query.Where(b => b.StartDate <= end && (b.EndDate == null || b.EndDate >= period.Start));
    }

    public void Add(BenefitType type) => _context.BenefitTypes.Add(type);

    public void Add(EmployeeBenefit benefit) => _context.EmployeeBenefits.Add(benefit);

    public async Task<bool> TrySaveTypeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: DuplicateKey })
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> TrySaveAsync(EmployeeBenefit benefit, int version, CancellationToken cancellationToken = default)
    {
        if (benefit.Id != 0)
        {
            _context.Entry(benefit).Property(b => b.Version).OriginalValue = version;
            benefit.Version = version + 1;
        }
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
}
