using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public interface IWorkforceTrendRepository
{
    /// <summary>
    /// Headcount, hires, leavers, leave, salaries and ending contracts of the last 36 months
    /// </summary>
    Task<WorkforceTrendDto> GetAsync(WorkforceTrendFilter filter, DateTime now, CancellationToken cancellationToken = default);
}
