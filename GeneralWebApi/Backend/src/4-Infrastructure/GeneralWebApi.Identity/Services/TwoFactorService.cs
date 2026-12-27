using System.Security.Cryptography;
using System.Text.Json;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Identity.Helpers;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Logging.Services;
using Microsoft.Extensions.Configuration;
using QRCoder;

namespace GeneralWebApi.Identity.Services;

public class TwoFactorService : ITwoFactorService
{
    private const int MaxAttempts = 5;
    private const int RecoveryCodeCount = 10;
    private const int RecoveryCodeLength = 12;
    private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan LoginTime = TimeSpan.FromMinutes(5);

    private readonly IUserTwoFactorRepository _repository;
    private readonly IRefreshTokenRepository _refreshTokens;
    private readonly TwoFactorProtector _protector;
    private readonly IConfiguration _configuration;
    private readonly ILoggingService _logger;
    private readonly TimeProvider _clock;

    public TwoFactorService(
        IUserTwoFactorRepository repository,
        IRefreshTokenRepository refreshTokens,
        TwoFactorProtector protector,
        IConfiguration configuration,
        ILoggingService logger,
        TimeProvider? clock = null)
    {
        _repository = repository;
        _refreshTokens = refreshTokens;
        _protector = protector;
        _configuration = configuration;
        _logger = logger;
        _clock = clock ?? TimeProvider.System;
    }

    public async Task<TwoFactorStatus> GetStatusAsync(int userId, CancellationToken cancellationToken = default)
    {
        var row = await _repository.FindAsync(userId, cancellationToken);
        return row?.EnabledAt == null ? new(null, 0) : new(row.EnabledAt, SplitCodes(row).Length);
    }

    public async Task<bool> IsEnabledAsync(int userId, CancellationToken cancellationToken = default) =>
        (await _repository.FindAsync(userId, cancellationToken))?.EnabledAt != null;

    public async Task<TwoFactorSetup> StartSetupAsync(int userId, string username, CancellationToken cancellationToken = default)
    {
        var secret = RandomNumberGenerator.GetBytes(20);
        if (await IsEnabledAsync(userId, cancellationToken)
            || !await _repository.SaveSetupAsync(userId, _protector.Encrypt(secret, SecretPurpose(userId)), cancellationToken))
            throw new InvalidOperationException("Two-factor authentication is already on, or was changed at the same time. Please refresh the page.");

        var text = Totp.ToBase32(secret);
        var issuer = Uri.EscapeDataString(_configuration["AppName"] ?? "Accordo");
        var address = $"otpauth://totp/{issuer}:{Uri.EscapeDataString(username)}?secret={text}&issuer={issuer}";
        // Drawn here: the key must never reach a service that makes QR codes
        using var qrCode = QRCodeGenerator.GenerateQrCode(address, QRCodeGenerator.ECCLevel.M);
        using var image = new PngByteQRCode(qrCode);
        return new(text, $"data:image/png;base64,{Convert.ToBase64String(image.GetGraphic(8))}");
    }

    public async Task<string[]?> EnableAsync(int userId, string code, string? currentRefreshToken, CancellationToken cancellationToken = default)
    {
        var row = await _repository.FindAsync(userId, cancellationToken);
        if (row == null || row.EnabledAt != null)
            throw new InvalidOperationException("The setup was not started or is already finished. Please refresh the page.");

        // No limit of attempts: this user has just received the key
        if (FindStep(row, Normalize(code)) is not { } step) return null;

        var codes = NewRecoveryCodes();
        if (!await _repository.EnableAsync(userId, row.Secret, step, HashCodes(userId, codes), _clock.GetUtcNow().UtcDateTime, cancellationToken))
            throw new InvalidOperationException("The setup was changed at the same time. Please refresh the page.");

        // The other sessions were opened without a code
        await _refreshTokens.RevokeUserTokensAsync(userId, currentRefreshToken);
        _logger.LogInformation("Two-factor authentication enabled for user {UserId}", userId);
        return codes;
    }

