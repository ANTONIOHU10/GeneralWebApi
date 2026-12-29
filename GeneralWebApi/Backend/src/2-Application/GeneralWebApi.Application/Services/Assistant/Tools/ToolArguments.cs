using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>Reads what a model wrote. What cannot be right is left out, as if the model had not written it.</summary>
public static class ToolArguments
{
    public static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);

    public static string? Text(this IReadOnlyDictionary<string, JsonElement> arguments, string name) =>
        arguments.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!.Trim() : null;

    public static string? OneOf(this IReadOnlyDictionary<string, JsonElement> arguments, string name, string[] allowed) =>
        allowed.FirstOrDefault(a => string.Equals(a, arguments.Text(name), StringComparison.OrdinalIgnoreCase));

    // Small models also write numbers and yes or no as texts
    /// <summary>A year that is neither in the question nor near ("last year") was invented by the model</summary>
    public static int? Year(this IReadOnlyDictionary<string, JsonElement> arguments, string question) =>
        arguments.TryGetValue("year", out var value) && int.TryParse(value.ToString(), out var year) && year is >= 1900 and <= 2100
        && (question.Contains($"{year}") || Math.Abs(year - DateTime.Today.Year) <= 2) ? year : null;

    public static bool IsTrue(this IReadOnlyDictionary<string, JsonElement> arguments, string name) =>
        arguments.TryGetValue(name, out var value) && bool.TryParse(value.ToString(), out var yes) && yes;

    public static DateOnly? Date(this IReadOnlyDictionary<string, JsonElement> arguments, string name) =>
        DateOnly.TryParseExact(arguments.Text(name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}

/// <summary>
/// Small models are often wrong by a day when they calculate a date, also with a calendar before them.
/// So they only repeat what the person said, without knowing the day of today, and the date is calculated here.
/// </summary>
public static partial class ToolDays
{
    private static readonly string[] Weekdays = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"];

    public static readonly string[] Days =
    [
        "yesterday", "today", "tomorrow", "day_after_tomorrow",
        .. new[] { "this_week", "next_week", "in_2_weeks", "in_3_weeks" }.SelectMany(week => Weekdays.Select(day => $"{week}_{day}"))
    ];

    /// <summary>For the argument "when" of a tool that looks for something: a day or a longer time</summary>
    public static readonly string[] Periods = ["this_week", "next_week", "this_month", "next_month", .. Days];

    /// <summary>A date that the person did not say was calculated by the model</summary>
    public static bool IsIn(string question, DateOnly date) => Regex.IsMatch(question, $"(?<![0-9])0?{date.Day}(?![0-9])");

    /// <summary>One day: the date when the person said one, otherwise what they said instead</summary>
    public static DateOnly? Read(IReadOnlyDictionary<string, JsonElement> arguments, string day, string date, string question, DateOnly today) =>
        arguments.Date(date) is { } named && IsIn(question, named) ? named : Resolve(arguments.Text(day), today, pastIsPossible: false);

    /// <summary>The days of "when" and "date", null when the question names none that can be read</summary>
    public static (DateOnly From, DateOnly To)? ReadPeriod(IReadOnlyDictionary<string, JsonElement> arguments, string question, DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var month = new DateOnly(today.Year, today.Month, 1);
        if (Read(arguments, "when", "date", question, today) is { } day)
            return (day, day);
        return arguments.OneOf("when", Periods) switch
        {
            "this_week" => (monday, monday.AddDays(6)),
            "next_week" => (monday.AddDays(7), monday.AddDays(13)),
            "this_month" => (month, month.AddMonths(1).AddDays(-1)),
            "next_month" => (month.AddMonths(1), month.AddMonths(2).AddDays(-1)),
            _ => null
        };
    }

    public static DateOnly? Resolve(string? text, DateOnly today, bool pastIsPossible)
    {
        text = text?.ToLowerInvariant().Replace(' ', '_');
        switch (text)
        {
            case "yesterday": return today.AddDays(-1);
            case "today": return today;
            case "tomorrow": return today.AddDays(1);
            case "day_after_tomorrow": return today.AddDays(2);
        }
        var match = Weekday().Match(text ?? string.Empty);
        if (!match.Success)
            return null;

        var weeks = match.Groups["weeks"].Success ? int.Parse(match.Groups["weeks"].Value) : match.Groups["next"].Success ? 1 : 0;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var day = monday.AddDays(weeks * 7 + ((int)Enum.Parse<DayOfWeek>(match.Groups["day"].Value, ignoreCase: true) + 6) % 7);
        // "Monday", said on a Wednesday, is the one to come, but who was ill can mean the last one
        return day < today && !pastIsPossible ? day.AddDays(7) : day;
    }

    [GeneratedRegex("^(this_week_|(?<next>next_week_)|in_(?<weeks>[1-9])_weeks?_)(?<day>monday|tuesday|wednesday|thursday|friday|saturday|sunday)$")]
    private static partial Regex Weekday();
}
