using System.Linq.Expressions;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public class EmployeeRepository : BaseRepository<Employee>, IEmployeeRepository
{
    // Binary comparison: much cheaper than the default collation when a search has to scan the whole table
    private const string SearchCollation = "Latin1_General_100_BIN2";

    public EmployeeRepository(ApplicationDbContext context, ILogger<BaseRepository<Employee>> logger) : base(context, logger)
    {
    }

    public async Task<bool> ExistsByEmployeeNumberAsync(string employeeNumber, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(e => e.EmployeeNumber == employeeNumber, cancellationToken);
    }

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(e => e.Email == email, cancellationToken);
    }

    public async Task<bool> HasDirectReportsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(e => e.ManagerId == id && e.Id != id && e.EmploymentStatus == "Active", cancellationToken);
    }

    public override async Task<Employee> GetByIdAsync(object id, CancellationToken cancellationToken = default)
    {
        var employee = await GetActiveAndEnabledEntities()
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.Manager)
            .Include(e => e.Contracts)
            .FirstOrDefaultAsync(e => e.Id.Equals(id), cancellationToken);

        if (employee == null)
        {
            _logger.LogWarning("Employee with ID {EmployeeId} not found", id);
            throw new KeyNotFoundException($"Employee with ID {id} not found");
        }

        return employee;
    }

    public Task<bool> IsDirectManagerAsync(int managerId, int employeeId, CancellationToken cancellationToken = default) =>
        GetActiveAndEnabledEntities().AnyAsync(e => e.Id == employeeId && e.ManagerId == managerId, cancellationToken);

    public async Task<PagedResult<Employee>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, int? departmentId = null, int? positionId = null, string? employmentStatus = null, DateTime? hireDateFrom = null, DateTime? hireDateTo = null, string? firstName = null, string? lastName = null, string? email = null, string? employeeNumber = null, string? phone = null, bool? isManager = null, string? sortBy = null, bool sortDescending = false, int? knownTotalCount = null, CancellationToken cancellationToken = default)
    {
        // Count on base query without includes to avoid heavy JOINs and timeout (same filters, no cartesian explosion)
        var countQuery = GetActiveAndEnabledEntities();
        countQuery = ApplySearchFilters(countQuery, searchTerm, departmentId, positionId, employmentStatus, hireDateFrom, hireDateTo, firstName, lastName, email, employeeNumber, phone, isManager);
        var totalCount = knownTotalCount ?? await countQuery.CountAsync(cancellationToken);

        if (totalCount == 0)
        {
            return new PagedResult<Employee>([], totalCount, pageNumber, pageSize);
        }

        // Data query: keep list queries lightweight (avoid Include(Contracts) which can explode query cost)
        var query = GetActiveAndEnabledEntities()
            .AsNoTracking()
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.Manager)
            .AsSplitQuery();

        query = ApplySearchFilters(query, searchTerm, departmentId, positionId, employmentStatus, hireDateFrom, hireDateTo, firstName, lastName, email, employeeNumber, phone, isManager);
        query = ApplySorting(query, sortBy, sortDescending);

        var employees = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Employee>(employees, totalCount, pageNumber, pageSize);
    }

    public async Task<List<Employee>> GetManagersAsync(string? searchTerm, int? excludeEmployeeId, int maxResults, CancellationToken cancellationToken = default)
    {
        // Start from active & enabled employees only, no includes to keep query lightweight
        var query = GetActiveAndEnabledEntities()
            .AsNoTracking()
            .Where(e => e.IsManager && e.EmploymentStatus == "Active");

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(e =>
                e.FirstName.Contains(searchTerm) ||
                e.LastName.Contains(searchTerm) ||
                e.EmployeeNumber.Contains(searchTerm));
        }

        if (excludeEmployeeId.HasValue)
        {
            query = query.Where(e => e.Id != excludeEmployeeId.Value);
        }

        // Default ordering by indexed EmployeeNumber
        query = query.OrderBy(e => e.EmployeeNumber);

        return await query
            .Take(maxResults)
            .ToListAsync(cancellationToken);
    }


    #region Private Helper Methods

    private static IQueryable<Employee> ApplySearchFilters(IQueryable<Employee> query, string? searchTerm, int? departmentId, int? positionId, string? employmentStatus, DateTime? hireDateFrom, DateTime? hireDateTo, string? firstName = null, string? lastName = null, string? email = null, string? employeeNumber = null, string? phone = null, bool? isManager = null)
    {
        // General search term (searches across multiple fields)
        if (!string.IsNullOrEmpty(searchTerm))
        {
            // Both sides in upper case, so the binary comparison still ignores case
            var upperSearchTerm = searchTerm.ToUpperInvariant();
            query = query.Where(e => EF.Functions.Collate(e.FirstName.ToUpper(), SearchCollation).Contains(upperSearchTerm) ||
                                   EF.Functions.Collate(e.LastName.ToUpper(), SearchCollation).Contains(upperSearchTerm) ||
                                   EF.Functions.Collate(e.EmployeeNumber.ToUpper(), SearchCollation).Contains(upperSearchTerm) ||
                                   EF.Functions.Collate(e.Email.ToUpper(), SearchCollation).Contains(upperSearchTerm));
        }

        // Individual field filters (more specific than searchTerm)
        if (!string.IsNullOrEmpty(firstName))
        {
            query = query.Where(e => e.FirstName.Contains(firstName));
        }

        if (!string.IsNullOrEmpty(lastName))
        {
            query = query.Where(e => e.LastName.Contains(lastName));
        }

        if (!string.IsNullOrEmpty(email))
        {
            query = query.Where(e => e.Email.Contains(email));
        }

        if (!string.IsNullOrEmpty(employeeNumber))
        {
            query = query.Where(e => e.EmployeeNumber.Contains(employeeNumber));
        }

        if (!string.IsNullOrEmpty(phone))
        {
            query = query.Where(e => !string.IsNullOrEmpty(e.PhoneNumber) && e.PhoneNumber.Contains(phone));
        }

        if (isManager.HasValue)
        {
            query = query.Where(e => e.IsManager == isManager.Value);
        }

        if (departmentId.HasValue)
        {
            query = query.Where(e => e.DepartmentId == departmentId.Value);
        }

        if (positionId.HasValue)
        {
            query = query.Where(e => e.PositionId == positionId.Value);
        }

        if (!string.IsNullOrEmpty(employmentStatus))
        {
            query = query.Where(e => e.EmploymentStatus == employmentStatus);
        }

        if (hireDateFrom.HasValue)
        {
            query = query.Where(e => e.HireDate >= hireDateFrom.Value);
        }

        if (hireDateTo.HasValue)
        {
            query = query.Where(e => e.HireDate <= hireDateTo.Value);
        }

        return query;
    }

    private static IQueryable<Employee> ApplySorting(IQueryable<Employee> query, string? sortBy, bool sortDescending)
    {
        return sortBy?.ToLower() switch
        {
            "firstname" => sortDescending ? query.OrderByDescending(e => e.FirstName) : query.OrderBy(e => e.FirstName),
            "lastname" => sortDescending ? query.OrderByDescending(e => e.LastName) : query.OrderBy(e => e.LastName),
            "employeenumber" => sortDescending ? query.OrderByDescending(e => e.EmployeeNumber) : query.OrderBy(e => e.EmployeeNumber),
            "email" => sortDescending ? query.OrderByDescending(e => e.Email) : query.OrderBy(e => e.Email),
            "hiredate" => sortDescending ? query.OrderByDescending(e => e.HireDate) : query.OrderBy(e => e.HireDate),
            "employmentsstatus" => sortDescending ? query.OrderByDescending(e => e.EmploymentStatus) : query.OrderBy(e => e.EmploymentStatus),
            "department" => sortDescending ? query.OrderByDescending(e => e.Department!.Name) : query.OrderBy(e => e.Department!.Name),
            "position" => sortDescending ? query.OrderByDescending(e => e.Position!.Title) : query.OrderBy(e => e.Position!.Title),
            _ => query.OrderBy(e => e.EmployeeNumber) // default to sort by indexed employee number
        };
    }

    /// <summary>
    /// Get an employee with two levels of managers, the colleagues of the same manager and the direct reports
    /// </summary>
    public async Task<EmployeeHierarchyDto?> GetHierarchyAsync(int id, CancellationToken cancellationToken = default)
    {
        var employee = await SelectHierarchy(e => e.Id == id).FirstOrDefaultAsync(cancellationToken);
        if (employee == null)
        {
            return null;
        }

        employee.Subordinates = await SelectHierarchy(e => e.ManagerId == id && e.EmploymentStatus == "Active")
            .ToListAsync(cancellationToken);

        if (employee.ManagerId is not int managerId)
        {
            return employee;
        }

        var manager = await SelectHierarchy(e => e.Id == managerId).FirstOrDefaultAsync(cancellationToken);
        if (manager == null)
        {
            return employee;
        }

        // The employee is part of the team, even when not active
        manager.Subordinates = await SelectHierarchy(e => e.ManagerId == managerId && (e.EmploymentStatus == "Active" || e.Id == id))
            .ToListAsync(cancellationToken);
        if (manager.ManagerId is int upperManagerId)
        {
            manager.Manager = await SelectHierarchy(e => e.Id == upperManagerId).FirstOrDefaultAsync(cancellationToken);
        }

        employee.Manager = manager;
        employee.TopManagerId = await GetTopManagerIdAsync(id, manager, cancellationToken);
        return employee;
    }

    private IQueryable<EmployeeHierarchyDto> SelectHierarchy(Expression<Func<Employee, bool>> filter)
    {
        var employees = GetActiveAndEnabledEntities();

        return employees
            .Where(filter)
            .OrderBy(e => e.LastName)
            .ThenBy(e => e.FirstName)
            .ThenBy(e => e.Id)
            .Select(e => new EmployeeHierarchyDto
            {
                Id = e.Id,
                FirstName = e.FirstName,
                LastName = e.LastName,
                EmployeeNumber = e.EmployeeNumber,
                Email = e.Email,
                PositionTitle = e.Position!.Title,
                DepartmentName = e.Department!.Name,
                Avatar = e.Avatar,
                IsManager = e.IsManager,
                EmploymentStatus = e.EmploymentStatus,
                ManagerId = e.ManagerId,
                DirectReportCount = employees.Count(s => s.ManagerId == e.Id && s.EmploymentStatus == "Active")
            });
    }

    private async Task<int> GetTopManagerIdAsync(int employeeId, EmployeeHierarchyDto manager, CancellationToken cancellationToken)
    {
        var topId = manager.Id;
        var nextId = manager.ManagerId;
        var visited = new HashSet<int> { employeeId, topId }; // Prevent circular references

        while (nextId is int upperId && visited.Add(upperId))
        {
            var upper = await GetActiveAndEnabledEntities()
                .Where(e => e.Id == upperId)
                .Select(e => new { e.ManagerId })
                .FirstOrDefaultAsync(cancellationToken);
            if (upper == null)
            {
                break;
            }

            topId = upperId;
            nextId = upper.ManagerId;
        }

        return topId;
    }

    #endregion
}