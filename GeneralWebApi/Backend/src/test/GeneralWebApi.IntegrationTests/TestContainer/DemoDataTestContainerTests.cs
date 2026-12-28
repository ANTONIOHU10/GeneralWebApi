using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Seeds;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class DemoDataTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public DemoDataTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        // Of its own, because the other tests add employees
        var connection = new SqlConnectionStringBuilder(dbFixture.ConnectionString) { InitialCatalog = "DemoData" };
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString).Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Demo_Data_Should_Be_Complete_Legal_And_Added_Once()
    {
        await using var db = new ApplicationDbContext(_options);
        await db.Database.MigrateAsync();
        await DemoDataSeeder.SeedAsync(db); // Without the default accounts there is nobody to show it to
        Assert.False(await db.Employees.AnyAsync());

        await UserSeeder.SeedAsync(db);
        await DemoDataSeeder.SeedAsync(db);
        var count = await db.Employees.CountAsync();
        await using var again = new ApplicationDbContext(_options);
        await DemoDataSeeder.SeedAsync(again);

        Assert.InRange(count, 30, 60);
        Assert.Equal(count, await again.Employees.CountAsync());
        Assert.True(await again.Users.AllAsync(u => u.EmployeeId != null));
        Assert.False(await again.Employees.AnyAsync(e => e.FirstName.Contains("?") || e.LastName.Contains("?")));
        Assert.True(await again.LeaveRequests.AnyAsync());
        Assert.Equal(4, await again.Projects.CountAsync(p => p.Assignments.Any()));
        Assert.Equal(2, await again.Budgets.CountAsync(b => b.Departments.Sum(d => d.Amount) <= b.Total));
        Assert.Equal(5, await again.EmployeeBenefits.Select(b => b.BenefitTypeId).Distinct().CountAsync());
        Assert.Equal(3, await again.ContractApprovals.CountAsync(a => a.Status == "Pending"));

        var contracts = await again.Contracts.AsNoTracking().ToListAsync();
        foreach (var contract in contracts)
        {
            var others = contracts.Where(c => c.EmployeeId == contract.EmployeeId).ToList<Contract>();
            Assert.DoesNotContain(ContractTermRules.Check(contract, others, DateTime.Today, ContractTermRules.DefaultOwnReasonsUntil), i => i.IsError);
        }
    }
}
