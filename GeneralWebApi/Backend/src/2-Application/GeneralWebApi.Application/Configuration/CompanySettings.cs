using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Settings;

namespace GeneralWebApi.Application.Configuration;

/// <summary>
/// Rules of the company as they apply now: what an admin has changed, otherwise the configuration
/// </summary>
public class CompanySettings
{
    /// <summary>See <see cref="LeaveSettings.AnnualDays"/></summary>
    public int AnnualLeaveDays { get; set; }

    /// <summary>
    /// Days off besides the national holidays. A change applies to new requests: the days of the others are stored with them
    /// </summary>
    public List<CompanyHoliday> CompanyHolidays { get; set; } = [];

    /// <summary>
    /// The national holidays and those of the company
    /// </summary>
    public HashSet<DateOnly> GetHolidays(int year) =>
        ItalianHolidays.Get(year).Select(h => h.Date).Concat(CompanyHolidays.Select(h => h.GetDate(year)).OfType<DateOnly>()).ToHashSet();

    /// <summary>
    /// Until this day the employer and the employee can agree on a reason of their own for a fixed term.
    /// The law has moved it several times.
    /// </summary>
    public DateOnly OwnReasonsUntil { get; set; }

    /// <summary>See <see cref="DataRetentionSettings.CleanUpAfterDays"/></summary>
    public int CleanUpAfterDays { get; set; }

    /// <summary>See <see cref="DataRetentionSettings.AnonymizeAfterYears"/></summary>
    public int AnonymizeAfterYears { get; set; }

    /// <summary>
    /// Estimate of what the company pays on top of the salaries, such as social security. Only for the budgets
    /// </summary>
    public int ContributionPercent { get; set; }
}
