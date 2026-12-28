using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.DTOs.Leave;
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
    /// One page of the pending requests, by default oldest leave first
    /// </summary>
    /// <param name="managerId">Only those of the direct reports of this employee; null for all</param>
    /// <param name="exceptEmployeeId">Whose own requests are left out</param>
    Task<PagedResult<LeaveRequest>> GetPendingAsync(LeaveListDto list, int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Approved requests that have not started, with the same parameters
    /// </summary>
    Task<PagedResult<LeaveRequest>> GetUpcomingAsync(LeaveListDto list, int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// One page of the requests that match, read without loading entities
    /// </summary>
    /// <param name="managerId">Only those of the direct reports of this employee; null for all</param>
    Task<PagedResult<LeaveSearchRowDto>> SearchAsync(LeaveSearchDto search, int? managerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Working days of annual leave that wait for approval in a year
    /// </summary>
    Task<decimal> GetPendingAnnualDaysAsync(int employeeId, int year, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether a pending or approved request of the employee has a day in common with the period. The two halves of a day do not overlap
    /// </summary>
    Task<bool> HasOverlapAsync(int employeeId, DateOnly start, DateOnly end, string? dayPart = null, CancellationToken cancellationToken = default);
}
