using System.Text.Json;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using MediatR;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>
/// Only shows what can be withdrawn: the person clicks on the right request, so the model cannot choose a wrong one.
/// Approved leave is shown too, because only the manager or an admin can cancel it, and the page says so.
/// </summary>
public class WithdrawLeaveTool(IMediator mediator) : IAssistantTool
{
    public static readonly ToolDefinition Tool = new(
        "withdraw_leave",
        "When the person who asks wants to cancel, withdraw or delete their own leave or leave request. They then choose and confirm it. Not for questions about cancelling and not for other people.",
        new Dictionary<string, JsonElement>
        {
            ["when"] = ToolArguments.Schema(new { type = "string", @enum = ToolDays.Periods, description = "When the leave is, as the person says it without a date: 'next Friday' and 下周五 are next_week_friday. Leave it out when they do not say." }),
            ["date"] = ToolArguments.Schema(new { type = "string", description = "One day of the leave as yyyy-MM-dd, only when the person says the day of a month, such as 7 June. Never calculate it." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public async Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var period = ToolDays.ReadPeriod(arguments, question, today);
        var leave = await mediator.Send(new GetMyLeaveQuery { UserId = user.Id }, cancellationToken);
        var requests = leave.Requests
            .Where(r => r.Status == LeaveStatuses.Pending || (r.Status == LeaveStatuses.Approved && r.StartDate > today))
            .Where(r => period is not { } days || (r.StartDate <= days.To && r.EndDate >= days.From))
            .OrderBy(r => r.StartDate)
            .ToList();
        return new AssistantToolResultDto
        {
            Tool = Tool.Name,
            HasEmployee = leave.HasEmployee,
            From = period?.From,
            To = period?.To,
            Requests = requests,
            TotalRequests = requests.Count
        };
    }
}
