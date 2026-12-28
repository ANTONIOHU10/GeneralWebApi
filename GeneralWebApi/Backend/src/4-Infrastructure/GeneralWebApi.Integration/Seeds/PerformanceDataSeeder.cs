using System.Data;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.Integration.Context;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GeneralWebApi.Integration.Seeds;

/// <summary>
/// A big invented company, to measure how fast the pages are (perf/measure.mjs). For each employee about 1.5 contracts,
/// 5 leave requests and 50 rows of the audit log. The same number of employees always gives the same data, apart from
/// the dates, so that two measurements can be compared.
/// </summary>
public class PerformanceDataSeeder
{
    private const int AuditLogsPerEmployee = 50;

    private static readonly string[] Areas =
        ["Operations", "Sales", "Engineering", "Customer Support", "Logistics", "Finance", "Marketing", "Human Resources", "Purchasing", "Legal"];

    private static readonly string[] Teams = ["Italy", "Europe", "Planning", "Services", "Projects"];

    private static readonly (string Title, int Level, decimal Salary)[] Jobs =
        [("Director", 1, 95000), ("Manager", 2, 62000), ("Senior Specialist", 3, 44000), ("Specialist", 4, 33000), ("Assistant", 5, 25000)];

    private static readonly string[] FirstNames =
    [
        "Anna", "Marco", "Giulia", "Luca", "Sara", "Andrea", "Chiara", "Matteo", "Elena", "Davide", "Francesca", "Paolo", "Laura", "Simone", "Marta",
        "Stefano", "Silvia", "Federico", "Valentina", "Alessandro", "Ilaria", "Roberto", "Nicolò", "Beatrice", "Yuki", "Omar", "Camille", "Ana", "Kevin", "Noemi"
    ];

    private static readonly string[] LastNames =
    [
        "Rossi", "Russo", "Ferrari", "Esposito", "Bianchi", "Romano", "Colombo", "Ricci", "Marino", "Greco", "Bruno", "Gallo", "Conti", "De Luca", "Costa",
        "Giordano", "Mancini", "Rizzo", "Lombardi", "Moretti", "Barbieri", "Fontana", "Santoro", "Mariani", "Rinaldi", "Caruso", "Ferrara", "Galli", "Martini", "Leone",
        "Longo", "Gentile", "Martinelli", "Vitale", "Lombardo", "Serra", "Coppola", "De Santis", "D'Angelo", "Marchetti", "Parisi", "Villa", "Conte", "Ferraro", "Ferri",
        "Fabbri", "Bianco", "Marini", "Grasso", "Valentini"
    ];

    private static readonly (string City, string PostalCode)[] Places =
        [("Milano", "20121"), ("Roma", "00184"), ("Torino", "10123"), ("Bologna", "40121"), ("Napoli", "80133"), ("Verona", "37121"), ("Bari", "70121")];

    private readonly DateTime _today = DateTime.Today;
    private readonly Random _random = new(20260101);
    private readonly ApplicationDbContext _db;
    private readonly List<Position> _positions = [];

    private PerformanceDataSeeder(ApplicationDbContext db) => _db = db;

