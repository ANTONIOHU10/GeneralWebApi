using GeneralWebApi.Domain.Entities.Policies;
using GeneralWebApi.DTOs.Policies;
using GeneralWebApi.Integration.Repository.PoliciesRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services.Assistant;

public interface ICompanyPolicyService
{
    Task<List<CompanyPolicyRowDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<CompanyPolicyDto> GetAsync(int id, CancellationToken cancellationToken = default);
    Task<CompanyPolicyDto> SaveAsync(int? id, SaveCompanyPolicyDto dto, string userId, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, string userId, CancellationToken cancellationToken = default);

    /// <summary>The first policies of a new database. Does nothing when there was ever one, also a deleted one.</summary>
    Task ImportAsync(string folder, CancellationToken cancellationToken = default);
}

/// <summary>The policies that admins write. AssistantSearch notices every change and calculates the vectors.</summary>
public class CompanyPolicyService(ICompanyPolicyRepository repository, ILogger<CompanyPolicyService> logger) : ICompanyPolicyService
{
    public const int MaxTitleLength = 200, MaxTextLength = 100_000;

    public async Task<List<CompanyPolicyRowDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        (await repository.GetAllAsync(withVectors: false, cancellationToken)).Select(p => Fill(new CompanyPolicyRowDto(), p)).ToList();

    public async Task<CompanyPolicyDto> GetAsync(int id, CancellationToken cancellationToken = default) => ToDto(await FindAsync(id, cancellationToken));

    public async Task<CompanyPolicyDto> SaveAsync(int? id, SaveCompanyPolicyDto dto, string userId, CancellationToken cancellationToken = default)
    {
        var title = dto.Title?.Trim() ?? string.Empty;
        var text = dto.Text?.ReplaceLineEndings("\n").Trim() ?? string.Empty;
        if (title.Length is 0 or > MaxTitleLength)
            throw new InvalidOperationException($"The title needs 1 to {MaxTitleLength} characters");
        if (dto.Access is not (Policy.ForAll or Policy.ForManagers))
            throw new InvalidOperationException("The access must be all or manager");
        if (text.Length is 0 or > MaxTextLength)
            throw new InvalidOperationException($"The text needs 1 to {MaxTextLength} characters");
        if (!PolicyParser.Split(new Policy(string.Empty, title, dto.Access, null, text)).Any())
            throw new InvalidOperationException("The policy has only titles and no text");

        var policy = id == null ? new CompanyPolicy() : await FindAsync(id.Value, cancellationToken);
        (policy.Title, policy.Access, policy.ValidUntil, policy.Text) = (title, dto.Access, dto.ValidUntil, text);
        if (id == null)
        {
            (policy.CreatedAt, policy.CreatedBy) = (DateTime.UtcNow, userId);
            await repository.AddAsync([policy], cancellationToken);
            return ToDto(policy);
        }

        (policy.UpdatedAt, policy.UpdatedBy) = (DateTime.UtcNow, userId);
        if (!await repository.TrySaveAsync(policy, dto.Version, cancellationToken))
            throw new InvalidOperationException("Somebody else has changed this policy. Open it again.");
        return ToDto(policy);
    }

    public async Task DeleteAsync(int id, string userId, CancellationToken cancellationToken = default)
    {
        var policy = await FindAsync(id, cancellationToken);
        (policy.IsDeleted, policy.DeletedAt, policy.DeletedBy) = (true, DateTime.UtcNow, userId);
        if (!await repository.TrySaveAsync(policy, policy.Version, cancellationToken))
            throw new InvalidOperationException("Somebody else has changed this policy. Open it again.");
        await repository.TryReplacePassagesAsync(id, [], cancellationToken);
    }

    public async Task ImportAsync(string folder, CancellationToken cancellationToken = default)
    {
        if (await repository.HasEverHadAnyAsync(cancellationToken))
            return;
        if (!Directory.Exists(folder))
        {
            logger.LogWarning("The folder with the first policies of the assistant does not exist");
            return;
        }
        var policies = PolicyParser.ReadFolder(folder)
            .Select(p => new CompanyPolicy { Title = p.Title, Access = p.Access, ValidUntil = p.ValidUntil, Text = p.Text, CreatedAt = DateTime.UtcNow, CreatedBy = "System" })
            .ToList();
        await repository.AddAsync(policies, cancellationToken);
        logger.LogInformation("Imported {Count} policies for the assistant", policies.Count);
    }

    private async Task<CompanyPolicy> FindAsync(int id, CancellationToken cancellationToken) =>
        await repository.FindAsync(id, cancellationToken) ?? throw new KeyNotFoundException("Policy not found");

    private static CompanyPolicyDto ToDto(CompanyPolicy policy) =>
        Fill(new CompanyPolicyDto { Text = policy.Text, Version = policy.Version }, policy);

    private static T Fill<T>(T dto, CompanyPolicy policy) where T : CompanyPolicyRowDto
    {
        (dto.Id, dto.Title, dto.Access, dto.ValidUntil) = (policy.Id, policy.Title, policy.Access, policy.ValidUntil);
        dto.Passages = PolicyParser.Split(AssistantSearch.ToPolicy(policy)).Count();
        dto.ChangedAt = policy.UpdatedAt ?? policy.CreatedAt;
        return dto;
    }
}
