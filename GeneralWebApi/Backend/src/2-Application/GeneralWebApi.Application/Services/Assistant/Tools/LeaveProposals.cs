using System.Collections.Concurrent;
using System.Security.Cryptography;
using GeneralWebApi.DTOs.Leave;

namespace GeneralWebApi.Application.Services.Assistant.Tools;

public interface ILeaveProposals
{
    /// <returns>The number that confirms it</returns>
    string Add(int userId, CreateLeaveRequestDto request);

    /// <summary>What the person has seen and now confirms. Null when it is too old, was used, or belongs to somebody else.</summary>
    CreateLeaveRequestDto? Take(string id, int userId);
}

/// <summary>
/// Leave that the assistant has prepared and nobody has confirmed yet. It is kept here and not sent by the page,
/// so that exactly what was checked is requested. Only in memory: after a restart the person asks again. With
/// more than one server this needs a common store.
/// </summary>
public class LeaveProposals(Func<DateTime> now) : ILeaveProposals
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, Proposal> _proposals = new();

    public string Add(int userId, CreateLeaveRequestDto request)
    {
        foreach (var old in _proposals.Where(p => p.Value.Expires <= now()))
            _proposals.TryRemove(old);
        var id = RandomNumberGenerator.GetHexString(32, lowercase: true);
        _proposals[id] = new Proposal(userId, request, now() + Lifetime);
        return id;
    }

    // Removing succeeds for one of two confirmations at the same time
    public CreateLeaveRequestDto? Take(string id, int userId) =>
        _proposals.TryGetValue(id, out var proposal) && proposal.UserId == userId && _proposals.TryRemove(id, out _) && proposal.Expires > now()
            ? proposal.Request
            : null;

    private sealed record Proposal(int UserId, CreateLeaveRequestDto Request, DateTime Expires);
}
