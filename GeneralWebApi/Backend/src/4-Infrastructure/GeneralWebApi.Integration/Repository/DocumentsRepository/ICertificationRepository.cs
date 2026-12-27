using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.DocumentsRepository;

public interface ICertificationRepository : IBaseRepository<Certification>
{
    /// <summary>
    /// With the name of the employee, to show it. Null when it does not exist or was deleted.
    /// </summary>
    Task<Certification?> GetWithEmployeeAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> ExistsByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<PagedResult<Certification>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, int? employeeId = null, DateTime? expiryDateFrom = null, DateTime? expiryDateTo = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default);
    Task<List<Certification>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<List<Certification>> GetExpiringCertificationsAsync(DateTime expiryDate, CancellationToken cancellationToken = default);
}





