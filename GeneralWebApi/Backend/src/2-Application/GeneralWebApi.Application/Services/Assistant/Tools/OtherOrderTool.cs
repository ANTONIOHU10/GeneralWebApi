using System.Text.Json;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>
/// For orders that the assistant cannot carry out. Without it the model writes something from the policies instead,
/// and the person can believe that it was done. Never for questions: described more widely, small models also use
/// it for many questions that the policies answer.
/// </summary>
public class OtherOrderTool : IAssistantTool
{
    public static readonly ToolDefinition Tool = new(
        "other_order",
        "For an order to do something in the HR system that no other tool does: approve, reject or change something, or request leave for a colleague. Only when the person tells you to do it, never for a question.",
        new Dictionary<string, JsonElement>());

    public ToolDefinition Definition => Tool;
    public IReadOnlyList<Role> Roles => [Role.User, Role.Manager, Role.Admin];
    public bool IsAbility => false;

    public Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken) =>
        Task.FromResult(new AssistantToolResultDto { Tool = Tool.Name, HasEmployee = true });
}
