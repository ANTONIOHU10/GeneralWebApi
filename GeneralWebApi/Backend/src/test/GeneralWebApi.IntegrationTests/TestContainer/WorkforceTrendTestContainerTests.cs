using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class WorkforceTrendTestContainerTests
{
    // The months go from April 2024 (0) to March 2027 (35)
    private static readonly DateTime Now = new(2027, 3, 15, 10, 0, 0, DateTimeKind.Utc);
    private readonly SqlServerTestcontainerFixture _dbFixture;

    public WorkforceTrendTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Trend_Follows_Hires_Leavers_And_The_History_Of_Each_Employee()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_dbFixture.ConnectionString)
            .Options);
        await using var transaction = await db.Database.BeginTransactionAsync(); // rolled back at the end

        // The other tests share the database: start from no employees
        await db.Employees.ExecuteUpdateAsync(s => s.SetProperty(e => e.IsDeleted, true));

        var research = new Department { Name = "Trend Research", Code = "TRENDRD", Level = 1, Path = "/TRENDRD" };
        var sales = new Department { Name = "Trend Sales", Code = "TRENDSA", Level = 1, Path = "/TRENDSA" };

        var old = New(1, research, 40_000, new DateTime(2020, 1, 1));
        old.Contracts.Add(NewContract(new DateTime(2027, 3, 31)));
        old.Contracts.Add(NewContract(new DateTime(2027, 3, 31), "Pending"));
        old.Contracts.Add(NewContract(new DateTime(2027, 4, 1)));
        var left = New(2, research, 60_000, new DateTime(2024, 4, 10), new DateTime(2027, 1, 31), "Terminated");
        var leavesToday = New(3, sales, 30_000, new DateTime(2027, 2, 1), new DateTime(2027, 3, 15));
        var leavesLater = New(4, sales, 30_000, new DateTime(2027, 2, 1), new DateTime(2027, 3, 31));
        var unknownDay = New(5, sales, 30_000, new DateTime(2020, 1, 1), null, "Terminated");
        var future = New(6, sales, 30_000, new DateTime(2027, 3, 16));
        var dollars = New(7, sales, 500_000, new DateTime(2020, 1, 1));
        dollars.SalaryCurrency = "USD";
        // From sales to research in January 2027, with a higher salary; the second row of the day corrects the first
        var moved = New(8, research, 50_000, new DateTime(2026, 12, 1));
        // Left in February 2027, which only the history tells
        var gone = New(9, sales, 20_000, new DateTime(2020, 1, 1), null, "Terminated");
        db.AddRange(old, left, leavesToday, leavesLater, unknownDay, future, dollars, moved, gone);
        db.AddRange(
            NewChange(moved, null, sales, 30_000),
            NewChange(moved, new DateOnly(2027, 1, 20), sales, 45_000),
            NewChange(moved, new DateOnly(2027, 1, 20), research, 50_000),
            NewChange(gone, null, sales, 20_000),
            NewChange(gone, new DateOnly(2027, 2, 10), sales, 20_000, "Terminated"));
        db.AddRange(
            NewLeave(old, new DateOnly(2027, 1, 30), 5),
            NewLeave(old, new DateOnly(2027, 1, 4), 0.5m),
            NewLeave(old, new DateOnly(2027, 1, 11), 3, LeaveStatuses.Rejected),
            NewLeave(old, new DateOnly(2027, 3, 16), 3)); // not started yet
        db.AddRange(
            NewBenefit(old, 1, 1_000, new DateOnly(2027, 1, 15)),
            NewBenefit(old, 1, 9_000, new DateOnly(2027, 1, 15), currency: "USD"),
            NewBenefit(old, 1, 9_000, new DateOnly(2027, 3, 16)), // not paid yet
            NewBenefit(old, 3, 100, new DateOnly(2020, 1, 10), end: new DateOnly(2027, 2, 10)),
            NewBenefit(left, 3, 50, new DateOnly(2026, 12, 20)), // until the person left in January
            NewBenefit(leavesLater, 4, 8, new DateOnly(2027, 3, 1), quantity: 10));
        await db.SaveChangesAsync();
        var repository = new WorkforceTrendRepository(db);

        var all = await repository.GetAsync(new(WorkforceSplit.None, null, null), Now);

        Assert.Equal((2024, 4, "EUR"), (all.FirstYear, all.FirstMonth, all.SalaryCurrency));
        var total = Assert.Single(all.Groups);
        Assert.Equal(37, total.Headcount.Length);
        Assert.Equal([3, 4], total.Headcount.Take(2)); // before April 2024, and at its end
        Assert.Equal([4, 5, 4, 5, 4], total.Headcount.TakeLast(5)); // November to March
        Assert.Equal((1, 1, 0, 2, 0), (total.Hires[0], total.Hires[32], total.Hires[33], total.Hires[34], total.Hires[35]));
        Assert.Equal([0, 1, 1, 1], total.Leavers.TakeLast(4));
        Assert.Equal(3, total.Leavers.Sum());
        // At the end of each month there are as many as before, with who came and without who left
        for (var month = 0; month < 36; month++)
            Assert.Equal(total.Headcount[month + 1], total.Headcount[month] + total.Hires[month] - total.Leavers[month]);
        Assert.Equal([5.5m, 0, 0], total.LeaveDays!.TakeLast(3));
        Assert.Equal([0, 0, 1], total.EndingContracts!.TakeLast(3));
        Assert.All(total.Benefits!.Take(32), amount => Assert.Equal(100, amount));
        Assert.Equal([150, 1_150, 100, 80], total.Benefits.TakeLast(4));
        // Dollars are left out: 40 + 60 + 20 + 30 thousand in December, 40 + 30 + 50 in March
        Assert.Equal((150_000m, 4), (total.SalarySum![32], total.SalaryCount![32]));
        Assert.Equal((120_000m, 3), (total.SalarySum[35], total.SalaryCount[35]));

        var departments = (await repository.GetAsync(new(WorkforceSplit.Department, null, null), Now)).Groups;
        var (inResearch, inSales) = (departments.Single(g => g.Name == "Trend Research"), departments.Single(g => g.Name == "Trend Sales"));
        Assert.Equal(2, departments.Count);
        Assert.Equal([2, 2, 2, 2], inResearch.Headcount.TakeLast(4)); // one left and one moved in during January
        Assert.Equal([3, 2, 3, 2], inSales.Headcount.TakeLast(4));
        Assert.Equal((0, 1), (inResearch.Hires[32], inSales.Hires[32]));
        Assert.Equal(90_000m, inResearch.SalarySum![33]);

        var onlySales = await repository.GetAsync(new(WorkforceSplit.None, sales.Id, null), Now);
        Assert.Equal(inSales.Headcount, onlySales.Groups.Single().Headcount);
        Assert.Equal(inSales.SalarySum, onlySales.Groups.Single().SalarySum);

        Assert.Equal([150, 1_150, 100, 0], inResearch.Benefits!.TakeLast(4));

        var types = (await repository.GetAsync(new(WorkforceSplit.BenefitType, null, null), Now)).Groups;
        Assert.Equal([("Bonus", 0), ("Allowance", 2), ("MealVouchers", 3)], types.Select(g => (g.Name, g.Rank!.Value)));
        Assert.Equal([150, 150, 100, 0], types[1].Benefits!.TakeLast(4));
        Assert.Equal(80, types[2].Benefits![35]);

        var cities = (await repository.GetAsync(new(WorkforceSplit.City, null, null), Now)).Groups;
