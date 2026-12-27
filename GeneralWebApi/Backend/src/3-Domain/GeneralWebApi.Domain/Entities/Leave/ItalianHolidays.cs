namespace GeneralWebApi.Domain.Entities.Leave;

/// <summary>
/// National public holidays (law 260/1949 and its changes). Easter Sunday is left out: it is never a working day
/// </summary>
public static class ItalianHolidays
{
    /// <returns>The days in order, with a key that the frontend translates</returns>
    public static IEnumerable<(DateOnly Date, string Key)> Get(int year)
    {
        yield return (new(year, 1, 1), "NewYear");
        yield return (new(year, 1, 6), "Epiphany");

        // Can fall before or after 25 April
        var easterMonday = GetEaster(year).AddDays(1);
        var liberation = new DateOnly(year, 4, 25);
        if (easterMonday <= liberation)
            yield return (easterMonday, "EasterMonday");
        yield return (liberation, "Liberation");
        if (easterMonday > liberation)
            yield return (easterMonday, "EasterMonday");

        yield return (new(year, 5, 1), "Labour");
        yield return (new(year, 6, 2), "Republic");
        yield return (new(year, 8, 15), "Assumption");
        if (year >= 2026) // Law 151/2025
            yield return (new(year, 10, 4), "SaintFrancis");
        yield return (new(year, 11, 1), "AllSaints");
        yield return (new(year, 12, 8), "ImmaculateConception");
        yield return (new(year, 12, 25), "Christmas");
        yield return (new(year, 12, 26), "SaintStephen");
    }

    /// <summary>
    /// Anonymous Gregorian algorithm (Meeus, Jones and Butcher)
    /// </summary>
    private static DateOnly GetEaster(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100;
        int d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var n = h + l - 7 * m + 114;
        return new DateOnly(year, n / 31, n % 31 + 1);
    }
}
