using AutoMapper;
using GeneralWebApi.Caching;
using GeneralWebApi.Caching.Extensions;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;
    public class EmployeeService : IEmployeeService
{
    // Counting all employees reads the whole table; imports outside of the application show up after this time
    private static readonly TimeSpan CountExpiry = TimeSpan.FromMinutes(1);

    // The statistics read the table several times; the page shows when they were calculated
    private static readonly TimeSpan StatisticsExpiry = TimeSpan.FromMinutes(10);

    private readonly IEmployeeRepository _employeeRepository;
    private readonly IMapper _mapper;
    private readonly ILogger<EmployeeService> _logger;
    private readonly IRedisCacheService _cacheService;

    public EmployeeService(IEmployeeRepository employeeRepository, ILogger<EmployeeService> logger, IMapper mapper, IRedisCacheService cacheService)
    {
        _employeeRepository = employeeRepository;
        _logger = logger;
        _mapper = mapper;
        _cacheService = cacheService;
    }
    public async Task<EmployeeDto> CreateAsync(CreateEmployeeDto createDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating employee with number: {EmployeeNumber}", createDto.EmployeeNumber);

        // If employee number is not provided, generate a unique one
        if (string.IsNullOrWhiteSpace(createDto.EmployeeNumber))
        {
            createDto.EmployeeNumber = await GenerateUniqueEmployeeNumberAsync(cancellationToken);
            _logger.LogInformation("Generated employee number: {EmployeeNumber}", createDto.EmployeeNumber);
        }

        // Check if employee number already exists (only when provided/generated)
        if (await _employeeRepository.ExistsByEmployeeNumberAsync(createDto.EmployeeNumber!, cancellationToken))
        {
            _logger.LogWarning("Employee with number {EmployeeNumber} already exists", createDto.EmployeeNumber);
            throw new InvalidOperationException($"Employee with number {createDto.EmployeeNumber} already exists");
        }

        // Check if email already exists
        if (!string.IsNullOrWhiteSpace(createDto.Email))
        {
            if (await _employeeRepository.ExistsByEmailAsync(createDto.Email, cancellationToken))
            {
                _logger.LogWarning("Employee with email {Email} already exists", createDto.Email);
                throw new InvalidOperationException($"Employee with email {createDto.Email} already exists");
            }
        }

        var employee = _mapper.Map<Employee>(createDto);
        var createdEmployee = await _employeeRepository.AddAsync(employee, cancellationToken);
        await _cacheService.RemoveAsync(CacheKeys.EmployeeCount);

        _logger.LogInformation("Successfully created employee with ID: {EmployeeId}", createdEmployee.Id);
        return _mapper.Map<EmployeeDto>(createdEmployee);
    }

    public async Task<EmployeeDto> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Deleting employee with ID: {EmployeeId}", id);

        var employee = await _employeeRepository.GetByIdAsync(id, cancellationToken);
        if (employee == null)
        {
            _logger.LogWarning("Employee with ID {EmployeeId} not found for deletion", id);
            throw new KeyNotFoundException($"Employee with ID {id} not found");
        }

        await _employeeRepository.DeleteAsync(id, cancellationToken);
        await _cacheService.RemoveAsync(CacheKeys.EmployeeCount);

