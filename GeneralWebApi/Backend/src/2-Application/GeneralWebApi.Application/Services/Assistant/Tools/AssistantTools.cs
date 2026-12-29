using System.Text.Json;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

/// <summary>Who asks. It comes from the login, and never from the model.</summary>
public record AssistantUser(int Id, string? Role);

/// <summary>What a model reads to choose a tool</summary>
/// <param name="Parameters">JSON schema of each parameter. All are optional: the model can leave out what the question does not say.</param>
public record ToolDefinition(string Name, string Description, IReadOnlyDictionary<string, JsonElement> Parameters);

/// <summary>What a model wants to use. It can be wrong, so nothing of it is trusted.</summary>
public record ToolCall(string Name, IReadOnlyDictionary<string, JsonElement> Arguments);

/// <summary>A function of the system that the assistant can use for the person who asks</summary>
public interface IAssistantTool
{
    ToolDefinition Definition { get; }

    /// <summary>
    /// The roles that can use it. Many checks of roles are only in the controllers, which a tool does not pass,
    /// so they must be repeated here.
    /// </summary>
    IReadOnlyList<Role> Roles { get; }

    /// <summary>False for a tool that only talks about the assistant: its result names the abilities of the person</summary>
    bool IsAbility => true;

    /// <param name="question">To check that the arguments are really from it</param>
    Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken);
}

public interface IAssistantTools
{
    IReadOnlyList<ToolDefinition> For(string? role);

    /// <summary>
    /// The results go to the person and never back to the model: a model outside does not get personal data,
    /// and none can change a number.
    /// </summary>
    Task<List<AssistantToolResultDto>> RunAsync(IReadOnlyList<ToolCall> calls, string question, AssistantUser user, CancellationToken cancellationToken);
}

public class AssistantTools(IEnumerable<IAssistantTool> tools, ILogger<AssistantTools> logger) : IAssistantTools
{
    public IReadOnlyList<ToolDefinition> For(string? role) => Allowed(role).Select(t => t.Definition).ToList();

    public async Task<List<AssistantToolResultDto>> RunAsync(IReadOnlyList<ToolCall> calls, string question, AssistantUser user, CancellationToken cancellationToken)
    {
        // Checked again: a model can name a tool that it was not offered
        var allowed = Allowed(user.Role).ToDictionary(t => t.Definition.Name);
        var results = new List<AssistantToolResultDto>();
        // Each tool once, also when the model repeats itself
        foreach (var call in calls.DistinctBy(c => c.Name))
        {
            if (!allowed.TryGetValue(call.Name, out var tool))
            {
                logger.LogWarning("The model chose a tool that the user does not have");
                continue;
            }
            var result = await tool.RunAsync(call.Arguments, question, user, cancellationToken);
            if (!tool.IsAbility)
                result.Abilities = Allowed(user.Role).Where(t => t.IsAbility).Select(t => t.Definition.Name).ToList();
            results.Add(result);
        }
        return results;
    }

    private IEnumerable<IAssistantTool> Allowed(string? role) => tools.Where(t => t.Roles.Any(r => r.ToString() == role));
}
