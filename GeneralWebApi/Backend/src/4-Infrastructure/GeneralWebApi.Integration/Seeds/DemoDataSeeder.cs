using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Budgets;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.Domain.Entities.Settings;
using GeneralWebApi.Domain.Entities.Notifications;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.Domain.Entities.SelfService;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;
using TaskEntity = GeneralWebApi.Domain.Entities.Tasks.Task;

namespace GeneralWebApi.Integration.Seeds;

/// <summary>
/// A small invented company, so that every page has something to show. All dates follow the day of the first start.
/// The people do not exist: their tax codes have the impossible birth day 00.
/// </summary>
public class DemoDataSeeder
{
    private const string Agreement = "CCNL Commercio e Terziario";

    private readonly DateTime _today = DateTime.Today;
    private readonly Dictionary<string, Department> _departments = [];
    private readonly Dictionary<string, Position> _positions = [];
    private readonly Dictionary<string, Employee> _people = [];
    private readonly ApplicationDbContext _db;

    private DemoDataSeeder(ApplicationDbContext db) => _db = db;

    /// <summary>
    /// Only for a database without employees, and saved at once: there is all of it or nothing
    /// </summary>
    public static async Task SeedAsync(ApplicationDbContext db)
    {
        if (await db.Employees.AnyAsync()) return;

        var users = await db.Users.ToDictionaryAsync(u => u.Name);
        if (!users.TryGetValue("admin", out var admin) || !users.TryGetValue("manager", out var manager) || !users.TryGetValue("user", out var user))
            return; // The demo needs the default accounts

        var seeder = new DemoDataSeeder(db);
        seeder.AddCompany();
        seeder.AddPeople();
        (admin.Employee, manager.Employee, user.Employee) = (seeder._people["Ferrari"], seeder._people["Conti"], seeder._people["Moretti"]);
        seeder.AddContracts(admin.Id.ToString(), manager.Id.ToString());
        seeder.AddHistory();
        await seeder.AddBenefitsAsync();
        seeder.AddBudgets(admin.Id.ToString());
        seeder.AddProjects();
        seeder.AddLeave(manager.Id.ToString());
        seeder.AddChecklists(admin.Id, manager.Id);
        seeder.AddContactChanges(admin.Id);
        seeder.AddDocuments();
        seeder.AddTasksAndNotifications(admin.Id.ToString(), manager.Id.ToString(), user.Id.ToString());
        seeder.AddActivity(admin, manager);
        await db.SaveChangesAsync();
    }

    private void AddCompany()
    {
        AddDepartment("MGT", "Management", "Strategy and general management");
        AddDepartment("HR", "Human Resources", "People, contracts and training");
        AddDepartment("ENG", "Engineering", "Design and development of the products");
        AddDepartment("PLT", "Platform", "Cloud infrastructure and internal tools", "ENG");
        AddDepartment("PRD", "Product Development", "Web and mobile applications", "ENG");
        AddDepartment("SAL", "Sales", "Customers and partners in Italy and abroad");
        AddDepartment("MKT", "Marketing", "Brand, events and communication");
        AddDepartment("FIN", "Finance", "Accounting, budget and purchases");
        AddDepartment("SUP", "Customer Support", "Help for the customers");

        AddPosition("CEO", "Chief Executive Officer", "MGT", 1, 95000, 130000, true);
        AddPosition("HRD", "HR Director", "HR", 2, 65000, 85000, true);
        AddPosition("HRS", "HR Specialist", "HR", 4, 28000, 40000);
        AddPosition("CTO", "Head of Engineering", "ENG", 2, 75000, 98000, true);
        AddPosition("PLE", "Platform Engineer", "PLT", 3, 38000, 58000);
        AddPosition("DEV", "Software Developer", "PRD", 4, 30000, 45000);
        AddPosition("SDV", "Senior Software Developer", "PRD", 3, 45000, 62000);
        AddPosition("UXD", "UX Designer", "PRD", 4, 30000, 46000);
        AddPosition("SLD", "Head of Sales", "SAL", 2, 62000, 85000, true);
        AddPosition("ACC", "Account Manager", "SAL", 4, 29000, 46000);
        AddPosition("MKM", "Marketing Manager", "MKT", 2, 48000, 66000, true);
        AddPosition("CNT", "Content Specialist", "MKT", 4, 26000, 36000);
        AddPosition("CFO", "Finance Manager", "FIN", 2, 58000, 78000, true);
        AddPosition("BKK", "Accountant", "FIN", 4, 28000, 40000);
        AddPosition("SPM", "Support Manager", "SUP", 2, 42000, 56000, true);
        AddPosition("SPA", "Support Specialist", "SUP", 5, 24000, 32000);
    }

