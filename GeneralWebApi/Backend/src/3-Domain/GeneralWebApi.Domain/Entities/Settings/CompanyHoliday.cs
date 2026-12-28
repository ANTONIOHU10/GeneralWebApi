using System.Globalization;

namespace GeneralWebApi.Domain.Entities.Settings;

/// <summary>
/// Day off besides the national holidays: the patron saint of the town, or when the company is closed
/// </summary>
public class CompanyHoliday
{
    public int Id { get; set; }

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