        _logger.LogInformation("Successfully deleted employee with ID: {EmployeeId}", id);
        return _mapper.Map<EmployeeDto>(employee);
    }

    public async Task<EmployeeDto> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting employee with ID: {EmployeeId}", id);

        var employee = await _employeeRepository.GetByIdAsync(id, cancellationToken);
        if (employee == null)
        {
            _logger.LogWarning("Employee with ID {EmployeeId} not found", id);
            throw new KeyNotFoundException($"Employee with ID {id} not found");
        }

        return _mapper.Map<EmployeeDto>(employee);
    }

    public async Task<EmployeeStatisticsDto> GetStatisticsAsync(bool includePersonal, CancellationToken cancellationToken = default)
    {
        var statistics = await _cacheService.GetOrCreateAsync(
            CacheKeys.EmployeeStatistics,
            StatisticsExpiry,
            () => _employeeRepository.GetStatisticsAsync(DateTime.UtcNow, cancellationToken));

        if (!includePersonal)
        {
            statistics.Personal = null;
        }

        return statistics;
    }

    public async Task<PagedResult<EmployeeDto>> GetPagedAsync(EmployeeSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting paged employees with search term: {SearchTerm}", searchDto.SearchTerm);

        var isUnfiltered = IsUnfiltered(searchDto);
        var knownTotalCount = isUnfiltered ? await _cacheService.GetAsync<int?>(CacheKeys.EmployeeCount) : null;

        var employees = await _employeeRepository.GetPagedAsync(
            searchDto.PageNumber,
            searchDto.PageSize,
            searchDto.SearchTerm,
            searchDto.DepartmentId,
            searchDto.PositionId,
            searchDto.EmploymentStatus,
            searchDto.HireDateFrom,
            searchDto.HireDateTo,
            searchDto.FirstName,
            searchDto.LastName,
            searchDto.Email,
            searchDto.EmployeeNumber,
            searchDto.Phone,
            searchDto.IsManager,
            searchDto.SortBy,
            searchDto.SortDescending,
            knownTotalCount,
            cancellationToken);

        if (isUnfiltered && knownTotalCount == null)
        {
            await _cacheService.SetAsync(CacheKeys.EmployeeCount, employees.TotalCount, CountExpiry);
        }

        // manually map PagedResult - use EmployeeDto instead of EmployeeListDto for complete data
        var mappedItems = _mapper.Map<List<EmployeeDto>>(employees.Items);
        var result = new PagedResult<EmployeeDto>(mappedItems, employees.TotalCount, employees.PageNumber, employees.PageSize);

        _logger.LogInformation("Found {Count} employees", result.TotalCount);
        return result;
    }

    private static bool IsUnfiltered(EmployeeSearchDto searchDto) =>
        searchDto is { DepartmentId: null, PositionId: null, HireDateFrom: null, HireDateTo: null, IsManager: null }
        && string.IsNullOrWhiteSpace(searchDto.SearchTerm)
        && string.IsNullOrWhiteSpace(searchDto.EmploymentStatus)
        && string.IsNullOrWhiteSpace(searchDto.FirstName)
        && string.IsNullOrWhiteSpace(searchDto.LastName)
        && string.IsNullOrWhiteSpace(searchDto.Email)
        && string.IsNullOrWhiteSpace(searchDto.EmployeeNumber)
        && string.IsNullOrWhiteSpace(searchDto.Phone);

    public async Task<EmployeeDto> UpdateAsync(int id, UpdateEmployeeDto updateDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating employee with ID: {EmployeeId}", id);

        var existingEmployee = await _employeeRepository.GetByIdAsync(id, cancellationToken);
        if (existingEmployee == null)   
        {
            _logger.LogWarning("Employee with ID {EmployeeId} not found for update", id);
            throw new KeyNotFoundException($"Employee with ID {id} not found");
        }

        if (existingEmployee.AnonymizedAt != null)
            throw new InvalidOperationException("The data of this former employee was anonymized and cannot be changed");

        // Check if employee number is being changed and if new number already exists
        if (updateDto.EmployeeNumber != existingEmployee.EmployeeNumber)
        {
            if (await _employeeRepository.ExistsByEmployeeNumberAsync(updateDto.EmployeeNumber, cancellationToken))
            {
                _logger.LogWarning("Employee with number {EmployeeNumber} already exists", updateDto.EmployeeNumber);
                throw new InvalidOperationException($"Employee with number {updateDto.EmployeeNumber} already exists");
            }
        }

        // Check if email is being changed and if new email already exists
        if (!string.IsNullOrWhiteSpace(updateDto.Email) && updateDto.Email != existingEmployee.Email)
        {
            if (await _employeeRepository.ExistsByEmailAsync(updateDto.Email, cancellationToken))
            {
                _logger.LogWarning("Employee with email {Email} already exists", updateDto.Email);
                throw new InvalidOperationException($"Employee with email {updateDto.Email} already exists");
            }
        }

        _mapper.Map(updateDto, existingEmployee);
        
        // The mapping keeps the manual setting, but an employee with direct reports is always a manager
        if (!existingEmployee.IsManager && await _employeeRepository.HasDirectReportsAsync(id, cancellationToken))
        {
            existingEmployee.IsManager = true;
            _logger.LogInformation("Automatically set IsManager to true for employee {EmployeeId} because they have direct reports", id);
        }

        var updatedEmployee = await _employeeRepository.UpdateAsync(existingEmployee, updateDto.EffectiveDate, cancellationToken);

        _logger.LogInformation("Successfully updated employee with ID: {EmployeeId}", id);
        return _mapper.Map<EmployeeDto>(updatedEmployee);
    }

    /// <summary>
    /// Generate a unique employee number with prefix EMP plus random 8-char token.
    /// Ensure uniqueness by checking repository.
    /// </summary>
    private async Task<string> GenerateUniqueEmployeeNumberAsync(CancellationToken cancellationToken)
    {
        const string prefix = "EMP";
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var random = new Random();

        string GenerateToken()
        {
            return new string(Enumerable.Repeat(chars, 8).Select(s => s[random.Next(s.Length)]).ToArray());
        }

        string employeeNumber;
        int attempts = 0;
        do
        {
            employeeNumber = $"{prefix}{GenerateToken()}";
            attempts++;
            if (attempts > 10)
            {
                // Extremely unlikely - fallback to GUID based
                employeeNumber = $"{prefix}{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
            }
        }
        while (await _employeeRepository.ExistsByEmployeeNumberAsync(employeeNumber, cancellationToken));

        return employeeNumber;
    }

    public Task<List<EmploymentChangeDto>> GetHistoryAsync(int employeeId, CancellationToken cancellationToken = default) =>
        _employeeRepository.GetHistoryAsync(employeeId, cancellationToken);

    /// <summary>
    /// Get the people around an employee for the organization chart
    /// </summary>
    public async Task<EmployeeHierarchyDto?> GetHierarchyAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting hierarchy for employee with ID: {EmployeeId}", employeeId);

        var employee = await _employeeRepository.GetHierarchyAsync(employeeId, cancellationToken);
        if (employee == null)
        {
            _logger.LogWarning("Employee with ID {EmployeeId} not found", employeeId);
            return null;
        }

        return employee;
    }

    public async Task<List<ManagerLookupDto>> GetManagersAsync(string? searchTerm, int? excludeEmployeeId, int maxResults, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting managers with search term: {SearchTerm}", searchTerm);

        var employees = await _employeeRepository.GetManagersAsync(searchTerm, excludeEmployeeId, maxResults, cancellationToken);
        var managers = _mapper.Map<List<ManagerLookupDto>>(employees);

        _logger.LogInformation("Found {Count} managers", managers.Count);
        return managers;
    }
}
