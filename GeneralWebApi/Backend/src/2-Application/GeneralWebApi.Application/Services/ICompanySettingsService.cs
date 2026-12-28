using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Settings;

namespace GeneralWebApi.Application.Services;

public interface ICompanySettingsService
{
    /// <summary>
    /// Read from the database every time, so that a change applies at once and on every server
    /// </summary>
    Task<CompanySettings> GetAsync(CancellationToken cancellationToken = default);

    Task<CompanySettingsDto> GetForEditAsync(CancellationToken cancellationToken = default);

    /// <param name="auditLog">Who changes it; the old and the new values are added here</param>
    Task<CompanySettingsDto> UpdateAsync(CompanySettingsDto dto, AuditLog auditLog, CancellationToken cancellationToken = default);
}
