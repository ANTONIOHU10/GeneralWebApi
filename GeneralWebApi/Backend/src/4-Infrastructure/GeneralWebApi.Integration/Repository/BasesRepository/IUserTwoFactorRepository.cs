using GeneralWebApi.Domain.Entities;

namespace GeneralWebApi.Integration.Repository.BasesRepository;

/// <summary>
/// Every change is one conditional statement, so that parallel requests cannot use a code twice
/// or get more attempts than allowed. A result of false means that the condition was not met.
/// </summary>
public interface IUserTwoFactorRepository
{
    Task<UserTwoFactor?> FindAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>Stores the key of a setup that is not confirmed yet, and replaces an earlier one</summary>
    Task<bool> SaveSetupAsync(int userId, string secret, CancellationToken cancellationToken = default);

    Task<bool> EnableAsync(int userId, string secret, long step, string recoveryCodes, DateTime now, CancellationToken cancellationToken = default);

    /// <summary>Counts an attempt before its code is checked; false while the user is locked</summary>
    Task<bool> ReserveAttemptAsync(int userId, int maxAttempts, DateTime now, DateTime lockedUntil, CancellationToken cancellationToken = default);

    /// <summary>Accepts a code of the app and forgets the failed attempts</summary>
    Task<bool> UseStepAsync(int userId, long step, CancellationToken cancellationToken = default);

    /// <summary>Accepts a recovery code (by removing it) and forgets the failed attempts</summary>
    Task<bool> UseRecoveryCodeAsync(int userId, string codesBefore, string codesAfter, CancellationToken cancellationToken = default);

    Task ReplaceRecoveryCodesAsync(int userId, string recoveryCodes, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(int userId, CancellationToken cancellationToken = default);
}