    public async Task<TwoFactorOutcome> VerifyAsync(int userId, string code, CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        // Counted before the check, so that parallel requests do not get extra attempts
        if (!await _repository.ReserveAttemptAsync(userId, MaxAttempts, now, now + LockTime, cancellationToken))
            return await IsEnabledAsync(userId, cancellationToken) ? TwoFactorOutcome.Locked : TwoFactorOutcome.NotEnabled;

        var row = await _repository.FindAsync(userId, cancellationToken);
        if (row?.EnabledAt == null) return TwoFactorOutcome.NotEnabled;

        var text = Normalize(code);
        if (await TryUseAsync(row, text, cancellationToken)) return TwoFactorOutcome.Accepted;

        _logger.LogWarning("Wrong two-factor code for user {UserId}", userId);
        return row.LockedUntil != null ? TwoFactorOutcome.Locked : TwoFactorOutcome.WrongCode;
    }

    public async Task<TwoFactorOutcome> DisableAsync(int userId, string code, CancellationToken cancellationToken = default)
    {
        var outcome = await VerifyAsync(userId, code, cancellationToken);
        if (outcome == TwoFactorOutcome.Accepted)
        {
            await _repository.DeleteAsync(userId, cancellationToken);
            _logger.LogInformation("Two-factor authentication disabled for user {UserId}", userId);
        }
        return outcome;
    }

    public async Task<(TwoFactorOutcome Outcome, string[] Codes)> RenewRecoveryCodesAsync(int userId, string code, CancellationToken cancellationToken = default)
    {
        var outcome = await VerifyAsync(userId, code, cancellationToken);
        if (outcome != TwoFactorOutcome.Accepted) return (outcome, []);

        var codes = NewRecoveryCodes();
        await _repository.ReplaceRecoveryCodesAsync(userId, HashCodes(userId, codes), cancellationToken);
        return (outcome, codes);
    }

    public async Task<bool> ResetAsync(int userId, CancellationToken cancellationToken = default)
    {
        if (!await _repository.DeleteAsync(userId, cancellationToken)) return false;
        await _refreshTokens.RevokeUserTokensAsync(userId);
        _logger.LogWarning("Two-factor authentication of user {UserId} reset by an admin", userId);
        return true;
    }

    private record LoginToken(int UserId, bool RememberMe, DateTimeOffset ExpiresAt);

    public string CreateLoginToken(TwoFactorLogin login) =>
        _protector.Encrypt(
            JsonSerializer.SerializeToUtf8Bytes(new LoginToken(login.UserId, login.RememberMe, _clock.GetUtcNow() + LoginTime)),
            "login");

    public TwoFactorLogin? ReadLoginToken(string token)
    {
        var data = _protector.Decrypt(token, "login");
        if (data == null) return null;
        var login = JsonSerializer.Deserialize<LoginToken>(data)!;
        return login.ExpiresAt > _clock.GetUtcNow() ? new(login.UserId, login.RememberMe) : null;
    }

    private async Task<bool> TryUseAsync(UserTwoFactor row, string code, CancellationToken cancellationToken)
    {
        if (code.Length != RecoveryCodeLength)
            return FindStep(row, code) is { } step && await _repository.UseStepAsync(row.UserId, step, cancellationToken);

        var hash = HashCode(row.UserId, code);
        var codes = SplitCodes(row);
        return codes.Contains(hash) && await _repository.UseRecoveryCodeAsync(
            row.UserId, row.RecoveryCodes, string.Join(',', codes.Where(c => c != hash)), cancellationToken);
    }

    private long? FindStep(UserTwoFactor row, string code)
    {
        var secret = _protector.Decrypt(row.Secret, SecretPurpose(row.UserId));
        if (secret == null)
        {
            _logger.LogError("The two-factor key of user {UserId} cannot be decrypted. Was TWO_FACTOR_SECRET or JWT_SECRET changed?", row.UserId);
            return null;
        }
        return Totp.FindStep(secret, code, _clock.GetUtcNow());
    }

    /// <summary>Apps and people write the codes with spaces and dashes</summary>
    private static string Normalize(string code) =>
        string.Concat(code.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();

    private static string[] NewRecoveryCodes() =>
        [.. Enumerable.Range(0, RecoveryCodeCount).Select(_ =>
            // Without letters and digits that look alike
            string.Join('-', RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", RecoveryCodeLength).Chunk(4).Select(c => new string(c))))];

    private string HashCodes(int userId, IEnumerable<string> codes) =>
        string.Join(',', codes.Select(c => HashCode(userId, Normalize(c))));

    private string HashCode(int userId, string code) => _protector.Hash($"{userId}:{code}");
    private static string[] SplitCodes(UserTwoFactor row) => row.RecoveryCodes.Split(',', StringSplitOptions.RemoveEmptyEntries);
    private static string SecretPurpose(int userId) => $"secret:{userId}";
}