    private void AddDepartment(string code, string name, string description, string? parent = null)
    {
        var above = parent == null ? null : _departments[parent];
        _departments[code] = new Department
        {
            Code = code, Name = name, Description = description, ParentDepartment = above,
            Level = above == null ? 1 : 2, Path = above == null ? name : $"{above.Name}/{name}", CreatedAt = DateTime.UtcNow
        };
        _db.Add(_departments[code]);
    }

    private void AddPosition(string code, string title, string department, int level, decimal min, decimal max, bool isManagement = false)
    {
        _positions[code] = new Position
        {
            Code = code, Title = title, Department = _departments[department], Level = level,
            MinSalary = min, MaxSalary = max, IsManagement = isManagement, CreatedAt = DateTime.UtcNow
        };
        _db.Add(_positions[code]);
    }

    private void AddPeople()
    {
        // Managers come before the people who report to them
        AddPerson("Elena", "Marchetti", "CEO", null, 118000, 3150);
        AddPerson("Giulia", "Ferrari", "HRD", "Marchetti", 74000, 2480);
        AddPerson("Marco", "Conti", "CTO", "Marchetti", 88000, 2710);
        AddPerson("Francesca", "Rinaldi", "SLD", "Marchetti", 76000, 1985);
        AddPerson("Paolo", "Galli", "MKM", "Marchetti", 57000, 1420);
        AddPerson("Roberta", "Lombardi", "CFO", "Marchetti", 69000, 2260);
        AddPerson("Stefano", "Barbieri", "SPM", "Marchetti", 48500, 1690);

        AddPerson("Chiara", "Fontana", "HRS", "Ferrari", 34500, 980);
        AddPerson("Davide", "Caruso", "HRS", "Ferrari", 30500, 410);

        AddPerson("Luca", "Moretti", "DEV", "Conti", 38500, 890);
        AddPerson("Sara", "Colombo", "SDV", "Conti", 56000, 1830);
        AddPerson("Andrea", "Ricci", "SDV", "Conti", 53500, 1340);
        AddPerson("Matteo", "Greco", "DEV", "Conti", 34000, 520);
        AddPerson("Alessia", "Bruno", "DEV", "Conti", 32500, 300);
        AddPerson("Yuki", "Tanaka", "UXD", "Conti", 41000, 760);
        AddPerson("Federico", "Santoro", "PLE", "Conti", 51000, 1550);
        AddPerson("Marta", "Villa", "PLE", "Conti", 45500, 690);
        AddPerson("Omar", "Haddad", "PLE", "Conti", 42000, 260);
        AddPerson("Nicole", "Weber", "DEV", "Conti", 33000, 5);

        AddPerson("Simone", "De Luca", "ACC", "Rinaldi", 43500, 1610);
        AddPerson("Valentina", "Costa", "ACC", "Rinaldi", 39000, 1105);
        AddPerson("Giorgio", "Mancini", "ACC", "Rinaldi", 36500, 640);
        AddPerson("Camille", "Laurent", "ACC", "Rinaldi", 35000, 335);
        AddPerson("Tommaso", "Longo", "ACC", "Rinaldi", 31000, 170);

        AddPerson("Beatrice", "Leone", "CNT", "Galli", 32500, 870);
        AddPerson("Riccardo", "Martini", "CNT", "Galli", 29500, 340);
        AddPerson("Ana", "Popescu", "CNT", "Galli", 28000, 150);

        AddPerson("Laura", "Gatti", "BKK", "Lombardi", 37500, 1760);
        AddPerson("Enrico", "Serra", "BKK", "Lombardi", 33500, 720);
        AddPerson("Ilaria", "Ferri", "BKK", "Lombardi", 30000, 320);

        AddPerson("Michele", "Vitale", "SPA", "Barbieri", 29500, 1290);
        AddPerson("Silvia", "Pellegrini", "SPA", "Barbieri", 28500, 930);
        AddPerson("Kevin", "Mensah", "SPA", "Barbieri", 27000, 480);
        AddPerson("Noemi", "Sala", "SPA", "Barbieri", 25500, 345);
        AddPerson("Lorenzo", "Farina", "SPA", "Barbieri", 25000, 210);
        AddPerson("Irene", "Monti", "SPA", "Barbieri", 24500, 160);

        // Starts in two weeks, leaves in ten days, and left a while ago
        AddPerson("Pietro", "Cattaneo", "DEV", "Conti", 33500, -14);
        AddPerson("Alberto", "Riva", "ACC", "Rinaldi", 38000, 1205).TerminationDate = _today.AddDays(10);
        var former = AddPerson("Daniela", "Neri", "CNT", "Galli", 30500, 1480);
        (former.TerminationDate, former.EmploymentStatus) = (_today.AddDays(-45), "Terminated");
    }

