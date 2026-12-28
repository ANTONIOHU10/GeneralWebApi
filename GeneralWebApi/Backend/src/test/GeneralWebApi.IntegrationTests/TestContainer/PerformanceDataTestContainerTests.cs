using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Seeds;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class PerformanceDataTestContainerTests
{
    private readonly string _connectionString;

    public PerformanceDataTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        // Of its own, because the other tests add employees
        _connectionString = new SqlConnectionStringBuilder(dbFixture.ConnectionString) { InitialCatalog = "PerformanceData" }.ConnectionString;
    }

    [Fact]
    public async Task Performance_Data_Should_Fit_Together_And_Be_Added_Once()
    {
        const int count = 300;
        await using (var db = new ApplicationDbContext(Options()))
        {
            await db.Database.MigrateAsync();
            await UserSeeder.SeedAsync(db);
            await PerformanceDataSeeder.SeedAsync(db, count);
        }

        await using var again = new ApplicationDbContext(Options());
        await PerformanceDataSeeder.SeedAsync(again, count);

        Assert.Equal(count, await again.Employees.CountAsync());
        Assert.Equal(count * 50, await again.Set<AuditLog>().CountAsync());
        Assert.Equal(1, await again.Employees.CountAsync(e => e.ManagerId == null));
        Assert.True(await again.Users.AllAsync(u => u.EmployeeId != null));
        Assert.True(await again.Employees.AllAsync(e => e.Contracts.Any()));
        Assert.True(await again.ContractApprovals.AnyAsync(a => a.Status == "Pending" && a.Contract.Status == "Pending"));
        Assert.True(await again.ContractApprovals.AllAsync(a => a.ApprovalSteps.Count == 2));
        Assert.True(await again.LeaveRequests.AnyAsync(r => r.Status == "Pending" && r.StartDate > DateOnly.FromDateTime(DateTime.Today)));
        Assert.False(await again.LeaveBalances.AnyAsync(b => b.UsedDays > b.EntitledDays));

        // The keys were given by the seeder: new rows must go on after them
        var employee = await again.Employees.AsNoTracking().FirstAsync();
        (employee.Id, employee.EmployeeNumber, employee.TaxCode) = (0, "NEXT", "");
        again.Add(employee);
        await again.SaveChangesAsync();
        Assert.Equal(count + 1, employee.Id);
    }

    private DbContextOptions<ApplicationDbContext> Options() =>
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_connectionString).Options;
}
