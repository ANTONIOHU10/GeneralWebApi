using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Settings;

namespace GeneralWebApi.Integration.Repository.SettingsRepository;

public interface ICompanySettingsRepository
{
    Task<Dictionary<string, string>> GetValuesAsync(CancellationToken cancellationToken = default);
    Task<List<CompanyHoliday>> GetHolidaysAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Save the changes and their audit log together
    /// </summary>
    /// <param name="values">Only what changes; null goes back to the default</param>
    /// <param name="holidays">All of them, or null if they stay as they are</param>
    Task SaveAsync(IReadOnlyDictionary<string, string?> values, IReadOnlyCollection<CompanyHoliday>? holidays, AuditLog auditLog, CancellationToken cancellationToken = default);
}
