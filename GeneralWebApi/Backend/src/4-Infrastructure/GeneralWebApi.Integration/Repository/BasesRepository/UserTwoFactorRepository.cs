using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.BasesRepository;

public class UserTwoFactorRepository : IUserTwoFactorRepository
{
    private readonly ApplicationDbContext _context;

    public UserTwoFactorRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<UserTwoFactor> Enabled(int userId) =>
        _context.UserTwoFactors.Where(t => t.UserId == userId && t.EnabledAt != null);

    public Task<UserTwoFactor?> FindAsync(int userId, CancellationToken cancellationToken = default) =>
        _context.UserTwoFactors.AsNoTracking().FirstOrDefaultAsync(t => t.UserId == userId, cancellationToken);

    public async Task<bool> SaveSetupAsync(int userId, string secret, CancellationToken cancellationToken = default)
    {
        if (await _context.UserTwoFactors.Where(t => t.UserId == userId && t.EnabledAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Secret, secret), cancellationToken) == 1)
            return true;

        var added = new UserTwoFactor { UserId = userId, Secret = secret };
        _context.UserTwoFactors.Add(added);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Added or enabled by another request; anything else is a real error
            if (!await _context.UserTwoFactors.AnyAsync(t => t.UserId == userId, cancellationToken)) throw;
            return false;
        }
        finally
        {
            _context.Entry(added).State = EntityState.Detached;
        }
    }

    public async Task<bool> EnableAsync(int userId, string secret, long step, string recoveryCodes, DateTime now, CancellationToken cancellationToken = default) =>
        await _context.UserTwoFactors
            .Where(t => t.UserId == userId && t.EnabledAt == null && t.Secret == secret)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.EnabledAt, now)
                .SetProperty(t => t.LastUsedStep, step)
                .SetProperty(t => t.RecoveryCodes, recoveryCodes)
                .SetProperty(t => t.FailedAttempts, 0)
                .SetProperty(t => t.LockedUntil, (DateTime?)null), cancellationToken) == 1;

    public async Task<bool> ReserveAttemptAsync(int userId, int maxAttempts, DateTime now, DateTime lockedUntil, CancellationToken cancellationToken = default) =>
        // After a lock the count starts again
        await Enabled(userId)
            .Where(t => t.LockedUntil == null || t.LockedUntil <= now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.FailedAttempts, t => t.LockedUntil != null ? 1 : t.FailedAttempts + 1)
                .SetProperty(t => t.LockedUntil, t => t.LockedUntil == null && t.FailedAttempts + 1 >= maxAttempts
                    ? (DateTime?)lockedUntil
                    : null), cancellationToken) == 1;

    public async Task<bool> UseStepAsync(int userId, long step, CancellationToken cancellationToken = default) =>
        await Enabled(userId)
            .Where(t => t.LastUsedStep < step)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.LastUsedStep, step)
                .SetProperty(t => t.FailedAttempts, 0)
                .SetProperty(t => t.LockedUntil, (DateTime?)null), cancellationToken) == 1;

    public async Task<bool> UseRecoveryCodeAsync(int userId, string codesBefore, string codesAfter, CancellationToken cancellationToken = default) =>
        await Enabled(userId)
            .Where(t => t.RecoveryCodes == codesBefore)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RecoveryCodes, codesAfter)
                .SetProperty(t => t.FailedAttempts, 0)
                .SetProperty(t => t.LockedUntil, (DateTime?)null), cancellationToken) == 1;

    public Task ReplaceRecoveryCodesAsync(int userId, string recoveryCodes, CancellationToken cancellationToken = default) =>
        Enabled(userId).ExecuteUpdateAsync(s => s.SetProperty(t => t.RecoveryCodes, recoveryCodes), cancellationToken);

    public async Task<bool> DeleteAsync(int userId, CancellationToken cancellationToken = default) =>
        await _context.UserTwoFactors.Where(t => t.UserId == userId).ExecuteDeleteAsync(cancellationToken) == 1;
}
