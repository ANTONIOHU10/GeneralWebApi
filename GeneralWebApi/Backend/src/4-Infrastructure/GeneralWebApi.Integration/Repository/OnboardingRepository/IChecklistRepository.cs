using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.DTOs.Onboarding;

namespace GeneralWebApi.Integration.Repository.OnboardingRepository;

public interface IChecklistRepository
{
    /// <param name="managerId">Only checklists of the direct reports of this employee, null for all</param>
    Task<PagedResult<ChecklistDto>> SearchAsync(ChecklistSearchDto search, int? managerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// With its employee and the items that are not deleted, to be changed
    /// </summary>
    Task<Checklist?> FindAsync(int id, CancellationToken cancellationToken = default);

    Task<bool> HasOpenAsync(int employeeId, string kind, CancellationToken cancellationToken = default);
    Task AddAsync(Checklist checklist, CancellationToken cancellationToken = default);
    Task SaveAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Items due until this day of which nobody was told yet, with their checklist and employee
    /// </summary>
    Task<List<ChecklistItem>> GetReminderDueAsync(DateOnly until, CancellationToken cancellationToken = default);

    /// <returns>False if another server was faster</returns>
    Task<bool> MarkRemindedAsync(IReadOnlyCollection<int> itemIds, CancellationToken cancellationToken = default);
}
