using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Embeddings;
using GeneralWebApi.RagEvaluation;

// dotnet run --project src/test/GeneralWebApi.RagEvaluation [-- number of passages]
// dotnet run --project src/test/GeneralWebApi.RagEvaluation -- download
// dotnet run --project src/test/GeneralWebApi.RagEvaluation -- answers [--provider Claude] [--questions 58] [--set held-out|tools|key] [--kind request] [--only tools]
Console.OutputEncoding = System.Text.Encoding.UTF8;
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

if (args is ["download"])
{
    await ModelDownload.RunAsync();
    return;
}

if (args is ["answers", .. var options])
{
    await AnswerRun.RunAsync(options);
    return;
}

var count = args.Length > 0 ? int.Parse(args[0]) : 3;
var today = DateOnly.FromDateTime(DateTime.Today);
var policies = EvaluationData.LoadPolicies();
var questions = EvaluationData.LoadQuestions();
List<IRetriever> retrievers = [new SharedWordsRetriever(policies, today)];

using var model = ModelDownload.IsReady ? new E5EmbeddingModel(ModelDownload.Folder) : null;
if (model == null) Console.WriteLine("Without vectors: run this program once with -- download\n");
foreach (var withTitle in new[] { false, true })
{
    var keywords = new KeywordRetriever(policies, () => today, withTitle);
    retrievers.Add(keywords);
    if (model == null) continue;
    var vectors = new VectorRetriever(model, policies, () => today, withTitle);
    retrievers.AddRange([vectors, new HybridRetriever(vectors, keywords)]);
}

Console.WriteLine($"{policies.Count} documents, {questions.Count} questions ({questions.Count(q => q.Tool != null)} for a tool, not measured), {count} passages\n");
var runs = retrievers.Select(r => (r.Name, Results: Evaluator.Run(r, questions, count, today))).ToList();
for (var i = 0; i < runs.Count; i++) Console.WriteLine($"  [{i + 1}] {runs[i].Name}");

Row("", (i, _) => $"[{i + 1}]");
foreach (var kind in questions.Where(q => q.Tool == null).GroupBy(q => q.Kind))
    Row(kind.Key, (_, results) => $"{results.Count(r => r.Correct && r.Question.Kind == kind.Key)}/{kind.Count()}");
Console.WriteLine();
Row("correct", (_, results) => $"{results.Count(r => r.Correct)}/{results.Count}");
Row($"recall@{count}", (_, results) => $"{results.Average(r => r.Recall):0.00}");
Row("MRR", (_, results) => $"{results.Average(r => r.ReciprocalRank):0.00}");
Row("leaked", (_, results) => $"{results.Count(r => r.Leaked)}");
Row("outdated", (_, results) => $"{results.Count(r => r.Outdated)}");

foreach (var (name, results) in runs)
{
    Console.WriteLine($"\nWrong with {name}:");
    foreach (var result in results.Where(r => !r.Correct))
        Console.WriteLine($"  {result.Question.Id,-18}{string.Join(", ", result.Found.Select(p => $"{p.Policy.Id}/{p.Heading}"))}");
}

void Row(string label, Func<int, List<QuestionResult>, string> value) =>
    Console.WriteLine($"  {label,-14}{string.Concat(runs.Select((run, i) => $"{value(i, run.Results),-8}"))}");
