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

    public async Task<PagedResult<Employee>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, int? departmentId = null, int? positionId = null, string? employmentStatus = null, DateTime? hireDateFrom = null, DateTime? hireDateTo = null, string? firstName = null, string? lastName = null, string? email = null, string? employeeNumber = null, string? phone = null, bool? isManager = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        // Count on base query without includes to avoid heavy JOINs and timeout (same filters, no cartesian explosion)
        var countQuery = GetActiveAndEnabledEntities();
        countQuery = ApplySearchFilters(countQuery, searchTerm, departmentId, positionId, employmentStatus, hireDateFrom, hireDateTo, firstName, lastName, email, employeeNumber, phone, isManager);
        var totalCount = await countQuery.CountAsync(cancellationToken);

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
    /// Get employee by ID with all hierarchy relations (Manager chain and Subordinates)
    /// </summary>
    public async Task<Employee?> GetByIdWithRelationsAsync(int id, CancellationToken cancellationToken = default)
    {
        var employee = await GetActiveAndEnabledEntities()
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.Manager)
                .ThenInclude(m => m!.Department)
            .Include(e => e.Manager)
                .ThenInclude(m => m!.Position)
            .Include(e => e.Manager)
                .ThenInclude(m => m!.Manager)
            .Include(e => e.Subordinates)
                .ThenInclude(s => s.Department)
            .Include(e => e.Subordinates)
                .ThenInclude(s => s.Position)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (employee != null)
        {
            // Recursively load manager chain
            await LoadManagerChainAsync(employee, cancellationToken);

            // Recursively load subordinates with visited tracking to prevent duplicates
            var visited = new HashSet<int>();
            await LoadSubordinatesAsync(employee, visited, cancellationToken);
        }

        return employee;
    }

    /// <summary>
    /// Recursively load manager chain
    /// </summary>
    private async Task LoadManagerChainAsync(Employee employee, CancellationToken cancellationToken)
    {
        if (employee.ManagerId == null || employee.Manager != null)
        {
            return; // Already loaded or no manager
        }

        var manager = await GetActiveAndEnabledEntities()
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.Manager)
            .FirstOrDefaultAsync(e => e.Id == employee.ManagerId, cancellationToken);

        if (manager != null)
        {
            employee.Manager = manager;
            // Recursively load manager's manager
            await LoadManagerChainAsync(manager, cancellationToken);
        }
    }

    /// <summary>
    /// Recursively load subordinates with visited tracking to prevent duplicates
    /// </summary>
    private async Task LoadSubordinatesAsync(Employee employee, HashSet<int> visited, CancellationToken cancellationToken)
    {
        // Prevent circular references and duplicate processing
        if (visited.Contains(employee.Id))
        {
            return;
        }

        visited.Add(employee.Id);

        // Get all direct subordinates (may already be loaded via Include, but we need to ensure all are loaded)
        var directSubordinateIds = employee.Subordinates.Select(s => s.Id).ToHashSet();
        var allSubordinates = await GetActiveAndEnabledEntities()
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Where(e => e.ManagerId == employee.Id && e.EmploymentStatus == "Active")
            .ToListAsync(cancellationToken);

        // Add subordinates that aren't already in the collection
        foreach (var subordinate in allSubordinates)
        {
            if (!directSubordinateIds.Contains(subordinate.Id))
            {
                employee.Subordinates.Add(subordinate);
            }

            // Recursively load subordinate's subordinates (only if not already visited)
            if (!visited.Contains(subordinate.Id))
            {
                await LoadSubordinatesAsync(subordinate, visited, cancellationToken);
            }
        }
    }

    #endregion
}