using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.DTOs.Benefits;
using GeneralWebApi.Integration.Context;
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
