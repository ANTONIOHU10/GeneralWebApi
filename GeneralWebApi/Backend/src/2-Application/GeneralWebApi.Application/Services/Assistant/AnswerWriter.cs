namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>What a model counts, and what a paid one charges for</summary>
public record AnswerTokens(long Read, long Written);

/// <param name="Text">Null when the passages do not have the answer</param>
/// <param name="Sources">The passages that the text is based on</param>
public record WrittenAnswer(string? Text, IReadOnlyList<Passage> Sources, bool Simulated, AnswerTokens? Tokens = null);

/// <summary>Writes the answer to a question from the passages that were found, and from nothing else</summary>
public interface IAnswerWriter
{
    Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken);
}

/// <summary>
/// Stands in for a model: it repeats the best passage, and cannot see that this does not answer the question
/// </summary>
public class SimulatedAnswerWriter : IAnswerWriter
{
    public Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken) =>
        Task.FromResult(new WrittenAnswer(passages.FirstOrDefault()?.Text, passages.Take(1).ToList(), Simulated: true));
}
