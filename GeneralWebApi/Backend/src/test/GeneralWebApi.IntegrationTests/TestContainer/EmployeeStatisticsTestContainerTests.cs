using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.Base;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class EmployeeStatisticsTestContainerTests
{
    private static readonly DateTime Now = new(2027, 3, 15, 10, 0, 0, DateTimeKind.Utc);
    private readonly SqlServerTestcontainerFixture _dbFixture;

    public EmployeeStatisticsTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Statistics_Count_All_Employees_And_Keep_Currencies_Apart()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_dbFixture.ConnectionString)
            .Options);
        await using var transaction = await db.Database.BeginTransactionAsync(); // rolled back at the end

        // The other tests share the database: start from no employees
        await db.Employees.ExecuteUpdateAsync(s => s.SetProperty(e => e.IsDeleted, true));

        var research = new Department { Name = "Stat Research", Code = "STATRD", Level = 1, Path = "/STATRD" };
        var sales = new Department { Name = "Stat Sales", Code = "STATSA", Level = 1, Path = "/STATSA" };
        var first = New(1, research, 40_000, "EUR", new DateTime(2025, 3, 1), manager: true);
        first.Contracts.Add(NewContract("Indefinite", null));
        first.Contracts.Add(NewContract("Fixed", Now.AddDays(30)));
        first.Contracts.Add(NewContract("Fixed", Now.AddDays(200)));
        first.Contracts.Add(NewContract("Fixed", Now.AddDays(30), "Pending"));
        var deleted = New(7, research, 1, "EUR", Now);
        deleted.IsDeleted = true;
        db.Employees.AddRange(
            first,
            New(2, research, 50_000, "EUR", new DateTime(2027, 3, 10)),
            New(3, sales, 250_000, "EUR", new DateTime(2026, 12, 31), status: "Inactive"),
            New(4, sales, 90_000, "USD", new DateTime(2020, 1, 1), status: "Terminated"),
            New(5, null, null, null, new DateTime(2027, 2, 1), hours: null),
            New(6, null, 20, "EUR", new DateTime(2027, 6, 1)), // not hired yet
            deleted);
        await db.SaveChangesAsync();

        var result = await new EmployeeRepository(db, NullLogger<BaseRepository<Employee>>.Instance).GetStatisticsAsync(Now);

        Assert.Equal(6, result.Total);
        Assert.Equal(1, result.Managers);
        Assert.Equal(2, result.DepartmentCount);
        Assert.Equal([new("Active", 4), new("Inactive", 1), new("Terminated", 1)], result.Statuses);
        Assert.Equal([new("40", 5), new("", 1)], result.WorkingHours);
        Assert.Equal([new("", 2), new("Stat Research", 2), new("Stat Sales", 2)], result.Departments);

        // 24, 0, 3 and 1 months; the terminated and the future employee are left out
        Assert.Equal(0.6m, result.AverageTenureYears);

        Assert.Equal(12, result.HiresByMonth.Count);
        Assert.Equal(new MonthlyHiresDto(2026, 4, 0), result.HiresByMonth[0]);
        Assert.Equal([new(2026, 12, 1), new(2027, 1, 0), new(2027, 2, 1), new(2027, 3, 1)], result.HiresByMonth.TakeLast(4));
        Assert.Equal(["Stat 2", "Stat 5", "Stat 3"], result.RecentHires.Select(h => h.FullName));

        var personal = result.Personal!;
        Assert.Equal([new("Rome", 6)], personal.Cities);
        Assert.Equal([new("Fixed", 2), new("Indefinite", 1)], personal.ContractTypes);
        Assert.Equal(1, personal.ExpiringContracts);

        Assert.Equal(["EUR", "USD"], personal.Salaries.Select(s => s.Currency));
        var euro = personal.Salaries[0];
        Assert.Equal((4, 85_005m, 20m, 250_000m), (euro.Count, euro.Average, euro.Minimum, euro.Maximum));
        Assert.Equal([2, 1, 0, 0, 1], euro.Ranges.Select(r => r.Count)); // 50,000 belongs to the second range
        Assert.Equal(new DepartmentSalaryDto("Stat Sales", 1, 250_000, 250_000, 250_000), euro.Departments[0]);
        Assert.Equal(new DepartmentSalaryDto("Stat Research", 2, 45_000, 40_000, 50_000), euro.Departments[1]);
    }

    private static Employee New(int number, Department? department, decimal? salary, string? currency, DateTime hireDate,
        string status = "Active", int? hours = 40, bool manager = false) => new()
    {
        FirstName = "Stat",
        LastName = number.ToString(),
        EmployeeNumber = $"EMPSTAT{number}",
        Email = $"stat{number}@example.com",
        TaxCode = $"STATTEST0000000{number}",
        Department = department,
        CurrentSalary = salary,
        SalaryCurrency = currency,
        HireDate = hireDate,
        EmploymentStatus = status,
        EmploymentType = "FullTime",
        WorkingHoursPerWeek = hours,
        IsManager = manager,
        City = "Rome",
        Country = "Italy",
        IsActive = true,
    };

    private static Contract NewContract(string type, DateTime? endDate, string status = "Active") => new()
    {
        ContractType = type,
        StartDate = Now.AddYears(-1),
        EndDate = endDate,
        Status = status,
        IsActive = true,
    };
}
