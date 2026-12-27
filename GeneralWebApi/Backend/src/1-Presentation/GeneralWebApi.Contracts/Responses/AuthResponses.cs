namespace GeneralWebApi.Contracts.Responses;

using GeneralWebApi.Contracts.Common;

public class TokenInfo
{
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string TokenType { get; set; } = "Bearer";
    public long ExpiresIn { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime RefreshTokenExpiresAt { get; set; }
    public string[]? Scope { get; set; }
}

public class LoginResponseData
{
    public string? UserId { get; set; }
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string[]? Roles { get; set; }
    public Dictionary<string, object>? Profile { get; set; }

    // Null while the code of the second step is missing: then only TwoFactorToken is set
    public TokenInfo? Token { get; set; }
    public string? TwoFactorToken { get; set; }
}

public class RegisterResponseData
{
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool EmailConfirmed { get; set; }

    //optional, depends on whether to auto-login after registration
    public TokenInfo? Token { get; set; }
}



public class RefreshTokenResponseData
{
    public TokenInfo Token { get; set; } = new();
    public DateTime RefreshedAt { get; set; } = DateTime.UtcNow;
}

public class LogoutResponseData
{
    public string Message { get; set; } = "Logout successful";
}

public class UpdatePasswordResponseData
{
    public string Message { get; set; } = "Password updated successfully";
}

public class UserInfoResponseData
{
    public string? UserId { get; set; }
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string[]? Roles { get; set; }
}

public class ForgotPasswordResponseData
{
    public string Message { get; set; } = "If the email exists, a password reset link has been sent.";
}

public class ResetPasswordResponseData
{
    public string Message { get; set; } = "Password reset successfully";
}

public class VerifyResetTokenResponseData
{
    public bool IsValid { get; set; }
    public string? Email { get; set; }
}

//Factory methods for creating ApiResponse instances
public static class AuthResponse
{
    public static ApiResponse<LoginResponseData> LoginSuccess(LoginResponseData data)
        => ApiResponse<LoginResponseData>.SuccessResult(data, "Login successful");

    public static ApiResponse<RegisterResponseData> RegisterSuccess(RegisterResponseData data)
        => ApiResponse<RegisterResponseData>.SuccessResult(data, "Register successful");

    public static ApiResponse<RefreshTokenResponseData> RefreshTokenSuccess(RefreshTokenResponseData data)
        => ApiResponse<RefreshTokenResponseData>.SuccessResult(data, "Token refreshed successfully");

    public static ApiResponse<LogoutResponseData> LogoutSuccess()
        => ApiResponse<LogoutResponseData>.SuccessResult(new LogoutResponseData(), "Logout successful");

    public static ApiResponse<UpdatePasswordResponseData> UpdatePasswordSuccess()
        => ApiResponse<UpdatePasswordResponseData>.SuccessResult(new UpdatePasswordResponseData(), "Password updated successfully");

    public static ApiResponse<UserInfoResponseData> UserInfoSuccess(UserInfoResponseData data)
        => ApiResponse<UserInfoResponseData>.SuccessResult(data, "User information retrieved successfully");

    public static ApiResponse<LoginResponseData> LoginFailed(string error = "Username or password is incorrect")
        => ApiResponse<LoginResponseData>.Unauthorized(error);

    public static ApiResponse<RegisterResponseData> RegisterFailed(string error)
        => ApiResponse<RegisterResponseData>.ErrorResult(error, 400);

    public static ApiResponse<RefreshTokenResponseData> RefreshTokenFailed(string error = "Invalid refresh token")
        => ApiResponse<RefreshTokenResponseData>.Unauthorized(error);

    public static ApiResponse<UpdatePasswordResponseData> UpdatePasswordFailed(string error = "Invalid passwords inserted")
        => ApiResponse<UpdatePasswordResponseData>.ErrorResult(error, 400);

    public static ApiResponse<UserInfoResponseData> UserInfoFailed(string error = "User not found")
        => ApiResponse<UserInfoResponseData>.NotFound(error);
}