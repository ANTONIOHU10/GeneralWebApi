using System.Text.Json;
using GeneralWebApi.Application.Services.Assistant;

namespace GeneralWebApi.RagEvaluation;

/// <summary>
/// Words of the document that answer the question. Not the number of a passage, so that the questions stay
/// valid when the documents are split in another way.
/// </summary>
public record Evidence(string Document, string Quote)
{
    public bool IsIn(Passage passage) => passage.Policy.Id == Document && passage.Text.Contains(Quote, StringComparison.Ordinal);
}

/// <param name="Evidence">Empty when nothing must be found: there is no answer, or the person cannot see it</param>
/// <param name="Tool">Set when the answer is calculated, so no document has it</param>
/// <param name="Facts">
/// What a right answer must contain, each with the ways to write it. Meaning is not checked: a "yes" instead of
/// a "no" with the same facts is seen only by reading the answers.
/// </param>
public record Question(string Id, string Kind, string Role, string Text, IReadOnlyList<Evidence> Evidence, string Answer, string? Tool,
    IReadOnlyList<IReadOnlyList<string>> Facts);

/// <summary>Reads the folder Data, which the build copies beside the program</summary>
public static class EvaluationData
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Data");

    public static List<Policy> LoadPolicies() =>
        Directory.GetFiles(Path.Combine(Folder, "policies"), "*.md").Order(StringComparer.Ordinal)
            .Select(path => PolicyParser.Parse(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))
            .ToList();

    /// <param name="heldOut">
    /// The questions that are not looked at while something is improved. They show whether an improvement
    /// also holds for questions that it was not made for.
    /// </param>
    public static List<Question> LoadQuestions(bool heldOut = false)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, heldOut ? "questions-held-out.json" : "questions.json")));
        return json.RootElement.EnumerateArray().Select(q => new Question(
            Read(q, "id"), Read(q, "kind"), Read(q, "role"), Read(q, "question"),
            q.GetProperty("evidence").EnumerateArray().Select(e => new Evidence(Read(e, "document"), Read(e, "quote"))).ToList(),
            Read(q, "answer"),
            q.TryGetProperty("tool", out var tool) ? tool.GetString() : null,
            q.TryGetProperty("facts", out var facts)
                ? facts.EnumerateArray().Select(f => (IReadOnlyList<string>)f.EnumerateArray().Select(w => w.GetString()!).ToList()).ToList()
                : [])).ToList();
    }

    private static string Read(JsonElement element, string name) => element.GetProperty(name).GetString()!;
}
