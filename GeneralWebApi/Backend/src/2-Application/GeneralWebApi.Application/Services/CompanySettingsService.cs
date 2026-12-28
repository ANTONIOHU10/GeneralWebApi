using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Settings;
using GeneralWebApi.DTOs.Settings;
using GeneralWebApi.Integration.Repository.SettingsRepository;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Application.Services;

public class CompanySettingsService : ICompanySettingsService
{
    private const string HolidaysKey = "CompanyHolidays";
    private const int MaxHolidays = 40; // All of them must fit into the audit log
    private const int MaxNameLength = 60;

    // Readable names in the audit log. It is only shown as text
    private static readonly JsonSerializerOptions AuditJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Every setting that can be stored. The key stays the same for ever; a new one also needs a field on the settings page
    /// </summary>
    private static readonly Setting[] Settings =
    [
        // Four weeks are the minimum of the law
        Number("Leave.AnnualDays", s => s.AnnualLeaveDays, (s, v) => s.AnnualLeaveDays = v, 20, 60),
        // A mistake here would let data be deleted that is still needed
        Number("DataRetention.CleanUpAfterDays", s => s.CleanUpAfterDays, (s, v) => s.CleanUpAfterDays = v, 30, 3650),
        Number("DataRetention.AnonymizeAfterYears", s => s.AnonymizeAfterYears, (s, v) => s.AnonymizeAfterYears = v, 5, 50),
        // 0 until an admin knows it: it depends on the sector and the size of the company
        Number("Budget.ContributionPercent", s => s.ContributionPercent, (s, v) => s.ContributionPercent = v, 0, 60),
        new("Contracts.OwnReasonsUntil",
            s => s.OwnReasonsUntil.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            (s, text) =>
            {
                var valid = DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day);
                s.OwnReasonsUntil = day;
                return valid;
            },
            s => s.OwnReasonsUntil.Year is >= 2023 and <= 2100, "a day from 2023 to 2100"),
    ];

    private readonly ICompanySettingsRepository _repository;
    private readonly LeaveSettings _leave;
    private readonly DataRetentionSettings _retention;
    private readonly ILogger<CompanySettingsService> _logger;

    public CompanySettingsService(
        ICompanySettingsRepository repository,
        IOptions<LeaveSettings> leave,
        IOptions<DataRetentionSettings> retention,
        ILogger<CompanySettingsService> logger)
    {
        _repository = repository;
        _leave = leave.Value;
        _retention = retention.Value;
        _logger = logger;
    }

    public async Task<CompanySettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var values = await _repository.GetValuesAsync(cancellationToken);
        var settings = GetDefaults();
        foreach (var setting in Settings)
        {
            // Not the default instead: it could be a shorter time to keep data
            if (values.TryGetValue(setting.Key, out var value) && !setting.Write(settings, value))
                throw new InvalidOperationException($"The setting {setting.Key} has a value that cannot be read");
        }
        settings.CompanyHolidays = await _repository.GetHolidaysAsync(cancellationToken);
        return settings;
    }

    public async Task<CompanySettingsDto> GetForEditAsync(CancellationToken cancellationToken = default) =>
        MapToDto(await GetAsync(cancellationToken));

    public async Task<CompanySettingsDto> UpdateAsync(CompanySettingsDto dto, AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        var before = await GetAsync(cancellationToken);
        if (dto.Version != GetVersion(before))
            throw new InvalidOperationException("The settings were changed by someone else. Refresh the page");

        var after = new CompanySettings
        {
            AnnualLeaveDays = dto.AnnualLeaveDays,
            OwnReasonsUntil = dto.OwnReasonsUntil,
            CleanUpAfterDays = dto.CleanUpAfterDays,
            AnonymizeAfterYears = dto.AnonymizeAfterYears,
            ContributionPercent = dto.ContributionPercent,
            CompanyHolidays = (dto.CompanyHolidays ?? [])
                .Select(h => new CompanyHoliday { Day = h.Day?.Trim() ?? string.Empty, Name = h.Name?.Trim() ?? string.Empty })
                .OrderBy(h => h.Day, StringComparer.Ordinal)
                .ToList()
        };

        var defaults = GetDefaults();
        var changes = new Dictionary<string, string?>();
        var (oldValues, newValues) = (new Dictionary<string, string>(), new Dictionary<string, string>());
        foreach (var setting in Settings)
        {
            var (old, value) = (setting.Read(before), setting.Read(after));
            if (value == old)
                continue; // Also a value of the configuration outside of the limits can stay
            if (!setting.IsAllowed(after))
                throw new ArgumentException($"{setting.Key} must be {setting.Limits}");
            changes[setting.Key] = value == setting.Read(defaults) ? null : value;
            (oldValues[setting.Key], newValues[setting.Key]) = (old, value);
        }

        var holidays = Describe(after.CompanyHolidays);
        var holidaysChanged = holidays != Describe(before.CompanyHolidays);
        if (holidaysChanged)
        {
            CheckHolidays(after.CompanyHolidays);
            (oldValues[HolidaysKey], newValues[HolidaysKey]) = (Describe(before.CompanyHolidays), holidays);
        }
        if (newValues.Count == 0)
            return MapToDto(before);

        auditLog.Action = "Update";
        auditLog.EntityType = auditLog.EntityName = auditLog.EntityId = auditLog.Category = "CompanySettings";
        auditLog.OldValues = JsonSerializer.Serialize(oldValues, AuditJson);
        auditLog.NewValues = JsonSerializer.Serialize(newValues, AuditJson);
        await _repository.SaveAsync(changes, holidaysChanged ? after.CompanyHolidays : null, auditLog, cancellationToken);
        _logger.LogInformation("Company settings changed: {Settings}", string.Join(", ", newValues.Keys));
        return MapToDto(after);
    }

    private CompanySettings GetDefaults() => new()
    {
        AnnualLeaveDays = _leave.AnnualDays,
        OwnReasonsUntil = ContractTermRules.DefaultOwnReasonsUntil,
        CleanUpAfterDays = _retention.CleanUpAfterDays,
        AnonymizeAfterYears = _retention.AnonymizeAfterYears
    };

    private static void CheckHolidays(List<CompanyHoliday> holidays)
    {
        if (holidays.Count > MaxHolidays)
            throw new ArgumentException($"There can be at most {MaxHolidays} company holidays");
        if (holidays.Any(h => !h.IsValid || h.Name.Length > MaxNameLength))
            throw new ArgumentException($"A company holiday needs a name of at most {MaxNameLength} characters and a day like 12-07 or 2027-12-24");
        if (holidays.DistinctBy(h => h.Day).Count() < holidays.Count)
            throw new ArgumentException("A day can be a company holiday only once");
    }

    private static string Describe(IEnumerable<CompanyHoliday> holidays) =>
        string.Join("; ", holidays.OrderBy(h => h.Day, StringComparer.Ordinal).Select(h => $"{h.Day} {h.Name}"));

    private static string GetVersion(CompanySettings settings) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join("|", Settings.Select(s => s.Read(settings)).Append(Describe(settings.CompanyHolidays))))))[..16];

    private static CompanySettingsDto MapToDto(CompanySettings settings) => new()
    {
        AnnualLeaveDays = settings.AnnualLeaveDays,
        OwnReasonsUntil = settings.OwnReasonsUntil,
        CleanUpAfterDays = settings.CleanUpAfterDays,
        AnonymizeAfterYears = settings.AnonymizeAfterYears,
        ContributionPercent = settings.ContributionPercent,
        CompanyHolidays = settings.CompanyHolidays.Select(h => new CompanyHolidayDto { Day = h.Day, Name = h.Name }).ToList(),
        Version = GetVersion(settings)
    };

    private static Setting Number(string key, Func<CompanySettings, int> get, Action<CompanySettings, int> set, int min, int max) => new(
        key,
        s => get(s).ToString(CultureInfo.InvariantCulture),
        (s, text) =>
        {
            var valid = int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value);
            set(s, value);
            return valid;
        },
        s => get(s) >= min && get(s) <= max, $"from {min} to {max}");

    /// <param name="Write">False if the text is not a value</param>
    private sealed record Setting(
        string Key,
        Func<CompanySettings, string> Read,
        Func<CompanySettings, string, bool> Write,
        Func<CompanySettings, bool> IsAllowed,
        string Limits);
}
