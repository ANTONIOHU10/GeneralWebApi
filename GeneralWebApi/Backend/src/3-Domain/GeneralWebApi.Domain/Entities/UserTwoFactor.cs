namespace GeneralWebApi.Domain.Entities;

/// <summary>
/// Two-factor authentication of one user. Not part of <see cref="User"/>, so that a copy of the user,
/// like the one in the audit log, never contains it.
/// </summary>
public class UserTwoFactor
{
    public int UserId { get; set; }

    /// <summary>
    /// Encrypted key that the authenticator app shares
    /// </summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// Null until the user has confirmed the setup with a first code
    /// </summary>
    public DateTime? EnabledAt { get; set; }

    /// <summary>
    /// Time step of the last accepted code: each code works only once
    /// </summary>
    public long LastUsedStep { get; set; }

    public int FailedAttempts { get; set; }
    public DateTime? LockedUntil { get; set; }

    /// <summary>
    /// Hashes of the unused recovery codes, separated by a comma
    /// </summary>
    public string RecoveryCodes { get; set; } = string.Empty;

    public User User { get; set; } = null!;
}
