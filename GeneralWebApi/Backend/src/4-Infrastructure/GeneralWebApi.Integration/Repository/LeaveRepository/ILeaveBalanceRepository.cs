using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Integration.Repository.Base;

namespace GeneralWebApi.Integration.Repository.LeaveRepository;

public interface ILeaveBalanceRepository : IBaseRepository<LeaveBalance>
{
    /// <summary>
    /// The balance of a year. If there is none yet, a new one that is not saved, with the days already approved.
    /// </summary>
    /// <param name="entitledDays">Only for a new balance</param>
    Task<LeaveBalance> GetOrCreateAsync(int employeeId, int year, int entitledDays, CancellationToken cancellationToken = default);

    /// <summary>
    /// The same for many employees with two queries, only to read. The key is the employee and the year.
    /// </summary>
    Task<Dictionary<(int EmployeeId, int Year), LeaveBalance>> GetManyAsync(IReadOnlyCollection<int> employeeIds, IReadOnlyCollection<int> years, int entitledDays, CancellationToken cancellationToken = default);

    /// <summary>
    /// Change the used days without saving: the next save, the one of the request, writes both or neither
    /// </summary>
    void ChangeUsedDays(LeaveBalance balance, decimal days);
}
