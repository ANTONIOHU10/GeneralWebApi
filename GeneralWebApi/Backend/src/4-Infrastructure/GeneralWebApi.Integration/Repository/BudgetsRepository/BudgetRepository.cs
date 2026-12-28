using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Budgets;
using GeneralWebApi.DTOs.Budgets;
using GeneralWebApi.Integration.Context;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.BudgetsRepository;

public class BudgetRepository : IBudgetRepository
{
    private const int DuplicateKey = 2601;
    private const int DuplicatePrimaryKey = 2627;

    // Who has one of these and no termination date left on a day nobody knows, and cannot be counted
    private static readonly string[] LeftStatuses = ["Terminated", "Inactive", "Retired"];

    private readonly ApplicationDbContext _context;

    public BudgetRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<Employee> Employees => _context.Employees.AsNoTracking().Where(e => !e.IsDeleted && e.IsActive);

    public async Task<BudgetDto> GetWithCostsAsync(int year, DateOnly today, CancellationToken cancellationToken = default)
    {
        var budget = await _context.Budgets.AsNoTracking().Include(b => b.Departments)
            .FirstOrDefaultAsync(b => b.Year == year, cancellationToken);
        var currency = budget?.Currency ?? await GetCurrencyAsync(cancellationToken);
        var costs = new Dictionary<int, DepartmentCostDto>(); // 0: without a department

        foreach (var part in budget?.Departments ?? [])
            Of(part.DepartmentId).Budget[part.Month - 1] = part.Amount;
        await AddSalariesAsync();
        await AddBenefitsAsync();

        var departments = await _context.Departments.AsNoTracking()
            .Where(d => !d.IsDeleted || costs.Keys.Contains(d.Id))
            .OrderBy(d => d.Name).ThenBy(d => d.Id)
            .Select(d => new { d.Id, d.Name, d.IsDeleted })
            .ToListAsync(cancellationToken);
        var result = new BudgetDto
        {
            Year = year,
            Total = budget?.Total,
            Currency = currency,
            Version = budget?.Version ?? 0,
            MonthsBegun = Math.Clamp((today.Year - year) * 12 + today.Month, 0, 12)
        };
        foreach (var department in departments)
        {
            var cost = Of(department.Id);
            (cost.DepartmentId, cost.Name, cost.IsDeleted) = (department.Id, department.Name, department.IsDeleted);
            result.Departments.Add(cost);
        }
        if (costs.TryGetValue(0, out var without))
            result.Departments.Add(without);
        return result;

        DepartmentCostDto Of(int? departmentId) =>
            costs.TryGetValue(departmentId ?? 0, out var cost) ? cost : costs[departmentId ?? 0] = new DepartmentCostDto();

        async Task AddSalariesAsync()
        {
            var (first, last) = (new DateTime(year, 1, 1), new DateTime(year, 12, 31));
            var inYear = Employees.Where(e => e.HireDate <= last && (e.TerminationDate == null || e.TerminationDate >= first));

            // Without a history the salary never changed, so the database adds up those with the same days
            var unchanged = await inYear
                .Where(e => e.SalaryCurrency == currency && e.CurrentSalary > 0
                    && !(e.TerminationDate == null && LeftStatuses.Contains(e.EmploymentStatus))
                    && !_context.EmploymentChanges.Any(c => c.EmployeeId == e.Id && !c.IsDeleted))
                .Select(e => new
                {
                    e.DepartmentId, e.CurrentSalary,
                    From = e.HireDate <= first ? first : e.HireDate,
                    Until = e.TerminationDate == null || e.TerminationDate > last ? last : e.TerminationDate.Value
                })
                .GroupBy(e => new { e.DepartmentId, e.From, e.Until })
                .Select(g => new { g.Key.DepartmentId, g.Key.From, g.Key.Until, Salary = g.Sum(e => e.CurrentSalary) ?? 0 })
                .ToListAsync(cancellationToken);
            foreach (var row in unchanged)
            {
                for (var month = 1; month <= 12; month++)
                    Of(row.DepartmentId).Salaries[month - 1] += GetPay(row.Salary, month, row.From, row.Until);
            }

            var history = await (
                from change in _context.EmploymentChanges
                join employee in inYear on change.EmployeeId equals employee.Id
                where !change.IsDeleted
                orderby change.EmployeeId, change.EffectiveDate, change.Id // Null, the first row, comes before every day
                select new
                {
                    change.EmployeeId, change.EffectiveDate, change.DepartmentId, change.EmploymentStatus, change.Salary, change.SalaryCurrency,
                    employee.HireDate, employee.TerminationDate
                }).ToListAsync(cancellationToken);
            foreach (var changes in history.GroupBy(c => c.EmployeeId).Select(g => g.ToList()))
            {
                var latest = changes[^1];
                var until = latest.TerminationDate ?? last;
                if (latest.TerminationDate == null && LeftStatuses.Contains(latest.EmploymentStatus))
                {
                    // The day on which the status changed, if it is known
                    var stayed = changes.FindLastIndex(c => !LeftStatuses.Contains(c.EmploymentStatus));
                    if (changes[stayed + 1].EffectiveDate is not DateOnly left)
                        continue;
                    until = left.ToDateTime(TimeOnly.MinValue);
                }
                for (var month = 1; month <= 12; month++)
                {
                    // The salary and the department at the end of the month, or on the last day of work
                    var end = new DateTime(year, month, DateTime.DaysInMonth(year, month));
                    var day = DateOnly.FromDateTime(until < end ? until : end);
                    var state = changes.FindLast(c => c.EffectiveDate == null || c.EffectiveDate <= day) ?? changes[0];
                    if (state.SalaryCurrency == currency && state.Salary > 0 && GetPay(state.Salary.Value, month, latest.HireDate, until) is > 0 and var pay)
                        Of(state.DepartmentId).Salaries[month - 1] += pay;
                }
            }
        }

        // A twelfth of the yearly salary, for the days of work in the month. The first and the last day count
        decimal GetPay(decimal salary, int month, DateTime from, DateTime until)
        {
            var days = DateTime.DaysInMonth(year, month);
            var start = new DateTime(year, month, 1);
            var end = start.AddDays(days - 1);
            var worked = ((until < end ? until.Date : end) - (from > start ? from.Date : start)).Days + 1;
            return worked <= 0 ? 0 : salary / 12 * worked / days;
        }

        // In the present department, because they have no history. Those of days to come are planned costs
        async Task AddBenefitsAsync()
        {
            var (first, last) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
            var benefits =
                from benefit in _context.EmployeeBenefits
                join employee in Employees on benefit.EmployeeId equals employee.Id
                where !benefit.IsDeleted && benefit.Currency == currency && benefit.StartDate <= last
                select new
                {
                    employee.DepartmentId, employee.TerminationDate, benefit.BenefitType.Kind, benefit.Amount, benefit.Quantity,
                    benefit.StartDate, benefit.EndDate
                };

            var paid = await benefits
                .Where(b => b.Kind != BenefitKinds.Monthly && b.StartDate >= first)
                .GroupBy(b => new { b.DepartmentId, b.StartDate.Month })
                .Select(g => new { g.Key.DepartmentId, g.Key.Month, Amount = g.Sum(b => b.Amount * (b.Quantity ?? 1)) })
                .ToListAsync(cancellationToken);
            foreach (var row in paid)
                Of(row.DepartmentId).Benefits[row.Month - 1] += row.Amount;

            // The first and the last month count as whole ones, and nobody gets it after leaving
            var firstDay = first.ToDateTime(TimeOnly.MinValue);
            var monthly = await benefits
                .Where(b => b.Kind == BenefitKinds.Monthly && (b.EndDate == null || b.EndDate >= first)
                    && (b.TerminationDate == null || b.TerminationDate >= firstDay))
                .GroupBy(b => new
                {
                    b.DepartmentId,
                    From = b.StartDate < first ? 1 : b.StartDate.Month,
                    End = b.EndDate == null || b.EndDate > last ? 12 : b.EndDate.Value.Month,
                    Left = b.TerminationDate == null || b.TerminationDate.Value.Year > year ? 12 : b.TerminationDate.Value.Month
                })
                .Select(g => new { g.Key.DepartmentId, g.Key.From, g.Key.End, g.Key.Left, Amount = g.Sum(b => b.Amount) })
                .ToListAsync(cancellationToken);
            foreach (var row in monthly)
            {
                for (var month = row.From; month <= Math.Min(row.End, row.Left); month++)
                    Of(row.DepartmentId).Benefits[month - 1] += row.Amount;
            }
        }
    }

    public Task<Budget?> FindAsync(int year, CancellationToken cancellationToken = default) =>
        _context.Budgets.Include(b => b.Departments).FirstOrDefaultAsync(b => b.Year == year, cancellationToken);

    public Task<List<int>> GetDepartmentIdsAsync(CancellationToken cancellationToken = default) =>
        _context.Departments.Where(d => !d.IsDeleted).Select(d => d.Id).ToListAsync(cancellationToken);

    public Task<string?> GetCurrencyAsync(CancellationToken cancellationToken = default) =>
        Employees.Where(e => e.CurrentSalary > 0 && e.SalaryCurrency != null && !LeftStatuses.Contains(e.EmploymentStatus))
            .GroupBy(e => e.SalaryCurrency)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => g.Key)
            .FirstOrDefaultAsync(cancellationToken);

    public void Add(Budget budget) => _context.Budgets.Add(budget);

    public async Task<bool> TrySaveAsync(Budget budget, int version, CancellationToken cancellationToken = default)
    {
        if (budget.Id != 0)
        {
            _context.Entry(budget).Property(b => b.Version).OriginalValue = version;
            budget.Version = version + 1;
        }
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is SqlException { Number: DuplicateKey or DuplicatePrimaryKey })
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}
