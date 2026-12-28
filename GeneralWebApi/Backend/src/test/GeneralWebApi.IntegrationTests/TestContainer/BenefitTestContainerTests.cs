using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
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

    public BenefitTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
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
}
