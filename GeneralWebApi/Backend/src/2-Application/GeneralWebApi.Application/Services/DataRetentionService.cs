using System.Globalization;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.FileOperation.Services;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class DataRetentionService : IDataRetentionService
{
    private readonly IDataRetentionRepository _repository;
    private readonly LocalFileStorageService _storage;
    private readonly IRedisCacheService _cacheService;
    private readonly ICompanySettingsService _settingsService;
    private readonly ILogger<DataRetentionService> _logger;

    public DataRetentionService(
        IDataRetentionRepository repository,
        LocalFileStorageService storage,
        IRedisCacheService cacheService,
        ICompanySettingsService settingsService,
        ILogger<DataRetentionService> logger)
    {
        _repository = repository;
        _storage = storage;
        _cacheService = cacheService;
        _settingsService = settingsService;
        _logger = logger;
    }

    // Also when someone sets fewer years than days, anonymizing is the later step
    private async Task<(DateTime CleanUpBefore, DateTime AnonymizeBefore)> GetLimitsAsync(CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetAsync(cancellationToken);
        return (DateTime.Today.AddDays(-settings.CleanUpAfterDays), DateTime.Today.AddYears(-settings.AnonymizeAfterYears));
    }

    public async Task<PagedResult<DataRetentionRowDto>> GetDueAsync(DataRetentionSearchDto search, CancellationToken cancellationToken = default)
    {
        var (cleanUpBefore, anonymizeBefore) = await GetLimitsAsync(cancellationToken);
        return await _repository.GetDueAsync(cleanUpBefore, anonymizeBefore, search, cancellationToken);
    }

    public async Task<CleanUpResultDto> CleanUpAsync(int employeeId, string step, AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        var (cleanUpBefore, anonymizeBefore) = await GetLimitsAsync(cancellationToken);
        var due = await _repository.GetDueAsync(cleanUpBefore, anonymizeBefore, employeeId, cancellationToken)
            ?? throw new InvalidOperationException("There is no data of this employee to delete now");
        if (due.HoldReason != null)
            throw new InvalidOperationException("The data of this employee is on hold");
        if (due.Step != step)
            throw new InvalidOperationException("Another step is due for this employee by now. Refresh the page");

        var accounts = await _repository.GetAccountsAsync(employeeId, cancellationToken);
        if (accounts.Any(a => a.Id.ToString(CultureInfo.InvariantCulture) == auditLog.UserId))
            throw new InvalidOperationException("You cannot delete your own data: another admin has to do it");

        auditLog.Action = step == DataRetentionSteps.Anonymize ? "AnonymizePersonalData" : "CleanUpPersonalData";
        auditLog.EntityType = auditLog.EntityName = "Employees";
        auditLog.EntityId = employeeId.ToString(CultureInfo.InvariantCulture);
        auditLog.Category = "System";

        // Not cancelled any more when the browser closes: the files must follow
        var files = await _repository.CleanUpAsync(employeeId, step, cleanUpBefore, anonymizeBefore, auditLog, CancellationToken.None)
            ?? throw new InvalidOperationException("The data of this employee was changed by someone else. Refresh the page");

        // After the commit: a file cannot come back if the transaction fails
        var filesLeft = 0;
        foreach (var file in files.Where(_storage.FileExists))
        {
            if (await _storage.DeleteFileAsync(file, CancellationToken.None))
                continue;
            filesLeft++;
            _logger.LogError("The file {FilePath} of former employee {EmployeeId} must be deleted by hand", file, employeeId);
        }
        foreach (var account in accounts)
            await _cacheService.RemoveAsync(CachedUserInfo.CacheKey(account.Name));

        _logger.LogInformation("{Action} done for employee {EmployeeId}", auditLog.Action, employeeId);
        return new CleanUpResultDto { FilesLeft = filesLeft };
    }

    public async Task SetHoldAsync(int employeeId, string? reason, CancellationToken cancellationToken = default)
    {
        if (!await _repository.SetHoldAsync(employeeId, string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(), cancellationToken))
            throw new KeyNotFoundException($"Employee with ID {employeeId} not found");
    }
}
