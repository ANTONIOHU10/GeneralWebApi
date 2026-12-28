using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Settings;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.SettingsRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.UnitTests.Services;

public sealed class CompanySettingsServiceTests : IDisposable
{
    private readonly ApplicationDbContext _context = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task WithoutChanges_TheConfigurationApplies()
    {
        var settings = await Service(annualDays: 26).GetAsync();
        settings.Should().BeEquivalentTo(new
        {
            AnnualLeaveDays = 26,
            CleanUpAfterDays = 30,
            AnonymizeAfterYears = 10,
            ContributionPercent = 0,
            OwnReasonsUntil = new DateOnly(2026, 12, 31)
        });
        settings.CompanyHolidays.Should().BeEmpty();
    }

    [Fact]
    public async Task OnlyWhatChanges_IsStored_WithAnAuditLog()
    {
        await ChangeAsync(s =>
        {
            s.AnnualLeaveDays = 24;
            s.OwnReasonsUntil = new(2027, 12, 31);
            s.CompanyHolidays = [new() { Day = "12-07", Name = " Sant'Ambrogio " }];
        });

        (await _context.SystemSettings.Select(s => s.Key + "=" + s.Value + " by " + s.UpdatedBy).ToListAsync()).Should()
            .BeEquivalentTo("Leave.AnnualDays=24 by 7", "Contracts.OwnReasonsUntil=2027-12-31 by 7");
        var log = await _context.Set<AuditLog>().SingleAsync();
        log.OldValues.Should().Be("""{"Leave.AnnualDays":"20","Contracts.OwnReasonsUntil":"2026-12-31","CompanyHolidays":""}""");
        log.NewValues.Should().Be("""{"Leave.AnnualDays":"24","Contracts.OwnReasonsUntil":"2027-12-31","CompanyHolidays":"12-07 Sant'Ambrogio"}""");

        // What was not changed still follows the configuration
        var settings = await Service(cleanUpDays: 60).GetAsync();
        (settings.AnnualLeaveDays, settings.CleanUpAfterDays, settings.CompanyHolidays.Single().Name).Should().Be((24, 60, "Sant'Ambrogio"));

        // Back to the default
        await ChangeAsync(s => s.AnnualLeaveDays = 20);
        (await _context.SystemSettings.AsNoTracking().SingleAsync()).Key.Should().Be("Contracts.OwnReasonsUntil");
        (await _context.CompanyHolidays.CountAsync()).Should().Be(1);

        await ChangeAsync(_ => { });
        (await _context.Set<AuditLog>().CountAsync()).Should().Be(2);
    }

    [Theory]
    [InlineData(19, 30, 10, "2026-12-31", "*AnnualDays must be from 20 to 60")]
    [InlineData(20, 29, 10, "2026-12-31", "*CleanUpAfterDays must be from 30 to 3650")]
    [InlineData(20, 30, 4, "2026-12-31", "*AnonymizeAfterYears must be from 5 to 50")]
    [InlineData(20, 30, 10, "0001-01-01", "*OwnReasonsUntil must be a day*")]
    public async Task Limits_AreChecked(int annual, int cleanUp, int anonymize, string until, string message)
    {
        await FluentActions.Awaiting(() => ChangeAsync(s =>
            (s.AnnualLeaveDays, s.CleanUpAfterDays, s.AnonymizeAfterYears, s.OwnReasonsUntil) = (annual, cleanUp, anonymize, DateOnly.Parse(until))))
            .Should().ThrowAsync<ArgumentException>().WithMessage(message);
        (await _context.SystemSettings.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ADefaultOutsideOfTheLimits_DoesNotBlockOtherChanges()
    {
        var service = Service(cleanUpDays: 5);
        var dto = await service.GetForEditAsync();
        dto.AnnualLeaveDays = 25;
        (await service.UpdateAsync(dto, new AuditLog { UserId = "7" })).CleanUpAfterDays.Should().Be(5);
    }

    [Theory]
    [InlineData("12-07", "")]
    [InlineData("13-07", "x")]
    [InlineData("02-30", "x")]
    [InlineData("12-08", "x")] // Twice
    public async Task Holidays_AreChecked(string day, string name) =>
        await FluentActions.Awaiting(() => ChangeAsync(s => s.CompanyHolidays = [new() { Day = "12-08", Name = "a" }, new() { Day = day, Name = name }]))
            .Should().ThrowAsync<ArgumentException>();

    [Fact]
    public async Task ChangesOfSomeoneElse_AreNotOverwritten()
    {
        var opened = await Service().GetForEditAsync();
        await ChangeAsync(s => s.AnnualLeaveDays = 22);

        opened.CleanUpAfterDays = 90;
        await FluentActions.Awaiting(() => Service().UpdateAsync(opened, new AuditLog { UserId = "8" }))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*changed by someone else*");
        (await Service().GetAsync()).AnnualLeaveDays.Should().Be(22);
    }

    [Fact]
    public async Task AValueThatCannotBeRead_IsNotReplacedByTheDefault()
    {
        _context.Add(new Domain.Entities.Settings.SystemSetting { Key = "DataRetention.AnonymizeAfterYears", Value = "fifteen" });
        await _context.SaveChangesAsync();
        await FluentActions.Awaiting(() => Service().GetAsync()).Should().ThrowAsync<InvalidOperationException>();
    }

    private async Task ChangeAsync(Action<CompanySettingsDto> change)
    {
        var dto = await Service().GetForEditAsync();
        change(dto);
        var saved = await Service().UpdateAsync(dto, new AuditLog { UserId = "7", UserName = "admin" });
        saved.Should().BeEquivalentTo(await Service().GetForEditAsync());
    }

    private CompanySettingsService Service(int annualDays = 20, int cleanUpDays = 30) => new(
        new CompanySettingsRepository(_context),
        Options.Create(new LeaveSettings { AnnualDays = annualDays }),
        Options.Create(new DataRetentionSettings { CleanUpAfterDays = cleanUpDays }),
        NullLogger<CompanySettingsService>.Instance);
}
