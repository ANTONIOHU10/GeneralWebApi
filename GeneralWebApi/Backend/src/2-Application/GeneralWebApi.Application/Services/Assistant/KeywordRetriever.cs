using System.Text.RegularExpressions;

namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>
/// Search by words with BM25: a rare word counts more than a common one, a repeated word counts less each time,
/// and a word in a short passage counts more than in a long one
/// </summary>
public partial class KeywordRetriever : IRetriever
{
    // The usual values: how fast repetitions stop counting, and how much the length matters
    private const double K1 = 1.2, B = 0.75;

    private readonly List<(Passage Passage, Dictionary<string, int> Words, int Length)> _passages;
    private readonly Dictionary<string, int> _passagesWithWord;
    private readonly double _averageLength;
    private readonly Func<DateOnly> _today;

    public KeywordRetriever(IEnumerable<Policy> policies, Func<DateOnly> today, bool withTitle = true)
    {
        _today = today;
        Name = withTitle ? "Keywords + title" : "Keywords";
        _passages = policies.SelectMany(PolicyParser.Split)
            .Select(p => (Passage: p, Words: Words(p.SearchText(withTitle)).ToList()))
            .Select(p => (p.Passage, p.Words.CountBy(w => w).ToDictionary(), p.Words.Count))
            .ToList();
        _passagesWithWord = _passages.SelectMany(p => p.Words.Keys).CountBy(w => w).ToDictionary();
        _averageLength = _passages.Count == 0 ? 0 : _passages.Average(p => p.Length);
    }

    public string Name { get; }

    public IReadOnlyList<Passage> Search(string question, string role, int count)
    {
        var asked = Words(question).Distinct().ToList();
        var day = _today(); // Asked every time: the API runs for longer than a day
        return _passages
            .Where(p => p.Passage.Policy.CanBeFound(role, day))
            .Select(p => (p.Passage, Score: asked.Sum(word => Score(word, p.Words, p.Length))))
            .Where(p => p.Score > 0)
            .OrderByDescending(p => p.Score)
            .Take(count)
            .Select(p => p.Passage)
            .ToList();
    }

    private double Score(string word, Dictionary<string, int> words, int length)
    {
        if (!words.TryGetValue(word, out var times)) return 0;
        var with = _passagesWithWord[word];
        var rarity = Math.Log(1 + (_passages.Count - with + 0.5) / (with + 0.5));
        return rarity * times * (K1 + 1) / (times + K1 * (1 - B + B * length / _averageLength));
    }

    private static IEnumerable<string> Words(string text) =>
        WordPattern().Matches(text.ToLowerInvariant()).Select(m => m.Value).Where(w => !StopWords.Contains(w));

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordPattern();
}