    /// <summary>
    /// Only for a database without employees, and in one transaction: there is all of it or nothing
    /// </summary>
    public static async Task SeedAsync(ApplicationDbContext db, int employees)
    {
        if (await db.Employees.AnyAsync()) return;

        var users = await db.Users.ToDictionaryAsync(u => u.Name);
        if (!users.TryGetValue("admin", out var admin) || !users.TryGetValue("manager", out var manager) || !users.TryGetValue("user", out var user))
            return; // Somebody must be able to sign in

        employees = Math.Max(employees, 100); // Fewer make no company
        var timeout = db.Database.GetCommandTimeout();
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
        try
        {
            // EF Core already has a transaction when this runs with the migrations
            await using var transaction = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync() : null;

            var seeder = new PerformanceDataSeeder(db);
            var people = seeder.CreatePeople(employees);
            db.AddRange(seeder._positions); // With their departments
            await db.SaveChangesAsync();
            foreach (var person in people)
                (person.PositionId, person.DepartmentId) = (person.Position!.Id, person.Department!.Id);
            await seeder.InsertAsync(people);

            (admin.EmployeeId, manager.EmployeeId) = (people[1].Id, people[2].Id);
            user.EmployeeId = people.FindLast(p => p.TerminationDate == null)!.Id;
            await db.SaveChangesAsync();

            var approvals = new List<ContractApproval>();
            await seeder.InsertAsync(seeder.CreateContracts(people, approvals, admin.Id.ToString(), manager.Id.ToString()));
            await seeder.InsertAsync(approvals);
            await seeder.InsertAsync(approvals.SelectMany(a => a.ApprovalSteps));

            var balances = new List<LeaveBalance>();
            await seeder.InsertAsync(seeder.CreateLeave(people, balances, manager.Id.ToString()));
            await seeder.InsertAsync(balances);
            var types = await db.BenefitTypes.Where(t => t.Key != null).ToDictionaryAsync(t => t.Key!, t => t.Id);
            await seeder.InsertAsync(seeder.CreateBenefits(people, types));
            var projects = seeder.CreateProjects(people.Count);
            await seeder.InsertAsync(projects);
            await seeder.InsertAsync(CreateAssignments(people, projects));
            await seeder.AddAuditLogsAsync(employees * AuditLogsPerEmployee, admin.Id, manager.Id, user.Id);

            if (transaction != null)
                await transaction.CommitAsync();
        }
        finally
        {
            db.Database.SetCommandTimeout(timeout);
        }
    }

    /// <summary>
    /// Copies the rows with the columns that EF Core knows, because SaveChanges needs minutes for so many. The tables
    /// are empty, so the rows get their keys here, from 1, before others refer to them
    /// </summary>
    private async Task InsertAsync<T>(IEnumerable<T> rows) where T : BaseEntity
    {
        var entity = _db.Model.FindEntityType(typeof(T))!;
        var columns = entity.GetProperties().Where(p => p.PropertyInfo != null).ToList();
        using var table = new DataTable();
        foreach (var column in columns)
        {
            var type = Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType;
            table.Columns.Add(column.GetColumnName(), type == typeof(DateOnly) ? typeof(DateTime) : type);
        }
        foreach (var row in rows)
        {
            row.Id = table.Rows.Count + 1;
            table.Rows.Add(columns.Select(c => c.PropertyInfo!.GetValue(row) switch
            {
                null => DBNull.Value,
                DateOnly day => day.ToDateTime(TimeOnly.MinValue),
                var value => value
            }).ToArray());
        }

        using var copy = new SqlBulkCopy((SqlConnection)_db.Database.GetDbConnection(), SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.CheckConstraints,
            (SqlTransaction)_db.Database.CurrentTransaction!.GetDbTransaction());
        copy.DestinationTableName = entity.GetTableName();
        copy.BulkCopyTimeout = 600;
        foreach (DataColumn column in table.Columns)
            copy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        await copy.WriteToServerAsync(table);
    }

