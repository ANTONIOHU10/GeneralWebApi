using GeneralWebApi.Application.Services.Assistant.Tools;

namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>What a model counts, and what a paid one charges for</summary>
public record AnswerTokens(long Read, long Written);

/// <param name="Text">Null when the passages do not have the answer</param>
/// <param name="Sources">The passages that the text is based on</param>
public record WrittenAnswer(string? Text, IReadOnlyList<Passage> Sources, bool Simulated, AnswerTokens? Tokens = null);

/// <param name="Calls">Empty when the question needs no tool</param>
public record ToolChoice(IReadOnlyList<ToolCall> Calls, AnswerTokens? Tokens = null);

/// <summary>
/// Chooses the tools that have the answer to a question, or writes it from the passages that were found, and
/// from nothing else. These are two requests: with the passages before them, small models do not use the tools.
/// </summary>
public interface IAnswerWriter
{
    /// <param name="today">What "tomorrow" and "last year" are counted from</param>
    Task<ToolChoice> ChooseToolsAsync(string question, IReadOnlyList<ToolDefinition> tools, DateOnly today, CancellationToken cancellationToken);

    Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken);
}

/// <summary>
/// Stands in for a model: it repeats the best passage, cannot see that this does not
/// answer the question, and chooses no tool
/// </summary>
public class SimulatedAnswerWriter : IAnswerWriter
{
    public Task<ToolChoice> ChooseToolsAsync(string question, IReadOnlyList<ToolDefinition> tools, DateOnly today, CancellationToken cancellationToken) =>
        Task.FromResult(new ToolChoice([]));

    public Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken) =>
        Task.FromResult(new WrittenAnswer(passages.FirstOrDefault()?.Text, passages.Take(1).ToList(), Simulated: true));
}
