using System.Security.Claims;

namespace GeneralWebApi.Identity.Services;

public enum LoginStatus { Failed, Success, TwoFactorRequired, WrongCode, Locked }

public record LoginResult(LoginStatus Status)
{
    public string Username { get; init; } = string.Empty;
    public bool RememberMe { get; init; }
    public string? AccessToken { get; init; }
    public string? RefreshToken { get; init; }
    public string? TwoFactorToken { get; init; }
}

public interface IUserService
{
    // With two-factor authentication the result has only a TwoFactorToken, for CompleteTwoFactorLoginAsync
    Task<LoginResult> LoginAsync(string username, string password, bool rememberMe = false);
    Task<LoginResult> CompleteTwoFactorLoginAsync(string twoFactorToken, string code);
    Task<(bool Success, string? AccessToken, string? RefreshToken)> RefreshTokenAsync(string refreshToken);
    Task<bool> LogoutAsync(string refreshToken);
    Task<ClaimsPrincipal?> GetUserClaimsAsync(string userName);
    Task<bool> ValidateUserAsync(string username, string password);
    Task<(bool Success, string ErrorMessage)> RegisterUserAsync(string username, string password, string email);
    string GeneratePasswordHash(string password);
    Task<UpdatePasswordResult> UpdatePasswordAsync(string username, string oldPassword, string newPassword, string? currentRefreshToken = null);
    Task<(bool Success, string Message)> ForgotPasswordAsync(string email, string? requestedFromIp = null, string? requestedFromUserAgent = null);
    Task<(bool Success, string? ErrorMessage)> ResetPasswordAsync(string token, string newPassword);
    Task<(bool IsValid, string? Email)> VerifyResetTokenAsync(string token);

}