using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Onboarding;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// Onboarding and offboarding. The lists are created by EmployeeRepository, together with the employee
/// or the termination date
/// </summary>
public interface IChecklistService
{
    /// <summary>
    /// All for HR (admins and managers), those of the direct reports for others
    /// </summary>
    Task<PagedResult<ChecklistDto>> SearchAsync(int userId, bool isHr, ChecklistSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <summary>
    /// For an employee who has none, e.g. because they were hired before the lists existed
    /// </summary>
    Task<ChecklistChangedDto> StartAsync(StartChecklistDto dto, CancellationToken cancellationToken = default);
    Task<ChecklistChangedDto> AddItemAsync(int id, AddChecklistItemDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// HR does every item, the direct manager those of the manager
    /// </summary>
    Task<ChecklistChangedDto> SetDoneAsync(int id, int itemId, bool done, int userId, bool isHr, CancellationToken cancellationToken = default);
    Task<ChecklistChangedDto> DeleteItemAsync(int id, int itemId, CancellationToken cancellationToken = default);
    Task<ChecklistChangedDto> DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tell those responsible about items that are due, once
    /// </summary>
    Task RemindAsync(CancellationToken cancellationToken = default);
}
