using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// Deletes data of former employees when an admin confirms it (GDPR art. 5 and 17). Nothing here can be undone
/// </summary>
public interface IDataRetentionService
{
    Task<PagedResult<DataRetentionRowDto>> GetDueAsync(DataRetentionSearchDto search, CancellationToken cancellationToken = default);

    /// <param name="auditLog">Who confirmed it. The service fills in what was done</param>
    Task<CleanUpResultDto> CleanUpAsync(int employeeId, string step, AuditLog auditLog, CancellationToken cancellationToken = default);

    /// <summary>
    /// Keep the data as long as there is a reason, for example a lawsuit
    /// </summary>
    Task SetHoldAsync(int employeeId, string? reason, CancellationToken cancellationToken = default);
}