// Cities where nobody works today are among the others
        Assert.Equal(["City 1", "City 4", "City 7", "City 8"], cities.Where(g => g.Rank != null).Select(g => g.Name).Order());
        Assert.Equal(2, cities.Single(g => g.Rank == null).Headcount[1]);
        var elsewhere = await repository.GetAsync(new(WorkforceSplit.None, null, "Nowhere"), Now);
        Assert.Equal(0, elsewhere.Groups.Single().Headcount.Sum());
    }

    private static Employee New(int number, Department department, decimal salary, DateTime hired, DateTime? left = null, string status = "Active") => new()
    {
        FirstName = "Trend",
        LastName = number.ToString(),
        EmployeeNumber = $"EMPTREND{number}",
        Email = $"trend{number}@example.com",
        TaxCode = $"TRENDTEST000000{number}",
        Department = department,
        CurrentSalary = salary,
        SalaryCurrency = "EUR",
        HireDate = hired,
        TerminationDate = left,
        EmploymentStatus = status,
        EmploymentType = "FullTime",
        City = $"City {number}",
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

    private static LeaveRequest NewLeave(Employee employee, DateOnly start, decimal days, string status = LeaveStatuses.Approved) => new()
    {
        Employee = employee,
        StartDate = start,
        EndDate = start.AddDays(7),
        WorkingDays = days,
        Status = status,
        IsActive = true,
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

    private static Contract NewContract(DateTime end, string status = "Active") => new()
    {
        ContractType = "Fixed",
        StartDate = Now.AddYears(-1),
        EndDate = end,
        Status = status,
        IsActive = true,
    };
}
