namespace GeneralWebApi.DTOs.Settings;

/// <summary>
/// Rules of the company that an admin can change, all in one
/// </summary>
public class CompanySettingsDto
{
    public int AnnualLeaveDays { get; set; }
    public List<CompanyHolidayDto> CompanyHolidays { get; set; } = [];
    public DateOnly OwnReasonsUntil { get; set; }
    public int CleanUpAfterDays { get; set; }
    public int AnonymizeAfterYears { get; set; }
    public int ContributionPercent { get; set; }

    /// <summary>
    /// Sent back with a change, so that nobody overwrites the change of someone else
    /// </summary>
    public string Version { get; set; } = string.Empty;
}

public class CompanyHolidayDto
{
    /// <summary>
    /// "12-07" for every year, or "2027-12-24" for one
    /// </summary>
    public string Day { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
