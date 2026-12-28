using System.Linq.Expressions;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.DTOs.Leave;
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

    public Task<PagedResult<LeaveRequest>> GetPendingAsync(LeaveListDto list, int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default) =>
        GetForManagerAsync(r => r.Status == LeaveStatuses.Pending, list, managerId, exceptEmployeeId, cancellationToken);

    public Task<PagedResult<LeaveRequest>> GetUpcomingAsync(LeaveListDto list, int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return GetForManagerAsync(r => r.Status == LeaveStatuses.Approved && r.StartDate > today, list, managerId, exceptEmployeeId, cancellationToken);
    }

    public async Task<PagedResult<LeaveSearchRowDto>> SearchAsync(LeaveSearchDto search, int? managerId, CancellationToken cancellationToken = default)
    {
        var query = GetActiveAndEnabledEntities();
        if (managerId.HasValue)
            query = query.Where(r => r.Employee.ManagerId == managerId);
        query = FilterByName(query, search.SearchTerm);
        if (!string.IsNullOrEmpty(search.Type))
            query = query.Where(r => r.Type == search.Type);
        if (!string.IsNullOrEmpty(search.Status))
            query = query.Where(r => r.Status == search.Status);
        if (search.From.HasValue)
            query = query.Where(r => r.EndDate >= search.From);
        if (search.To.HasValue)
            query = query.Where(r => r.StartDate <= search.To);

        var totalCount = await query.CountAsync(cancellationToken);

        // Select puts only these columns into the SQL: no Include and no change tracking are needed
        var rows = await ApplySorting(query, search.SortBy, search.SortDescending)
            .Skip((search.PageNumber - 1) * search.PageSize)
            .Take(search.PageSize)
            .Select(r => new LeaveSearchRowDto
            {
                Id = r.Id,
                EmployeeName = r.Employee.FirstName + " " + r.Employee.LastName,
                DepartmentName = r.Employee.Department!.Name,
                Type = r.Type,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                DayPart = r.DayPart,
                WorkingDays = r.WorkingDays,
                Status = r.Status
            })
            .ToListAsync(cancellationToken);
        return new PagedResult<LeaveSearchRowDto>(rows, totalCount, search.PageNumber, search.PageSize);
    }

    private static IQueryable<LeaveRequest> FilterByName(IQueryable<LeaveRequest> query, string? searchTerm)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
            return query;
        var name = searchTerm.Trim();
        return query.Where(r => (r.Employee.FirstName + " " + r.Employee.LastName).Contains(name));
    }

    /// <summary>
    /// The latest leave first by default. The ID makes the order of equal rows stable between pages.
    /// </summary>
    private static IQueryable<LeaveRequest> ApplySorting(IQueryable<LeaveRequest> query, string? sortBy, bool descending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "employeename" => Sort(r => r.Employee.FirstName + " " + r.Employee.LastName),
            "type" => Sort(r => r.Type),
            "startdate" => Sort(r => r.StartDate),
            "workingdays" => Sort(r => r.WorkingDays),
            "status" => Sort(r => r.Status),
            _ => query.OrderByDescending(r => r.StartDate).ThenByDescending(r => r.Id)
        };

        IQueryable<LeaveRequest> Sort<TKey>(Expression<Func<LeaveRequest, TKey>> key) =>
            (descending ? query.OrderByDescending(key) : query.OrderBy(key)).ThenByDescending(r => r.Id);
    }

    public async Task<decimal> GetPendingAnnualDaysAsync(int employeeId, int year, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Where(r => r.EmployeeId == employeeId && r.Type == LeaveTypes.Annual &&
                r.Status == LeaveStatuses.Pending && r.StartDate.Year == year)
            .SumAsync(r => r.WorkingDays, cancellationToken);
    }

    private async Task<PagedResult<LeaveRequest>> GetForManagerAsync(
        Expression<Func<LeaveRequest, bool>> filter, LeaveListDto list, int? managerId, int? exceptEmployeeId, CancellationToken cancellationToken)
    {
        var query = GetActiveAndEnabledEntities()
            .Where(filter)
            .Where(r => !r.Employee.IsDeleted);

        if (managerId.HasValue)
            query = query.Where(r => r.Employee.ManagerId == managerId);
        if (exceptEmployeeId.HasValue)
            query = query.Where(r => r.EmployeeId != exceptEmployeeId);

        query = FilterByName(query, list.SearchTerm);

        var totalCount = await query.CountAsync(cancellationToken);
        var sorted = string.IsNullOrEmpty(list.SortBy)
            ? query.OrderBy(r => r.StartDate).ThenBy(r => r.Id) // What starts first is the most urgent
            : ApplySorting(query, list.SortBy, list.SortDescending);
        var requests = await sorted
            .Skip((list.PageNumber - 1) * list.PageSize)
            .Take(list.PageSize)
            .Include(r => r.Employee)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return new PagedResult<LeaveRequest>(requests, totalCount, list.PageNumber, list.PageSize);
    }

    public async Task<bool> HasOverlapAsync(int employeeId, DateOnly start, DateOnly end, string? dayPart = null, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(r => r.EmployeeId == employeeId &&
                (r.Status == LeaveStatuses.Pending || r.Status == LeaveStatuses.Approved) &&
                r.StartDate <= end && r.EndDate >= start &&
                (dayPart == null || r.DayPart == null || r.DayPart == dayPart), cancellationToken);
    }
}