    private Employee AddPerson(string firstName, string lastName, string position, string? manager, decimal salary, int daysSinceHired)
    {
        var number = _people.Count + 1;
        var (city, postalCode, street) = Places[number % Places.Length];
        var partTime = number % 9 == 0;
        var employee = new Employee
        {
            FirstName = firstName,
            LastName = lastName,
            EmployeeNumber = $"EMP{number:000}",
            Email = $"{firstName}.{lastName}@accordo.example".Replace(" ", "").ToLowerInvariant(),
            PhoneNumber = $"+39 02 0000{number:0000}",
            Position = _positions[position],
            Department = _positions[position].Department,
            Manager = manager == null ? null : _people[manager],
            HireDate = _today.AddDays(-daysSinceHired),
            Address = $"{street} {number + 3}",
            City = city,
            PostalCode = postalCode,
            Country = "Italia",
            EmergencyContactName = $"{(number % 2 == 0 ? "Anna" : "Carlo")} {lastName}",
            EmergencyContactPhone = $"+39 02 0000{number + 500:0000}",
            EmergencyContactRelation = number % 3 == 0 ? "Parent" : "Spouse",
            TaxCode = $"{Letters(lastName)}{Letters(firstName)}00A00X{number:000}X",
            CurrentSalary = salary,
            SalaryCurrency = "EUR",
            EmploymentStatus = "Active",
            EmploymentType = partTime ? "PartTime" : "FullTime",
            WorkingHoursPerWeek = partTime ? 24 : 40,
            IsManager = _positions[position].IsManagement,
            ManagerRole = _positions[position].IsManagement ? "Manager" : "None",
            CreatedAt = DateTime.UtcNow
        };
        _people[lastName] = employee;
        _db.Add(employee);
        return employee;
    }

    private static readonly (string City, string PostalCode, string Street)[] Places =
    [
        ("Milano", "20121", "Via Solferino"), ("Milano", "20144", "Via Savona"), ("Monza", "20900", "Via Italia"),
        ("Bergamo", "24121", "Via Tasso"), ("Torino", "10123", "Via Po"), ("Bologna", "40121", "Via Galliera"), ("Pavia", "27100", "Corso Cavour")
    ];

    private static string Letters(string name) => name.Replace(" ", "").ToUpperInvariant().PadRight(3, 'X')[..3];

