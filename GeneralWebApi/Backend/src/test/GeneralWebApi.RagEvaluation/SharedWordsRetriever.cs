using System.Text.RegularExpressions;
using GeneralWebApi.Application.Services.Assistant;

namespace GeneralWebApi.RagEvaluation;

/// <summary>
/// The simplest search that works, only to compare the others with: the passages
/// ordered by how many different words they share with the question
/// </summary>
public class SharedWordsRetriever(IEnumerable<Policy> policies, DateOnly today) : IRetriever
{
    private readonly List<(Passage Passage, HashSet<string> Words)> _passages =
        policies.SelectMany(PolicyParser.Split).Select(p => (p, Words($"{p.Heading} {p.Text}"))).ToList();

    public string Name => "Shared words";

    public IReadOnlyList<Passage> Search(string question, string role, int count)
    {
        var asked = Words(question);
        return _passages
            .Where(p => p.Passage.Policy.CanBeFound(role, today))
            .Select(p => (p.Passage, Score: p.Words.Count(asked.Contains)))
            .Where(p => p.Score > 0)
            .OrderByDescending(p => p.Score) // Stable: with the same score the order of the documents
            .Take(count)
            .Select(p => p.Passage)
            .ToList();
    }

    private static HashSet<string> Words(string text) =>
        Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]+").Select(m => m.Value).ToHashSet();
}