    /// <summary>
    /// The first person leads the company, then the heads of the areas and of their teams. Each group of ten has its own
    /// manager, so there are up to five levels. The first areas are much bigger than the last ones
    /// </summary>
    private List<Employee> CreatePeople(int count)
    {
        var people = new List<Employee>(count);
        var teams = new List<(Position[] Jobs, Employee Head)>();

        var company = NewDepartment("Management", "D00", null);
        var first = NewPerson(1, NewPosition(company, "D00-1", "Chief Executive Officer", 1, 150000), null);
        people.Add(first);

        for (var area = 0; area < Areas.Length && people.Count < count; area++)
        {
            var department = NewDepartment(Areas[area], $"D{area + 1:00}", null);
            var head = NewPerson(people.Count + 1, NewPosition(department, $"{department.Code}-1", $"{Areas[area]} Director", 1, 95000), first);
            people.Add(head);

            foreach (var (name, number) in Teams.Select((name, index) => (name, index + 1)))
            {
                if (people.Count >= count) break;
                var team = NewDepartment($"{Areas[area]} {name}", $"{department.Code}{number}", department);
                var jobs = Jobs.Select(j => NewPosition(team, $"{team.Code}-{j.Level}", $"{Areas[area]} {j.Title}", j.Level, j.Salary)).ToArray();
                var teamHead = NewPerson(people.Count + 1, jobs[1], head);
                people.Add(teamHead);
                teams.Add((jobs, teamHead));
            }
        }

        var groups = new Dictionary<int, (Employee Manager, int Size)>();
        while (people.Count < count)
        {
            // The square makes the first teams the biggest
            var team = (int)(_random.NextDouble() * _random.NextDouble() * teams.Count);
            var (jobs, head) = teams[team];
            if (!groups.TryGetValue(team, out var group) || group.Size == 10)
            {
                var lead = NewPerson(people.Count + 1, jobs[2], head);
                (lead.IsManager, lead.ManagerRole) = (true, "TeamLead");
                people.Add(lead);
                groups[team] = (lead, 0);
                continue;
            }

            var person = NewPerson(people.Count + 1, jobs[_random.Next(10) switch { < 2 => 2, < 7 => 3, _ => 4 }], group.Manager);
            groups[team] = (group.Manager, group.Size + 1);
            people.Add(person);

            // One in twenty has left, some months ago or years ago
            if (_random.Next(20) == 0 && person.HireDate < _today.AddDays(-400))
            {
                person.TerminationDate = _today.AddDays(-_random.Next(1, (_today - person.HireDate).Days - 200));
                person.EmploymentStatus = "Terminated";
            }
        }
        return people;
    }

    private static Department NewDepartment(string name, string code, Department? parent) => new()
    {
        Name = name, Code = code, Description = "Performance data", ParentDepartment = parent, Level = parent == null ? 1 : 2,
        Path = parent == null ? name : $"{parent.Name}/{name}", CreatedAt = DateTime.UtcNow
    };

    private Position NewPosition(Department department, string code, string title, int level, decimal salary)
    {
        var position = new Position
        {
            Title = title, Code = code, Department = department, Level = level, IsManagement = level <= 2,
            MinSalary = salary * 0.8m, MaxSalary = salary * 1.3m, CreatedAt = DateTime.UtcNow
        };
        _positions.Add(position);
        return position;
    }

    private Employee NewPerson(int number, Position position, Employee? manager)
    {
        var (firstName, lastName) = (Pick(FirstNames), Pick(LastNames));
        var (city, postalCode) = Pick(Places);
        var partTime = _random.Next(8) == 0;
        // More people were hired in the last years than long ago
        var hired = _today.AddDays(-20 - (int)(_random.NextDouble() * _random.NextDouble() * 7000));
        return new Employee
        {
            Id = number, // The same that InsertAsync gives
            FirstName = firstName,
            LastName = lastName,
            EmployeeNumber = $"P{number:0000000}",
            Email = $"p{number}@accordo.example",
            PhoneNumber = $"+39 02 {number:00000000}",
            Position = position,
            Department = position.Department,
            ManagerId = manager?.Id,
            HireDate = hired,
            Address = $"Via Roma {number % 200 + 1}",
            City = city,
            PostalCode = postalCode,
            Country = "Italia",
            TaxCode = $"PERF00A{number:00000000}X", // Nobody is born on the day 00
            CurrentSalary = Math.Round(position.MinSalary!.Value * (1 + (decimal)_random.NextDouble() / 2) / 100) * 100,
            SalaryCurrency = "EUR",
            EmploymentStatus = _random.Next(50) == 0 ? "OnLeave" : "Active",
            EmploymentType = partTime ? "PartTime" : "FullTime",
            WorkingHoursPerWeek = partTime ? 24 : 40,
            IsManager = position.IsManagement,
            ManagerRole = position.IsManagement ? "Manager" : "None",
            CreatedAt = hired
        };
    }

