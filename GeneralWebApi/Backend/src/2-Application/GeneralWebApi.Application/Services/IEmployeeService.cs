using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Application.Services;

public interface IEmployeeService
{
    Task<PagedResult<EmployeeDto>> GetPagedAsync(EmployeeSearchDto searchDto, CancellationToken cancellationToken = default);
    Task<EmployeeDto> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<EmployeeDto> CreateAsync(CreateEmployeeDto createDto, CancellationToken cancellationToken = default);
    Task<EmployeeDto> UpdateAsync(int id, UpdateEmployeeDto updateDto, CancellationToken cancellationToken = default);
    Task<EmployeeDto> DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Jobs, salaries and statuses over time, oldest first. Empty when nothing changed since they are recorded
    /// </summary>
    Task<List<EmploymentChangeDto>> GetHistoryAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<EmployeeHierarchyDto?> GetHierarchyAsync(int employeeId, CancellationToken cancellationToken = default);
    Task<List<ManagerLookupDto>> GetManagersAsync(string? searchTerm, int? excludeEmployeeId, int maxResults, CancellationToken cancellationToken = default);

    /// <param name="includePersonal">Also the figures about salaries, addresses and contracts</param>
    Task<EmployeeStatisticsDto> GetStatisticsAsync(bool includePersonal, CancellationToken cancellationToken = default);
}