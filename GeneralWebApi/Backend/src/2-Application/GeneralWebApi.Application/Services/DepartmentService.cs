using AutoMapper;
using GeneralWebApi.Caching;
using GeneralWebApi.Caching.Extensions;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Department;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class DepartmentService : IDepartmentService
{
    // The first page that the selects of the frontend load
    private const int LookupPageSize = 100;
    private static readonly TimeSpan LookupExpiry = TimeSpan.FromMinutes(10);

    private readonly IDepartmentRepository _departmentRepository;
    private readonly IMapper _mapper;
    private readonly ILogger<DepartmentService> _logger;
    private readonly IRedisCacheService _cacheService;

    public DepartmentService(IDepartmentRepository departmentRepository, ILogger<DepartmentService> logger, IMapper mapper, IRedisCacheService cacheService)
    {
        _departmentRepository = departmentRepository;
        _logger = logger;
        _mapper = mapper;
        _cacheService = cacheService;
    }

    public async Task<DepartmentDto> CreateAsync(CreateDepartmentDto createDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating department with code: {DepartmentCode}", createDto.Code);

        // Check if department code already exists
        if (await _departmentRepository.ExistsByCodeAsync(createDto.Code, cancellationToken))
        {
            _logger.LogWarning("Department with code {DepartmentCode} already exists", createDto.Code);
            throw new InvalidOperationException($"Department with code {createDto.Code} already exists");
        }

        var department = _mapper.Map<Department>(createDto);
        SetPlaceInTree(department, await GetParentAsync(createDto.ParentDepartmentId, cancellationToken));
        var createdDepartment = await _departmentRepository.AddAsync(department, cancellationToken);
        await _cacheService.RemoveAsync(CacheKeys.DepartmentLookup);

        _logger.LogInformation("Successfully created department with ID: {DepartmentId}", createdDepartment.Id);
        return _mapper.Map<DepartmentDto>(createdDepartment);
    }

    public async Task<DepartmentDto> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Deleting department with ID: {DepartmentId}", id);

        var department = await _departmentRepository.GetByIdAsync(id, cancellationToken);
        if (department == null)
        {
            _logger.LogWarning("Department with ID {DepartmentId} not found", id);
            throw new KeyNotFoundException($"Department with ID {id} not found");
        }

        await _departmentRepository.DeleteAsync(id, cancellationToken);
        await _cacheService.RemoveAsync(CacheKeys.DepartmentLookup);
        await _cacheService.RemoveAsync(CacheKeys.PositionLookup);

        _logger.LogInformation("Successfully deleted department with ID: {DepartmentId}", id);
        return _mapper.Map<DepartmentDto>(department);
    }

    public async Task<DepartmentDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting department by ID: {DepartmentId}", id);

        var department = await _departmentRepository.GetByIdAsync(id, cancellationToken);
        if (department == null)
        {
            _logger.LogWarning("Department with ID {DepartmentId} not found", id);
            throw new KeyNotFoundException($"Department with ID {id} not found");
        }

        return _mapper.Map<DepartmentDto>(department);
    }

    public async Task<PagedResult<DepartmentListDto>> GetPagedAsync(DepartmentSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting paged departments with search term: {SearchTerm}", searchDto.SearchTerm);

        return IsLookup(searchDto)
            ? await _cacheService.GetOrCreateAsync(CacheKeys.DepartmentLookup, LookupExpiry, () => LoadPageAsync(searchDto, cancellationToken))
            : await LoadPageAsync(searchDto, cancellationToken);
    }

    private static bool IsLookup(DepartmentSearchDto searchDto) =>
        searchDto is { PageNumber: 1, PageSize: LookupPageSize, SortDescending: false, ParentDepartmentId: null, Level: null }
        && string.Equals(searchDto.SortBy, nameof(Department.Name), StringComparison.OrdinalIgnoreCase)
        && string.IsNullOrWhiteSpace(searchDto.SearchTerm)
        && string.IsNullOrWhiteSpace(searchDto.Name)
        && string.IsNullOrWhiteSpace(searchDto.Code)
        && string.IsNullOrWhiteSpace(searchDto.Description);

    private async Task<PagedResult<DepartmentListDto>> LoadPageAsync(DepartmentSearchDto searchDto, CancellationToken cancellationToken)
    {
        var result = await _departmentRepository.GetPagedAsync(
            searchDto.PageNumber,
            searchDto.PageSize,
            searchDto.SearchTerm,
            searchDto.ParentDepartmentId,
            searchDto.Level,
            searchDto.Name,
            searchDto.Code,
            searchDto.Description,
            searchDto.SortBy,
            searchDto.SortDescending,
            cancellationToken);

        var departmentListDtos = _mapper.Map<List<DepartmentListDto>>(result.Items);

        return new PagedResult<DepartmentListDto>(departmentListDtos, result.TotalCount, result.PageNumber, result.PageSize);
    }

    public async Task<DepartmentDto> UpdateAsync(int id, UpdateDepartmentDto updateDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating department with ID: {DepartmentId}", id);

        var department = await _departmentRepository.GetByIdAsync(id, cancellationToken);
        if (department == null)
        {
            _logger.LogWarning("Department with ID {DepartmentId} not found", id);
            throw new KeyNotFoundException($"Department with ID {id} not found");
        }

        // Check if code is being changed and if new code already exists
        if (department.Code != updateDto.Code && await _departmentRepository.ExistsByCodeAsync(updateDto.Code, cancellationToken))
        {
            _logger.LogWarning("Department with code {DepartmentCode} already exists", updateDto.Code);
            throw new InvalidOperationException($"Department with code {updateDto.Code} already exists");
        }

        var parent = updateDto.ParentDepartmentId == department.ParentDepartmentId
            ? department.ParentDepartment
            : await GetParentAsync(updateDto.ParentDepartmentId, cancellationToken);
        var descendants = await _departmentRepository.GetDescendantsAsync(id, cancellationToken);
        if (parent != null && (parent.Id == id || descendants.Any(d => d.Id == parent.Id)))
        {
            _logger.LogWarning("Department {DepartmentId} cannot be moved below department {ParentId}", id, parent.Id);
            throw new InvalidOperationException($"Department {department.Name} cannot be moved below itself");
        }

        _mapper.Map(updateDto, department);
        department.ParentDepartment = parent;
        SetPlaceInTree(department, parent);

        // The departments below move along
        var changedDepartments = new List<Department> { department };
        var departmentsById = descendants.Append(department).ToDictionary(d => d.Id);
        foreach (var descendant in descendants)
        {
            if (SetPlaceInTree(descendant, departmentsById[descendant.ParentDepartmentId!.Value]))
            {
                changedDepartments.Add(descendant);
            }
        }
        await _departmentRepository.UpdateRangeAsync(changedDepartments, cancellationToken);
        await _cacheService.RemoveAsync(CacheKeys.DepartmentLookup);
        await _cacheService.RemoveAsync(CacheKeys.PositionLookup);

        _logger.LogInformation("Successfully updated department with ID: {DepartmentId}", id);
        return _mapper.Map<DepartmentDto>(department);
    }

    public async Task<List<DepartmentDto>> GetHierarchyAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting department hierarchy");

        var departments = await _departmentRepository.GetHierarchyAsync(cancellationToken);
        return _mapper.Map<List<DepartmentDto>>(departments);
    }

    public async Task<List<DepartmentDto>> GetByParentIdAsync(int parentId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting departments by parent ID: {ParentId}", parentId);

        var departments = await _departmentRepository.GetByParentIdAsync(parentId, cancellationToken);
        var employeeCounts = await _departmentRepository.GetEmployeeCountsAsync(
            departments.Select(d => d.Id).ToList(), cancellationToken);

        var departmentDtos = _mapper.Map<List<DepartmentDto>>(departments);
        foreach (var departmentDto in departmentDtos)
        {
            departmentDto.EmployeeCount = employeeCounts.GetValueOrDefault(departmentDto.Id);
        }
        return departmentDtos;
    }

    private async Task<Department?> GetParentAsync(int? parentId, CancellationToken cancellationToken)
    {
        return parentId.HasValue
            ? await _departmentRepository.GetByIdAsync(parentId.Value, cancellationToken)
            : null;
    }

    /// <summary>
    /// Set level and path from the parent, such as 2 and /TECH/RD. Returns whether they changed.
    /// </summary>
    private static bool SetPlaceInTree(Department department, Department? parent)
    {
        var level = (parent?.Level ?? 0) + 1;
        var path = $"{parent?.Path}/{department.Code}";
        if (department.Level == level && department.Path == path)
        {
            return false;
        }

        department.Level = level;
        department.Path = path;
        return true;
    }
}