    /// <summary>
    /// Everybody has a contract, and half of the people had a fixed term before it. One in five is still in a fixed term,
    /// and one in sixty waits for the approval
    /// </summary>
    private IEnumerable<Contract> CreateContracts(List<Employee> people, List<ContractApproval> approvals, string adminId, string managerId)
    {
        foreach (var person in people)
        {
            var start = person.HireDate;
            if (_random.Next(2) == 0 && (_today - start).Days > 400 && (person.TerminationDate == null || (person.TerminationDate.Value - start).Days > 190))
            {
                var end = start.AddMonths(6).AddDays(-1);
                yield return NewContract(person, "Fixed", start, end, "Expired");
                start = end.AddDays(1);
            }

            if (person.TerminationDate != null)
            {
                yield return NewContract(person, "Indefinite", start, person.TerminationDate, "Terminated");
                continue;
            }

            Contract contract;
            if (_random.Next(5) == 0)
            {
                // Twelve months, the longest term without a reason
                var end = _today.AddDays(_random.Next(1, 360));
                contract = NewContract(person, "Fixed", end.AddMonths(-12).AddDays(1), end, "Active");
                contract.RenewalReminderDate = end.AddDays(-30);
                if (contract.RenewalReminderDate <= _today)
                    contract.RenewalReminderSentAt = DateTime.UtcNow; // No hundreds of notifications at the start
            }
            else
            {
                contract = NewContract(person, "Indefinite", start, null, "Active");
            }

            var waits = _random.Next(60) == 0;
            if (waits)
                contract.Status = "Pending";
            yield return contract; // Has its key afterwards
            if (waits || _random.Next(4) == 0)
                approvals.Add(NewApproval(contract, approvals.Count + 1, waits, adminId, managerId));
        }
    }

    private static Contract NewContract(Employee person, string type, DateTime start, DateTime? end, string status) => new()
    {
        EmployeeId = person.Id, ContractType = type, StartDate = start, EndDate = end, Status = status, Salary = person.CurrentSalary,
        CollectiveAgreement = "CCNL Commercio e Terziario", JobLevel = "3", ProbationLength = 1, ProbationUnit = ContractProbationUnits.Months,
        Notes = "Performance data", CreatedAt = start.AddDays(-10)
    };

    private ContractApproval NewApproval(Contract contract, int id, bool waits, string adminId, string managerId)
    {
        var requested = waits ? _today.AddDays(-_random.Next(1, 20)) : contract.CreatedAt;
        // Half of those that wait have the first of the two steps behind them
        var firstDone = !waits || _random.Next(2) == 0;
        return new ContractApproval
        {
            ContractId = contract.Id, Status = waits ? "Pending" : "Approved", RequestedBy = adminId, RequestedAt = requested, CreatedAt = requested,
            CurrentApprovalLevel = firstDone ? 2 : 1, MaxApprovalLevel = 2,
            ApprovedBy = waits ? null : adminId, ApprovedAt = waits ? null : requested.AddDays(2),
            ApprovalSteps =
            [
                Step(1, "Department Manager Approval", "Manager", firstDone ? managerId : null),
                Step(2, "HR Approval", "Admin", waits ? null : adminId)
            ]
        };

        ContractApprovalStep Step(int order, string name, string role, string? doneBy) => new()
        {
            ContractApprovalId = id, StepOrder = order, StepName = name, ApproverRole = role, DueDate = requested.AddDays(7 * order), CreatedAt = requested,
            Status = doneBy == null ? "Pending" : "Approved", ProcessedBy = doneBy, ProcessedAt = doneBy == null ? null : requested.AddDays(order)
        };
    }