    private void AddContracts(string adminId, string managerId)
    {
        // Days until the end of the fixed terms, all at most 12 months long or with a reason
        var ending = new Dictionary<string, int>
        {
            ["Bruno"] = 12, ["Laurent"] = 21, ["Martini"] = 24, ["Sala"] = 19, ["Ferri"] = 44, ["Haddad"] = 78,
            ["Longo"] = 194, ["Popescu"] = 132, ["Farina"] = 88, ["Monti"] = -6
        };

        foreach (var (name, employee) in _people)
        {
            if (name is "Weber" or "Cattaneo" or "Tanaka") continue; // Below: they wait for approval

            var contract = NewContract(employee);
            if (ending.TryGetValue(name, out var days))
            {
                contract.ContractType = "Fixed";
                contract.EndDate = _today.AddDays(days);
                contract.RenewalReminderDate = contract.EndDate.Value.AddDays(-30);
                (contract.ProbationLength, contract.ProbationUnit) = (10, ContractProbationUnits.Days);
            }
            if (employee.TerminationDate < _today)
                (contract.Status, contract.EndDate) = ("Terminated", employee.TerminationDate);
            _db.Add(contract);

            if (name is "Caruso" or "Greco" or "Longo" or "Farina")
                AddApproval(contract, "Approved", employee.HireDate.AddDays(-12), adminId, managerId);
        }

        // An earlier fixed term, then hired for good
        foreach (var name in new[] { "Villa", "Mensah" })
        {
            var hired = _people[name].HireDate;
            var first = NewContract(_people[name]);
            (first.ContractType, first.EndDate, first.Status, first.Salary) = ("Fixed", hired.AddMonths(6).AddDays(-1), "Expired", first.Salary - 3000);
            var current = _db.ChangeTracker.Entries<Contract>().Single(e => e.Entity.Employee == _people[name]).Entity;
            (current.StartDate, current.ProbationLength, current.ProbationUnit) = (hired.AddMonths(6), null, null);
            (first.ProbationLength, first.ProbationUnit) = (10, ContractProbationUnits.Days);
            _db.Add(first);
        }

        // Hired again after a few days: allowed only if the collective agreement says so, which the page tells
        var haddad = _db.ChangeTracker.Entries<Contract>().Single(e => e.Entity.Employee == _people["Haddad"]).Entity;
        var earlier = NewContract(_people["Haddad"]);
        (earlier.ContractType, earlier.EndDate, earlier.Status) = ("Fixed", haddad.StartDate.AddMonths(5), "Expired");
        (earlier.ProbationLength, earlier.ProbationUnit) = (10, ContractProbationUnits.Days);
        _db.Add(earlier);
        (haddad.StartDate, haddad.ProbationLength, haddad.ProbationUnit) = (earlier.EndDate.Value.AddDays(6), null, null);
        (haddad.FixedTermReason, haddad.FixedTermReasonDetails) = (FixedTermReasons.Replacement, "Parental leave of a colleague");

        var weber = Waiting("Weber", "Fixed", _today.AddDays(-5).AddMonths(12).AddDays(-1));
        AddApproval(weber, "Pending", _today.AddDays(-4), adminId, managerId);
        AddApproval(Waiting("Cattaneo", "Indefinite", null), "Pending", _today.AddDays(-2), adminId, managerId);
        // The first step is done, the admin is next
        AddApproval(Waiting("Tanaka", "Indefinite", null), "SecondStep", _today.AddDays(-3), adminId, managerId);

        _db.AddRange(
            Template("Permanent contract", "Indefinite", "Standard employment contract without an end date", true, 31,
                "The employee {{EmployeeName}} is hired from {{StartDate}} as {{Position}}, level {{JobLevel}} of the {{CollectiveAgreement}}, with a gross salary of {{Salary}} a year."),
            Template("Fixed-term contract", "Fixed", "Up to 12 months without a reason, D.Lgs. 81/2015", true, 14,
                "The employee {{EmployeeName}} is hired from {{StartDate}} to {{EndDate}} as {{Position}}, level {{JobLevel}} of the {{CollectiveAgreement}}."),
            Template("Internship", "Internship", "Agreement for a training period of up to 6 months", false, 3,
                "The trainee {{EmployeeName}} attends a training period from {{StartDate}} to {{EndDate}} in the department {{Department}}."));

        Contract Waiting(string name, string type, DateTime? end)
        {
            var contract = NewContract(_people[name]);
            (contract.ContractType, contract.EndDate, contract.Status) = (type, end, "Pending");
            if (end != null)
                (contract.RenewalReminderDate, contract.ProbationLength, contract.ProbationUnit) = (end.Value.AddDays(-30), 15, ContractProbationUnits.Days);
            _db.Add(contract);
            return contract;
        }
    }

    private static Contract NewContract(Employee employee) => new()
    {
        Employee = employee,
        ContractType = "Indefinite",
        StartDate = employee.HireDate,
        Status = "Active",
        Salary = employee.CurrentSalary,
        CollectiveAgreement = Agreement,
        JobLevel = employee.Position!.Level switch { 1 or 2 => "Quadro", 3 => "1", 4 => "3", _ => "4" },
        ProbationLength = employee.Position.Level <= 2 ? 6 : 2,
        ProbationUnit = ContractProbationUnits.Months,
        Notes = employee.EmploymentType == "PartTime" ? "Part time, 24 hours a week" : "",
        CreatedAt = DateTime.UtcNow
    };

    private static ContractTemplate Template(string name, string type, string description, bool isDefault, int used, string content) => new()
    {
        Name = name, ContractType = type, Description = description, IsDefault = isDefault, UsageCount = used,
        TemplateContent = content, Category = "Standard", CreatedAt = DateTime.UtcNow
    };

    private void AddApproval(Contract contract, string state, DateTime requestedAt, string adminId, string managerId)
    {
        var approved = state == "Approved";
        var firstDone = state != "Pending";
        _db.Add(new ContractApproval
        {
            Contract = contract,
            Status = approved ? "Approved" : "Pending",
            RequestedBy = adminId,
            RequestedAt = requestedAt.AddHours(9),
            Comments = "Please check the level and the salary.",
            CurrentApprovalLevel = firstDone ? 2 : 1,
            MaxApprovalLevel = 2,
            ApprovedBy = approved ? adminId : null,
            ApprovedAt = approved ? requestedAt.AddDays(2) : null,
            CreatedAt = requestedAt,
            ApprovalSteps =
            [
                Step(1, "Department Manager Approval", "Manager", _today.AddDays(5), firstDone ? managerId : null, requestedAt.AddDays(1)),
                Step(2, "HR Approval", "Admin", _today.AddDays(9), approved ? adminId : null, requestedAt.AddDays(2))
            ]
        });

        static ContractApprovalStep Step(int order, string name, string role, DateTime due, string? doneBy, DateTime doneAt) => new()
        {
            StepOrder = order, StepName = name, ApproverRole = role, DueDate = due, CreatedAt = DateTime.UtcNow,
            Status = doneBy == null ? "Pending" : "Approved", ProcessedBy = doneBy, ProcessedAt = doneBy == null ? null : doneAt
        };
    }

