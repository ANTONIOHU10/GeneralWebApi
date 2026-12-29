using GeneralWebApi.Application.Services.Assistant;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.AnswerModels;

internal static class GroundedAnswer
{
    /// <summary>An answer that names no passage could be invented, so it counts as no answer</summary>
    /// <param name="cited">Positions in the passages, from 0</param>
    public static WrittenAnswer From(string text, IEnumerable<int> cited, IReadOnlyList<Passage> passages, ILogger logger)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Contains(AnswerInstructions.NoAnswer, StringComparison.Ordinal))
            return new WrittenAnswer(null, [], Simulated: false);

        var sources = cited.Where(i => i >= 0 && i < passages.Count).Distinct().Order().Select(i => passages[i]).ToList();
        if (sources.Count > 0)
            return new WrittenAnswer(text, sources, Simulated: false);

        logger.LogWarning("An answer without sources was not shown");
        return new WrittenAnswer(null, [], Simulated: false);
    }
}
