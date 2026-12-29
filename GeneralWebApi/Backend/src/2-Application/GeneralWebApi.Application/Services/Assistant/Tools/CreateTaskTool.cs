using System.Text.Json;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using GeneralWebApi.DTOs.Task;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>Prepares a task and saves nothing: the person confirms it on the page, by its number</summary>
public class CreateTaskTool(IProposals<CreateTaskDto> proposals) : IAssistantTool
{
    /// <summary>Same limit as CreateTaskDtoValidator, which only the controller asks</summary>
    public const int MaxTitle = 200;

    public static readonly ToolDefinition Tool = new(
        "create_task",
        "Prepares a new task for the to-do list of the person who asks, who then confirms it: when they want to be reminded of something or to note something to do. Not for leave.",
        new Dictionary<string, JsonElement>
        {
            ["title"] = ToolArguments.Schema(new { type = "string", description = "What has to be done, short, in the language and the words of the person, without the day." }),
            ["due"] = ToolArguments.Schema(new { type = "string", @enum = ToolDays.Days, description = "The day it must be done by, when the person says it without a date. A weekday alone is this_week, 'next Monday' and 下周一 are next_week_monday. Leave it out when they name no day." }),
            ["due_date"] = ToolArguments.Schema(new { type = "string", description = "The day as yyyy-MM-dd, only when the person says the day of a month, such as 7 June. Never calculate it." })
        });

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];

    public Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        var result = new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true };
        if (arguments.Text("title") is { } title)
        {
            title = title.Length > MaxTitle ? title[..MaxTitle] : title;
            // Without a day that can be read the task has none, and the card says so before the person confirms
            var due = ToolDays.Read(arguments, "due", "due_date", question, DateOnly.FromDateTime(DateTime.Today));
            var id = proposals.Add(user.Id, new CreateTaskDto { Title = title, DueDate = due?.ToDateTime(TimeOnly.MinValue) });
            result.Task = new TaskProposalDto(id, title, due);
        }
        return Task.FromResult(result);
    }
}
