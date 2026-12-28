using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.DocumentsRepository;

public interface IContractRepository : IBaseRepository<Contract>
{
    Task<bool> ExistsByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<PagedResult<Contract>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, int? employeeId = null, string? contractType = null, string? status = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default);
    Task<List<Contract>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The contracts of an employee to compare with. Not tracked: a save of one contract would otherwise write them too.
    /// </summary>
    Task<List<Contract>> GetForComparisonAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<List<Contract>> GetExpiringContractsAsync(DateTime expiryDate, CancellationToken cancellationToken = default);
    Task<List<Contract>> GetExpiringContractsAsync(int daysFromNow, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the contracts whose last day is over, by default first the ones that ended first
    /// </summary>
    Task<PagedResult<Contract>> GetExpiredContractsAsync(int pageNumber, int pageSize, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default);
    Task<List<Contract>> GetContractsByStatusAsync(string status, CancellationToken cancellationToken = default);

    /// <summary>
    /// Active contracts whose reminder day has come and that nobody was reminded of, first the ones that end first
    /// </summary>
    Task<List<Contract>> GetReminderDueAsync(DateTime today, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mark the contracts as reminded, in one save with the messages that were enqueued for them
    /// </summary>
    Task SaveRemindedAsync(IEnumerable<Contract> contracts, CancellationToken cancellationToken = default);
}





