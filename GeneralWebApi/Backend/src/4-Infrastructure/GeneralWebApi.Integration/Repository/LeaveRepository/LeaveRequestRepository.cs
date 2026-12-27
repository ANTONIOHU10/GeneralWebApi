using System.Linq.Expressions;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.LeaveRepository;

public class LeaveRequestRepository : BaseRepository<LeaveRequest>, ILeaveRequestRepository
{
    public LeaveRequestRepository(ApplicationDbContext context, ILogger<BaseRepository<LeaveRequest>> logger) : base(context, logger)
    {
    }

    public async Task<LeaveRequest?> GetWithEmployeeAsync(int id, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Include(r => r.Employee)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<List<LeaveRequest>> GetByEmployeeIdAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AsNoTracking()
            .Include(r => r.Employee)
            .Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.StartDate)
            .ThenByDescending(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<List<LeaveRequest>> GetPendingAsync(int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default) =>
        GetForManagerAsync(r => r.Status == LeaveStatuses.Pending, managerId, exceptEmployeeId, cancellationToken);

    public Task<List<LeaveRequest>> GetUpcomingAsync(int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return GetForManagerAsync(r => r.Status == LeaveStatuses.Approved && r.StartDate > today, managerId, exceptEmployeeId, cancellationToken);
    }

    public async Task<int> GetPendingAnnualDaysAsync(int employeeId, int year, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Where(r => r.EmployeeId == employeeId && r.Type == LeaveTypes.Annual &&
                r.Status == LeaveStatuses.Pending && r.StartDate.Year == year)
            .SumAsync(r => r.WorkingDays, cancellationToken);
    }

    private async Task<List<LeaveRequest>> GetForManagerAsync(
        Expression<Func<LeaveRequest, bool>> filter, int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken)
    {
        var query = GetActiveAndEnabledEntities()
            .AsNoTracking()
            .Include(r => r.Employee)
            .Where(filter)
            .Where(r => !r.Employee.IsDeleted);

        if (managerId.HasValue)
            query = query.Where(r => r.Employee.ManagerId == managerId);
        if (exceptEmployeeId.HasValue)
            query = query.Where(r => r.EmployeeId != exceptEmployeeId);

        return await query
            .OrderBy(r => r.StartDate)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasOverlapAsync(int employeeId, DateOnly start, DateOnly end, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(r => r.EmployeeId == employeeId &&
                (r.Status == LeaveStatuses.Pending || r.Status == LeaveStatuses.Approved) &&
                r.StartDate <= end && r.EndDate >= start, cancellationToken);
    }
}
