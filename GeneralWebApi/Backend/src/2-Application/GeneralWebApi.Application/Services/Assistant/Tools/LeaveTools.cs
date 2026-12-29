using System.Text.Json;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using MediatR;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

public class MyLeaveBalanceTool(IMediator mediator) : IAssistantTool
{
    public static readonly ToolDefinition Tool = new(
        "get_my_leave_balance",
        "How many days of annual leave the person who asks has left, used and requested, this year and the next one.",
        new Dictionary<string, JsonElement>());

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var leave = await mediator.Send(new GetMyLeaveQuery { UserId = user.Id }, cancellationToken);
        return new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = leave.HasEmployee, Balances = leave.Balances };
    }
}

public class MyLeaveRequestsTool(IMediator mediator) : IAssistantTool
{
    public const int MaxRequests = 10;

    private static readonly string[] Statuses =
        [LeaveStatuses.Pending, LeaveStatuses.Approved, LeaveStatuses.Rejected, LeaveStatuses.Withdrawn, LeaveStatuses.Cancelled];

    public static readonly ToolDefinition Tool = new(
        "get_my_leave_requests",
        "The leave requests of the person who asks, with their days and status: for example whether a request was approved, or which leave is planned or was taken.",
        new Dictionary<string, JsonElement>
        {
            ["status"] = ToolArguments.Schema(new { type = "string", @enum = Statuses, description = "Only requests with this status. Leave it out when the question does not name one." }),
            ["type"] = ToolArguments.Schema(new { type = "string", @enum = LeaveTypes.All, description = "Annual is holidays, Sick is illness. Leave it out when the question does not name one." }),
            ["year"] = ToolArguments.Schema(new { type = "integer", description = "Only leave that starts in this year. Leave it out when the question does not name one." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        // An unknown value is no filter. The answer names the filters, so that the person sees what is shown.
        var status = arguments.OneOf("status", Statuses);
        var type = arguments.OneOf("type", LeaveTypes.All);
        var year = arguments.Year(question);

        var leave = await mediator.Send(new GetMyLeaveQuery { UserId = user.Id }, cancellationToken);
        var requests = leave.Requests
            .Where(r => (status == null || r.Status == status) && (type == null || r.Type == type) && (year == null || r.StartDate.Year == year))
            .OrderByDescending(r => r.StartDate)
            .ToList();
        return new AssistantToolResultDto
        {
            Tool = Tool.Name,
            HasEmployee = leave.HasEmployee,
            Status = status,
            Type = type,
            Year = year,
            Requests = requests.Take(MaxRequests).ToList(),
            TotalRequests = requests.Count
        };
    }
}
