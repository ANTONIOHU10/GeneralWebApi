using System.Globalization;
using System.Linq.Expressions;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

/// <summary>
/// The past is calculated from the hire and termination dates and the employment history. Employees without a
/// history always had the values of today: the database counts them by month. The few with one are read one by one
/// </summary>
public class WorkforceTrendRepository : IWorkforceTrendRepository
{
    private const int MonthCount = 36;

    // More could not be told apart in a chart
    private const int LargestCount = 7;

    // Who has one of these and no termination date left on a day nobody knows, and cannot be counted
    private static readonly string[] LeftStatuses = ["Terminated", "Inactive", "Retired"];

    private readonly ApplicationDbContext _context;

    public WorkforceTrendRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<WorkforceTrendDto> GetAsync(WorkforceTrendFilter filter, DateTime now, CancellationToken cancellationToken = default)
    {
        var today = now.Date;
        var start = new DateTime(today.Year, today.Month, 1).AddMonths(1 - MonthCount);
        // Months are numbers that go on after December: the first one of the result is 0, all before it are -1
        var first = start.Year * 12 + start.Month;

        var employees = _context.Employees.AsNoTracking().Where(e => !e.IsDeleted && e.IsActive);
        var employed = employees.Where(e => e.HireDate <= today
            && (e.TerminationDate > today || (e.TerminationDate == null && !LeftStatuses.Contains(e.EmploymentStatus))));

        var currency = await employed.Where(e => e.CurrentSalary > 0 && e.SalaryCurrency != null)
            .GroupBy(e => e.SalaryCurrency)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => g.Key)
            .FirstOrDefaultAsync(cancellationToken);

        var filtered = filter.City == null ? employees : employees.Where(e => e.City == filter.City);
        var inDepartment = filter.DepartmentId == null ? filtered : filtered.Where(e => e.DepartmentId == filter.DepartmentId);
        var groups = new Dictionary<string, Figures>(StringComparer.OrdinalIgnoreCase);

        if (filter.Split == WorkforceSplit.BenefitType)
        {
            await AddBenefitsAsync();
            return await CreateResultAsync();
        }

        // 1. Employees without a history
        var unchanged = Select(inDepartment.Where(e => e.HireDate <= today
            && !(e.TerminationDate == null && LeftStatuses.Contains(e.EmploymentStatus))
            && !_context.EmploymentChanges.Any(c => c.EmployeeId == e.Id && !c.IsDeleted)), filter.Split);

        var hires = await unchanged
            .GroupBy(p => new { p.Key, Month = p.HireDate < start ? -1 : p.HireDate.Year * 12 + p.HireDate.Month - first })
            .Select(g => new
            {
                g.Key.Key,
                g.Key.Month,
                Count = g.Count(),
                Paid = g.Count(p => p.Salary > 0 && p.Currency == currency),
                Salary = g.Sum(p => p.Salary > 0 && p.Currency == currency ? p.Salary : 0) ?? 0
            })
            .ToListAsync(cancellationToken);
        foreach (var row in hires)
        {
            var figures = Group(row.Key);
            figures.Employ(row.Month, MonthCount, row.Count, row.Paid, row.Salary);
            if (row.Month >= 0)
                figures.Hires[row.Month] += row.Count;
        }

        var leavers = await unchanged
            .Where(p => p.TerminationDate <= today)
            .GroupBy(p => new { p.Key, Month = p.TerminationDate < start ? -1 : p.TerminationDate!.Value.Year * 12 + p.TerminationDate.Value.Month - first })
            .Select(g => new
            {
                g.Key.Key,
                g.Key.Month,
                Count = g.Count(),
                Paid = g.Count(p => p.Salary > 0 && p.Currency == currency),
                Salary = g.Sum(p => p.Salary > 0 && p.Currency == currency ? p.Salary : 0) ?? 0
            })
            .ToListAsync(cancellationToken);
        foreach (var row in leavers)
        {
            var figures = Group(row.Key);
            figures.Employ(row.Month, MonthCount, -row.Count, -row.Paid, -row.Salary);
            if (row.Month >= 0)
                figures.Leavers[row.Month] += row.Count;
        }

