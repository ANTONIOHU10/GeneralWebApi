using GeneralWebApi.Application.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Application.Services.Assistant;

public interface IAssistantSearch
{
    IRetriever Get(SearchStrategy strategy);
}

/// <summary>
/// Reads the documents and prepares each search when it is asked for the first time, then keeps it.
/// Changed documents are read after a restart.
/// </summary>
public class AssistantSearch(IOptions<AssistantSettings> settings, Func<IEmbeddingModel> model, IHostEnvironment environment) : IAssistantSearch
{
    private readonly Lock _lock = new();
    private readonly Dictionary<SearchStrategy, IRetriever> _ready = [];
    private List<Policy>? _policies;

    public IRetriever Get(SearchStrategy strategy)
    {
        lock (_lock)
        {
            if (_ready.TryGetValue(strategy, out var ready)) return ready;
            IRetriever retriever = strategy switch
            {
                SearchStrategy.Vectors => new VectorRetriever(model(), Policies, Today),
                SearchStrategy.Keywords => new KeywordRetriever(Policies, Today),
                SearchStrategy.Hybrid => new HybridRetriever(Get(SearchStrategy.Vectors), Get(SearchStrategy.Keywords)),
                _ => throw new ArgumentOutOfRangeException(nameof(strategy))
            };
            return _ready[strategy] = retriever;
        }
    }

    private List<Policy> Policies => _policies ??= Load();

    private List<Policy> Load()
    {
        if (string.IsNullOrWhiteSpace(settings.Value.DocumentsFolder))
            throw new InvalidOperationException("The assistant has no documents yet");
        return Directory.GetFiles(Path.Combine(environment.ContentRootPath, settings.Value.DocumentsFolder), "*.md")
            .Order(StringComparer.Ordinal)
            .Select(path => PolicyParser.Parse(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))
            .ToList();
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.Today);
}
