using System.Text.Json;
using GeneralWebApi.Application.Features.Benefits.Queries;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Features.Onboarding.Queries;
using GeneralWebApi.Application.Features.Tasks.Queries;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using GeneralWebApi.DTOs.Task;
using GeneralWebApi.Integration.Repository.BasesRepository;
using MediatR;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

public class MyBenefitsTool(IMediator mediator, IUserRepository users) : IAssistantTool
{
    public const int MaxBenefits = 10;

    public static readonly ToolDefinition Tool = new(
        "get_my_benefits",
        "The bonuses, allowances and meal vouchers that the person who asks has received, with amounts and dates. Only for their own ones, not for what the company offers or how much something is.",
        new Dictionary<string, JsonElement>());

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name };
        if ((await users.GetUserWithEmployeeAsync(user.Id, cancellationToken))?.EmployeeId is not { } employeeId)
            return result;

        var benefits = await mediator.Send(new GetEmployeeBenefitsQuery(employeeId), cancellationToken);
        result.HasEmployee = true;
        result.Benefits = benefits.OrderByDescending(b => b.StartDate).Take(MaxBenefits).ToList();
        result.Total = benefits.Count;
        return result;
    }
}

public class MyTasksTool(IMediator mediator) : IAssistantTool
{
    public const int MaxTasks = 10;

    public static readonly ToolDefinition Tool = new(
        "get_my_tasks",
        "The open tasks on the to-do list of the person who asks, with their due dates.",
        new Dictionary<string, JsonElement>());

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        // The query takes the user from the login itself
        var open = new List<TaskListDto>();
        var total = 0;
        foreach (var status in new[] { "Pending", "InProgress" })
        {
            var page = await mediator.Send(new GetTasksQuery { SearchDto = new TaskSearchDto { Status = status, PageSize = 100 } }, cancellationToken);
            open.AddRange(page.Items);
            total += page.TotalCount;
        }
        return new AssistantToolResultDto
        {
            Tool = Tool.Name,
            HasEmployee = true,
            Tasks = open.OrderBy(t => t.DueDate ?? DateTime.MaxValue).ThenBy(t => t.Id).Take(MaxTasks).ToList(),
            Total = total
        };
    }
}

/// <summary>Everybody can use it, because the direct manager can have any role. Who has no reports sees an empty list.</summary>
public class TeamLeaveTool(IMediator mediator) : IAssistantTool
{
    public const int MaxRows = 20;
    private const int DefaultDays = 30;

    public static readonly ToolDefinition Tool = new(
        "get_team_leave",
        "The leave of the team of the person who asks: who is away and when, or which requests of the team wait for a decision. Not for the leave of the person who asks.",
        new Dictionary<string, JsonElement>
        {
            ["when"] = ToolArguments.Schema(new { type = "string", @enum = ToolDays.Periods, description = "When the question names a time without a date. Leave it out otherwise." }),
            ["date"] = ToolArguments.Schema(new { type = "string", description = "One day as yyyy-MM-dd, only when the person says the day of a month, such as 7 June. Never calculate it." }),
            ["status"] = ToolArguments.Schema(new { type = "string", @enum = Statuses, description = "Pending only for requests that wait for a decision." })
        });

    private static string[] Statuses => [LeaveStatuses.Approved, LeaveStatuses.Pending];

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var status = arguments.OneOf("status", Statuses) ?? LeaveStatuses.Approved;
        var period = ToolDays.ReadPeriod(arguments, question, today);
        // What waits for a decision matters whenever it is
        if (period == null && status == LeaveStatuses.Approved)
            period = (today, today.AddDays(DefaultDays));

        // Never as an admin, who would see the whole company instead of the own team
        var page = await mediator.Send(new SearchLeaveQuery
        {
            UserId = user.Id,
            IsAdmin = false,
            SearchDto = new() { Status = status, From = period?.From, To = period?.To, PageSize = MaxRows }
        }, cancellationToken);
        return new AssistantToolResultDto
        {
            Tool = Tool.Name,
            HasEmployee = true,
            Status = status,
            From = period?.From,
            To = period?.To,
            TeamLeave = page.Items,
            Total = page.TotalCount
        };
    }
}

/// <summary>Managers and admins see all checklists, others those of their direct reports, like on the page</summary>
public class ChecklistsTool(IMediator mediator) : IAssistantTool
{
    public const int MaxChecklists = 10;

    public static readonly ToolDefinition Tool = new(
        "get_open_checklists",
        "What still has to be done for people who start or leave: the open onboarding and offboarding checklists. Not for the rules of starting or leaving.",
        new Dictionary<string, JsonElement>());

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var page = await mediator.Send(new SearchChecklistsQuery
        {
            UserId = user.Id,
            IsHr = user.Role is nameof(Role.Manager) or nameof(Role.Admin),
            SearchDto = new() { Completed = false, PageSize = MaxChecklists }
        }, cancellationToken);
        return new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true, Checklists = page.Items, Total = page.TotalCount };
    }
}
