using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

public interface IProposals<T> where T : class
{
    /// <returns>The number that confirms it</returns>
    string Add(int userId, T request);

    /// <summary>What the person has seen and now confirms. Null when it is too old, was used, or belongs to somebody else.</summary>
    T? Take(string id, int userId);
}

/// <summary>
/// What the assistant has prepared and nobody has confirmed yet. It is kept here and not sent by the page,
/// so that exactly what was checked is saved. Only in memory: after a restart the person asks again. With
/// more than one server this needs a common store.
/// </summary>
public class Proposals<T>(Func<DateTime> now) : IProposals<T> where T : class
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, Proposal> _proposals = new();

    public string Add(int userId, T request)
    {
        foreach (var old in _proposals.Where(p => p.Value.Expires <= now()))
            _proposals.TryRemove(old);
        var id = RandomNumberGenerator.GetHexString(32, lowercase: true);
        _proposals[id] = new Proposal(userId, request, now() + Lifetime);
        return id;
    }

    // Removing succeeds for one of two confirmations at the same time
    public T? Take(string id, int userId) =>
        _proposals.TryGetValue(id, out var proposal) && proposal.UserId == userId && _proposals.TryRemove(id, out _) && proposal.Expires > now()
            ? proposal.Request
            : null;

    private sealed record Proposal(int UserId, T Request, DateTime Expires);
}
