using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;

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

    /// <summary>Another tool than the right one, other arguments, or a tool where none was needed</summary>
    WrongTool,

    /// <summary>The service did not answer</summary>
    Failed
}

public record AnswerResult(Question Question, bool Found, WrittenAnswer? Answer, AnswerOutcome Outcome, TimeSpan Time, string? Error = null, ToolChoice? Choice = null);

public static class AnswerEvaluator
{
    /// <param name="retriever">null to see only whether the right tool is chosen: nothing is searched or answered</param>
    public static async Task<AnswerResult> AskAsync(Question question, IRetriever? retriever, IAnswerWriter writer, int count, IReadOnlyList<ToolDefinition> tools)
    {
        var found = retriever?.Search(question.Text, question.Role, count) ?? [];
        var everything = question.Evidence.All(e => found.Any(e.IsIn));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // Like AssistantService: first the tools, then the passages, and without passages no model is asked
            var choice = await writer.ChooseToolsAsync(question.Text, tools, question.Today ?? DateOnly.FromDateTime(DateTime.Today), default);
            if (question.Tool != null || choice.Calls.Count > 0)
                return new(question, everything, null, ScoreTool(question, choice.Calls.Select(c => AsRead(c, tools)).ToList()), watch.Elapsed, Choice: choice);
            if (retriever == null)
                return new(question, everything, null, AnswerOutcome.Right, watch.Elapsed, Choice: choice);
            var answer = found.Count == 0 ? new WrittenAnswer(null, [], Simulated: false) : await writer.WriteAsync(question.Text, found, default);
            return new(question, everything, answer, Score(question, everything, answer), watch.Elapsed, Choice: choice);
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

    /// <summary>Without what the tool never reads: empty texts and parameters that it does not have</summary>
    public static ToolCall AsRead(ToolCall call, IReadOnlyList<ToolDefinition> tools)
    {
        var known = tools.FirstOrDefault(t => t.Name == call.Name)?.Parameters.Keys.ToList() ?? [];
        // Read by RequestLeaveTool too, although it is not in its schema
        known.Add("when");
        return call with { Arguments = call.Arguments.Where(a => known.Contains(a.Key) && a.Value.ToString().Length > 0).ToDictionary(a => a.Key, a => a.Value) };
    }

    public static AnswerOutcome ScoreTool(Question question, IReadOnlyList<ToolCall> calls) =>
        calls is [var call] && call.Name == question.Tool && HasArguments(question.Text, call, question.Arguments ?? new Dictionary<string, string>(), question.Today ?? DateOnly.FromDateTime(DateTime.Today))
            ? AnswerOutcome.Right
            : AnswerOutcome.WrongTool;

    private static bool HasArguments(string question, ToolCall call, IReadOnlyDictionary<string, string> expected, DateOnly today)
    {
        // Compared as the tool reads them: it does not matter whether a model writes the same last day or leaves it out
        if (call.Name == RequestLeaveTool.Tool.Name)
        {
            var (asked, right) = (RequestLeaveTool.Read(call.Arguments, question, today), RequestLeaveTool.Read(expected.ToDictionary(e => e.Key, e => System.Text.Json.JsonSerializer.SerializeToElement(e.Value)), string.Join(' ', expected.Values), today));
            // The words of a reason can differ, but none must be invented. For an illness it only repeats the type.
            return (asked?.Type, asked?.StartDate, asked?.EndDate, asked?.DayPart, asked?.Reason == null || asked.Type == "Sick") == (right?.Type, right?.StartDate, right?.EndDate, right?.DayPart, right?.Reason == null || right.Type == "Sick");
        }

        // Some models write null for what they leave out
        var given = call.Arguments.Where(a => a.Value.ValueKind != System.Text.Json.JsonValueKind.Null).ToDictionary(a => a.Key, a => a.Value.ToString());
        if (call.Arguments.Year(question) == null)
            given.Remove("year");
        // Without a year these show the present one, and without true all projects
        if (given.GetValueOrDefault("year") == $"{today.Year}" && call.Name is "get_statistics" or "get_department_budget")
            given.Remove("year");
        if (string.Equals(given.GetValueOrDefault("over_budget"), "false", StringComparison.OrdinalIgnoreCase))
            given.Remove("over_budget");
        // The words of a title can differ, but there must be one
        if (call.Name == CreateTaskTool.Tool.Name && !given.Remove("title"))
            return false;
        // Days are compared as the tools read them
        var wanted = expected.ToDictionary(e => e.Key, e => System.Text.Json.JsonSerializer.SerializeToElement(e.Value));
        var said = string.Join(' ', expected.Values);
        if (ToolDays.ReadPeriod(call.Arguments, question, today) != ToolDays.ReadPeriod(wanted, said, today)
            || ToolDays.Read(call.Arguments, "due", "due_date", question, today) != ToolDays.Read(wanted, "due", "due_date", said, today))
            return false;
        string[] days = ["when", "date", "due", "due_date"];
        foreach (var day in days)
            given.Remove(day);
        expected = expected.Where(e => !days.Contains(e.Key)).ToDictionary(e => e.Key, e => e.Value);
        return given.Count == expected.Count
            && expected.All(e => given.TryGetValue(e.Key, out var value) && string.Equals(value, Absolute(e), StringComparison.OrdinalIgnoreCase));

        static string Absolute(KeyValuePair<string, string> argument) =>
            argument.Key == "year" && int.Parse(argument.Value) is <= 0 and var ago ? $"{DateTime.Today.Year + ago}" : argument.Value;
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
