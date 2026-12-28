using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Settings;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.SettingsRepository;

public class CompanySettingsRepository : ICompanySettingsRepository
{
    private readonly ApplicationDbContext _context;

    public CompanySettingsRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<Dictionary<string, string>> GetValuesAsync(CancellationToken cancellationToken = default) =>
        _context.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

    public Task<List<CompanyHoliday>> GetHolidaysAsync(CancellationToken cancellationToken = default) =>
        _context.CompanyHolidays.AsNoTracking().OrderBy(h => h.Day).ToListAsync(cancellationToken);

    public async Task SaveAsync(IReadOnlyDictionary<string, string?> values, IReadOnlyCollection<CompanyHoliday>? holidays, AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var keys = values.Keys.ToList();
        var stored = await _context.SystemSettings.Where(s => keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, cancellationToken);
        foreach (var (key, value) in values)
        {
            var setting = stored.GetValueOrDefault(key);
            if (value == null)
            {
                if (setting != null)
                    _context.Remove(setting);
                continue;
            }
            if (setting == null)
                _context.Add(setting = new SystemSetting { Key = key });
            (setting.Value, setting.UpdatedAt, setting.UpdatedBy) = (value, now, auditLog.UserId);
        }

        if (holidays != null)
        {
            _context.RemoveRange(await _context.CompanyHolidays.ToListAsync(cancellationToken));
            _context.AddRange(holidays);
        }

        auditLog.CreatedAt = now;
        auditLog.CreatedBy = auditLog.UserId;
        _context.Add(auditLog);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
