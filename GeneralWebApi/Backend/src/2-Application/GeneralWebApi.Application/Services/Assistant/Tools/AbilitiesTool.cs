using System.Text.Json;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>
/// What the assistant can do for this person. <see cref="AssistantTools"/> makes the list from the tools of the
/// role, so it is always right; a model would promise more than there is.
/// </summary>
public class AbilitiesTool : IAssistantTool
{
    public static readonly ToolDefinition Tool = new(
        "list_abilities",
        "What you, the assistant, can do and how you can help. Only for questions about yourself, not about what the person can, may or must do.",
        new Dictionary<string, JsonElement>());

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];
    public bool IsAbility => false;

    public Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken) =>
        Task.FromResult(new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true });
}
