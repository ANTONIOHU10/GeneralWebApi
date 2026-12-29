using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

/// <summary>Employees who work here or are about to start. Reads only the columns that are shown.</summary>
public interface IEmployeeDirectoryRepository
{
    /// <param name="name">Every word must be in the first or the last name, in any order</param>
    Task<PagedResult<EmployeeDirectoryRowDto>> FindAsync(string? name, int? departmentId, string? position, int maxResults, CancellationToken cancellationToken = default);

    /// <param name="information">One of <see cref="EmployeeInformation"/>, null for any</param>
    Task<EmployeeMissingDataDto> GetMissingDataAsync(string? information, int? departmentId, int maxResults, CancellationToken cancellationToken = default);
}
