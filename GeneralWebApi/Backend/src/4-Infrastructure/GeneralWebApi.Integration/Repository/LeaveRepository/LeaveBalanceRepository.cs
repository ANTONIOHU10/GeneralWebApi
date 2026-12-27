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

    public async Task<Dictionary<(int EmployeeId, int Year), LeaveBalance>> GetManyAsync(IReadOnlyCollection<int> employeeIds, IReadOnlyCollection<int> years, int entitledDays, CancellationToken cancellationToken = default)
    {
        var balances = await GetActiveAndEnabledEntities().AsNoTracking()
            .Where(b => employeeIds.Contains(b.EmployeeId) && years.Contains(b.Year))
            .ToDictionaryAsync(b => (b.EmployeeId, b.Year), cancellationToken);
        var approved = await _context.LeaveRequests
            .Where(r => employeeIds.Contains(r.EmployeeId) && years.Contains(r.StartDate.Year) && !r.IsDeleted &&
                r.Type == LeaveTypes.Annual && r.Status == LeaveStatuses.Approved)
            .GroupBy(r => new { r.EmployeeId, r.StartDate.Year })
            .Select(g => new { g.Key.EmployeeId, g.Key.Year, Days = g.Sum(r => r.WorkingDays) })
            .ToDictionaryAsync(g => (g.EmployeeId, g.Year), g => g.Days, cancellationToken);

        foreach (var key in employeeIds.Distinct().SelectMany(id => years.Distinct().Select(year => (EmployeeId: id, Year: year))))
        {
            balances.TryAdd(key, new LeaveBalance
            {
                EmployeeId = key.EmployeeId,
                Year = key.Year,
                EntitledDays = entitledDays,
                UsedDays = approved.GetValueOrDefault(key)
            });
        }
        return balances;
    }

    public void ChangeUsedDays(LeaveBalance balance, decimal days)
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
