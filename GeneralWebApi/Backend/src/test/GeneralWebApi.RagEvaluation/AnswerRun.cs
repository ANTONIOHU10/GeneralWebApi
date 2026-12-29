using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using GeneralWebApi.AnswerModels;
using GeneralWebApi.AnswerModels.Extensions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;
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
    // A model of a service can cost money, so it answers all the questions only when somebody asks for it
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
        var onlyTools = configuration["only"] switch
        {
            null => false,
            "tools" => true,
            var other => throw new InvalidOperationException($"--only {other}: only tools is possible")
        };
        using var model = onlyTools || settings.Search == SearchStrategy.Keywords ? null
            : ModelDownload.IsReady ? new E5EmbeddingModel(ModelDownload.Folder)
            : throw new InvalidOperationException("The embedding model is not there: use -- download, or --search Keywords");
        var retriever = onlyTools ? null : Retriever(settings.Search, model);
        var search = retriever?.Name ?? "only the choice of the tool";

        var set = configuration["set"] switch
        {
            null => QuestionSet.Usual,
            "held-out" => QuestionSet.HeldOut,
            "tools" => QuestionSet.Tools,
            "key" => QuestionSet.Key,
            var other => throw new InvalidOperationException($"--set {other}: only held-out, tools and key are possible")
        };
        var heldOut = set == QuestionSet.HeldOut;
        // Like on the site, also for the questions about rules: a tool must not be used for them
        var tools = AllTools();
        var all = EvaluationData.LoadQuestions(set)
            .Where(q => configuration["kind"] is not { } kind || q.Kind == kind).ToList();
        var free = settings.Answers.Provider == AnswerProvider.Simulated
            || (settings.Answers.Provider == AnswerProvider.OpenAiCompatible && new Uri(settings.Answers.OpenAiCompatible.Address).IsLoopback);
        var questions = Choose(all, configuration.GetValue("questions", free ? all.Count : FewQuestions));
        var name = settings.Answers.Provider switch
        {
            AnswerProvider.Claude => settings.Answers.Claude.Model,
            AnswerProvider.OpenAiCompatible => settings.Answers.OpenAiCompatible.Model,
            var provider => provider.ToString()
        };
        Console.WriteLine($"{name}, {search}, {(onlyTools ? "" : $"{settings.Passages} passages, ")}{questions.Count} of {all.Count} {(set == QuestionSet.Usual ? "" : $"{configuration["set"]} ")}questions\n");

        var results = new List<AnswerResult>();
        foreach (var question in questions)
        {
            var result = await AnswerEvaluator.AskAsync(question, retriever, writer, settings.Passages, For(tools, question.Role));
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
        var tokens = results.SelectMany(r => new[] { r.Choice?.Tokens, r.Answer?.Tokens }).OfType<AnswerTokens>().ToList();
        Console.WriteLine($"\n  {results.Average(r => r.Time.TotalSeconds):0.0} s for each answer, tokens read {tokens.Sum(t => t.Read)}, written {tokens.Sum(t => t.Written)}");
        if (!onlyTools) Console.WriteLine("  Only facts and sources are checked: read the answers too, above all where the question wants a yes or no.");
        if (questions.Count < all.Count)
            Console.WriteLine($"  All questions: --questions {all.Count}");
        Console.WriteLine($"  Saved: {Save(name, search, settings.Passages, configuration["set"], results)}");
    }

    /// <summary>Keeps the instructions too, because the results are only valid for them</summary>
    private static string Save(string model, string search, int passages, string? set, List<AnswerResult> results)
    {
        Directory.CreateDirectory(ResultsFolder);
        var path = Path.Combine(ResultsFolder, $"{DateTime.Now:yyyy-MM-dd-HHmmss}{(set == null ? "" : $"-{set}")}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            model,
            search,
            passages,
            right = results.Count(r => r.Outcome == AnswerOutcome.Right),
            questions = results.Count,
            instructions = AnswerInstructions.Text,
            toolInstructions = AnswerInstructions.ForTools(DateOnly.FromDateTime(DateTime.Today)),
            results = results.Select(r => new
            {
                r.Question.Id,
                r.Outcome,
                answer = r.Answer?.Text,
                tools = r.Choice?.Calls,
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

    /// <summary>Every tool of the API, so that a new one cannot be forgotten. Only described, never run: they get no services.</summary>
    public static IReadOnlyList<IAssistantTool> AllTools() =>
        [.. typeof(IAssistantTool).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(IAssistantTool)))
            .OrderBy(t => t.Name)
            .Select(t => (IAssistantTool)Activator.CreateInstance(t, new object?[t.GetConstructors().Single().GetParameters().Length])!)];

    /// <summary>What somebody with this role is offered on the site</summary>
    public static IReadOnlyList<ToolDefinition> For(IReadOnlyList<IAssistantTool> tools, string role) =>
        [.. tools.Where(t => t.Roles.Any(r => string.Equals(r.ToString(), role, StringComparison.OrdinalIgnoreCase))).Select(t => t.Definition)];

    private static string? Tools(ToolChoice? choice) =>
        choice is { Calls.Count: > 0 } ? string.Join(", ", choice.Calls.Select(c => $"{c.Name} {JsonSerializer.Serialize(c.Arguments)}")) : null;

    private static void Print(AnswerResult result)
    {
        Console.WriteLine($"{result.Outcome,-12}{result.Question.Id}: {result.Question.Text}{(result.Question.Today is { } day ? FormattableString.Invariant($" ({day:ddd yyyy-MM-dd})") : "")}");
        Console.WriteLine($"            answer:   {result.Error ?? result.Answer?.Text?.ReplaceLineEndings(" ") ?? Tools(result.Choice) ?? "none"}");
        if (result.Outcome != AnswerOutcome.Right || result.Answer?.Text != null)
            Console.WriteLine($"            expected: {(result.Question.Arguments is { } arguments ? JsonSerializer.Serialize(arguments) : result.Question.Answer)}");
        if (result.Answer?.Sources is { Count: > 0 } sources)
            Console.WriteLine($"            sources:  {string.Join(", ", sources.Select(p => $"{p.Policy.Id}/{p.Heading}"))}");
    }
}
