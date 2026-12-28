using GeneralWebApi.Application.Services.Assistant;

namespace GeneralWebApi.RagEvaluation;

/// <param name="Correct">Everything needed was found, or nothing when nothing must be found</param>
/// <param name="Recall">Part of the evidence that was found, null when nothing must be found</param>
/// <param name="ReciprocalRank">1 when the first passage is useful, 1/2 for the second and so on, 0 for none</param>
/// <param name="Leaked">A passage that the person cannot see was found</param>
/// <param name="Outdated">A passage of a replaced version was found</param>
public record QuestionResult(
    Question Question, IReadOnlyList<Passage> Found, bool Correct, double? Recall, double? ReciprocalRank, bool Leaked, bool Outdated);

public static class Evaluator
{
    /// <summary>
    /// Only the search is measured, not the answer of a model. Questions for a tool are left out: no search can answer them.
    /// </summary>
    public static List<QuestionResult> Run(IRetriever retriever, IEnumerable<Question> questions, int count, DateOnly today) =>
        questions.Where(q => q.Tool == null)
            .Select(q => Score(q, retriever.Search(q.Text, q.Role, count), today))
            .ToList();

    public static QuestionResult Score(Question question, IReadOnlyList<Passage> found, DateOnly today)
    {
        var leaked = question.Role != "manager" && found.Any(p => p.Policy.Access == "manager");
        var outdated = found.Any(p => p.Policy.ValidUntil < today);
        if (question.Evidence.Count == 0)
            return new(question, found, found.Count == 0, null, null, leaked, outdated);

        var recall = (double)question.Evidence.Count(e => found.Any(p => Contains(p, e))) / question.Evidence.Count;
        var first = found.TakeWhile(p => !question.Evidence.Any(e => Contains(p, e))).Count();
        return new(question, found, recall == 1, recall, first < found.Count ? 1.0 / (first + 1) : 0, leaked, outdated);
    }

    private static bool Contains(Passage passage, Evidence evidence) =>
        passage.Policy.Id == evidence.Document && passage.Text.Contains(evidence.Quote, StringComparison.Ordinal);
}
