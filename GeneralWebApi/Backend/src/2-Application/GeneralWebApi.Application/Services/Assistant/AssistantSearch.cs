using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Domain.Entities.Policies;
using GeneralWebApi.Integration.Repository.PoliciesRepository;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services.Assistant;

public interface IAssistantSearch
{
    Task<IRetriever> GetAsync(SearchStrategy strategy, CancellationToken cancellationToken = default);
}

/// <summary>
/// Keeps the policies and each search that was asked for in memory, until a policy changes in the database.
/// The database keeps the vectors, so that only new and changed passages go through the model.
/// </summary>
public class AssistantSearch(IServiceScopeFactory scopes, Func<IEmbeddingModel> model, ILogger<AssistantSearch> logger) : IAssistantSearch
{
    private readonly SemaphoreSlim _lock = new(1);
    private readonly Dictionary<SearchStrategy, IRetriever> _ready = [];
    private string? _stamp;

    public async Task<IRetriever> GetAsync(SearchStrategy strategy, CancellationToken cancellationToken = default)
    {
        using var scope = scopes.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ICompanyPolicyRepository>();
        await _lock.WaitAsync(cancellationToken);
        try
        {
            // Asked every time, because another instance of the API can have saved a change
            var stamp = await repository.GetStampAsync(cancellationToken);
            if (stamp != _stamp)
                _ready.Clear();
            _stamp = stamp;
            return await PrepareAsync(strategy, repository, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IRetriever> PrepareAsync(SearchStrategy strategy, ICompanyPolicyRepository repository, CancellationToken cancellationToken)
    {
        if (_ready.TryGetValue(strategy, out var ready)) return ready;
        return _ready[strategy] = strategy switch
        {
            SearchStrategy.Vectors => new VectorRetriever(model(), await GetVectorsAsync(repository, cancellationToken), Today),
            SearchStrategy.Keywords => new KeywordRetriever((await LoadAsync(repository, false, cancellationToken)).Select(ToPolicy), Today),
            SearchStrategy.Hybrid => new HybridRetriever(
                await PrepareAsync(SearchStrategy.Vectors, repository, cancellationToken),
                await PrepareAsync(SearchStrategy.Keywords, repository, cancellationToken)),
            _ => throw new ArgumentOutOfRangeException(nameof(strategy))
        };
    }

    private async Task<List<(Passage, float[])>> GetVectorsAsync(ICompanyPolicyRepository repository, CancellationToken cancellationToken)
    {
        var embedding = model();
        var all = new List<(Passage, float[])>();
        var calculated = 0;
        foreach (var policy in await LoadAsync(repository, true, cancellationToken))
        {
            var stored = policy.Passages.ToDictionary(p => p.VectorKey);
            var current = new Dictionary<string, PolicyPassage>();
            foreach (var passage in PolicyParser.Split(ToPolicy(policy)))
            {
                var text = passage.SearchText(withTitle: true);
                var key = GetKey(embedding.Name, text);
                if (!stored.TryGetValue(key, out var row))
                {
                    var vector = embedding.EmbedPassage(text);
                    row = new PolicyPassage { PolicyId = policy.Id, Heading = passage.Heading, Text = passage.Text, VectorKey = key, Vector = MemoryMarshal.AsBytes(vector.AsSpan()).ToArray() };
                    calculated++;
                }
                // The same passage twice needs only one row
                if (current.TryAdd(key, row))
                    all.Add((passage, MemoryMarshal.Cast<byte, float>(row.Vector).ToArray()));
            }
            // Only an instance that did the same at the same time can be in the way, and then the rows are there
            if (!stored.Keys.ToHashSet().SetEquals(current.Keys) && !await repository.TryReplacePassagesAsync(policy.Id, current.Values.ToList(), cancellationToken))
                logger.LogInformation("The passages of policy {Id} were already saved", policy.Id);
        }
        logger.LogInformation("The assistant searches {Count} passages, {Calculated} of them with a new vector", all.Count, calculated);
        return all;
    }

    private static async Task<List<CompanyPolicy>> LoadAsync(ICompanyPolicyRepository repository, bool withVectors, CancellationToken cancellationToken)
    {
        var policies = await repository.GetAllAsync(withVectors, cancellationToken);
        return policies.Count > 0 ? policies : throw new InvalidOperationException("The assistant has no documents yet");
    }

    private static string GetKey(string model, string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{model}\n{text}")));

    public static Policy ToPolicy(CompanyPolicy policy) => new(policy.Id.ToString(), policy.Title, policy.Access, policy.ValidUntil, policy.Text);

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.Today);
}