    /// <summary>
    /// What was before a change, then the change, as EmployeeRepository stores them
    /// </summary>
    private void AddHistory()
    {
        AddChanges("Moretti", (null, "DEV", 32000), (540, "DEV", 35000), (180, "DEV", 38500));
        AddChanges("Colombo", (null, "DEV", 41000), (980, "SDV", 50000), (210, "SDV", 56000));
        AddChanges("Costa", (null, "ACC", 34500), (400, "ACC", 39000));
        AddChanges("Conti", (null, "SDV", 60000), (1300, "CTO", 80000), (330, "CTO", 88000));
        AddChanges("Vitale", (null, "SPA", 26500), (620, "SPA", 29500));
    }

    private void AddChanges(string name, params (int? DaysAgo, string Position, decimal Salary)[] changes)
    {
        var employee = _people[name];
        foreach (var (daysAgo, position, salary) in changes)
        {
            _db.Add(new EmploymentChange
            {
                Employee = employee,
                EffectiveDate = daysAgo == null ? null : DateOnly.FromDateTime(_today.AddDays(-daysAgo.Value)),
                Position = _positions[position],
                Department = _positions[position].Department,
                Manager = employee.Manager,
                EmploymentStatus = "Active",
                EmploymentType = employee.EmploymentType,
                Salary = salary,
                SalaryCurrency = "EUR",
                CreatedAt = DateTime.UtcNow
            });
        }
        employee.LastSalaryIncreaseDate = _today.AddDays(-changes[^1].DaysAgo!.Value);
    }

    /// <summary>
    /// Meal vouchers for all, an allowance and a bonus for some
    /// </summary>
    private async Task AddBenefitsAsync()
    {
        var types = await _db.BenefitTypes.Where(t => t.Key != null).ToDictionaryAsync(t => t.Key!);
        var phone = new BenefitType { Name = "Company phone", Kind = BenefitKinds.Monthly, SortOrder = 5, CreatedAt = DateTime.UtcNow };
        var month = DateOnly.FromDateTime(_today).AddDays(1 - _today.Day);

        foreach (var (person, index) in _people.Values.Select((p, i) => (p, i)))
        {
            var hired = DateOnly.FromDateTime(person.HireDate);
            var left = person.TerminationDate == null ? DateOnly.MaxValue : DateOnly.FromDateTime(person.TerminationDate.Value);
            for (var ago = 0; ago < 24; ago++)
            {
                var day = month.AddMonths(-ago);
                if (day >= hired && day <= left)
                    Add(person, types["MealVouchers"], day, 8, quantity: day.Month == 8 ? 10 : 17 + (index + day.Month) % 4);
            }

            if (index % 3 == 0)
                Add(person, types["Allowance"], Later(hired, month.AddMonths(-18 + index % 12)), 60 + index % 4 * 20, note: "Public transport");
            if (index < 7)
                Add(person, phone, Later(hired, month.AddMonths(-30)), 25);
            for (var year = _today.Year - 2; year < _today.Year; year++)
            {
                var paid = new DateOnly(year, 12, 15);
                if (hired < paid.AddMonths(-6) && paid <= left)
                    Add(person, types["Bonus"], paid, Math.Round(person.CurrentSalary!.Value * 0.02m / 50) * 50);
                if (index % 4 == 1 && hired < paid.AddMonths(-6) && paid.AddMonths(3) <= left)
                    Add(person, types["PerformanceBonus"], paid.AddMonths(3), 600 + index % 5 * 200, note: $"Goals of {year}");
            }
        }

        void Add(Employee person, BenefitType type, DateOnly start, decimal amount, int? quantity = null, string? note = null) =>
            _db.Add(new EmployeeBenefit
            {
                Employee = person, BenefitType = type, StartDate = start, Amount = amount, Quantity = quantity, Note = note,
                Currency = "EUR", CreatedAt = DateTime.UtcNow
            });

        static DateOnly Later(DateOnly a, DateOnly b) => a > b ? a : b;
    }