        // 2. Employees with a history, whose department, type and salary depend on the day
        var history = await (
            from change in _context.EmploymentChanges
            join employee in filtered on change.EmployeeId equals employee.Id
            where !change.IsDeleted && employee.HireDate <= today
            orderby change.EmployeeId, change.EffectiveDate, change.Id // Null, the first row, comes before every day
            select new
            {
                change.EmployeeId, change.EffectiveDate, change.DepartmentId, change.EmploymentType, change.EmploymentStatus,
                change.Salary, change.SalaryCurrency, employee.HireDate, employee.TerminationDate, employee.City
            }).ToListAsync(cancellationToken);
        foreach (var changes in history.GroupBy(c => c.EmployeeId).Select(g => g.ToList()))
        {
            var last = changes[^1];
            var left = last.TerminationDate;
            if (left == null && LeftStatuses.Contains(last.EmploymentStatus))
            {
                // The day on which the status changed, if it is known
                var stayed = changes.FindLastIndex(c => !LeftStatuses.Contains(c.EmploymentStatus));
                if (changes[stayed + 1].EffectiveDate is not DateOnly day)
                    continue;
                left = day.ToDateTime(TimeOnly.MinValue);
            }
            if (left > today)
                left = null;

            // The figures of the group to which the employee belonged on a day, null if another department
            Figures? GroupOn(DateTime date, out decimal salary)
            {
                var day = DateOnly.FromDateTime(date);
                var state = changes.FindLast(c => c.EffectiveDate == null || c.EffectiveDate <= day) ?? changes[0];
                salary = state.SalaryCurrency == currency ? state.Salary ?? 0 : 0;
                if (filter.DepartmentId != null && state.DepartmentId != filter.DepartmentId)
                    return null;
                return Group(filter.Split switch
                {
                    WorkforceSplit.Department => state.DepartmentId?.ToString(CultureInfo.InvariantCulture),
                    WorkforceSplit.City => state.City,
                    _ => state.EmploymentType
                });
            }

            var hired = Math.Max(MonthOf(last.HireDate), -1);
            var gone = left == null ? MonthCount : Math.Max(MonthOf(left.Value), -1);
            if (hired >= 0 && GroupOn(last.HireDate, out _) is { } hiredBy)
                hiredBy.Hires[hired]++;
            if (left != null && gone >= 0 && GroupOn(left.Value, out _) is { } leftBy)
                leftBy.Leavers[gone]++;
            for (var month = hired; month < gone; month++)
            {
                var end = start.AddMonths(month + 1).AddDays(-1);
                if (GroupOn(end > today ? today : end, out var salary) is { } figures)
                    figures.Employ(month, month + 1, 1, salary > 0 ? 1 : 0, salary);
            }
        }

        // 3. Leave, contracts and benefits, in the present group of the employee
        var people = Select(inDepartment, filter.Split);
        var (firstDay, lastDay) = (DateOnly.FromDateTime(start), DateOnly.FromDateTime(today));
        var leave = await (
            from request in _context.LeaveRequests
            join person in people on request.EmployeeId equals person.Id
            where !request.IsDeleted && request.Status == LeaveStatuses.Approved && request.StartDate >= firstDay && request.StartDate <= lastDay
            group request by new { person.Key, Month = request.StartDate.Year * 12 + request.StartDate.Month - first } into g
            select new { g.Key.Key, g.Key.Month, Days = g.Sum(r => r.WorkingDays) }).ToListAsync(cancellationToken);
        foreach (var row in leave)
            Group(row.Key).LeaveDays[row.Month] += row.Days;

        var until = start.AddMonths(MonthCount);
        var contracts = await (
            from contract in _context.Contracts
            join person in people on contract.EmployeeId equals person.Id
            where !contract.IsDeleted && (contract.Status == "Active" || contract.Status == "Expired")
                && contract.EndDate >= start && contract.EndDate < until
            group contract by new { person.Key, Month = contract.EndDate!.Value.Year * 12 + contract.EndDate.Value.Month - first } into g
            select new { g.Key.Key, g.Key.Month, Count = g.Count() }).ToListAsync(cancellationToken);
        foreach (var row in contracts)
            Group(row.Key).EndingContracts[row.Month] += row.Count;

        await AddBenefitsAsync();
        return await CreateResultAsync();

