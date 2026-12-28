using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Budgets;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BudgetsRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class BudgetTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public BudgetTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(dbFixture.ConnectionString).Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Costs_Follow_The_Days_Of_Work_And_The_History_Of_Each_Employee()
    {
        await using var db = new ApplicationDbContext(_options);
        await using var transaction = await db.Database.BeginTransactionAsync(); // rolled back at the end

        // The other tests share the database: start from no employees
        await db.Employees.ExecuteUpdateAsync(s => s.SetProperty(e => e.IsDeleted, true));

        var research = new Department { Name = "Budget Research", Code = "BUDRD", Level = 1, Path = "/BUDRD" };
        var sales = new Department { Name = "Budget Sales", Code = "BUDSA", Level = 1, Path = "/BUDSA", IsDeleted = true };
        var unused = new Department { Name = "Budget Unused", Code = "BUDUN", Level = 1, Path = "/BUDUN", IsDeleted = true };

        var old = New(1, research, 36_000, new DateTime(2020, 1, 1));
        var left = New(2, research, 12_000, new DateTime(2024, 4, 10), new DateTime(2027, 1, 31), "Terminated");
        var hired = New(3, sales, 12_000, new DateTime(2027, 2, 15));
        var unknownDay = New(4, sales, 12_000, new DateTime(2020, 1, 1), null, "Terminated");
        var dollars = New(5, sales, 500_000, new DateTime(2020, 1, 1));
        dollars.SalaryCurrency = "USD";
        var moved = New(6, research, 24_000, new DateTime(2020, 1, 1));
        var gone = New(7, sales, 12_000, new DateTime(2020, 1, 1), null, "Terminated");
        var alone = New(8, null, 1_200, new DateTime(2020, 1, 1));
        var before = New(9, sales, 12_000, new DateTime(2020, 1, 1), new DateTime(2026, 12, 31), "Terminated");
        var later = New(10, sales, 12_000, new DateTime(2028, 1, 1));
        db.AddRange(old, left, hired, unknownDay, dollars, moved, gone, alone, before, later, unused);
        db.AddRange(
            NewChange(moved, null, sales, 12_000),
            NewChange(moved, new DateOnly(2027, 3, 10), research, 24_000),
            NewChange(gone, null, sales, 12_000),
            NewChange(gone, new DateOnly(2027, 1, 31), sales, 12_000, "Terminated"));
        db.AddRange(
            NewBenefit(old, 3, 100, new DateOnly(2020, 1, 10), end: new DateOnly(2027, 2, 10)),
            NewBenefit(old, 1, 1_000, new DateOnly(2027, 12, 15)),
            NewBenefit(old, 1, 9_000, new DateOnly(2026, 12, 15)),
            NewBenefit(old, 1, 9_000, new DateOnly(2027, 12, 15), currency: "USD"),
            NewBenefit(left, 3, 50, new DateOnly(2026, 12, 20)),
            NewBenefit(before, 3, 50, new DateOnly(2026, 1, 1)),
            NewBenefit(hired, 4, 8, new DateOnly(2027, 3, 1), quantity: 10));
        db.Add(new Budget
        {
            Year = 2027, Total = 90_000, Currency = "EUR",
            Departments = [new() { Department = research, Month = 1, Amount = 4_500 }, new() { Department = research, Month = 12, Amount = 7_000 }]
        });
        await db.SaveChangesAsync();
        var repository = new BudgetRepository(db);

        var result = await repository.GetWithCostsAsync(2027, new DateOnly(2027, 3, 15));

        Assert.Equal((90_000m, "EUR", 1, 3), (result.Total, result.Currency, result.Version, result.MonthsBegun));
        Assert.DoesNotContain(result.Departments, d => d.Name == "Budget Unused");
        var inResearch = result.Departments.Single(d => d.Name == "Budget Research");
        Assert.Equal([4_000, 3_000, 5_000], Rounded(inResearch.Salaries).Take(3));
        Assert.Equal(5_000, Math.Round(inResearch.Salaries[11], 2));
        Assert.Equal([150, 100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1_000], inResearch.Benefits);
        Assert.Equal([4_500, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 7_000], inResearch.Budget);
        var inSales = result.Departments.Single(d => d.Name == "Budget Sales");
        Assert.True(inSales.IsDeleted);
        Assert.Equal([2_000, 1_500, 1_000, 1_000], Rounded(inSales.Salaries).Take(4)); // 14 of 28 days in February
        Assert.Equal([0, 0, 80, 0], inSales.Benefits.Take(4));
        var without = result.Departments[^1];
        Assert.Null(without.DepartmentId);
        Assert.All(Rounded(without.Salaries), salary => Assert.Equal(100, salary));

        // Without a budget, and before or after today
        Assert.Equal((null, "EUR", 0, 12), await SummaryAsync(2026));
        Assert.Equal((null, "EUR", 0, 0), await SummaryAsync(2028));

        async Task<(decimal?, string?, int, int)> SummaryAsync(int year)
        {
            var other = await repository.GetWithCostsAsync(year, new DateOnly(2027, 3, 15));
            return (other.Total, other.Currency, other.Version, other.MonthsBegun);
        }
    }

    [Fact]
    public async Task Two_People_Cannot_Overwrite_Each_Other()
    {
        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var (one, two) = (new BudgetRepository(first), new BudgetRepository(second));
        var budget = new Budget { Year = 2099, Total = 100, Currency = "EUR" };
        one.Add(budget);
        var same = new Budget { Year = 2099, Total = 200, Currency = "EUR" };
        two.Add(same);

        Assert.True(await one.TrySaveAsync(budget, 0));
        Assert.False(await two.TrySaveAsync(same, 0));

        var other = (await two.FindAsync(2099))!;
        budget.Total = 300;
        Assert.True(await one.TrySaveAsync(budget, 1));
        other.Total = 400;
        Assert.False(await two.TrySaveAsync(other, 1));
        Assert.Equal((300, 2), ((int)(await two.FindAsync(2099))!.Total, budget.Version));

        first.Remove(budget);
        await first.SaveChangesAsync();
    }

    private static decimal[] Rounded(decimal[] values) => Array.ConvertAll(values, v => Math.Round(v, 2));

    private static Employee New(int number, Department? department, decimal salary, DateTime hired, DateTime? left = null, string status = "Active") => new()
    {
        FirstName = "Budget",
        LastName = number.ToString(),
        EmployeeNumber = $"EMPBUDGET{number}",
        Email = $"budget{number}@example.com",
        TaxCode = $"BUDGETTEST0000{number:D2}",
        Department = department,
        CurrentSalary = salary,
        SalaryCurrency = "EUR",
        HireDate = hired,
        TerminationDate = left,
        EmploymentStatus = status,
        EmploymentType = "FullTime",
        IsActive = true,
    };

    private static EmploymentChange NewChange(Employee employee, DateOnly? day, Department department, decimal salary, string status = "Active") => new()
    {
        Employee = employee,
        EffectiveDate = day,
        Department = department,
        EmploymentStatus = status,
        EmploymentType = "FullTime",
        Salary = salary,
        SalaryCurrency = "EUR",
    };

    private static EmployeeBenefit NewBenefit(Employee employee, int type, decimal amount, DateOnly start, DateOnly? end = null, int? quantity = null, string currency = "EUR") => new()
    {
        Employee = employee,
        BenefitTypeId = type,
        Amount = amount,
        Quantity = quantity,
        Currency = currency,
        StartDate = start,
        EndDate = end,
    };
}
