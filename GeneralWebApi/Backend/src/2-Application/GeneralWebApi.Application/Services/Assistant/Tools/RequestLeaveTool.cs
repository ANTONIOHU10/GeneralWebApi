using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>Prepares a leave request and saves nothing: the person confirms it on the page, by its number</summary>
public partial class RequestLeaveTool(IMediator mediator, ILeaveProposals proposals) : IAssistantTool
{
    private static readonly string[] Weekdays = ["monday", "tuesday", "wednesday", "thursday", "friday", "saturday", "sunday"];

    // Small models are often wrong by a day when they calculate a date, also with a calendar before them.
    // So they only repeat what the person said, without knowing the day of today, and the date is calculated here.
    private static readonly string[] Days =
    [
        "yesterday", "today", "tomorrow", "day_after_tomorrow",
        .. new[] { "this_week", "next_week", "in_2_weeks", "in_3_weeks" }.SelectMany(week => Weekdays.Select(day => $"{week}_{day}"))
    ];

    public static readonly ToolDefinition Tool = new(
        "request_leave",
        "Prepares a new leave request for the person who asks, who then confirms it. Also when they do not say when. Only when they want to request leave, not for questions about leave and not for other people.",
        new Dictionary<string, JsonElement>
        {
            ["type"] = Schema(new { type = "string", @enum = LeaveTypes.All, description = "Annual is holidays or a day off, Sick only when the person is ill, Unpaid only when they say unpaid." }),
            ["start"] = Schema(new { type = "string", @enum = Days, description = "First day, when the person says it without a date. A weekday alone is this_week, 'next Monday' and 下周一 are next_week_monday, 后天 is day_after_tomorrow. Leave it out when they name no day, and never assume today." }),
            ["end"] = Schema(new { type = "string", @enum = Days, description = "Last day that is still leave, when it is not the first one. The friday for a whole week." }),
            ["start_date"] = Schema(new { type = "string", description = "First day as yyyy-MM-dd, only when the person says the day of a month, such as 7 June. Never calculate it." }),
            ["end_date"] = Schema(new { type = "string", description = "Last day as yyyy-MM-dd, only together with start_date." }),
            ["day_part"] = Schema(new { type = "string", @enum = DayParts.All, description = "Only for half a day." }),
            ["reason"] = Schema(new { type = "string", description = "Only a reason that the person gives, in their words. Otherwise leave it out." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true };
        var request = Read(arguments, question, DateOnly.FromDateTime(DateTime.Today));
        if (request == null)
            return result;
        try
        {
            result.Proposal = await mediator.Send(new PreviewLeaveRequestQuery { UserId = user.Id, CreateDto = request }, cancellationToken);
        }
        // Rules of the leave, such as too few days left: the person can ask for something else
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            result.Problem = ex.Message;
            return result;
        }
        if (result.Proposal == null)
            result.HasEmployee = false;
        else
            result.Proposal.Id = proposals.Add(user.Id, request);
        return result;
    }

    /// <summary>Null without days that can be read. The rest has a default, because the person sees it before confirming.</summary>
    public static CreateLeaveRequestDto? Read(IReadOnlyDictionary<string, JsonElement> arguments, string question, DateOnly today)
    {
        var type = OneOf("type", LeaveTypes.All) ?? LeaveTypes.Annual;
        // A date that the person did not say was calculated by the model
        var exact = Date("start_date") is { } named && IsIn(question, named) ? named : (DateOnly?)null;
        if ((exact ?? Day("start")) is not { } start)
            return null;
        var end = exact != null ? Date("end_date") ?? Day("end") : Day("end") ?? (Date("end_date") is { } last && IsIn(question, last) ? last : null);
        // A last day that cannot be read must not become a shorter leave
        if (end == null && (Text("end") ?? Text("end_date")) != null)
            return null;
        return new CreateLeaveRequestDto
        {
            Type = type,
            StartDate = start,
            EndDate = end ?? start,
            DayPart = OneOf("day_part", DayParts.All),
            Reason = Text("reason")
        };

        string? Text(string name) =>
            arguments.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString())
                ? value.GetString()!.Trim() : null;
        string? OneOf(string name, string[] allowed) => allowed.FirstOrDefault(a => string.Equals(a, Text(name), StringComparison.OrdinalIgnoreCase));
        DateOnly? Day(string name) => Resolve(Text(name), today, pastIsPossible: type == LeaveTypes.Sick);
        DateOnly? Date(string name) =>
            DateOnly.TryParseExact(Text(name), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }

    private static bool IsIn(string question, DateOnly date) => Regex.IsMatch(question, $"(?<![0-9])0?{date.Day}(?![0-9])");

    private static DateOnly? Resolve(string? text, DateOnly today, bool pastIsPossible)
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

    private static JsonElement Schema(object schema) => JsonSerializer.SerializeToElement(schema);
}
