using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public class DepartmentRepository : BaseRepository<Department>, IDepartmentRepository
{
    public DepartmentRepository(ApplicationDbContext context, ILogger<BaseRepository<Department>> logger) : base(context, logger)
    {
    }

    public async Task<bool> ExistsByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .AnyAsync(d => d.Code == code, cancellationToken);
    }

    public override async Task<Department> GetByIdAsync(object id, CancellationToken cancellationToken = default)
    {
        var department = await GetActiveAndEnabledEntities()
            .Include(d => d.ParentDepartment)
            .FirstOrDefaultAsync(d => d.Id.Equals(id), cancellationToken);

        if (department == null)
        {
            _logger.LogWarning("Department with ID {DepartmentId} not found", id);
            throw new KeyNotFoundException($"Department with ID {id} not found");
        }

        return department;
    }

    public async Task<PagedResult<Department>> GetPagedAsync(int pageNumber, int pageSize, string? searchTerm = null, int? parentDepartmentId = null, int? level = null, string? name = null, string? code = null, string? description = null, string? sortBy = null, bool sortDescending = false, CancellationToken cancellationToken = default)
    {
        // Count without Include to avoid unnecessary JOIN and reduce query cost
        var countQuery = ApplySearchFilters(GetActiveAndEnabledEntities(), searchTerm, parentDepartmentId, level, name, code, description);
        var totalCount = await countQuery.CountAsync(cancellationToken);

        var dataQuery = GetActiveAndEnabledEntities()
            .Include(d => d.ParentDepartment)
            .AsQueryable();
        dataQuery = ApplySearchFilters(dataQuery, searchTerm, parentDepartmentId, level, name, code, description);
        dataQuery = ApplySorting(dataQuery, sortBy, sortDescending).ThenBy(d => d.Id);

        var departments = await dataQuery
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Department>(departments, totalCount, pageNumber, pageSize);
    }

    public async Task<List<Department>> GetHierarchyAsync(CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Include(d => d.ParentDepartment)
            .Include(d => d.SubDepartments)
            .Where(d => d.ParentDepartmentId == null)
            .OrderBy(d => d.Level)
            .ThenBy(d => d.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Department>> GetByParentIdAsync(int parentId, CancellationToken cancellationToken = default)
    {
        return await GetActiveAndEnabledEntities()
            .Where(d => d.ParentDepartmentId == parentId)
            .OrderBy(d => d.Name)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get all departments below a department, parents before their children
    /// </summary>
    public async Task<List<Department>> GetDescendantsAsync(int departmentId, CancellationToken cancellationToken = default)
    {
        var descendants = new List<Department>();
        var visited = new HashSet<int> { departmentId }; // Prevent circular references
        var parentIds = new List<int> { departmentId };

        while (parentIds.Count > 0)
        {
            var children = await GetActiveAndEnabledEntities()
                .Where(d => d.ParentDepartmentId.HasValue && parentIds.Contains(d.ParentDepartmentId.Value))
                .ToListAsync(cancellationToken);
            var newChildren = children.Where(d => visited.Add(d.Id)).ToList();
            descendants.AddRange(newChildren);
            parentIds = newChildren.Select(d => d.Id).ToList();
        }

        return descendants;
    }

    public async Task<Dictionary<int, int>> GetEmployeeCountsAsync(List<int> departmentIds, CancellationToken cancellationToken = default)
    {
        return await _context.Employees
            .Where(e => !e.IsDeleted && e.IsActive && e.DepartmentId.HasValue && departmentIds.Contains(e.DepartmentId.Value))
            .GroupBy(e => e.DepartmentId!.Value)
            .Select(g => new { DepartmentId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.DepartmentId, g => g.Count, cancellationToken);
    }

    #region Private Helper Methods

    private static IQueryable<Department> ApplySearchFilters(IQueryable<Department> query, string? searchTerm, int? parentDepartmentId, int? level, string? name = null, string? code = null, string? description = null)
    {
        // General search term (searches across multiple fields)
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(d => d.Name.Contains(searchTerm) ||
                                   d.Code.Contains(searchTerm) ||
                                   d.Description.Contains(searchTerm));
        }

        // Individual field filters (more specific than searchTerm)
        if (!string.IsNullOrWhiteSpace(name))
        {
            query = query.Where(d => d.Name.Contains(name));
        }

        if (!string.IsNullOrWhiteSpace(code))
        {
            query = query.Where(d => d.Code.Contains(code));
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            query = query.Where(d => d.Description.Contains(description));
        }

        if (parentDepartmentId.HasValue)
        {
            query = query.Where(d => d.ParentDepartmentId == parentDepartmentId.Value);
        }

        if (level.HasValue)
        {
            query = query.Where(d => d.Level == level.Value);
        }

        return query;
    }

    private static IOrderedQueryable<Department> ApplySorting(IQueryable<Department> query, string? sortBy, bool sortDescending)
    {
        return sortBy?.ToLower() switch
        {
            "name" => sortDescending ? query.OrderByDescending(d => d.Name) : query.OrderBy(d => d.Name),
            "code" => sortDescending ? query.OrderByDescending(d => d.Code) : query.OrderBy(d => d.Code),
            "level" => sortDescending ? query.OrderByDescending(d => d.Level) : query.OrderBy(d => d.Level),
            "createdat" => sortDescending ? query.OrderByDescending(d => d.CreatedAt) : query.OrderBy(d => d.CreatedAt),
            // Default: use primary key (Id), which is clustered and indexed
            _ => sortDescending ? query.OrderByDescending(d => d.Id) : query.OrderBy(d => d.Id)
        };
    }

    #endregion
}





