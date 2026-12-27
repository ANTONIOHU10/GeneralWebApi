using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.LeaveRepository;

public class LeaveBalanceRepository : BaseRepository<LeaveBalance>, ILeaveBalanceRepository
{
    public LeaveBalanceRepository(ApplicationDbContext context, ILogger<BaseRepository<LeaveBalance>> logger) : base(context, logger)
    {
    }

    public async Task<LeaveBalance> GetOrCreateAsync(int employeeId, int year, int entitledDays, CancellationToken cancellationToken = default)
    {
        var balance = await GetActiveAndEnabledEntities()
            .FirstOrDefaultAsync(b => b.EmployeeId == employeeId && b.Year == year, cancellationToken);
        if (balance != null)
            return balance;

        return new LeaveBalance
        {
            EmployeeId = employeeId,
            Year = year,
            EntitledDays = entitledDays,
            UsedDays = await _context.LeaveRequests
                .Where(r => r.EmployeeId == employeeId && !r.IsDeleted && r.Type == LeaveTypes.Annual &&
                    r.Status == LeaveStatuses.Approved && r.StartDate.Year == year)
                .SumAsync(r => r.WorkingDays, cancellationToken)
        };
    }

    public void ChangeUsedDays(LeaveBalance balance, int days)
    {
        balance.UsedDays += days;
        if (balance.Id == 0)
        {
            SetAuditFieldsForCreation(balance);
            _dbSet.Add(balance);
        }
        else
        {
            SetAuditFieldsForUpdate(balance);
        }
    }
}
