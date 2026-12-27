namespace GeneralWebApi.Identity.Services;

public enum TwoFactorOutcome { Accepted, WrongCode, Locked, NotEnabled }

public record TwoFactorStatus(DateTime? EnabledAt, int RecoveryCodesLeft);

/// <param name="Secret">Key to type into the app when the QR code cannot be scanned</param>
/// <param name="QrCode">Image as a data address</param>
public record TwoFactorSetup(string Secret, string QrCode);

public record TwoFactorLogin(int UserId, bool RememberMe);

/// <summary>
/// Second step of the login with the codes of an authenticator app, or one-time recovery codes
/// </summary>
public interface ITwoFactorService
{
    Task<TwoFactorStatus> GetStatusAsync(int userId, CancellationToken cancellationToken = default);
    Task<bool> IsEnabledAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>Starts the setup. The caller must have checked the password.</summary>
    Task<TwoFactorSetup> StartSetupAsync(int userId, string username, CancellationToken cancellationToken = default);

    /// <summary>Returns the recovery codes, or null when the code is wrong. Signs out the other sessions.</summary>
    Task<string[]?> EnableAsync(int userId, string code, string? currentRefreshToken, CancellationToken cancellationToken = default);

    Task<TwoFactorOutcome> VerifyAsync(int userId, string code, CancellationToken cancellationToken = default);
    Task<TwoFactorOutcome> DisableAsync(int userId, string code, CancellationToken cancellationToken = default);
    Task<(TwoFactorOutcome Outcome, string[] Codes)> RenewRecoveryCodesAsync(int userId, string code, CancellationToken cancellationToken = default);

    /// <summary>For an admin, when the user has lost the phone and the recovery codes. Signs the user out.</summary>
    Task<bool> ResetAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>Token that proves the correct password until the code is entered</summary>
    string CreateLoginToken(TwoFactorLogin login);
    TwoFactorLogin? ReadLoginToken(string token);
}