    /// <summary>
    /// For this year and the next one. Some departments cost more than planned
    /// </summary>
    private void AddBudgets(string adminId)
    {
        _db.Add(new SystemSetting { Key = "Budget.ContributionPercent", Value = "30", UpdatedAt = DateTime.UtcNow, UpdatedBy = adminId });
        for (var year = _today.Year; year <= _today.Year + 1; year++)
        {
            var budget = new Budget { Year = year, Currency = "EUR", CreatedAt = DateTime.UtcNow };
            foreach (var (code, department) in _departments)
            {
                var salaries = _people.Values.Where(p => p.Department == department && !(p.TerminationDate < _today)).Sum(p => p.CurrentSalary ?? 0);
                var planned = salaries * 1.36m * (code is "SUP" or "MKT" ? 0.88m : 1.04m) * (year == _today.Year ? 1 : 1.03m);
                var month = Math.Round(planned / 12 / 100) * 100;
                if (month == 0) continue;
                for (var number = 1; number <= 12; number++)
                    budget.Departments.Add(new DepartmentBudget { Department = department, Month = number, Amount = month });
            }
            budget.Total = Math.Ceiling(budget.Departments.Sum(d => d.Amount) / 50_000) * 50_000;
            _db.Add(budget);
        }
    }

    /// <summary>
    /// One that is over, two that go on, one of them too expensive, and one that has not begun
    /// </summary>
    private void AddProjects()
    {
        Add("Customer portal", -8, 10, 260_000, ["PRD", "ENG"], 60);
        Add("Move to the cloud", -5, 6, 45_000, ["PLT"], 50);
        Add("New website", -16, 6, 50_000, ["MKT"], 40);
        Add("Mobile app", 2, 9, 180_000, ["PRD"], 35);

        void Add(string name, int startsIn, int months, decimal budget, string[] departments, int percent)
        {
            var start = DateOnly.FromDateTime(_today).AddDays(1 - _today.Day).AddMonths(startsIn);
            var project = new Project
            {
                Name = name, StartDate = start, EndDate = start.AddMonths(months).AddDays(-1), Budget = budget, Currency = "EUR", CreatedAt = DateTime.UtcNow
            };
            foreach (var person in _people.Values.Where(p => p.TerminationDate == null && departments.Any(d => p.Department == _departments[d])))
                project.Assignments.Add(new ProjectAssignment
                {
                    Employee = person, Percent = percent, StartDate = project.StartDate, EndDate = project.EndDate, CreatedAt = DateTime.UtcNow
                });
            _db.Add(project);
        }
    }

    private void AddLeave(string deciderId)
    {
        var monday = _today.AddDays(-(((int)_today.DayOfWeek + 6) % 7));
        var used = new Dictionary<(string, int), decimal>();

        // Weeks from this one, first and last day of the week (0 is Monday)
        Add("Moretti", LeaveTypes.Annual, -20, 0, 4, LeaveStatuses.Approved);
        Add("Moretti", LeaveTypes.Annual, -6, 4, 4, LeaveStatuses.Approved, dayPart: DayParts.Afternoon);
        Add("Moretti", LeaveTypes.Annual, 3, 0, 2, LeaveStatuses.Pending, "A few days in the mountains");
        Add("Colombo", LeaveTypes.Annual, 0, 0, 4, LeaveStatuses.Approved);
        Add("Colombo", LeaveTypes.Annual, -18, 0, 4, LeaveStatuses.Approved);
        Add("Ricci", LeaveTypes.Annual, 4, 0, 4, LeaveStatuses.Pending, "Family holiday");
        Add("Villa", LeaveTypes.Annual, 5, 4, 4, LeaveStatuses.Pending, dayPart: DayParts.Morning);
        Add("Santoro", LeaveTypes.Sick, 0, 0, 2, LeaveStatuses.Approved);
        Add("Greco", LeaveTypes.Annual, 2, 3, 4, LeaveStatuses.Rejected);
        Add("Costa", LeaveTypes.Annual, 1, 0, 4, LeaveStatuses.Approved);
        Add("Gatti", LeaveTypes.Annual, 0, 2, 4, LeaveStatuses.Approved);
        Add("Mancini", LeaveTypes.Annual, 2, 0, 1, LeaveStatuses.Pending);
        Add("Pellegrini", LeaveTypes.Unpaid, 6, 0, 4, LeaveStatuses.Pending, "Course abroad");

        foreach (var ((name, year), days) in used)
            _db.Add(new LeaveBalance { Employee = _people[name], Year = year, EntitledDays = 20, UsedDays = days, CreatedAt = DateTime.UtcNow });

        void Add(string name, string type, int week, int from, int to, string status, string? reason = null, string? dayPart = null)
        {
            var start = DateOnly.FromDateTime(monday.AddDays(week * 7 + from));
            var end = DateOnly.FromDateTime(monday.AddDays(week * 7 + to));
            var holidays = Enumerable.Range(start.Year, end.Year - start.Year + 1).SelectMany(ItalianHolidays.Get).Select(h => h.Date).ToList();
            decimal days = LeaveRequest.CountWorkingDays(start, end, holidays);
            // A balance is for one year, and holidays can leave nothing to ask for
            if (days == 0 || start.Year != end.Year) return;
            if (dayPart != null) days = 0.5m;

            var decided = status != LeaveStatuses.Pending;
            _db.Add(new LeaveRequest
            {
                Employee = _people[name],
                Type = type,
                StartDate = start,
                EndDate = end,
                DayPart = dayPart,
                WorkingDays = days,
                Reason = reason,
                Status = status,
                DecidedBy = decided ? deciderId : null,
                DecidedAt = decided ? DateTime.UtcNow.AddDays(Math.Min(week * 7, 0) - 3) : null,
                RejectionReason = status == LeaveStatuses.Rejected ? "The release is planned for that week" : null,
                CreatedAt = DateTime.UtcNow.AddDays(Math.Min(week * 7, 0) - 7)
            });
            if (type == LeaveTypes.Annual && status == LeaveStatuses.Approved)
                used[(name, start.Year)] = used.GetValueOrDefault((name, start.Year)) + days;
        }
    }

