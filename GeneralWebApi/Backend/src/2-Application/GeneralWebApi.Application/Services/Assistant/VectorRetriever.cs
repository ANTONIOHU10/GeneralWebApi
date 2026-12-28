namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>
/// The passages whose meaning is nearest to the question. Every vector is compared, without an index:
/// with some thousands of passages this takes milliseconds.
/// </summary>
public class VectorRetriever(IEmbeddingModel model, IEnumerable<Policy> policies, DateOnly today, bool withTitle = true) : IRetriever
{
    private readonly List<(Passage Passage, float[] Vector)> _passages =
        policies.SelectMany(PolicyParser.Split).Select(p => (p, model.EmbedPassage(p.SearchText(withTitle)))).ToList();

    public string Name => withTitle ? "Vectors + title" : "Vectors";

    public IReadOnlyList<Passage> Search(string question, string role, int count) =>
        SearchWithScores(question, role, count).Select(p => p.Passage).ToList();

    /// <summary>The score is the cosine: 1 for the same direction</summary>
    public IReadOnlyList<(Passage Passage, float Score)> SearchWithScores(string question, string role, int count)
    {
        var asked = model.EmbedQuestion(question);
        return _passages
            .Where(p => p.Passage.Policy.CanBeFound(role, today))
            .Select(p => (p.Passage, Score: Dot(asked, p.Vector)))
            .OrderByDescending(p => p.Score)
            .Take(count)
            .ToList();
    }

    // The vectors have length 1, so this is the cosine
    private static float Dot(float[] a, float[] b)
    {
        var sum = 0f;
        for (var i = 0; i < a.Length; i++) sum += a[i] * b[i];
        return sum;
    }
}
