using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GeneralWebApi.AnswerModels;
using GeneralWebApi.AnswerModels.Extensions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Embeddings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GeneralWebApi.RagEvaluation;

/// <summary>
/// Measures the answers with the search and the model of appsettings.json, so with what the site uses.
/// The environment and the command line can change every setting.
/// </summary>
public static class AnswerRun
{
    // A real model can cost money, so it answers all the questions only when somebody asks for it
    private const int FewQuestions = 3;

    // Not in git
    private static readonly string ResultsFolder = Path.Combine(ModelDownload.Backend, "evaluations");
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Readable Chinese
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task RunAsync(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(ModelDownload.Backend, "src", "1-Presentation", "GeneralWebApi.WebApi", "appsettings.json"))
            .AddEnvironmentVariables()
            .AddCommandLine(args, new Dictionary<string, string>
            {
                ["--provider"] = "Assistant:Answers:Provider",
                ["--search"] = "Assistant:Search",
                ["--passages"] = "Assistant:Passages"
            })
            .Build();
        var section = configuration.GetSection(AssistantSettings.SectionName);
        var settings = section.Get<AssistantSettings>()!;
        if (!settings.Answers.IsComplete())
            throw new InvalidOperationException("Assistant:Answers: the chosen provider needs its Model, and OpenAiCompatible also an Address");

        await using var services = new ServiceCollection().AddLogging().Configure<AssistantSettings>(section).AddAnswerModels().BuildServiceProvider();
        var writer = services.GetRequiredService<IAnswerWriter>();
        using var model = settings.Search == SearchStrategy.Keywords ? null
            : ModelDownload.IsReady ? new E5EmbeddingModel(ModelDownload.Folder)
            : throw new InvalidOperationException("The embedding model is not there: use -- download, or --search Keywords");
        var retriever = Retriever(settings.Search, model);

        var heldOut = configuration["set"] switch
        {
            null => false,
            "held-out" => true,
            var set => throw new InvalidOperationException($"--set {set}: only held-out is possible")
        };
        var all = EvaluationData.LoadQuestions(heldOut).Where(q => q.Tool == null).ToList();
        var simulated = settings.Answers.Provider == AnswerProvider.Simulated;
        var questions = Choose(all, configuration.GetValue("questions", simulated ? all.Count : FewQuestions));
        var name = settings.Answers.Provider switch
        {
            AnswerProvider.Claude => settings.Answers.Claude.Model,
            AnswerProvider.OpenAiCompatible => settings.Answers.OpenAiCompatible.Model,
            var provider => provider.ToString()
        };
        Console.WriteLine($"{name}, {retriever.Name}, {settings.Passages} passages, {questions.Count} of {all.Count} {(heldOut ? "held-out " : "")}questions\n");

        var results = new List<AnswerResult>();
        foreach (var question in questions)
        {
            var result = await AnswerEvaluator.AskAsync(question, retriever, writer, settings.Passages);
            results.Add(result);
            var unreachable = results.Count == 1 && result.Outcome == AnswerOutcome.Failed;
            // Who reads the held-out questions starts to improve for them
            if (!heldOut || unreachable) Print(result);
            // A wrong key or address fails for every question
            if (unreachable) return;
        }

        Console.WriteLine();
        foreach (var kind in results.GroupBy(r => r.Question.Kind))
            Console.WriteLine($"  {kind.Key,-12}{kind.Count(r => r.Outcome == AnswerOutcome.Right)}/{kind.Count()}");
        Console.WriteLine();
        foreach (var outcome in Enum.GetValues<AnswerOutcome>())
            Console.WriteLine($"  {outcome,-12}{results.Count(r => r.Outcome == outcome)}/{results.Count}");
        var tokens = results.Select(r => r.Answer?.Tokens).OfType<AnswerTokens>().ToList();
        Console.WriteLine($"\n  {results.Average(r => r.Time.TotalSeconds):0.0} s for each answer, tokens read {tokens.Sum(t => t.Read)}, written {tokens.Sum(t => t.Written)}");
        Console.WriteLine("  Only facts and sources are checked: read the answers too, above all where the question wants a yes or no.");
        if (questions.Count < all.Count)
            Console.WriteLine($"  All questions: --questions {all.Count}");
        Console.WriteLine($"  Saved: {Save(name, retriever.Name, settings.Passages, heldOut, results)}");
    }

    /// <summary>Keeps the instructions too, because the results are only valid for them</summary>
    private static string Save(string model, string search, int passages, bool heldOut, List<AnswerResult> results)
    {
        Directory.CreateDirectory(ResultsFolder);
        var path = Path.Combine(ResultsFolder, $"{DateTime.Now:yyyy-MM-dd-HHmmss}{(heldOut ? "-held-out" : "")}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            model,
            search,
            passages,
            right = results.Count(r => r.Outcome == AnswerOutcome.Right),
            questions = results.Count,
            instructions = AnswerInstructions.Text,
            results = results.Select(r => new
            {
                r.Question.Id,
                r.Outcome,
                answer = r.Answer?.Text,
                sources = r.Answer?.Sources.Select(p => $"{p.Policy.Id}/{p.Heading}"),
                seconds = Math.Round(r.Time.TotalSeconds, 1),
                r.Error
            })
        }, Json));
        return path;
    }

    private static IRetriever Retriever(SearchStrategy search, IEmbeddingModel? model)
    {
        var policies = EvaluationData.LoadPolicies();
        var today = () => DateOnly.FromDateTime(DateTime.Today);
        var keywords = new KeywordRetriever(policies, today);
        if (search == SearchStrategy.Keywords) return keywords;
        var vectors = new VectorRetriever(model!, policies, today);
        return search == SearchStrategy.Hybrid ? new HybridRetriever(vectors, keywords) : vectors;
    }

    /// <summary>Spread over the list, which is sorted by kind, so that a few questions are not all alike</summary>
    public static List<Question> Choose(IReadOnlyList<Question> all, int count)
    {
        count = Math.Clamp(count, 1, all.Count);
        return Enumerable.Range(0, count).Select(i => all[count == 1 ? 0 : i * (all.Count - 1) / (count - 1)]).ToList();
    }

    private static void Print(AnswerResult result)
    {
        Console.WriteLine($"{result.Outcome,-12}{result.Question.Id}: {result.Question.Text}");
        Console.WriteLine($"            answer:   {result.Error ?? result.Answer?.Text?.ReplaceLineEndings(" ") ?? "none"}");
        if (result.Outcome != AnswerOutcome.Right || result.Answer?.Text != null)
            Console.WriteLine($"            expected: {result.Question.Answer}");
        if (result.Answer?.Sources is { Count: > 0 } sources)
            Console.WriteLine($"            sources:  {string.Join(", ", sources.Select(p => $"{p.Policy.Id}/{p.Heading}"))}");
    }
}