    private void AddChecklists(int adminId, int managerId)
    {
        Add("Weber", ChecklistKinds.Onboarding, _people["Weber"].HireDate, 7);
        Add("Cattaneo", ChecklistKinds.Onboarding, _people["Cattaneo"].HireDate, 0);
        Add("Riva", ChecklistKinds.Offboarding, _people["Riva"].TerminationDate!.Value, 1);

        void Add(string name, string kind, DateTime date, int completed)
        {
            var checklist = Checklist.Create(kind, DateOnly.FromDateTime(date));
            checklist.Employee = _people[name];
            foreach (var item in checklist.Items.Take(completed))
            {
                item.CompletedAt = DateTime.UtcNow.AddDays(-1);
                item.CompletedByUserId = item.Responsible == ChecklistResponsibles.HR ? adminId : managerId;
            }
            _db.Add(checklist);
        }
    }

    private void AddContactChanges(int adminId)
    {
        _db.AddRange(
            new ContactChangeRequest { Employee = _people["Greco"], PhoneNumber = "+39 02 00000913", CreatedAt = DateTime.UtcNow.AddDays(-1) },
            new ContactChangeRequest
            {
                Employee = _people["Costa"], Address = "Via Garibaldi 21", City = "Monza", PostalCode = "20900", Country = "Italia",
                CreatedAt = DateTime.UtcNow.AddDays(-2)
            },
            new ContactChangeRequest
            {
                Employee = _people["Moretti"], PhoneNumber = _people["Moretti"].PhoneNumber, Status = ContactChangeStatuses.Approved,
                DecidedByUserId = adminId, DecidedAt = DateTime.UtcNow.AddDays(-40), CreatedAt = DateTime.UtcNow.AddDays(-41)
            });
    }

    private void AddDocuments()
    {
        AddEducation("Moretti", "Politecnico di Milano", "Bachelor", "Computer Engineering", 7, 4);
        AddEducation("Colombo", "Università degli Studi di Milano", "Master", "Computer Science", 11, 9);
        AddEducation("Ricci", "Politecnico di Torino", "Master", "Software Engineering", 9, 7);
        AddEducation("Tanaka", "Politecnico di Milano", "Master", "Communication Design", 6, 4);
        AddEducation("Gatti", "Università Bocconi", "Bachelor", "Economics", 10, 7);
        AddEducation("Neri", "Università di Bologna", "Bachelor", "Communication Sciences", 12, 9);

        AddCertification("Santoro", "Azure Administrator Associate", "Microsoft", 10, 2);
        AddCertification("Villa", "Certified Kubernetes Administrator", "Cloud Native Computing Foundation", 14, 10);
        AddCertification("Colombo", "Professional Scrum Master I", "Scrum.org", 26, null);
        AddCertification("Moretti", "Azure Developer Associate", "Microsoft", 8, 4);
        AddCertification("Barbieri", "ITIL 4 Foundation", "PeopleCert", 30, 6);

        var number = 0;
        foreach (var name in new[] { "Moretti", "Colombo", "Tanaka", "Haddad", "Costa", "Weber", "Neri" })
        {
            number++;
            var foreign = name is "Tanaka" or "Haddad" or "Weber";
            _db.Add(new IdentityDocument
            {
                Employee = _people[name],
                DocumentType = foreign ? "Passport" : "ID",
                DocumentNumber = $"DEMO{number:0000}",
                IssueDate = _today.AddMonths(-40 - number),
                ExpirationDate = _today.AddDays(number * 25 - 10).AddYears(number % 3),
                IssuingAuthority = foreign ? "Consulate" : "Comune di Milano",
                IssuingPlace = "Milano",
                IssuingCountry = name switch { "Tanaka" => "Japan", "Haddad" => "Lebanon", "Weber" => "Germany", _ => "Italy" },
                CreatedAt = DateTime.UtcNow
            });
        }
    }

