using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BenefitsRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class BenefitTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly string _connectionString;

    public BenefitTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _connectionString = dbFixture.ConnectionString;
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(dbFixture.ConnectionString).Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Two_People_Cannot_Overwrite_Each_Other_And_Names_Are_Unique()
    {
        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var (one, two) = (new BenefitRepository(first), new BenefitRepository(second));

        var types = await one.GetTypesAsync();
        Assert.Equal(["Bonus", "PerformanceBonus", "Allowance", "MealVouchers"], types.Take(4).Select(t => t.Key!));
        one.Add(new BenefitType { Name = "bonus" });
        Assert.False(await one.TrySaveTypeAsync());

        var employee = new Employee { FirstName = "Benefit", LastName = "Test", EmployeeNumber = "BENEFIT1", Email = "benefit@test.local", TaxCode = "BENEFIT1", HireDate = new DateTime(2025, 1, 1) };
        var benefit = new EmployeeBenefit { Employee = employee, BenefitTypeId = types[0].Id, Amount = 100, Currency = "EUR", StartDate = new DateOnly(2026, 1, 1) };
        one.Add(benefit);
        Assert.True(await one.TrySaveAsync(benefit, 0));
        Assert.True((await one.GetTypesAsync())[0].IsUsed);

        var other = (await two.FindAsync(benefit.Id))!;
        benefit.Amount = 200;
        Assert.True(await one.TrySaveAsync(benefit, 1));
        other.Amount = 300;
        Assert.False(await two.TrySaveAsync(other, 1));

        var saved = Assert.Single(await two.GetByEmployeeAsync(employee.Id));
        Assert.Equal((200, 2, "Bonus"), (saved.Amount, saved.Version, saved.TypeKey));

        first.RemoveRange(benefit, employee);
        await first.SaveChangesAsync();
    }

    [Fact]
    public async Task A_Batch_Finds_Who_Works_In_The_Month_And_Gives_Nothing_Twice()
    {
        // With retries like the application, which allow a transaction only in an execution strategy
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_connectionString, sql => sql.EnableRetryOnFailure()).Options;
        await using var db = new ApplicationDbContext(options);
        var repository = new BenefitRepository(db);
        var department = new Department { Name = "Batch", Code = "BATCH", Path = "/batch" };
        Employee New(string name, DateTime hired, DateTime? left = null, string status = "Active") => new()
        {
            FirstName = "Batch", LastName = name, EmployeeNumber = $"BATCH{name}", Email = $"batch{name}@test.local", TaxCode = $"BATCH{name}",
            HireDate = hired, TerminationDate = left, EmploymentStatus = status, EmploymentType = "FullTime", Department = department
        };
        var (early, late) = (new DateTime(2020, 1, 1), new DateTime(2026, 6, 30));
        Employee[] all = [
            New("A", early), New("B", late), New("C", late.AddDays(1)), New("D", early, new(2026, 6, 1), "Terminated"),
            New("E", early, new(2026, 5, 31)), New("F", early, status: "Terminated")];
        db.AddRange(all);
        db.AddRange(
            new EmployeeBenefit { Employee = all[0], BenefitTypeId = 4, Amount = 8, Quantity = 20, Currency = "EUR", StartDate = new(2026, 6, 30) },
            new EmployeeBenefit { Employee = all[1], BenefitTypeId = 4, Amount = 8, Quantity = 20, Currency = "EUR", StartDate = new(2026, 7, 1) },
            new EmployeeBenefit { Employee = all[1], BenefitTypeId = 3, Amount = 50, Currency = "EUR", StartDate = new(2026, 8, 1) },
            new LeaveRequest { Employee = all[0], StartDate = new(2026, 5, 30), EndDate = new(2026, 6, 1), Status = LeaveStatuses.Approved },
            new LeaveRequest { Employee = all[0], StartDate = new(2026, 6, 8), EndDate = new(2026, 6, 9), Status = LeaveStatuses.Pending });
        await db.SaveChangesAsync();
        var ids = all.Select(e => e.Id).ToList();

        var vouchers = new BenefitPeriod(4, BenefitKinds.Units, new(2026, 6, 10), null);
        var found = await repository.GetCandidatesAsync(vouchers, 10, department.Id, null);
        Assert.Equal([("Batch A", true), ("Batch B", false), ("Batch D", false)], found.Select(c => (c.EmployeeName, c.AlreadyGiven)));
        Assert.Equal(new DateOnly(2026, 6, 1), Assert.Single(await repository.GetApprovedLeaveAsync(ids, new(2026, 6, 1), new(2026, 6, 30))).EndDate);
        // A monthly one is there in the whole period
        async Task<bool> HasMonthlyAsync(DateOnly? end) =>
            (await repository.GetCandidatesAsync(new(3, BenefitKinds.Monthly, new(2026, 6, 10), end), 10, null, [ids[1]])).Single().AlreadyGiven;
        Assert.Equal((true, false), (await HasMonthlyAsync(null), await HasMonthlyAsync(new(2026, 7, 31))));

        async Task<bool> SaveAsync(int[] employees, params int[] expected)
        {
            await using var own = new ApplicationDbContext(options);
            return await new BenefitRepository(own).TrySaveBatchAsync(vouchers, [.. employees.Select(id => new EmployeeBenefit
            {
                EmployeeId = id, BenefitTypeId = 4, Amount = 9, Quantity = 1, Currency = "EUR", StartDate = vouchers.Start, CreatedAt = DateTime.UtcNow
            })], [.. expected]);
        }
        Assert.False(await SaveAsync([ids[0], ids[1]])); // All or nobody
        // The same list sent more than once at the same moment
        Assert.Single(await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => SaveAsync([ids[0], ids[1], ids[3]], ids[0]))), saved => saved);
        Assert.Equal(3, await db.EmployeeBenefits.CountAsync(b => ids.Contains(b.EmployeeId) && b.StartDate == vouchers.Start));
        Assert.Equal(9, await repository.GetLastAmountAsync(4));
    }
}
