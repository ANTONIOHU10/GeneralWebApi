using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

/// <summary>
/// Data of former employees that need not be kept any more
/// </summary>
public interface IDataRetentionRepository
{
    /// <param name="cleanUpBefore">Who left until this day can be cleaned up</param>
    /// <param name="anonymizeBefore">Who left until this day can be anonymized</param>
    Task<PagedResult<DataRetentionRowDto>> GetDueAsync(DateTime cleanUpBefore, DateTime anonymizeBefore, DataRetentionSearchDto search, CancellationToken cancellationToken = default);

    /// <summary>
    /// Null if nothing is due for this employee
    /// </summary>
    Task<DataRetentionRowDto?> GetDueAsync(DateTime cleanUpBefore, DateTime anonymizeBefore, int employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Names of the accounts of an employee
    /// </summary>
    Task<List<User>> GetAccountsAsync(int employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete for good, not only marked as deleted: all in one transaction, together with <paramref name="auditLog"/>.
    /// </summary>
    /// <returns>Paths of the files to delete now, null if the data is not due or on hold any more</returns>
    Task<List<string>?> CleanUpAsync(int employeeId, string step, DateTime cleanUpBefore, DateTime anonymizeBefore, AuditLog auditLog, CancellationToken cancellationToken = default);

    /// <returns>False if there is no such employee</returns>
    Task<bool> SetHoldAsync(int employeeId, string? reason, CancellationToken cancellationToken = default);
}
