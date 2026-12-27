using System.Globalization;

namespace GeneralWebApi.Application.Configuration;

public class LeaveSettings
{
    public const string SectionName = "Leave";

    /// <summary>
    /// Annual leave per year. A change only applies to balances that are not created yet.
    /// </summary>
    public int AnnualDays { get; set; } = 20;

    /// <summary>
    /// Days off besides the national holidays: the patron saint of the town, or when the company is closed
    /// </summary>
    public List<CompanyHoliday> CompanyHolidays { get; set; } = [];
}

public class CompanyHoliday
{
    /// <summary>
    /// "12-07" for every year, or "2027-12-24" for one
    /// </summary>
    public string Day { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    // 2028 is a leap year: 02-29 is valid
    public bool IsValid => !string.IsNullOrWhiteSpace(Name) && (Parse(Day) ?? Parse($"2028-{Day}")) != null;

    /// <summary>
    /// Null if it does not exist in that year
    /// </summary>
    public DateOnly? GetDate(int year) =>
        Parse(Day) is DateOnly date ? (date.Year == year ? date : null) : Parse($"{year:0000}-{Day}");

    private static DateOnly? Parse(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
