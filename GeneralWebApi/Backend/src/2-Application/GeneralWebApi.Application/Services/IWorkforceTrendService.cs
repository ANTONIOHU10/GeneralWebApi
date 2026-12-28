using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Application.Services;

public interface IWorkforceTrendService
{
    /// <summary>
    /// Figures of the last 36 months, without leave, salaries and contracts if the user may not see them
    /// </summary>
    Task<WorkforceTrendDto> GetAsync(WorkforceTrendFilter filter, bool includePersonal, CancellationToken cancellationToken = default);
}
