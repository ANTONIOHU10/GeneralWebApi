namespace GeneralWebApi.Contracts.Requests;


public class LoginRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; } = false;
}

public class TwoFactorLoginRequest
{
    public string TwoFactorToken { get; set; } = string.Empty;

    // A code of the authenticator app or a recovery code
    public string Code { get; set; } = string.Empty;
}

public class TwoFactorSetupRequest
{
    public string Password { get; set; } = string.Empty;
}

public class TwoFactorCodeRequest
{
    public string Code { get; set; } = string.Empty;
}

public class TwoFactorEnableRequest : TwoFactorCodeRequest
{
    // The caller's own refresh token, so that only the other sessions are signed out
    public string? RefreshToken { get; set; }
}


public class RefreshTokenRequest
{
    public string RefreshToken { get; set; } = string.Empty;
}

public class RegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}


public class LogoutRequest
{
    public string RefreshToken { get; set; } = string.Empty;
}


public class UpdatePasswordRequest
{
    public string Username { get; set; } = string.Empty;
    public string OldPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;

    // Optional: the caller's own refresh token, so that only the other sessions are signed out
    public string? RefreshToken { get; set; }
}

public class ForgotPasswordRequest
{
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class VerifyResetTokenRequest
{
    public string Token { get; set; } = string.Empty;
}

