using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Notifications;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.Domain.Entities.SelfService;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.SettingsRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

/// <summary>
/// Not rolled back, because the cleanup has a transaction of its own: every test uses employees of its own
/// </summary>
[Collection("Testcontainers")]
public sealed class DataRetentionTestContainerTests : IDisposable
{
    private static int _counter;

    private readonly string _folder = Directory.CreateTempSubdirectory("data-retention").FullName;
    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly string _key = $"DR{System.Threading.Interlocked.Increment(ref _counter)}";

    public DataRetentionTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        // With retries as in the application, which refuse a transaction that is not started through the strategy
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString, o => o.EnableRetryOnFailure()).Options;
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task CleanUp_DeletesWhatNobodyNeeds_AndKeepsTheRest()
    {
        var (person, colleague) = await AddPeopleAsync(DateTime.Today.AddDays(-31));

        (await DueStepAsync(person)).Should().Be(DataRetentionSteps.CleanUp);
        (await CleanUpAsync(person, DataRetentionSteps.CleanUp)).FilesLeft.Should().Be(0);

        await using var db = new ApplicationDbContext(_options);
        var employee = await db.Employees.SingleAsync(e => e.Id == person);
        employee.LastName.Should().Be($"Rossi{_key}");
        employee.EmergencyContactName.Should().BeEmpty();
        employee.Avatar.Should().BeNull();
        File.Exists(PathOf("photo")).Should().BeFalse();
        File.Exists(PathOf("contract")).Should().BeTrue();
        (await db.IdentityDocuments.CountAsync(d => d.EmployeeId == person)).Should().Be(0);
        (await db.Contracts.CountAsync(c => c.EmployeeId == person)).Should().Be(2);
        (await db.LeaveRequests.SingleAsync(l => l.EmployeeId == person)).Reason.Should().BeNull();
        (await db.ContactChangeRequests.CountAsync(r => r.EmployeeId == person)).Should().Be(0);
        (await LogsAsync(db, "ContactChanges")).Should().OnlyContain(l => l.NewValues == null);

        var account = await db.Users.SingleAsync(u => u.FormerEmployeeId == person);
        account.Should().Match<User>(u => u.IsDeleted && !u.IsActive && u.EmployeeId == null
            && u.Name == $"former-user-{u.Id}" && u.PasswordHash == "" && u.PhoneNumber == null);
        (await db.UserSessions.CountAsync(s => s.UserId == account.Id)).Should().Be(0);
        (await db.UserTwoFactors.CountAsync(t => t.UserId == account.Id)).Should().Be(0);

        // The copies in the log go with the data, the copies of what is kept stay
        (await LogsAsync(db, "LeaveRequests")).Should().OnlyContain(l => l.NewValues == null || !l.NewValues.Contains("surgery"));
        (await LogsAsync(db, "Employees")).Should().Contain(l => l.OldValues != null && l.OldValues.Contains(TaxCode(1)));

        await ColleagueIsUnchangedAsync(db, colleague);
        (await DueStepAsync(person)).Should().BeNull();
    }

    [Fact]
    public async Task Anonymize_LeavesNothingThatTellsWhoItWas()
    {
        var (person, colleague) = await AddPeopleAsync(DateTime.Today.AddYears(-10).AddDays(-1));

        (await DueStepAsync(person)).Should().Be(DataRetentionSteps.Anonymize);
        await CleanUpAsync(person, DataRetentionSteps.Anonymize);

        await using var db = new ApplicationDbContext(_options);
        var employee = await db.Employees.SingleAsync(e => e.Id == person);
        $"{employee.FirstName} {employee.LastName}".Should().Be($"Former employee #{person}");
        employee.DepartmentId.Should().NotBeNull();
        employee.PositionId.Should().BeNull("a job with few people tells who it was");
        employee.HireDate.Should().Be(new DateTime(2010, 1, 1));
        employee.CurrentSalary.Should().BeNull();
        employee.ManagerId.Should().BeNull();
        Directory.GetFiles(_folder, "*.*", SearchOption.AllDirectories).Select(Path.GetFileName).Should().Equal("colleague");

        // No table has the name, the tax code, the address or the reason of the leave any more
        foreach (var text in new[] { $"Rossi{_key}", TaxCode(1), $"rossi{_key}@", $"Via {_key}", $"surgery {_key}" })
            (await FindInAllTablesAsync(db, text)).Should().BeEmpty($"{text} must be gone");

        // Who did what stays, without the content
        (await LogsAsync(db, "Employees")).Should().Contain(l => l.EntityId == person.ToString() && l.OldValues == null);
        (await db.Set<AuditLog>().SingleAsync(l => l.Action == "AnonymizePersonalData" && l.EntityId == person.ToString())).UserName.Should().Be("admin");

        await ColleagueIsUnchangedAsync(db, colleague);
        (await DueStepAsync(person)).Should().BeNull();
    }

    [Fact]
    public async Task Position_IsKept_WhenManyHaveIt()
    {
        var (person, _) = await AddPeopleAsync(DateTime.Today.AddYears(-11));
        await using (var db = new ApplicationDbContext(_options))
        {
            var employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == person);
            for (var i = 10; i < 14; i++)
            {
                db.Add(new Employee
                {
                    FirstName = "C", LastName = "C", EmployeeNumber = $"{_key}-{i}", TaxCode = TaxCode(i), Email = $"c{i}@test.local",
                    HireDate = DateTime.Today, EmploymentStatus = "Active", DepartmentId = employee.DepartmentId, PositionId = employee.PositionId
                });
            }
            await db.SaveChangesAsync();
        }

        await CleanUpAsync(person, DataRetentionSteps.Anonymize);

        await using var after = new ApplicationDbContext(_options);
        (await after.Employees.SingleAsync(e => e.Id == person)).PositionId.Should().NotBeNull();
    }

    [Fact]
    public async Task Hold_StopsTheCleanUp_UntilItEnds()
    {
        var (person, _) = await AddPeopleAsync(DateTime.Today.AddDays(-40));
        await using (var db = new ApplicationDbContext(_options))
            await Service(db).SetHoldAsync(person, " lawsuit ");

        await FluentActions.Awaiting(() => CleanUpAsync(person, DataRetentionSteps.CleanUp)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*on hold*");
        await using (var db = new ApplicationDbContext(_options))
        {
            // Also when the hold came after the check of the service
            (await new DataRetentionRepository(db).CleanUpAsync(person, DataRetentionSteps.CleanUp, DateTime.Today, DateTime.Today.AddYears(-10), Admin())).Should().BeNull();
            (await db.IdentityDocuments.CountAsync(d => d.EmployeeId == person)).Should().Be(1);
            (await db.Employees.SingleAsync(e => e.Id == person)).DataHoldReason.Should().Be("lawsuit");
            await Service(db).SetHoldAsync(person, " ");
        }
        await CleanUpAsync(person, DataRetentionSteps.CleanUp);
    }

    [Fact]
    public async Task NotDue_WhileWorking_TooEarly_OrForAnotherStep()
    {
        var (person, colleague) = await AddPeopleAsync(DateTime.Today.AddDays(-29));
        (await DueStepAsync(person)).Should().BeNull();
        (await DueStepAsync(colleague)).Should().BeNull();
        await FluentActions.Awaiting(() => CleanUpAsync(person, DataRetentionSteps.CleanUp)).Should().ThrowAsync<InvalidOperationException>();

        await SetAsync(person, e => (e.TerminationDate, e.EmploymentStatus) = (DateTime.Today.AddYears(-20), "Active")); // Came back
        (await DueStepAsync(person)).Should().BeNull();

        await SetAsync(person, e => (e.TerminationDate, e.EmploymentStatus) = (DateTime.Today.AddDays(-60), "Terminated"));
        await FluentActions.Awaiting(() => CleanUpAsync(person, DataRetentionSteps.Anonymize)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*Another step*");

        // Cleaned up after the first job, and left a second one
        await SetAsync(person, e => e.PersonalDataCleanedAt = DateTime.Today.AddYears(-1));
        (await DueStepAsync(person)).Should().Be(DataRetentionSteps.CleanUp);

        // Deleted without a termination date
        await SetAsync(person, e => (e.TerminationDate, e.EmploymentStatus, e.IsDeleted, e.DeletedAt) = (null, "Active", true, DateTime.UtcNow.AddYears(-11)));
        (await DueStepAsync(person)).Should().Be(DataRetentionSteps.Anonymize);
    }

    [Fact]
    public async Task OwnData_IsRefused()
    {
        var (person, _) = await AddPeopleAsync(DateTime.Today.AddDays(-40));
        await using var db = new ApplicationDbContext(_options);
        var log = Admin();
        log.UserId = (await db.Users.SingleAsync(u => u.EmployeeId == person)).Id.ToString();
        await FluentActions.Awaiting(() => Service(db).CleanUpAsync(person, DataRetentionSteps.CleanUp, log)).Should().ThrowAsync<InvalidOperationException>().WithMessage("*your own*");
    }

    /// <summary>
    /// A former manager with something in every table, and a direct report with the same kind of data
    /// </summary>
    private async Task<(int Person, int Colleague)> AddPeopleAsync(DateTime leftOn)
    {
        await using var db = new ApplicationDbContext(_options);
        var department = new Department { Name = $"Dep {_key}", Code = _key, Level = 1, Path = $"/{_key}" };
        var position = new Position { Title = $"Pos {_key}", Code = _key, Department = department };
        var person = NewEmployee(1, "Rossi", department, position);
        (person.TerminationDate, person.EmploymentStatus) = (leftOn, "Terminated");
        var colleague = NewEmployee(2, "Bianchi", department, position);
        colleague.Manager = person;
        db.AddRange(person, colleague);
        await db.SaveChangesAsync();

        var photo = new FileDocument { FileName = "p", FilePath = Store("photo"), FileContentType = "image/png", FileExtension = ".png", FileCategory = "images", OriginalFileName = $"Rossi{_key}.png", FileHash = "x" };
        db.Add(photo);
        await db.SaveChangesAsync();
        person.Avatar = $"/api/v1/document/files/download/{photo.Id}";

        var user = new User { Name = $"rossi{_key}", Email = $"rossi{_key}@test.local", PasswordHash = "hash", PhoneNumber = "1", Role = "Manager", EmployeeId = person.Id };
        db.Add(user);
        await db.SaveChangesAsync();
        var userId = user.Id.ToString();

        var contract = NewContract(person);
        var deleted = NewContract(person);
        deleted.IsDeleted = true;
        var otherContract = NewContract(colleague);
        db.AddRange(contract, deleted, otherContract,
            new ContractFile { Contract = contract, FileName = $"Rossi{_key}.pdf", FilePath = Store("contract"), Size = 1 },
            new ContractFile { Contract = deleted, FileName = "old.pdf", FilePath = Store("old"), Size = 1 },
            new ContractFile { Contract = otherContract, FileName = "b.pdf", FilePath = Store("colleague"), Size = 1 },
            new IdentityDocument { Employee = person, DocumentType = "ID", DocumentNumber = $"Rossi{_key}", IssueDate = leftOn, ExpirationDate = leftOn },
            new IdentityDocument { Employee = colleague, DocumentType = "ID", DocumentNumber = "B", IssueDate = leftOn, ExpirationDate = leftOn },
            new Education { Employee = person, Institution = "U", Degree = "D", FieldOfStudy = "F", StartDate = leftOn },
            new Certification { Employee = person, Name = "C", IssuingOrganization = "O", IssueDate = leftOn },
            new LeaveBalance { Employee = person, Year = 2015, EntitledDays = 20 },
            new EmployeeBenefit { Employee = person, BenefitTypeId = 1, Amount = 500, Currency = "EUR", StartDate = new DateOnly(2015, 12, 15) },
            new EmployeeBenefit { Employee = colleague, BenefitTypeId = 1, Amount = 500, Currency = "EUR", StartDate = new DateOnly(2015, 12, 15) },
            new Project
            {
                Name = $"Project {_key}", StartDate = new(2015, 1, 1), EndDate = new(2015, 12, 31), Budget = 1, Currency = "EUR",
                Assignments = [
                    new() { Employee = person, Percent = 50, StartDate = new(2015, 1, 1), EndDate = new(2015, 12, 31) },
                    new() { Employee = colleague, Percent = 50, StartDate = new(2015, 1, 1), EndDate = new(2015, 12, 31) }]
            },
            new EmploymentChange { Employee = person, EmploymentStatus = "Active", EmploymentType = "FullTime", Salary = 1 },
            new EmploymentChange { Employee = colleague, Manager = person, EmploymentStatus = "Active", EmploymentType = "FullTime", Salary = 1 },
            new Domain.Entities.Tasks.Task { UserId = userId, Title = $"Call Rossi{_key}" },
            new UserSession { Id = Guid.NewGuid(), UserId = user.Id, Username = user.Name, AccessToken = "a", RefreshToken = "r", CreatedAt = leftOn, LastAccessedAt = leftOn, ExpiresAt = leftOn },
            new UserTwoFactor { UserId = user.Id, Secret = "s", EnabledAt = leftOn });
        var approval = new ContractApproval { Contract = contract, RequestedBy = "1", Comments = $"for Rossi{_key}", ApprovalSteps = [new() { StepOrder = 1, StepName = "HR", ApproverRole = "Admin" }] };
        // The person decided about the contract of the colleague
        var decided = new ContractApproval { Contract = otherContract, RequestedBy = "1", ApprovalSteps = [new() { StepOrder = 1, StepName = "HR", ApproverRole = "Manager", ApproverUserId = userId, ApproverUserName = user.Name }] };
        var leave = new LeaveRequest { Employee = person, Type = "Sick", Reason = $"surgery {_key}", StartDate = new(2015, 1, 5), EndDate = new(2015, 1, 5), WorkingDays = 1 };
        var otherLeave = new LeaveRequest { Employee = colleague, Reason = "trip", StartDate = new(2015, 1, 5), EndDate = new(2015, 1, 5), WorkingDays = 1 };
        var checklist = Checklist.Create(ChecklistKinds.Offboarding, DateOnly.FromDateTime(leftOn));
        checklist.Employee = person;
        checklist.Items.Add(new ChecklistItem { Title = $"Car of Rossi{_key}", DueDate = DateOnly.FromDateTime(leftOn) });
        var contactChange = new ContactChangeRequest { Employee = person, Address = $"Via {_key}", RejectionReason = $"Rossi{_key} moved", Status = ContactChangeStatuses.Rejected };
        db.AddRange(approval, decided, leave, otherLeave, checklist, contactChange, new ContactChangeRequest { Employee = colleague, PhoneNumber = "222222" });
        await db.SaveChangesAsync();

        var name = $"Anna Rossi{_key}";
        db.AddRange(
            new Notification { UserId = "1", Type = "leave", Title = "t", Message = $"{name} surgery {_key}", SourceType = nameof(LeaveRequest), SourceId = leave.Id.ToString() },
            new Notification { UserId = "1", Type = "contract", Title = "t", Message = name, SourceType = nameof(Contract), SourceId = contract.Id.ToString() },
            new Notification { UserId = "1", Type = "approval", Title = "t", Message = name, SourceType = nameof(ContractApproval), SourceId = approval.Id.ToString() },
            new Notification { UserId = "1", Type = "leave", Title = "t", Message = "colleague", SourceType = nameof(LeaveRequest), SourceId = otherLeave.Id.ToString() },
            new Notification { UserId = "1", Type = "task", Title = name, Message = "m", SourceType = nameof(Checklist), SourceId = checklist.Id.ToString() },
            new Notification { UserId = "1", Type = "employee", Title = name, Message = "m", SourceType = nameof(ContactChangeRequest), SourceId = contactChange.Id.ToString() },
            // What the audit middleware saves
            NewLog("ContactChanges", contactChange.Id.ToString(), null, $"{{\"reason\":\"Rossi{_key} moved\"}}"),
            NewLog("Checklists", checklist.Id.ToString(), null, $"{{\"title\":\"Car of Rossi{_key}\"}}"),
            NewLog("Employees", "N/A", null, $$"""{"data":{"id":{{person.Id}},"firstName":"Anna","lastName":"Rossi{{_key}}","address":"Via {{_key}}"},"success":true}"""),
            NewLog("Employees", person.Id.ToString(), JsonSerializer.Serialize(new { person.Id, person.LastName, person.TaxCode }), null),
            NewLog("Contracts", "N/A", null, $$"""{"data":{"id":{{contract.Id}},"employeeId":{{person.Id}},"employeeName":"{{name}}"} }"""),
            NewLog("LeaveRequests", "N/A", null, $$"""{"data":{"id":1,"employeeId":{{person.Id}},"employeeName":"{{name}}","reason":"surgery {{_key}}"} }"""),
            NewLog("LeaveRequests", leave.Id.ToString(), null, $"{name} surgery {_key}"),
            NewLog("Employees", "N/A", null, $"{{\"taxCode\": \"{TaxCode(1)}\"}} refused"),
            // About the colleague: only the name of the manager goes. The ID starts with the one of the person
            NewLog("Employees", colleague.Id.ToString(), $$"""{"Id":{{colleague.Id}},"ManagerId":{{person.Id}},"LastName":"Bianchi{{_key}}"}""",
                $$"""{"data":{"id":{{colleague.Id}},"lastName":"Bianchi{{_key}}","managerId":{{person.Id}},"managerName":"{{name}}"} }"""),
            NewLog("Contracts", "N/A", null, $$"""{"data":{"id":0,"employeeId":{{person.Id}}7,"employeeName":"Bianchi{{_key}}"} }"""));
        var own = NewLog("Departments", "1", null, "{}");
        (own.UserId, own.UserName, own.IpAddress) = (userId, user.Name, "10.0.0.1");
        var refused = NewLog("ContactChanges", "N/A", null, $"{{\"address\":\"Via {_key}\",\"city\":\"\"}}");
        refused.UserId = userId;
        db.AddRange(own, refused);
        await db.SaveChangesAsync();
        return (person.Id, colleague.Id);
    }

    private async Task ColleagueIsUnchangedAsync(ApplicationDbContext db, int colleague)
    {
        var employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == colleague);
        employee.LastName.Should().Be($"Bianchi{_key}");
        employee.EmergencyContactName.Should().Be("M");
        (await db.Contracts.CountAsync(c => c.EmployeeId == colleague)).Should().Be(1);
        (await db.IdentityDocuments.CountAsync(d => d.EmployeeId == colleague)).Should().Be(1);
        (await db.EmploymentChanges.CountAsync(c => c.EmployeeId == colleague)).Should().Be(1);
        (await db.EmployeeBenefits.CountAsync(b => b.EmployeeId == colleague)).Should().Be(1);
        (await db.ProjectAssignments.CountAsync(a => a.EmployeeId == colleague)).Should().Be(1);
        var leave = await db.LeaveRequests.SingleAsync(l => l.EmployeeId == colleague);
        leave.Reason.Should().Be("trip");
        (await db.ContactChangeRequests.CountAsync(r => r.EmployeeId == colleague)).Should().Be(1);
        (await db.Notifications.CountAsync(n => n.SourceType == nameof(LeaveRequest) && n.SourceId == leave.Id.ToString())).Should().Be(1);
        File.Exists(PathOf("colleague")).Should().BeTrue();
        (await db.Set<AuditLog>().CountAsync(l => l.NewValues != null && l.NewValues.Contains($"Bianchi{_key}"))).Should().Be(2);
        (await db.Set<AuditLog>().CountAsync(l => l.OldValues != null && l.OldValues.Contains($"Bianchi{_key}"))).Should().Be(1);
    }

    /// <summary>
    /// Asks the database for its text columns, so that a new table is searched too
    /// </summary>
    private static async Task<List<string>> FindInAllTablesAsync(ApplicationDbContext db, string text)
    {
        var columns = await db.Database.SqlQueryRaw<string>(
            "select '[' + TABLE_NAME + '].[' + COLUMN_NAME + ']' as Value from INFORMATION_SCHEMA.COLUMNS where DATA_TYPE in ('nvarchar','varchar') and TABLE_SCHEMA = 'dbo'").ToListAsync();
        columns.Should().HaveCountGreaterThan(100);
        var found = new List<string>();
        foreach (var column in columns)
        {
            var table = column[..column.IndexOf('.')];
            var sql = $"select count(*) as Value from {table} where {column[(column.IndexOf('.') + 1)..]} like {{0}}";
            if ((await db.Database.SqlQueryRaw<int>(sql, $"%{text}%").ToListAsync())[0] > 0)
                found.Add(column);
        }
        return found;
    }

    private Task<List<AuditLog>> LogsAsync(ApplicationDbContext db, string entityType) =>
        db.Set<AuditLog>().Where(l => l.EntityType == entityType && l.Details == _key).ToListAsync();

    private AuditLog NewLog(string entityType, string entityId, string? oldValues, string? newValues) => new()
    {
        UserId = "1", UserName = "admin", Action = "Update", EntityType = entityType, EntityId = entityId, OldValues = oldValues, NewValues = newValues, Details = _key
    };

    private Employee NewEmployee(int number, string lastName, Department department, Position position) => new()
    {
        FirstName = "Anna", LastName = lastName + _key, EmployeeNumber = $"{_key}-{number}", TaxCode = TaxCode(number), Email = $"{lastName}{_key}@test.local",
        HireDate = new DateTime(2010, 5, 6), Address = $"Via {(number == 1 ? _key : "B")}", EmergencyContactName = "M", CurrentSalary = 1000,
        EmploymentStatus = "Active", EmploymentType = "FullTime", Department = department, Position = position
    };

    private static Contract NewContract(Employee employee) => new() { Employee = employee, ContractType = "Indefinite", StartDate = new DateTime(2010, 5, 6), Salary = 1000 };

    private string TaxCode(int number) => $"TAX{_key}X{number}X";

    private string PathOf(string name) => Path.Combine(_folder, name);

    private string Store(string name)
    {
        File.WriteAllText(PathOf(name), "x");
        return PathOf(name);
    }

    private static AuditLog Admin() => new() { UserId = "0", UserName = "admin" };

    private async Task SetAsync(int id, Action<Employee> change)
    {
        await using var db = new ApplicationDbContext(_options);
        change(await db.Employees.SingleAsync(e => e.Id == id));
        await db.SaveChangesAsync();
    }

    private async Task<string?> DueStepAsync(int id)
    {
        await using var db = new ApplicationDbContext(_options);
        var rows = await Service(db).GetDueAsync(new DataRetentionSearchDto { PageSize = 100 });
        rows.TotalCount.Should().Be(rows.Items.Count());
        return rows.Items.SingleOrDefault(r => r.EmployeeId == id)?.Step;
    }

    private async Task<CleanUpResultDto> CleanUpAsync(int id, string step)
    {
        await using var db = new ApplicationDbContext(_options);
        return await Service(db).CleanUpAsync(id, step, Admin());
    }

    private DataRetentionService Service(ApplicationDbContext db) => new(
        new DataRetentionRepository(db),
        new LocalFileStorageService(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["FileStorage:BasePath"] = _folder }).Build(),
            NullLogger<LocalFileStorageService>.Instance),
        Mock.Of<IRedisCacheService>(),
        new CompanySettingsService(new CompanySettingsRepository(db), Options.Create(new LeaveSettings()), Options.Create(new DataRetentionSettings()),
            NullLogger<CompanySettingsService>.Instance),
        NullLogger<DataRetentionService>.Instance);
}