    /// <summary>
    /// One request in each hundred days, so that none of a person overlap: from more than a year ago to the next months
    /// </summary>
    private IEnumerable<LeaveRequest> CreateLeave(List<Employee> people, List<LeaveBalance> balances, string managerId)
    {
        foreach (var person in people)
        {
            var usedDays = new Dictionary<int, decimal>();
            for (var period = 0; period < 6; period++)
            {
                var day = _today.AddDays(-460 + period * 100 + _random.Next(80));
                if (day < person.HireDate || day.AddDays(7) > person.TerminationDate) continue;

                var start = DateOnly.FromDateTime(day);
                var end = start.AddDays(_random.Next(7));
                var workingDays = LeaveRequest.CountWorkingDays(start, end, []);
                if (workingDays == 0) continue; // A weekend

                var type = _random.Next(10) switch { < 7 => LeaveTypes.Annual, < 9 => LeaveTypes.Sick, _ => LeaveTypes.Unpaid };
                var status = _random.Next(100) switch
                {
                    < 40 when day > _today => LeaveStatuses.Pending,
                    < 85 => LeaveStatuses.Approved,
                    < 93 => LeaveStatuses.Rejected,
                    _ => LeaveStatuses.Cancelled
                };
                if (type == LeaveTypes.Annual && status == LeaveStatuses.Approved)
                    usedDays[start.Year] = usedDays.GetValueOrDefault(start.Year) + workingDays;

                var asked = day.AddDays(-_random.Next(10, 40));
                if (asked > _today) asked = _today;
                yield return new LeaveRequest
                {
                    EmployeeId = person.Id, Type = type, StartDate = start, EndDate = end, WorkingDays = workingDays, Status = status,
                    DecidedBy = status == LeaveStatuses.Pending ? null : managerId, DecidedAt = status == LeaveStatuses.Pending ? null : asked,
                    RejectionReason = status == LeaveStatuses.Rejected ? "Too many people are away" : null, CreatedAt = asked
                };
            }

            foreach (var (year, days) in usedDays)
                balances.Add(new LeaveBalance { EmployeeId = person.Id, Year = year, EntitledDays = 20, UsedDays = days, CreatedAt = DateTime.UtcNow });
        }
    }

    /// <summary>
    /// Meal vouchers of a year for all, an allowance for one in three and a bonus for half of them
    /// </summary>
    private IEnumerable<EmployeeBenefit> CreateBenefits(List<Employee> people, Dictionary<string, int> types)
    {
        // Of its own, so that the other data stays the same
        var random = new Random(20260102);
        var month = DateOnly.FromDateTime(_today).AddDays(1 - _today.Day);
        foreach (var person in people)
        {
            var hired = DateOnly.FromDateTime(person.HireDate);
            var left = person.TerminationDate == null ? DateOnly.MaxValue : DateOnly.FromDateTime(person.TerminationDate.Value);
            for (var ago = 0; ago < 12; ago++)
            {
                var day = month.AddMonths(-ago);
                if (day >= hired && day <= left)
                    yield return New("MealVouchers", day, 8, random.Next(12, 23));
            }
            if (random.Next(3) == 0)
                yield return New("Allowance", hired, random.Next(4, 20) * 10);
            var paid = new DateOnly(_today.Year - 1, 12, 15);
            if (random.Next(2) == 0 && paid >= hired && paid <= left)
                yield return New("Bonus", paid, random.Next(5, 40) * 50);

            EmployeeBenefit New(string type, DateOnly start, decimal amount, int? quantity = null) => new()
            {
                EmployeeId = person.Id, BenefitTypeId = types[type], StartDate = start, Amount = amount, Quantity = quantity,
                Currency = "EUR", CreatedAt = DateTime.UtcNow
            };
        }
    }

    /// <summary>
    /// One for every 50 employees, each two years long
    /// </summary>
    private List<Project> CreateProjects(int people)
    {
        var month = DateOnly.FromDateTime(_today).AddDays(1 - _today.Day);
        return Enumerable.Range(1, Math.Max(people / 50, 1)).Select(number =>
        {
            var start = month.AddMonths(-(number % 18));
            return new Project
            {
                Name = $"Project {number:000}", StartDate = start, EndDate = start.AddYears(2).AddDays(-1), Budget = 1_000_000 + number % 10 * 100_000,
                Currency = "EUR", CreatedAt = DateTime.UtcNow
            };
        }).ToList();
    }

