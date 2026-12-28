using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BudgetsRepository;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.ProjectsRepository;

public class ProjectRepository : IProjectRepository
{
    private const int DuplicateKey = 2601;

    private readonly ApplicationDbContext _context;

    public ProjectRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<Project> Active => _context.Projects.Where(p => !p.IsDeleted);

    public async Task<PagedResult<Project>> SearchAsync(string? name, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = Active.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(name))
            query = query.Where(p => p.Name.Contains(name.Trim()));
        var count = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(p => p.StartDate).ThenByDescending(p => p.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize)
            .Include(p => p.Assignments.Where(a => !a.IsDeleted && !a.Employee.IsDeleted))
            .ToListAsync(cancellationToken);
        return new PagedResult<Project>(items, count, pageNumber, pageSize);
    }

    public Task<Project?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        Active.AsNoTracking()
            .Include(p => p.Assignments.Where(a => !a.IsDeleted && !a.Employee.IsDeleted))
            .ThenInclude(a => a.Employee).ThenInclude(e => e.Department)
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<List<AssignmentCost>> GetCostsAsync(IReadOnlyCollection<Project> projects, CancellationToken cancellationToken = default)
    {
        var assignments = projects.SelectMany(p => p.Assignments.Select(a => (Project: p, Assignment: a))).ToList();
        var ids = assignments.Select(a => a.Assignment.EmployeeId).Distinct().ToList();
        if (ids.Count == 0)
            return [];

        var employees = await _context.Employees.AsNoTracking()
            .Where(e => ids.Contains(e.Id) && !e.IsDeleted && e.IsActive)
            .Select(e => new EmploymentState
            {
                EmployeeId = e.Id, EmploymentStatus = e.EmploymentStatus, Salary = e.CurrentSalary, SalaryCurrency = e.SalaryCurrency,
                HireDate = e.HireDate, TerminationDate = e.TerminationDate
            })
            .ToDictionaryAsync(e => e.EmployeeId, cancellationToken);
        var history = (await (
            from change in _context.EmploymentChanges
            join employee in _context.Employees on change.EmployeeId equals employee.Id
            where ids.Contains(change.EmployeeId) && !change.IsDeleted
            orderby change.EmployeeId, change.EffectiveDate, change.Id // Null, the first row, comes before every day
            select new EmploymentState
            {
                EmployeeId = change.EmployeeId, EffectiveDate = change.EffectiveDate, EmploymentStatus = change.EmploymentStatus,
                Salary = change.Salary, SalaryCurrency = change.SalaryCurrency,
                HireDate = employee.HireDate, TerminationDate = employee.TerminationDate
            }).ToListAsync(cancellationToken)).ToLookup(c => c.EmployeeId);
        var (first, last) = (projects.Min(p => p.StartDate), projects.Max(p => p.EndDate));
        first = first.AddDays(1 - first.Day);
        last = last.AddMonths(1).AddDays(-last.Day); // At least the end of the month
        var benefits = (await _context.EmployeeBenefits.AsNoTracking()
            .Where(b => ids.Contains(b.EmployeeId) && !b.IsDeleted && b.StartDate <= last
                && (b.BenefitType.Kind == BenefitKinds.Monthly ? b.EndDate == null || b.EndDate >= first : b.StartDate >= first))
            .Select(b => new { b.EmployeeId, b.BenefitType.Kind, b.Amount, b.Quantity, b.Currency, b.StartDate, b.EndDate })
            .ToListAsync(cancellationToken)).ToLookup(b => b.EmployeeId);

        var result = new List<AssignmentCost>();
        foreach (var (project, assignment) in assignments)
        {
            var count = MonthOf(project.EndDate) - MonthOf(project.StartDate) + 1;
            var cost = new AssignmentCost(project.Id, assignment.Id, new decimal[count], new decimal[count]);
            result.Add(cost);
            if (!employees.TryGetValue(assignment.EmployeeId, out var employee))
                continue;
            var changes = history[assignment.EmployeeId].ToList();
            if (changes.Count == 0)
                changes = [employee];
            if (!EmploymentCosts.TryGetLastDay(changes, out var lastDay))
                continue;

            var (from, until) = (assignment.StartDate.ToDateTime(TimeOnly.MinValue), assignment.EndDate.ToDateTime(TimeOnly.MinValue));
            if (employee.HireDate > from) from = employee.HireDate;
            if (lastDay < until) until = lastDay;
            for (var index = 0; index < count; index++)
            {
                var month = project.StartDate.AddDays(1 - project.StartDate.Day).AddMonths(index);
                var assigned = EmploymentCosts.GetWorkedDays(month.Year, month.Month, from, until);
                if (assigned == 0)
                    continue;
                // Of all that the employee costs in the month, the days in the project and the percentage of them
                var share = (decimal)assigned / EmploymentCosts.GetWorkedDays(month.Year, month.Month, employee.HireDate, lastDay)
                    * assignment.Percent / 100;
                var state = EmploymentCosts.GetState(changes, month.Year, month.Month, lastDay);
                if (state.SalaryCurrency == project.Currency && state.Salary > 0)
                    cost.Salaries[index] = EmploymentCosts.GetPay(state.Salary.Value, month.Year, month.Month, employee.HireDate, lastDay) * share;
                cost.Benefits[index] = share * benefits[assignment.EmployeeId]
                    .Where(b => b.Currency == project.Currency && (b.Kind == BenefitKinds.Monthly
                        ? MonthOf(b.StartDate) <= MonthOf(month) && (b.EndDate == null || b.EndDate >= month)
                        : MonthOf(b.StartDate) == MonthOf(month)))
                    .Sum(b => b.Amount * (b.Kind == BenefitKinds.Monthly ? 1 : b.Quantity ?? 1));
            }
        }
        return result;

        static int MonthOf(DateOnly day) => day.Year * 12 + day.Month;
    }

    public Task<Project?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Active.Include(p => p.Assignments.Where(a => !a.IsDeleted)).FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<ProjectAssignment?> FindAssignmentAsync(int id, CancellationToken cancellationToken = default) =>
        _context.ProjectAssignments.Include(a => a.Project)
            .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted && !a.Project.IsDeleted, cancellationToken);

    public Task<Employee?> FindEmployeeAsync(int id, CancellationToken cancellationToken = default) =>
        _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, cancellationToken);

    public Task<bool> IsNameUsedAsync(string name, int? exceptId, CancellationToken cancellationToken = default) =>
        Active.AnyAsync(p => p.Name == name && p.Id != exceptId, cancellationToken);

    public void Add(Project project) => _context.Projects.Add(project);

    public async Task<bool> TrySaveAsync(Project project, int version, CancellationToken cancellationToken = default)
    {
        if (project.Id != 0)
        {
            _context.Entry(project).Property(p => p.Version).OriginalValue = version;
            project.Version = version + 1;
        }
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is SqlException { Number: DuplicateKey })
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> TryDeleteAsync(ProjectAssignment assignment, CancellationToken cancellationToken = default)
    {
        assignment.Version++;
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

    public async Task<AssignmentSaveResult> TrySaveAsync(ProjectAssignment assignment, int version, CancellationToken cancellationToken = default)
    {
        if (assignment.Id == 0)
        {
            _context.ProjectAssignments.Add(assignment);
        }
        else
        {
            _context.Entry(assignment).Property(a => a.Version).OriginalValue = version;
            assignment.Version = version + 1;
        }
        var result = AssignmentSaveResult.Saved;
        try
        {
            await _context.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(async token =>
            {
                // The row stays locked until the end of the transaction
                await _context.Database.ExecuteSqlAsync(
                    $"SELECT Id FROM Employees WITH (UPDLOCK, HOLDLOCK) WHERE Id = {assignment.EmployeeId}", token);
                var others = await _context.ProjectAssignments.AsNoTracking()
                    .Where(a => a.EmployeeId == assignment.EmployeeId && a.Id != assignment.Id && !a.IsDeleted && !a.Project.IsDeleted
                        && a.StartDate <= assignment.EndDate && a.EndDate >= assignment.StartDate)
                    .ToListAsync(token);
                result = ProjectAssignment.GetHighestPercent(others, assignment.StartDate, assignment.EndDate) + assignment.Percent > 100
                    ? AssignmentSaveResult.MoreThanAllTime
                    : AssignmentSaveResult.Saved;
                if (result == AssignmentSaveResult.Saved)
                    await _context.SaveChangesAsync(acceptAllChangesOnSuccess: false, token);
            }, token => _context.ProjectAssignments.AsNoTracking().AnyAsync(a => a.Id == assignment.Id && a.Version == assignment.Version, token),
            cancellationToken);
            if (result == AssignmentSaveResult.Saved)
                _context.ChangeTracker.AcceptAllChanges();
            else
                _context.ChangeTracker.Clear();
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return AssignmentSaveResult.ChangedBySomeoneElse;
        }
        return result;
    }
}
