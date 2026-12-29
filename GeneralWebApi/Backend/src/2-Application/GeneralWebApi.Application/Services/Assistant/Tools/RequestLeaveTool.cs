using System.Text.Json;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>Prepares a leave request and saves nothing: the person confirms it on the page, by its number</summary>
public class RequestLeaveTool(IMediator mediator, IProposals<CreateLeaveRequestDto> proposals) : IAssistantTool
{
    public static readonly ToolDefinition Tool = new(
        "request_leave",
        "Prepares a new leave request for the person who asks, who then confirms it. Also when they do not say when. Only when they want to request leave, not for questions about leave and not for other people.",
        new Dictionary<string, JsonElement>
        {
            ["type"] = ToolArguments.Schema(new { type = "string", @enum = LeaveTypes.All, description = "Annual is holidays or a day off, Sick only when the person is ill, Unpaid only when they say unpaid." }),
            ["start"] = ToolArguments.Schema(new { type = "string", @enum = ToolDays.Days, description = "First day, when the person says it without a date. A weekday alone is this_week, 'next Monday' and 下周一 are next_week_monday, 后天 is day_after_tomorrow. Leave it out when they name no day, and never assume today." }),
            ["end"] = ToolArguments.Schema(new { type = "string", @enum = ToolDays.LastDays, description = "Last day that is still leave, when it is not the first one. The friday for a whole week. 到年底 is end_of_year, 到月底 is end_of_month." }),
            ["start_date"] = ToolArguments.Schema(new { type = "string", description = "First day as yyyy-MM-dd, only when the person says the day of a month, such as 7 June. Never calculate it." }),
            ["end_date"] = ToolArguments.Schema(new { type = "string", description = "Last day as yyyy-MM-dd, only when the person says the day of a month. Also together with start: from today to the 31st is start today and this date." }),
            ["day_part"] = ToolArguments.Schema(new { type = "string", @enum = DayParts.All, description = "Only for half a day." }),
            ["reason"] = ToolArguments.Schema(new { type = "string", description = "Only a reason that the person gives, in their words. Otherwise leave it out." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true };
        var today = DateOnly.FromDateTime(DateTime.Today);
        var request = Read(arguments, question, today);
        if (request == null)
        {
            // The page then asks only for the first day
            if (ReadDays(arguments, question, today) is { Start: null, End: { } last })
                result.To = last;
            return result;
        }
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
        var (type, start, end) = ReadDays(arguments, question, today);
        // A last day that cannot be read must not become a shorter leave
        if (start is not { } first || (end == null && (arguments.Text("end") ?? arguments.Text("end_date")) != null))
            return null;
        return new CreateLeaveRequestDto
        {
            Type = type,
            StartDate = first,
            EndDate = end ?? first,
            DayPart = arguments.OneOf("day_part", DayParts.All),
            Reason = arguments.Text("reason")
        };
    }

    private static (string Type, DateOnly? Start, DateOnly? End) ReadDays(IReadOnlyDictionary<string, JsonElement> arguments, string question, DateOnly today)
    {
        var type = arguments.OneOf("type", LeaveTypes.All) ?? LeaveTypes.Annual;
        var isSick = type == LeaveTypes.Sick;
        // A date that the person did not say was calculated by the model. Small models also write a date as "start" or "end".
        var named = (arguments.Date("start_date") ?? arguments.Date("start")) is { } date && ToolDays.IsIn(question, date) ? date : (DateOnly?)null;
        // Who was ill can mean a day that is over
        var exact = named is { } said && !isSick ? ToolDays.WithMonth(question, said, today) : named;
        // Small models sometimes take the name "when" from the other tools
        var start = exact ?? Day("start") ?? Day("when");

        var from = start ?? today;
        var lastDate = (arguments.Date("end_date") ?? arguments.Date("end")) switch
        {
            { } last when ToolDays.IsIn(question, last) => ToolDays.WithMonth(question, last, from),
            // "Three days from 7 June": as many days as the model counted
            { } last when exact != null => last.AddDays(exact.Value.DayNumber - named!.Value.DayNumber),
            _ => (DateOnly?)null
        };
        var lastDay = ToolDays.ResolveLast(arguments.Text("end"), question, from, today, isSick);
        return (type, start, exact != null ? lastDate ?? lastDay : lastDay ?? lastDate);

        DateOnly? Day(string name) => ToolDays.Resolve(arguments.Text(name), today, isSick);
    }
}