    /// <summary>
    /// Half of the time of everybody
    /// </summary>
    private static IEnumerable<ProjectAssignment> CreateAssignments(List<Employee> people, List<Project> projects) =>
        people.Select((person, i) => (Person: person, Project: projects[i % projects.Count])).Select(x => new ProjectAssignment
        {
            EmployeeId = x.Person.Id, ProjectId = x.Project.Id, Percent = 50, StartDate = x.Project.StartDate, EndDate = x.Project.EndDate,
            CreatedAt = DateTime.UtcNow
        });

    /// <summary>
    /// Two years of changes, the latest last. In SQL, because they are too many to send them one by one
    /// </summary>
    private async Task AddAuditLogsAsync(int count, int adminId, int managerId, int userId)
    {
        var secondsApart = Math.Max(1, 2 * 365 * 24 * 3600 / count);
        var now = DateTime.UtcNow;

        // Much faster than keeping the indexes up to date for every row
        await _db.Database.ExecuteSqlAsync($"""
            DECLARE @off nvarchar(max);
            SELECT @off = STRING_AGG(CAST('ALTER INDEX ' + QUOTENAME(name) + ' ON AuditLogs DISABLE;' AS nvarchar(max)), '')
            FROM sys.indexes WHERE object_id = OBJECT_ID('AuditLogs') AND type_desc = 'NONCLUSTERED';
            EXEC (@off);
            """);
        await _db.Database.ExecuteSqlAsync($"""
            WITH Digits AS (SELECT d FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) AS v(d)),
            Numbers AS (
                SELECT TOP ({count}) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
                FROM Digits a, Digits b, Digits c, Digits d, Digits e, Digits f, Digits g, Digits h),
            Requests AS (
                SELECT n,
                    CHOOSE(n % 7 + 1, 'Employees', 'Contracts', 'Employees', 'LeaveRequests', 'Contracts', 'Tasks', 'Departments') AS Entity,
                    CHOOSE(n % 5 + 1, 'Update', 'Create', 'Update', 'Update', 'Delete') AS Act,
                    CHOOSE(n % 5 + 1, 'PUT', 'POST', 'PUT', 'PUT', 'DELETE') AS Method,
                    CAST(n * 7919 % 10007 + 1 AS varchar(20)) AS EntityId,
                    CASE WHEN n % 50 = 0 THEN 0 ELSE 1 END AS Success
                FROM Numbers)
            INSERT INTO AuditLogs (UserId, UserName, Action, EntityType, EntityId, EntityName, IpAddress, UserAgent, RequestPath, HttpMethod, RequestId,
                Details, NewValues, Severity, Category, IsSuccess, ErrorMessage, DurationMs, CreatedAt, CreatedBy, IsDeleted, Version, IsActive, SortOrder)
            SELECT CHOOSE(n % 3 + 1, {adminId}, {managerId}, {userId}), CHOOSE(n % 3 + 1, 'admin', 'manager', 'user'), Act, Entity, EntityId, '',
                '127.0.0.1', 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)', '/api/v1/' + LOWER(Entity) + '/' + EntityId, Method, CAST(n AS varchar(20)),
                'HTTP ' + Method + ' /api/v1/' + LOWER(Entity) + '/' + EntityId + ' - Status: ' + IIF(Success = 1, '200', '400'),
                IIF(Act = 'Delete', NULL, 'status: Active, notes: ' + REPLICATE('Performance data ', 15)),
                IIF(Success = 1, 'Info', 'Warning'), Entity, Success, IIF(Success = 1, NULL, 'Validation failed'), n % 400,
                DATEADD(SECOND, -({count} - n) * {secondsApart}, {now}), CHOOSE(n % 3 + 1, 'admin', 'manager', 'user'), 0, 1, 1, 0
            FROM Requests
            ORDER BY n
            """);
        await _db.Database.ExecuteSqlAsync($"ALTER INDEX ALL ON AuditLogs REBUILD");
    }

    private T Pick<T>(T[] values) => values[_random.Next(values.Length)];
}
