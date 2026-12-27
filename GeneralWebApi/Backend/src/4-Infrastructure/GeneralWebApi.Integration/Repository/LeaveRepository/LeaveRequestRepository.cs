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

    public async Task<List<LeaveRequest>> GetPendingAsync(int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default)
    {
        var query = GetActiveAndEnabledEntities()
            .AsNoTracking()
            .Include(r => r.Employee)
            .Where(r => r.Status == LeaveStatuses.Pending && !r.Employee.IsDeleted);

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