        async Task<WorkforceTrendDto> CreateResultAsync() => new()
        {
            GeneratedAt = now,
            FirstYear = start.Year,
            FirstMonth = start.Month,
            SalaryCurrency = currency,
            Groups = await NameGroupsAsync(groups, employed, filter, cancellationToken)
        };

        async Task AddBenefitsAsync()
        {
            var until = DateOnly.FromDateTime(today);
            var benefits =
                from benefit in _context.EmployeeBenefits
                join person in Select(inDepartment, filter.Split) on benefit.EmployeeId equals person.Id
                where !benefit.IsDeleted && benefit.Currency == currency && benefit.StartDate <= until
                select new
                {
                    Key = filter.Split == WorkforceSplit.BenefitType ? benefit.BenefitTypeId.ToString() : person.Key,
                    benefit.BenefitType.Kind, benefit.Amount, benefit.Quantity, benefit.EndDate, person.TerminationDate,
                    Month = benefit.StartDate.Year * 12 + benefit.StartDate.Month - first
                };

            var paid = await benefits
                .Where(b => b.Kind != BenefitKinds.Monthly && b.Month >= 0)
                .GroupBy(b => new { b.Key, b.Month })
                .Select(g => new { g.Key.Key, g.Key.Month, Amount = g.Sum(b => b.Amount * (b.Quantity ?? 1)) })
                .ToListAsync(cancellationToken);
            foreach (var row in paid)
                Group(row.Key).Benefits[row.Month] += row.Amount;

            // The first and the last month count as whole ones, and nobody gets it after leaving
            var monthly = await benefits
                .Where(b => b.Kind == BenefitKinds.Monthly)
                .GroupBy(b => new
                {
                    b.Key,
                    b.Month,
                    End = b.EndDate == null ? (int?)null : b.EndDate.Value.Year * 12 + b.EndDate.Value.Month - first,
                    Left = b.TerminationDate == null ? (int?)null : b.TerminationDate.Value.Year * 12 + b.TerminationDate.Value.Month - first
                })
                .Select(g => new { g.Key.Key, g.Key.Month, g.Key.End, g.Key.Left, Amount = g.Sum(b => b.Amount) })
                .ToListAsync(cancellationToken);
            foreach (var row in monthly)
            {
                var last = Math.Min(MonthCount - 1, Math.Min(row.End ?? MonthCount, row.Left ?? MonthCount));
                for (var month = Math.Max(row.Month, 0); month <= last; month++)
                    Group(row.Key).Benefits[month] += row.Amount;
            }
        }

        int MonthOf(DateTime date) => date.Year * 12 + date.Month - first;

