using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.RagEvaluation;

// dotnet run --project src/test/GeneralWebApi.RagEvaluation [-- number of passages]
var count = args.Length > 0 ? int.Parse(args[0]) : 3;
var policies = EvaluationData.LoadPolicies();
var questions = EvaluationData.LoadQuestions();
IRetriever[] retrievers = [new SharedWordsRetriever(policies)];

Console.OutputEncoding = System.Text.Encoding.UTF8;
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
Console.WriteLine($"{policies.Count} documents, {questions.Count} questions ({questions.Count(q => q.Tool != null)} for a tool, not measured), {count} passages");
foreach (var retriever in retrievers)
{
    var results = Evaluator.Run(retriever, questions, count, DateOnly.FromDateTime(DateTime.Today));
    Console.WriteLine($"\n{retriever.Name}\n");
    foreach (var kind in results.GroupBy(r => r.Question.Kind))
        Console.WriteLine($"  {kind.Key,-12}{kind.Count(r => r.Correct)}/{kind.Count()}");
    Console.WriteLine($"""

          correct     {results.Count(r => r.Correct)}/{results.Count}
          recall@{count}    {results.Average(r => r.Recall):0.00}
          MRR         {results.Average(r => r.ReciprocalRank):0.00}
          leaked      {results.Count(r => r.Leaked)}
          outdated    {results.Count(r => r.Outdated)}

        Wrong:
        """);
    foreach (var result in results.Where(r => !r.Correct))
        Console.WriteLine($"  {result.Question.Id,-18}{string.Join(", ", result.Found.Select(p => $"{p.Policy.Id}/{p.Heading}"))}");
}
