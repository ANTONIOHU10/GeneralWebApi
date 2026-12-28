using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Base;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using GeneralWebApi.Integration.Seeds;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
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
        Assert.True(await again.EmployeeBenefits.CountAsync() > count * 5);
        Assert.Equal(count, await again.ProjectAssignments.CountAsync());

        await Check_Pages_Should_Hold_Every_Row_OnceAsync(again);

        // The keys were given by the seeder: new rows must go on after them
        var employee = await again.Employees.AsNoTracking().FirstAsync();
        (employee.Id, employee.EmployeeNumber, employee.TaxCode) = (0, "NEXT", "");
        again.Add(employee);
        await again.SaveChangesAsync();
        Assert.Equal(count + 1, employee.Id);
    }

    private static async Task Check_Pages_Should_Hold_Every_Row_OnceAsync(ApplicationDbContext db)
    {
        var contracts = new ContractRepository(db, NullLogger<BaseRepository<Contract>>.Instance);
        var expired = await db.Contracts.Where(c => c.EndDate < DateTime.Today).OrderBy(c => c.EndDate).ThenBy(c => c.Id).Select(c => c.Id).ToListAsync();
        Assert.True(expired.Count > 20);
        Assert.Equal(expired, await ReadAllAsync(page => contracts.GetExpiredContractsAsync(page, 20)));
        foreach (var key in new[] { "employeeName", "contractType", "endDate" })
            Assert.Equal(expired.Order(), (await ReadAllAsync(page => contracts.GetExpiredContractsAsync(page, 20, key, true))).Order());
        Assert.All((await contracts.GetExpiredContractsAsync(1, 20)).Items, c => Assert.NotNull(c.Employee.Department));

        var leave = new LeaveRequestRepository(db, NullLogger<BaseRepository<LeaveRequest>>.Instance);
        var pending = await db.LeaveRequests.Where(r => r.Status == "Pending").OrderBy(r => r.StartDate).ThenBy(r => r.Id).Select(r => r.Id).ToListAsync();
        Assert.True(pending.Count > 20);
        Assert.Equal(pending, await ReadAllAsync(page => leave.GetPendingAsync(new() { PageNumber = page, PageSize = 20 }, null, null)));
        foreach (var key in new[] { "employeeName", "type", "startDate", "workingDays" })
            Assert.Equal(pending.Order(), (await ReadAllAsync(page => leave.GetPendingAsync(new() { PageNumber = page, PageSize = 20, SortBy = key }, null, null))).Order());
    }

    private static async Task<List<int>> ReadAllAsync<T>(Func<int, Task<PagedResult<T>>> getPage) where T : BaseEntity
    {
        var ids = new List<int>();
        for (var page = 1; ; page++)
        {
            var result = await getPage(page);
            ids.AddRange(result.Items.Select(i => i.Id));
            if (!result.HasNextPage)
            {
                Assert.Equal(result.TotalCount, ids.Count);
                return ids;
            }
        }
    }

    private DbContextOptions<ApplicationDbContext> Options() =>
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(_connectionString).Options;
}
