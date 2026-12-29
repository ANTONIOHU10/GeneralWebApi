using GeneralWebApi.Application.Services.Assistant;

namespace GeneralWebApi.RagEvaluation;

public enum AnswerOutcome
{
    /// <summary>The facts and the sources are right, or there was no answer to give and none was given</summary>
    Right,

    /// <summary>The facts are right, but a passage that they come from is not among the sources</summary>
    WrongSource,

    /// <summary>A fact is missing or different</summary>
    Wrong,

    /// <summary>An answer where the documents have none: the worst case, because it looks true</summary>
    Invented,

    /// <summary>No answer, although the search had found everything</summary>
    GaveUp,

    /// <summary>No answer, because the search had not found everything: not the fault of the model</summary>
    NotFound,

    /// <summary>The service did not answer</summary>
    Failed
}

public record AnswerResult(Question Question, bool Found, WrittenAnswer? Answer, AnswerOutcome Outcome, TimeSpan Time, string? Error = null);

public static class AnswerEvaluator
{
    public static async Task<AnswerResult> AskAsync(Question question, IRetriever retriever, IAnswerWriter writer, int count)
    {
        var found = retriever.Search(question.Text, question.Role, count);
        var everything = question.Evidence.All(e => found.Any(e.IsIn));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // Like AssistantService: without passages no model is asked
            var answer = found.Count == 0 ? new WrittenAnswer(null, [], Simulated: false) : await writer.WriteAsync(question.Text, found, default);
            return new(question, everything, answer, Score(question, everything, answer), watch.Elapsed);
        }
        catch (HttpRequestException ex)
        {
            return new(question, everything, null, AnswerOutcome.Failed, watch.Elapsed, $"{ex.Message} {ex.InnerException?.Message}".Trim());
        }
    }

    /// <param name="found">The search found all the evidence</param>
    public static AnswerOutcome Score(Question question, bool found, WrittenAnswer answer)
    {
        if (question.Evidence.Count == 0)
            return answer.Text == null ? AnswerOutcome.Right : AnswerOutcome.Invented;
        if (answer.Text == null)
            return found ? AnswerOutcome.GaveUp : AnswerOutcome.NotFound;
        if (!question.Facts.All(ways => ways.Any(way => Says(answer.Text, way))))
            return AnswerOutcome.Wrong;
        return question.Evidence.All(e => answer.Sources.Any(e.IsIn)) ? AnswerOutcome.Right : AnswerOutcome.WrongSource;
    }

    /// <summary>
    /// The words are in the text, and not as a part of others: "5" is neither in "50" nor in "7.5".
    /// Chinese has no spaces, so only Latin letters and digits count as a part.
    /// </summary>
    public static bool Says(string text, string words)
    {
        for (var at = text.IndexOf(words, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(words, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + words.Length;
            if (!(char.IsAsciiLetterOrDigit(words[0]) && Continues(at - 1, -1)) && !(char.IsAsciiLetterOrDigit(words[^1]) && Continues(end, 1)))
                return true;
        }
        return false;

        bool Continues(int next, int step) =>
            IsPart(next, char.IsAsciiLetterOrDigit)
            || (IsPart(next, c => c is '.' or ',') && IsPart(next + step, char.IsAsciiDigit) && IsPart(next - step, char.IsAsciiDigit));

        bool IsPart(int index, Func<char, bool> check) => index >= 0 && index < text.Length && check(text[index]);
    }
}
