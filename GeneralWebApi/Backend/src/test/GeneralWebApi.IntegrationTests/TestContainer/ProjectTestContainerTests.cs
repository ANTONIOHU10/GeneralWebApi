using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.ProjectsRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class ProjectTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public ProjectTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        // With retries like the application, which allow a transaction only in an execution strategy
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString, sql => sql.EnableRetryOnFailure()).Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Costs_Are_The_Part_Of_The_Time_In_The_Project()
    {
        await using var db = new ApplicationDbContext(_options);
        // From 16 November 2026 to 15 February 2027
        var project = NewProject("Costs", new(2026, 11, 16), new(2027, 2, 15));
        var whole = New(1, 36_000);
        var raised = New(2, 12_000); // Twice as much from January
        var left = New(3, 12_000, left: new DateTime(2026, 12, 31));
        var unknownDay = New(4, 12_000, status: "Terminated");
        var dollars = New(5, 12_000);
        dollars.SalaryCurrency = "USD";
        var hired = New(6, 12_000, hired: new DateTime(2027, 2, 15)); // 14 days in February, one of them in the project
        project.Assignments = [
            Assign(whole, 50, project.StartDate, project.EndDate), Assign(raised, 100, new(2026, 12, 1), new(2027, 1, 31)),
            Assign(left, 100, project.StartDate, project.EndDate), Assign(unknownDay, 100, project.StartDate, project.EndDate),
            Assign(dollars, 100, project.StartDate, project.EndDate), Assign(hired, 100, project.StartDate, project.EndDate)
        ];
        var removed = Assign(whole, 50, project.StartDate, project.EndDate);
        removed.IsDeleted = true;
        project.Assignments.Add(removed);
        db.Add(project);
        db.AddRange(
            new EmploymentChange { Employee = raised, Salary = 6_000, SalaryCurrency = "EUR", EmploymentStatus = "Active", EmploymentType = "FullTime" },
            new EmploymentChange { Employee = raised, Salary = 12_000, SalaryCurrency = "EUR", EmploymentStatus = "Active", EmploymentType = "FullTime", EffectiveDate = new(2027, 1, 1) },
            NewBenefit(whole, 3, 100, new(2020, 1, 10), end: new(2026, 12, 3)),
            NewBenefit(whole, 1, 1_000, new(2027, 1, 20)),
            NewBenefit(whole, 1, 9_000, new(2026, 10, 31)),
            NewBenefit(whole, 1, 9_000, new(2027, 3, 1)),
            NewBenefit(left, 1, 500, new(2027, 1, 20)), // Paid after the last day: of no project
            NewBenefit(hired, 4, 8, new(2027, 2, 1), quantity: 14));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repository = new ProjectRepository(db);

        var read = (await repository.GetAsync(project.Id))!;
        Assert.Equal(6, read.Assignments.Count);
        var costs = await repository.GetCostsAsync([read]);

        (decimal[] Salaries, decimal[] Benefits) Of(Employee employee)
        {
            var cost = costs.Single(c => c.AssignmentId == read.Assignments.Single(a => a.EmployeeId == employee.Id).Id);
            return (Array.ConvertAll(cost.Salaries, v => Math.Round(v, 2)), Array.ConvertAll(cost.Benefits, v => Math.Round(v, 2)));
        }
        Assert.Equal([750, 1_500, 1_500, 803.57m], Of(whole).Salaries); // 15 of 30 days, then 15 of 28
        Assert.Equal([25, 50, 500, 0], Of(whole).Benefits);
        Assert.Equal([0, 500, 1_000, 0], Of(raised).Salaries);
        Assert.Equal([500, 1_000, 0, 0], Of(left).Salaries);
        Assert.Equal([0, 0, 0, 0], Of(left).Benefits);
        Assert.Equal(0, Of(unknownDay).Salaries.Sum() + Of(dollars).Salaries.Sum());
        Assert.Equal([0, 0, 0, 35.71m], Of(hired).Salaries); // 1,000 / 28
        Assert.Equal([0, 0, 0, 8], Of(hired).Benefits);

        var found = await repository.SearchAsync("COSTS", 1, 10);
        Assert.Equal((1, 6), (found.TotalCount, found.Items.Single().Assignments.Count));
        Assert.True(await repository.IsNameUsedAsync(project.Name, null));
        Assert.False(await repository.IsNameUsedAsync(project.Name, project.Id));
    }

    [Fact]
    public async Task Nobody_Gives_More_Than_All_Of_The_Time()
    {
        await using var db = new ApplicationDbContext(_options);
        var (one, two) = (NewProject("Time one", new(2027, 1, 1), new(2027, 12, 31)), NewProject("Time two", new(2027, 1, 1), new(2027, 12, 31)));
        var (busy, racing) = (New(11, 1), New(12, 1));
        db.AddRange(one, two, busy, racing);
        await db.SaveChangesAsync();

        Task<AssignmentSaveResult> SaveAsync(Project project, Employee employee, int percent, DateOnly from, DateOnly until) => WithNewAsync(repository =>
            repository.TrySaveAsync(new ProjectAssignment { ProjectId = project.Id, EmployeeId = employee.Id, Percent = percent, StartDate = from, EndDate = until }, 0));

        Assert.Equal(AssignmentSaveResult.Saved, await SaveAsync(one, busy, 60, new(2027, 1, 1), new(2027, 6, 30)));
        Assert.Equal(AssignmentSaveResult.MoreThanAllTime, await SaveAsync(two, busy, 41, new(2027, 6, 30), new(2027, 8, 1)));
        Assert.Equal(AssignmentSaveResult.Saved, await SaveAsync(two, busy, 40, new(2027, 6, 30), new(2027, 8, 1)));
        Assert.Equal(AssignmentSaveResult.Saved, await SaveAsync(two, busy, 100, new(2027, 8, 2), new(2027, 8, 2)));

        // A change does not count the old value of the same assignment, and only of the version that was read
        var id = (await db.ProjectAssignments.AsNoTracking().SingleAsync(a => a.EmployeeId == busy.Id && a.Percent == 60)).Id;
        Task<AssignmentSaveResult> ChangeAsync(int percent, int version) => WithNewAsync(async repository =>
        {
            var assignment = (await repository.FindAssignmentAsync(id))!;
            assignment.Percent = percent;
            return await repository.TrySaveAsync(assignment, version);
        });
        Assert.Equal(AssignmentSaveResult.MoreThanAllTime, await ChangeAsync(61, 1));
        Assert.Equal(AssignmentSaveResult.Saved, await ChangeAsync(55, 1));
        Assert.Equal(AssignmentSaveResult.ChangedBySomeoneElse, await ChangeAsync(50, 1));

        // At the same moment
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => SaveAsync(i % 2 == 0 ? one : two, racing, 40, new(2027, 1, 1), new(2027, 1, 31))));
        Assert.Equal((2, 4), (results.Count(r => r == AssignmentSaveResult.Saved), results.Count(r => r == AssignmentSaveResult.MoreThanAllTime)));

        // Removed ones do not count
        Assert.True(await WithNewAsync(async repository =>
        {
            var assignment = (await repository.FindAssignmentAsync(id))!;
            assignment.IsDeleted = true;
            return await repository.TryDeleteAsync(assignment);
        }));
        Assert.Equal(AssignmentSaveResult.Saved, await SaveAsync(one, busy, 100, new(2027, 1, 1), new(2027, 6, 29)));
    }

    private async Task<T> WithNewAsync<T>(Func<ProjectRepository, Task<T>> action)
    {
        await using var db = new ApplicationDbContext(_options);
        return await action(new ProjectRepository(db));
    }

    private static Project NewProject(string name, DateOnly from, DateOnly until) => new()
    {
        Name = $"{name} {Guid.NewGuid():N}", StartDate = from, EndDate = until, Budget = 1_000, Currency = "EUR"
    };

    private static ProjectAssignment Assign(Employee employee, int percent, DateOnly from, DateOnly until) => new()
    {
        Employee = employee, Percent = percent, StartDate = from, EndDate = until
    };

    private static Employee New(int number, decimal salary, DateTime? hired = null, DateTime? left = null, string status = "Active") => new()
    {
        FirstName = "Project",
        LastName = number.ToString(),
        EmployeeNumber = $"EMPPROJECT{number}",
        Email = $"project{number}@example.com",
        TaxCode = $"PROJECTTEST000{number:D2}",
        CurrentSalary = salary,
        SalaryCurrency = "EUR",
        HireDate = hired ?? new DateTime(2020, 1, 1),
        TerminationDate = left,
        EmploymentStatus = status,
        EmploymentType = "FullTime",
        IsActive = true,
    };

    private static EmployeeBenefit NewBenefit(Employee employee, int type, decimal amount, DateOnly start, DateOnly? end = null, int? quantity = null) => new()
    {
        Employee = employee, BenefitTypeId = type, Amount = amount, Quantity = quantity, Currency = "EUR", StartDate = start, EndDate = end
    };
}