    private void AddEducation(string name, string institution, string degree, string field, int startYearsAgo, int endYearsAgo) =>
        _db.Add(new Education
        {
            Employee = _people[name], Institution = institution, Degree = degree, FieldOfStudy = field,
            StartDate = new DateTime(_today.Year - startYearsAgo, 9, 15), EndDate = new DateTime(_today.Year - endYearsAgo, 7, 20), CreatedAt = DateTime.UtcNow
        });

    private void AddCertification(string name, string title, string organization, int monthsAgo, int? monthsLeft) =>
        _db.Add(new Certification
        {
            Employee = _people[name], Name = title, IssuingOrganization = organization, IssueDate = _today.AddMonths(-monthsAgo),
            ExpiryDate = monthsLeft == null ? null : _today.AddMonths(monthsLeft.Value), CreatedAt = DateTime.UtcNow
        });

    private void AddTasksAndNotifications(string adminId, string managerId, string userId)
    {
        AddTask(adminId, "Prepare the contract renewals of this month", "High", "InProgress", 3, "Contracts");
        AddTask(adminId, "Send the UniLav notice for the new developer", "Urgent", "Pending", 6, "HR");
        AddTask(adminId, "Plan the safety training", "Medium", "Pending", 15, "Training");
        AddTask(adminId, "Update the welcome guide", "Low", "Completed", -4, "HR");
        AddTask(managerId, "Order a laptop for Pietro Cattaneo", "High", "Pending", 4, "Onboarding");
        AddTask(managerId, "Annual reviews of the team", "Medium", "InProgress", 12, "Reviews");
        AddTask(userId, "Complete the privacy course", "Medium", "Pending", 8, "Training");
        AddTask(userId, "Release notes for version 2.4", "Medium", "Completed", -2, "Product");

        AddNotification(adminId, "approval", "Contract waiting for approval", "The contract of Yuki Tanaka is waiting for your approval.", "/approvals", 3);
        AddNotification(adminId, "employee", "New contact details to check", "Matteo Greco asked for a change of the contact details.", "/contact-changes", 20);
        AddNotification(managerId, "approval", "Contract waiting for approval", "The contract of Nicole Weber is waiting for your approval.", "/approvals", 5);
        AddNotification(managerId, "employee", "Leave request to decide", "Andrea Ricci asked for annual leave.", "/leave-approvals", 26);
        AddNotification(userId, "employee", "Leave approved", "Your leave request was approved.", "/leave", 48);
    }

    /// <summary>
    /// For the recent activity of the dashboard, which reads the audit log
    /// </summary>
    private void AddActivity(User admin, User manager)
    {
        Add(admin, "Create", "Employees", "38", "/api/v1/employees", 2);
        Add(admin, "Create", "Contracts", "40", "/api/v1/contracts/40/submit-approval", 2.1);
        Add(manager, "Update", "Contracts", "12", "/api/v1/contracts/approvals/12/approve", 5);
        Add(admin, "Update", "Departments", "7", "/api/v1/departments/7", 22);
        Add(admin, "Create", "ContractTemplates", "3", "/api/v1/contracttemplates", 27);
        Add(manager, "Create", "Tasks", "5", "/api/v1/tasks", 30);
        Add(admin, "Update", "Employees", "21", "/api/v1/employees/21", 49);

        void Add(User user, string action, string entity, string id, string path, double hoursAgo) => _db.Add(new AuditLog
        {
            UserId = user.Id.ToString(), UserName = user.Name, Action = action, EntityType = entity, EntityId = id, RequestPath = path,
            HttpMethod = action == "Create" ? "POST" : "PUT", Details = "Demo data", CreatedAt = DateTime.UtcNow.AddHours(-hoursAgo)
        });
    }

    private void AddTask(string userId, string title, string priority, string status, int dueInDays, string category) => _db.Add(new TaskEntity
    {
        UserId = userId, Title = title, Priority = priority, Status = status, DueDate = _today.AddDays(dueInDays), Category = category,
        CompletedAt = status == "Completed" ? DateTime.UtcNow.AddDays(-3) : null, CreatedAt = DateTime.UtcNow.AddDays(-6)
    });

    private void AddNotification(string userId, string type, string title, string message, string url, int hoursAgo) => _db.Add(new Notification
    {
        UserId = userId, Type = type, Title = title, Message = message, ActionUrl = url, CreatedAt = DateTime.UtcNow.AddHours(-hoursAgo)
    });
}
