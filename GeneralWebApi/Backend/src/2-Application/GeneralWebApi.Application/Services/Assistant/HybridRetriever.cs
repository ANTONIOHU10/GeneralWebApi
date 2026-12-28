namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>
/// Joins the results of several searches with Reciprocal Rank Fusion. Their scores cannot be compared,
/// so only the places count: a passage that is high in more than one list comes first.
/// </summary>
public class HybridRetriever(params IRetriever[] retrievers) : IRetriever
{
    private const int Candidates = 20; // From every search
    private const double Smoothing = 60; // The usual value: the first place is not worth much more than the second

    public string Name => $"Hybrid ({string.Join(", ", retrievers.Select(r => r.Name))})";

    public IReadOnlyList<Passage> Search(string question, string role, int count) =>
        retrievers
            .SelectMany(r => r.Search(question, role, Math.Max(count, Candidates)).Select((passage, i) => (passage, Score: 1 / (Smoothing + i + 1))))
            .GroupBy(p => (p.passage.Policy.Id, p.passage.Heading))
            .OrderByDescending(p => p.Sum(x => x.Score))
            .Take(count)
            .Select(p => p.First().passage)
            .ToList();
}
