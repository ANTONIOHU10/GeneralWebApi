using GeneralWebApi.Caching;
using GeneralWebApi.Caching.Extensions;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;

namespace GeneralWebApi.Application.Services;

public class WorkforceTrendService : IWorkforceTrendService
{
    // The figures read several tables; the page shows when they were calculated
    private static readonly TimeSpan Expiry = TimeSpan.FromMinutes(10);

    private readonly IWorkforceTrendRepository _repository;
    private readonly IRedisCacheService _cacheService;

    public WorkforceTrendService(IWorkforceTrendRepository repository, IRedisCacheService cacheService)
    {
        _repository = repository;
        _cacheService = cacheService;
    }

    public async Task<WorkforceTrendDto> GetAsync(WorkforceTrendFilter filter, bool includePersonal, CancellationToken cancellationToken = default)
    {
        filter = filter with { City = string.IsNullOrWhiteSpace(filter.City) ? null : filter.City.Trim() };
        var trend = await _cacheService.GetOrCreateAsync(
            CacheKeys.WorkforceTrend((int)filter.Split, filter.DepartmentId, filter.City),
            Expiry,
            () => _repository.GetAsync(filter, DateTime.UtcNow, cancellationToken));

        if (!includePersonal)
        {
            trend.SalaryCurrency = null;
            foreach (var group in trend.Groups)
            {
                group.LeaveDays = null;
                group.SalarySum = null;
                group.SalaryCount = null;
                group.EndingContracts = null;
                group.Benefits = null;
            }
        }
        return trend;
    }
}