        Figures Group(string? key)
        {
            key = filter.Split == WorkforceSplit.None ? string.Empty : key?.Trim() ?? string.Empty;
            return groups.TryGetValue(key, out var figures) ? figures : groups[key] = new Figures();
        }
    }

    /// <summary>
    /// Only the largest groups stay on their own
    /// </summary>
    private async Task<List<WorkforceTrendGroupDto>> NameGroupsAsync(Dictionary<string, Figures> groups, IQueryable<Employee> employed,
        WorkforceTrendFilter filter, CancellationToken cancellationToken)
    {
        if (filter.Split == WorkforceSplit.None)
            return [groups.GetValueOrDefault(string.Empty, new Figures()).ToDto(string.Empty, 0)];
        if (filter.Split == WorkforceSplit.BenefitType)
        {
            // In the order of the list, which no filter changes
            var types = await _context.BenefitTypes.OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
                .Select(t => new { t.Id, Name = t.Key ?? t.Name }).ToListAsync(cancellationToken);
            return CreateGroups(groups, types.Take(LargestCount).Select(t => (t.Id.ToString(CultureInfo.InvariantCulture), t.Name)));
        }
        if (filter.Split == WorkforceSplit.Department && filter.DepartmentId != null)
            employed = employed.Where(e => e.DepartmentId == filter.DepartmentId);

        // Without the other filters, so that a group keeps its place and its color
        var largest = await Select(employed, filter.Split)
            .GroupBy(p => p.Key)
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Take(LargestCount)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        var names = new Dictionary<string, string>();
        if (filter.Split == WorkforceSplit.Department)
        {
            var ids = largest.Where(k => !string.IsNullOrEmpty(k)).Select(k => int.Parse(k!, CultureInfo.InvariantCulture)).ToList();
            names = await _context.Departments.Where(d => ids.Contains(d.Id))
                .ToDictionaryAsync(d => d.Id.ToString(CultureInfo.InvariantCulture), d => d.Name, cancellationToken);
        }

        return CreateGroups(groups, largest.Select(k => k?.Trim() ?? string.Empty).Select(key => (key, names.GetValueOrDefault(key, key))));
    }

    /// <summary>
    /// The named groups that have figures, and all others together
    /// </summary>
    private static List<WorkforceTrendGroupDto> CreateGroups(Dictionary<string, Figures> groups, IEnumerable<(string Key, string Name)> largest)
    {
        var result = new List<WorkforceTrendGroupDto>();
        foreach (var (rank, (key, name)) in largest.Index())
        {
            if (groups.Remove(key, out var figures))
                result.Add(figures.ToDto(name, rank));
        }
        if (groups.Count > 0)
        {
            var others = new Figures();
            foreach (var figures in groups.Values)
                others.Add(figures);
            result.Add(others.ToDto(string.Empty, null));
        }
        return result;
    }

    // Without a split the type is read too: SQL Server cannot group by a constant, and there are only a few types
    private static IQueryable<Person> Select(IQueryable<Employee> employees, WorkforceSplit split)
    {
        Expression<Func<Employee, Person>> person = split switch
        {
            WorkforceSplit.Department => e => new Person
            {
                Id = e.Id, HireDate = e.HireDate, TerminationDate = e.TerminationDate, Salary = e.CurrentSalary, Currency = e.SalaryCurrency,
                Key = e.DepartmentId.ToString()
            },
            WorkforceSplit.City => e => new Person
            {
                Id = e.Id, HireDate = e.HireDate, TerminationDate = e.TerminationDate, Salary = e.CurrentSalary, Currency = e.SalaryCurrency,
                Key = e.City
            },
            _ => e => new Person
            {
                Id = e.Id, HireDate = e.HireDate, TerminationDate = e.TerminationDate, Salary = e.CurrentSalary, Currency = e.SalaryCurrency,
                Key = e.EmploymentType
            }
        };
        return employees.Select(person);
    }

    private sealed class Person
    {
        public int Id { get; init; }
        public DateTime HireDate { get; init; }
        public DateTime? TerminationDate { get; init; }
        public decimal? Salary { get; init; }
        public string? Currency { get; init; }
        public string? Key { get; init; }
    }

    private sealed class Figures
    {
        // With one place for the time before the first month
        private readonly int[] _headcount = new int[MonthCount + 1];
        private readonly int[] _paid = new int[MonthCount + 1];
        private readonly decimal[] _salary = new decimal[MonthCount + 1];

        public int[] Hires { get; } = new int[MonthCount];
        public int[] Leavers { get; } = new int[MonthCount];
        public decimal[] LeaveDays { get; } = new decimal[MonthCount];
        public int[] EndingContracts { get; } = new int[MonthCount];
        public decimal[] Benefits { get; } = new decimal[MonthCount];

        /// <summary>
        /// Add employees, or take them away, from one month until before another
        /// </summary>
        public void Employ(int from, int until, int count, int paid, decimal salary)
        {
            for (var month = from; month < until; month++)
            {
                _headcount[month + 1] += count;
                _paid[month + 1] += paid;
                _salary[month + 1] += salary;
            }
        }

        public void Add(Figures other)
        {
            for (var i = 0; i <= MonthCount; i++)
                Employ(i - 1, i, other._headcount[i], other._paid[i], other._salary[i]);
            for (var i = 0; i < MonthCount; i++)
            {
                Hires[i] += other.Hires[i];
                Leavers[i] += other.Leavers[i];
                LeaveDays[i] += other.LeaveDays[i];
                EndingContracts[i] += other.EndingContracts[i];
                Benefits[i] += other.Benefits[i];
            }
        }

        public WorkforceTrendGroupDto ToDto(string name, int? rank) => new()
        {
            Name = name,
            Rank = rank,
            Headcount = _headcount,
            Hires = Hires,
            Leavers = Leavers,
            LeaveDays = LeaveDays,
            SalarySum = _salary[1..],
            SalaryCount = _paid[1..],
            EndingContracts = EndingContracts,
            Benefits = Benefits
        };
    }
}
