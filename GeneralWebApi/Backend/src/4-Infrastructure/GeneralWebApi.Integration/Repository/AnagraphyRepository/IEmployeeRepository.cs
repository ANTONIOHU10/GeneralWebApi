using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public interface IEmployeeRepository : IBaseRepository<Employee>
{
    Task<bool> ExistsByEmployeeNumberAsync(string employeeNumber, CancellationToken cancellationToken = default);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> HasDirectReportsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether <paramref name="managerId"/> is the direct manager of the employee
    /// </summary>
    Task<bool> IsDirectManagerAsync(int managerId, int employeeId, CancellationToken cancellationToken = default);
    /// <param name="knownTotalCount">Total for these filters when already known, to skip the count</param>
    Task<PagedResult<Employee>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, int? departmentId = null, int? positionId = null, string? employmentStatus = null, DateTime? hireDateFrom = null, DateTime? hireDateTo = null, string? firstName = null, string? lastName = null, string? email = null, string? employeeNumber = null, string? phone = null, bool? isManager = null, string? sortBy = null, bool sortDescending = false, int? knownTotalCount = null, CancellationToken cancellationToken = default);
    Task<List<Employee>> GetManagersAsync(string? searchTerm, int? excludeEmployeeId, int maxResults, CancellationToken cancellationToken = default);
    Task<EmployeeHierarchyDto?> GetHierarchyAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Count and average all employees in the database. Reads the whole table: keep the result in the cache.
    /// </summary>
    Task<EmployeeStatisticsDto> GetStatisticsAsync(DateTime now, CancellationToken cancellationToken = default);
}