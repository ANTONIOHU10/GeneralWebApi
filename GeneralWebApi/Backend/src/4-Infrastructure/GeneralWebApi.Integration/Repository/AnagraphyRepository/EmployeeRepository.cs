using System.Linq.Expressions;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public class EmployeeRepository : BaseRepository<Employee>, IEmployeeRepository
{
    // Binary comparison: much cheaper than the default collation when a search has to scan the whole table
    private const string SearchCollation = "Latin1_General_100_BIN2";

    // Entering somebody who started or left long ago needs no checklist
    private const int ChecklistMaxAgeDays = 30;

    public EmployeeRepository(ApplicationDbContext context, ILogger<BaseRepository<Employee>> logger) : base(context, logger)
    {
    }

    public async Task<bool> ExistsByEmployeeNumberAsync(string employeeNumber, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(e => e.EmployeeNumber == employeeNumber, cancellationToken);
    }

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(e => e.Email == email, cancellationToken);
    }

    public async Task<bool> HasDirectReportsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(e => e.ManagerId == id && e.Id != id && e.EmploymentStatus == "Active", cancellationToken);
    }

    public override async Task<Employee> GetByIdAsync(object id, CancellationToken cancellationToken = default)
    {
        var employee = await GetActiveAndEnabledEntities()
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.Manager)
            .Include(e => e.Contracts)
            .FirstOrDefaultAsync(e => e.Id.Equals(id), cancellationToken);

        if (employee == null)
        {
            _logger.LogWarning("Employee with ID {EmployeeId} not found", id);
            throw new KeyNotFoundException($"Employee with ID {id} not found");
        }

        return employee;
    }

    public override Task<Employee> AddAsync(Employee entity, CancellationToken cancellationToken = default)
    {
        if (entity.EmploymentStatus != "Terminated")
            AddChecklist(entity, ChecklistKinds.Onboarding, entity.HireDate);
        return base.AddAsync(entity, cancellationToken);
    }

    public override async Task<IEnumerable<Employee>> AddRangeAsync(IEnumerable<Employee> entities, CancellationToken cancellationToken = default)
    {
        var employees = entities.ToList();
        foreach (var employee in employees.Where(e => e.EmploymentStatus != "Terminated"))
            AddChecklist(employee, ChecklistKinds.Onboarding, employee.HireDate);

        // Somebody with direct reports is always a manager
        var managerIds = employees.Where(e => e.ManagerId != null).Select(e => e.ManagerId!.Value).Distinct().ToList();
        foreach (var manager in await _dbSet.Where(e => managerIds.Contains(e.Id) && !e.IsManager).ToListAsync(cancellationToken))
        {
            manager.IsManager = true;
            SetAuditFieldsForUpdate(manager);
        }

        return await base.AddRangeAsync(employees, cancellationToken);
    }

    public override Task<Employee> UpdateAsync(Employee entity, CancellationToken cancellationToken = default) =>
        UpdateAsync(entity, null, cancellationToken);

    public async Task<Employee> UpdateAsync(Employee employee, DateOnly? effectiveDate, CancellationToken cancellationToken = default)
    {
        // Compared with what was loaded, before the base marks every column as changed
        var values = _context.Entry(employee);
        var (before, after) = (ToChange(values.OriginalValues), ToChange(values.CurrentValues));
        if (!IsSame(before, after))
        {
            after.EffectiveDate = await CheckEffectiveDateAsync(employee, effectiveDate, cancellationToken);

            // The first change also keeps what was there before, so employees without changes need no row
            if (!await _context.EmploymentChanges.AnyAsync(c => c.EmployeeId == employee.Id, cancellationToken))
                _context.EmploymentChanges.Add(before);
            _context.EmploymentChanges.Add(after);
        }

        await UpdateChecklistAsync(employee, ChecklistKinds.Onboarding, (DateTime?)values.OriginalValues[nameof(Employee.HireDate)], employee.HireDate, cancellationToken);
        await UpdateChecklistAsync(employee, ChecklistKinds.Offboarding, (DateTime?)values.OriginalValues[nameof(Employee.TerminationDate)], employee.TerminationDate, cancellationToken);

        return await base.UpdateAsync(employee, cancellationToken);
    }

    /// <summary>
    /// The checklist follows the first or last day: it starts with a termination date, moves, or ends when somebody stays
    /// </summary>
    private async Task UpdateChecklistAsync(Employee employee, string kind, DateTime? before, DateTime? after, CancellationToken cancellationToken)
    {
        if (before?.Date == after?.Date)
            return;

        var open = await _context.Checklists
            .Include(c => c.Items.Where(i => !i.IsDeleted))
            .Where(c => c.EmployeeId == employee.Id && c.Kind == kind && !c.IsDeleted && c.Items.Any(i => !i.IsDeleted && i.CompletedAt == null))
            .ToListAsync(cancellationToken);
        foreach (var checklist in open)
        {
            if (after != null)
                checklist.MoveTo(DateOnly.FromDateTime(after.Value));
            else
                (checklist.IsDeleted, checklist.DeletedAt) = (true, DateTime.UtcNow);
        }

        if (before == null && after != null && open.Count == 0)
            AddChecklist(employee, kind, after.Value);
    }

    /// <summary>
    /// Saved together with the employee
    /// </summary>
    private void AddChecklist(Employee employee, string kind, DateTime date)
    {
        if (date < DateTime.Today.AddDays(-ChecklistMaxAgeDays))
            return;
        var checklist = Checklist.Create(kind, DateOnly.FromDateTime(date));
        checklist.Employee = employee;
        _context.Checklists.Add(checklist);
    }

    public async Task<List<EmploymentChangeDto>> GetHistoryAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        return await _context.EmploymentChanges
            .Where(c => c.EmployeeId == employeeId && !c.IsDeleted && !c.Employee.IsDeleted)
            .OrderBy(c => c.EffectiveDate) // Null, the first row, comes before every day
            .ThenBy(c => c.Id)
            .Select(c => new EmploymentChangeDto
            {
                Id = c.Id,
                EffectiveDate = c.EffectiveDate,
                DepartmentName = c.Department!.Name,
                PositionTitle = c.Position!.Title,
                ManagerName = c.Manager == null ? null : c.Manager.FirstName + " " + c.Manager.LastName,
                EmploymentStatus = c.EmploymentStatus,
                EmploymentType = c.EmploymentType,
                Salary = c.Salary,
                SalaryCurrency = c.SalaryCurrency
            })
            .ToListAsync(cancellationToken);
    }

    private static EmploymentChange ToChange(PropertyValues values) => new()
    {
        EmployeeId = values.GetValue<int>(nameof(Employee.Id)),
        DepartmentId = values.GetValue<int?>(nameof(Employee.DepartmentId)),
        PositionId = values.GetValue<int?>(nameof(Employee.PositionId)),
        ManagerId = values.GetValue<int?>(nameof(Employee.ManagerId)),
        EmploymentStatus = values.GetValue<string>(nameof(Employee.EmploymentStatus)) ?? string.Empty,
        EmploymentType = values.GetValue<string>(nameof(Employee.EmploymentType)) ?? string.Empty,
        Salary = values.GetValue<decimal?>(nameof(Employee.CurrentSalary)),
        SalaryCurrency = values.GetValue<string?>(nameof(Employee.SalaryCurrency)),
        CreatedAt = DateTime.UtcNow
    };

    private static bool IsSame(EmploymentChange a, EmploymentChange b) =>
        a.DepartmentId == b.DepartmentId && a.PositionId == b.PositionId && a.ManagerId == b.ManagerId
        && a.EmploymentStatus == b.EmploymentStatus && a.EmploymentType == b.EmploymentType
        && a.Salary == b.Salary && (a.SalaryCurrency ?? "") == (b.SalaryCurrency ?? "");

    /// <summary>
    /// The employee holds the values of today, so a change can neither start later nor be put before another one
    /// </summary>
    private async Task<DateOnly> CheckEffectiveDateAsync(Employee employee, DateOnly? effectiveDate, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (effectiveDate is not DateOnly date || date == today)
            return today;

        if (date > today)
            throw new ArgumentException("A change cannot start in the future");
        if (date < DateOnly.FromDateTime(employee.HireDate))
            throw new ArgumentException("A change cannot start before the hire date");

        var latest = await _context.EmploymentChanges
            .Where(c => c.EmployeeId == employee.Id && !c.IsDeleted)
            .MaxAsync(c => c.EffectiveDate, cancellationToken);
        if (date < latest)
            throw new ArgumentException($"A change cannot start before the latest one, of {latest:yyyy-MM-dd}");
        return date;
    }

    public Task<bool> IsDirectManagerAsync(int managerId, int employeeId, CancellationToken cancellationToken = default) =>
        GetActiveAndEnabledEntities().AnyAsync(e => e.Id == employeeId && e.ManagerId == managerId, cancellationToken);

    public async Task<PagedResult<Employee>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, int? departmentId = null, int? positionId = null, string? employmentStatus = null, DateTime? hireDateFrom = null, DateTime? hireDateTo = null, string? firstName = null, string? lastName = null, string? email = null, string? employeeNumber = null, string? phone = null, bool? isManager = null, string? sortBy = null, bool sortDescending = false, int? knownTotalCount = null, CancellationToken cancellationToken = default)
    {
        // Count on base query without includes to avoid heavy JOINs and timeout (same filters, no cartesian explosion)
        var countQuery = GetActiveAndEnabledEntities();
        countQuery = ApplySearchFilters(countQuery, searchTerm, departmentId, positionId, employmentStatus, hireDateFrom, hireDateTo, firstName, lastName, email, employeeNumber, phone, isManager);
        var totalCount = knownTotalCount ?? await countQuery.CountAsync(cancellationToken);

        if (totalCount == 0)
        {
            return new PagedResult<Employee>([], totalCount, pageNumber, pageSize);
        }

        // Data query: keep list queries lightweight (avoid Include(Contracts) which can explode query cost)
        var query = GetActiveAndEnabledEntities()
            .AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.Manager)
            .AsSplitQuery();

        query = ApplySearchFilters(query, searchTerm, departmentId, positionId, employmentStatus, hireDateFrom, hireDateTo, firstName, lastName, email, employeeNumber, phone, isManager);
        query = ApplySorting(query, sortBy, sortDescending);

        var employees = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Employee>(employees, totalCount, pageNumber, pageSize);
    }

    public async Task<List<Employee>> GetManagersAsync(string? searchTerm, int? excludeEmployeeId, int maxResults, CancellationToken cancellationToken = default)
    {
        // Start from active & enabled employees only, no includes to keep query lightweight
        var query = GetActiveAndEnabledEntities()
            .AsNoTracking()
            .Where(e => e.IsManager && e.EmploymentStatus == "Active");

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(e =>
                e.FirstName.Contains(searchTerm) ||
                e.LastName.Contains(searchTerm) ||
                e.EmployeeNumber.Contains(searchTerm));
        }

        if (excludeEmployeeId.HasValue)
        {
            query = query.Where(e => e.Id != excludeEmployeeId.Value);
        }

        // Default ordering by indexed EmployeeNumber
        query = query.OrderBy(e => e.EmployeeNumber);

        return await query
            .Take(maxResults)
            .ToListAsync(cancellationToken);
    }


    #region Private Helper Methods

    private static IQueryable<Employee> ApplySearchFilters(IQueryable<Employee> query, string? searchTerm, int? departmentId, int? positionId, string? employmentStatus, DateTime? hireDateFrom, DateTime? hireDateTo, string? firstName = null, string? lastName = null, string? email = null, string? employeeNumber = null, string? phone = null, bool? isManager = null)
    {
        // General search term (searches across multiple fields)
        if (!string.IsNullOrEmpty(searchTerm))
        {
            // Both sides in upper case, so the binary comparison still ignores case
            var upperSearchTerm = searchTerm.ToUpperInvariant();
            query = query.Where(e => EF.Functions.Collate(e.FirstName.ToUpper(), SearchCollation).Contains(upperSearchTerm) ||
                                   EF.Functions.Collate(e.LastName.ToUpper(), SearchCollation).Contains(upperSearchTerm) ||
                                   EF.Functions.Collate(e.EmployeeNumber.ToUpper(), SearchCollation).Contains(upperSearchTerm) ||
                                   EF.Functions.Collate(e.Email.ToUpper(), SearchCollation).Contains(upperSearchTerm));
        }

        // Individual field filters (more specific than searchTerm)
        if (!string.IsNullOrEmpty(firstName))
        {
            query = query.Where(e => e.FirstName.Contains(firstName));
        }

        if (!string.IsNullOrEmpty(lastName))
        {
            query = query.Where(e => e.LastName.Contains(lastName));
        }

        if (!string.IsNullOrEmpty(email))
        {
            query = query.Where(e => e.Email.Contains(email));
        }

        if (!string.IsNullOrEmpty(employeeNumber))
        {
            query = query.Where(e => e.EmployeeNumber.Contains(employeeNumber));
        }

        if (!string.IsNullOrEmpty(phone))
        {
            query = query.Where(e => !string.IsNullOrEmpty(e.PhoneNumber) && e.PhoneNumber.Contains(phone));
        }

        if (isManager.HasValue)
        {
            query = query.Where(e => e.IsManager == isManager.Value);
        }

        if (departmentId.HasValue)
        {
            query = query.Where(e => e.DepartmentId == departmentId.Value);
        }

        if (positionId.HasValue)
        {
            query = query.Where(e => e.PositionId == positionId.Value);
        }

        if (!string.IsNullOrEmpty(employmentStatus))
        {
            query = query.Where(e => e.EmploymentStatus == employmentStatus);
        }

        if (hireDateFrom.HasValue)
        {
            query = query.Where(e => e.HireDate >= hireDateFrom.Value);
        }

        if (hireDateTo.HasValue)
        {
            query = query.Where(e => e.HireDate <= hireDateTo.Value);
        }

        return query;
    }

    private static IQueryable<Employee> ApplySorting(IQueryable<Employee> query, string? sortBy, bool sortDescending)
    {
        return sortBy?.ToLower() switch
        {
            "firstname" => sortDescending ? query.OrderByDescending(e => e.FirstName) : query.OrderBy(e => e.FirstName),
            "lastname" => sortDescending ? query.OrderByDescending(e => e.LastName) : query.OrderBy(e => e.LastName),
            "employeenumber" => sortDescending ? query.OrderByDescending(e => e.EmployeeNumber) : query.OrderBy(e => e.EmployeeNumber),
            "email" => sortDescending ? query.OrderByDescending(e => e.Email) : query.OrderBy(e => e.Email),
            "hiredate" => sortDescending ? query.OrderByDescending(e => e.HireDate) : query.OrderBy(e => e.HireDate),
            "employmentsstatus" => sortDescending ? query.OrderByDescending(e => e.EmploymentStatus) : query.OrderBy(e => e.EmploymentStatus),
            "department" => sortDescending ? query.OrderByDescending(e => e.Department!.Name) : query.OrderBy(e => e.Department!.Name),
            "position" => sortDescending ? query.OrderByDescending(e => e.Position!.Title) : query.OrderBy(e => e.Position!.Title),
            _ => query.OrderBy(e => e.EmployeeNumber) // default to sort by indexed employee number
        };
    }

    /// <summary>
    /// Get an employee with two levels of managers, the colleagues of the same manager and the direct reports
    /// </summary>
    public async Task<EmployeeHierarchyDto?> GetHierarchyAsync(int id, CancellationToken cancellationToken = default)
    {
        var employee = await SelectHierarchy(e => e.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (employee == null)
        {
            return null;
        }

        employee.Subordinates = await SelectHierarchy(e => e.ManagerId == id && e.EmploymentStatus == "Active")
            .ToListAsync(cancellationToken);

        if (employee.ManagerId is not int managerId)
        {
            return employee;
        }

        var manager = await SelectHierarchy(e => e.Id == managerId).FirstOrDefaultAsync(cancellationToken);
        if (manager == null)
        {
            return employee;
        }

        // The employee is part of the team, even when not active
        manager.Subordinates = await SelectHierarchy(e => e.ManagerId == managerId && (e.EmploymentStatus == "Active" || e.Id == id))
            .ToListAsync(cancellationToken);
        if (manager.ManagerId is int upperManagerId)
        {
            manager.Manager = await SelectHierarchy(e => e.Id == upperManagerId).FirstOrDefaultAsync(cancellationToken);
        }

        employee.Manager = manager;
        employee.TopManagerId = await GetTopManagerIdAsync(id, manager, cancellationToken);
        return employee;
    }

    private IQueryable<EmployeeHierarchyDto> SelectHierarchy(Expression<Func<Employee, bool>> filter)
    {
        var employees = GetActiveAndEnabledEntities();

        return employees
            .Where(filter)
            .OrderBy(e => e.LastName)
            .ThenBy(e => e.FirstName)
            .ThenBy(e => e.Id)
            .Select(e => new EmployeeHierarchyDto
            {
                Id = e.Id,
                FirstName = e.FirstName,
                LastName = e.LastName,
                EmployeeNumber = e.EmployeeNumber,
                Email = e.Email,
                PositionTitle = e.Position!.Title,
                DepartmentName = e.Department!.Name,
                Avatar = e.Avatar,
                IsManager = e.IsManager,
                EmploymentStatus = e.EmploymentStatus,
                ManagerId = e.ManagerId,
                DirectReportCount = employees.Count(s => s.ManagerId == e.Id && s.EmploymentStatus == "Active")
            });
    }

    private async Task<int> GetTopManagerIdAsync(int employeeId, EmployeeHierarchyDto manager, CancellationToken cancellationToken)
    {
        var topId = manager.Id;
        var nextId = manager.ManagerId;
        var visited = new HashSet<int> { employeeId, topId }; // Prevent circular references

        while (nextId is int upperId && visited.Add(upperId))
        {
            var upper = await GetActiveAndEnabledEntities()
                .Where(e => e.Id == upperId)
                .Select(e => new { e.ManagerId })
                .FirstOrDefaultAsync(cancellationToken);
            if (upper == null)
            {
                break;
            }

            topId = upperId;
            nextId = upper.ManagerId;
        }

        return topId;
    }

    #endregion

    public async Task<EmployeeStatisticsDto> GetStatisticsAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        const int topCount = 10;
        var today = now.Date;
        var recentFrom = today.AddDays(-90);
        var employees = GetActiveAndEnabledEntities().AsNoTracking();

        // Every query below reads the table once and returns one row per group, never single employees.
        // Values that are grouped together share a query; the totals are added up in memory.
        var work = await employees
            .GroupBy(e => new { e.EmploymentStatus, e.EmploymentType, e.WorkingHoursPerWeek })
            .Select(g => new { g.Key, Count = g.Count(), Managers = g.Count(e => e.IsManager) })
            .ToListAsync(cancellationToken);

        var salaries = await employees
            .GroupBy(e => new
            {
                Department = e.Department!.Name,
                Currency = e.CurrentSalary > 0 ? e.SalaryCurrency ?? "" : null,
                Range = e.CurrentSalary < 50_000 ? 0
                    : e.CurrentSalary < 100_000 ? 1
                    : e.CurrentSalary < 150_000 ? 2
                    : e.CurrentSalary < 200_000 ? 3 : 4
            })
            .Select(g => new
            {
                g.Key.Department,
                g.Key.Currency,
                g.Key.Range,
                Count = g.Count(),
                Sum = g.Sum(e => e.CurrentSalary) ?? 0,
                Minimum = g.Min(e => e.CurrentSalary) ?? 0,
                Maximum = g.Max(e => e.CurrentSalary) ?? 0
            })
            .ToListAsync(cancellationToken);

        var positions = await employees
            .GroupBy(e => e.Position!.Title)
            .Select(g => new { Name = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var places = await employees
            .GroupBy(e => new { e.City, e.Country })
            .Select(g => new { g.Key.City, g.Key.Country, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var hires = await employees
            .Where(e => e.HireDate <= today)
            .GroupBy(e => new { e.HireDate.Year, e.HireDate.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                Count = g.Count(),
                Employed = g.Count(e => e.EmploymentStatus != "Terminated")
            })
            .ToListAsync(cancellationToken);

        var recentHires = await employees
            .Where(e => e.HireDate >= recentFrom && e.HireDate <= today)
            .OrderByDescending(e => e.HireDate).ThenByDescending(e => e.Id)
            .Take(topCount)
            .Select(e => new RecentHireDto(e.Id, e.FirstName + " " + e.LastName, e.Department!.Name, e.Position!.Title, e.HireDate))
            .ToListAsync(cancellationToken);

        var expiringTo = today.AddDays(90);
        var contracts = await _context.Contracts
            .Where(c => !c.IsDeleted && c.Status == "Active" && !c.Employee.IsDeleted && c.Employee.IsActive)
            .GroupBy(c => c.ContractType)
            .Select(g => new
            {
                Type = g.Key,
                Count = g.Count(),
                Expiring = g.Count(c => c.EndDate >= today && c.EndDate <= expiringTo)
            })
            .ToListAsync(cancellationToken);

        // The largest groups, adding up the rows with the same name
        static List<NamedCountDto> Largest(IEnumerable<(string? Name, int Count)> rows, int take = int.MaxValue) => rows
            .GroupBy(r => r.Name ?? string.Empty)
            .Select(g => new NamedCountDto(g.Key, g.Sum(r => r.Count)))
            .OrderByDescending(r => r.Count).ThenBy(r => r.Name)
            .Take(take)
            .ToList();

        var employed = hires.Sum(h => h.Employed);
        var months = hires.Sum(h => (long)h.Employed * MonthsBetween(h.Year, h.Month));

        return new EmployeeStatisticsDto
        {
            GeneratedAt = now,
            Total = work.Sum(w => w.Count),
            Managers = work.Sum(w => w.Managers),
            DepartmentCount = salaries.Where(s => s.Department != null).Select(s => s.Department).Distinct().Count(),
            AverageTenureYears = employed == 0 ? 0 : Math.Round(months / 12m / employed, 1),
            Statuses = Largest(work.Select(w => ((string?)w.Key.EmploymentStatus, w.Count))),
            EmploymentTypes = Largest(work.Select(w => ((string?)w.Key.EmploymentType, w.Count))),
            WorkingHours = Largest(work.Select(w => (w.Key.WorkingHoursPerWeek?.ToString(), w.Count))),
            Departments = Largest(salaries.Select(s => ((string?)s.Department, s.Count)), topCount),
            Positions = Largest(positions.Select(p => ((string?)p.Name, p.Count)), topCount),
            HiresByMonth = Enumerable.Range(0, 12)
                .Select(i => new DateTime(today.Year, today.Month, 1).AddMonths(i - 11))
                .Select(m => new MonthlyHiresDto(m.Year, m.Month,
                    hires.FirstOrDefault(h => h.Year == m.Year && h.Month == m.Month)?.Count ?? 0))
                .ToList(),
            RecentHires = recentHires,
            Personal = new PersonalStatisticsDto
            {
                Cities = Largest(places.Select(p => ((string?)p.City, p.Count)), topCount),
                Countries = Largest(places.Select(p => ((string?)p.Country, p.Count)), topCount),
                ContractTypes = Largest(contracts.Select(c => ((string?)c.Type, c.Count))),
                ExpiringContracts = contracts.Sum(c => c.Expiring),
                Salaries = salaries
                    .Where(s => s.Currency != null)
                    .GroupBy(s => s.Currency!)
                    .Select(currency => new SalaryStatisticsDto
                    {
                        Currency = currency.Key,
                        Count = currency.Sum(s => s.Count),
                        Average = Math.Round(currency.Sum(s => s.Sum) / currency.Sum(s => s.Count)),
                        Minimum = currency.Min(s => s.Minimum),
                        Maximum = currency.Max(s => s.Maximum),
                        Ranges = Enumerable.Range(0, 5)
                            .Select(range => new SalaryRangeDto(range * 50_000, range == 4 ? null : (range + 1) * 50_000,
                                currency.Where(s => s.Range == range).Sum(s => s.Count)))
                            .ToList(),
                        Departments = currency
                            .GroupBy(s => (string?)s.Department ?? string.Empty)
                            .Select(d => new DepartmentSalaryDto(d.Key, d.Sum(s => s.Count),
                                Math.Round(d.Sum(s => s.Sum) / d.Sum(s => s.Count)), d.Min(s => s.Minimum), d.Max(s => s.Maximum)))
                            .OrderByDescending(d => d.Average).ThenBy(d => d.Name)
                            .Take(topCount)
                            .ToList()
                    })
                    .OrderByDescending(s => s.Count).ThenBy(s => s.Currency)
                    .ToList()
            }
        };

        int MonthsBetween(int year, int month) => (today.Year - year) * 12 + today.Month - month;
    }
}
