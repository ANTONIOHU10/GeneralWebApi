using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.SettingsRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class CompanySettingsTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public CompanySettingsTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        // Of its own, because the settings apply to all other tests too
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(new SqlConnectionStringBuilder(dbFixture.ConnectionString) { InitialCatalog = "CompanySettings" }.ConnectionString)
            .Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Settings_Should_Be_Saved_Changed_And_Reset()
    {
        await using (var db = new ApplicationDbContext(_options))
            await db.Database.MigrateAsync();

        await ChangeAsync(24, ("12-07", "Sant'Ambrogio"), ("2027-08-16", "Chiusura è"));
        // The same day with another name: the unique index must not see both
        await ChangeAsync(25, ("12-07", "Patrono"));

        await using var check = new ApplicationDbContext(_options);
        Assert.Equal("25", (await check.SystemSettings.SingleAsync()).Value);
        Assert.Equal("Patrono", (await check.CompanyHolidays.SingleAsync()).Name);
        Assert.Contains("Chiusura è", (await check.Set<AuditLog>().OrderBy(a => a.Id).LastAsync()).OldValues);

        await ChangeAsync(20);
        Assert.False(await check.SystemSettings.AnyAsync());
        Assert.False(await check.CompanyHolidays.AnyAsync());
    }

    private async Task ChangeAsync(int days, params (string Day, string Name)[] holidays)
    {
        await using var db = new ApplicationDbContext(_options);
        var service = new CompanySettingsService(new CompanySettingsRepository(db), Options.Create(new LeaveSettings()),
            Options.Create(new DataRetentionSettings()), NullLogger<CompanySettingsService>.Instance);
        var dto = await service.GetForEditAsync();
        dto.AnnualLeaveDays = days;
        dto.CompanyHolidays = holidays.Select(h => new DTOs.Settings.CompanyHolidayDto { Day = h.Day, Name = h.Name }).ToList();
        await service.UpdateAsync(dto, new AuditLog { UserId = "1", UserName = "admin" });
    }
}
