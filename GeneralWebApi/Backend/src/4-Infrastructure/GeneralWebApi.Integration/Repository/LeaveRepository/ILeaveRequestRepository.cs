using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.LeaveRepository;

public interface ILeaveRequestRepository : IBaseRepository<LeaveRequest>
{
    /// <summary>
    /// The request with its employee, null if it does not exist or is deleted
    /// </summary>
    Task<LeaveRequest?> GetWithEmployeeAsync(int id, CancellationToken cancellationToken = default);

    Task<List<LeaveRequest>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pending requests, oldest leave first
    /// </summary>
    /// <param name="managerId">Only those of the direct reports of this employee; null for all</param>
    /// <param name="exceptEmployeeId">Whose own requests are left out</param>
    Task<List<LeaveRequest>> GetPendingAsync(int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Approved requests that have not started, with the same parameters
    /// </summary>
    Task<List<LeaveRequest>> GetUpcomingAsync(int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Working days of annual leave that wait for approval in a year
    /// </summary>
    Task<int> GetPendingAnnualDaysAsync(int employeeId, int year, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a pending or approved request of the employee has a day in common with the period
    /// </summary>
    Task<bool> HasOverlapAsync(int employeeId, DateOnly start, DateOnly end, CancellationToken cancellationToken = default);
}
