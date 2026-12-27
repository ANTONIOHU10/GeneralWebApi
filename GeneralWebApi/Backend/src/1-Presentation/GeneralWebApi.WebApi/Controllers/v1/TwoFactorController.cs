using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Contracts.Constants;
using GeneralWebApi.Contracts.Requests;
using GeneralWebApi.Controllers.Base;
using GeneralWebApi.Identity.Helpers;
using GeneralWebApi.Identity.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GeneralWebApi.Controllers.v1;

/// <summary>
/// Two-factor authentication of the signed-in user. A wrong password or code is answered with 400,
/// because the frontend takes 401 for an expired session. The audit log stores no content of these requests.
/// </summary>
[Route("api/v1/auth/two-factor")]
[Authorize(Policy = "AllRoles")]
[EnableRateLimiting("Default")]
public class TwoFactorController(ITwoFactorService twoFactorService, IUserService userService) : BaseController
{
    private int UserId => int.Parse(AuthorizationHelper.GetUserId(User)!);

    [HttpGet]
    public async Task<ActionResult> GetStatus(CancellationToken cancellationToken) =>
        Ok(ApiResponse<TwoFactorStatus>.SuccessResult(await twoFactorService.GetStatusAsync(UserId, cancellationToken), "Status retrieved successfully"));

    [HttpPost("setup")]
    public async Task<ActionResult> StartSetup([FromBody] TwoFactorSetupRequest request, CancellationToken cancellationToken)
    {
        var username = User.Identity?.Name ?? string.Empty;
        if (!await userService.ValidateUserAsync(username, request.Password))
            return BadRequest(ApiResponse<TwoFactorSetup>.ErrorResult(
                ErrorTitles.Authentication.InvalidCredentials, 400, "The password is incorrect."));

        var setup = await twoFactorService.StartSetupAsync(UserId, username, cancellationToken);
        return Ok(ApiResponse<TwoFactorSetup>.SuccessResult(setup, "Setup started successfully"));
    }

    [HttpPost("enable")]
    public async Task<ActionResult> Enable([FromBody] TwoFactorEnableRequest request, CancellationToken cancellationToken)
    {
        var codes = await twoFactorService.EnableAsync(UserId, request.Code, request.RefreshToken, cancellationToken);
        return codes == null
            ? Failed(TwoFactorOutcome.WrongCode)
            : Ok(ApiResponse<string[]>.SuccessResult(codes, "Two-factor authentication enabled successfully"));
    }

    [HttpPost("disable")]
    public async Task<ActionResult> Disable([FromBody] TwoFactorCodeRequest request, CancellationToken cancellationToken)
    {
        var outcome = await twoFactorService.DisableAsync(UserId, request.Code, cancellationToken);
        return outcome == TwoFactorOutcome.Accepted
            ? Ok(ApiResponse<bool>.SuccessResult(true, "Two-factor authentication disabled successfully"))
            : Failed(outcome);
    }

    [HttpPost("recovery-codes")]
    public async Task<ActionResult> RenewRecoveryCodes([FromBody] TwoFactorCodeRequest request, CancellationToken cancellationToken)
    {
        var (outcome, codes) = await twoFactorService.RenewRecoveryCodesAsync(UserId, request.Code, cancellationToken);
        return outcome == TwoFactorOutcome.Accepted
            ? Ok(ApiResponse<string[]>.SuccessResult(codes, "Recovery codes created successfully"))
            : Failed(outcome);
    }

    private ObjectResult Failed(TwoFactorOutcome outcome) => TwoFactorErrors.ToResult(outcome);
}

/// <summary>
/// Answers to a code that was not accepted, the same at login and in the settings
/// </summary>
public static class TwoFactorErrors
{
    public static ObjectResult ToResult(TwoFactorOutcome outcome)
    {
        var (status, message) = outcome switch
        {
            TwoFactorOutcome.Locked => (429, "Too many wrong codes. Please wait 15 minutes."),
            TwoFactorOutcome.WrongCode => (400, "The code is incorrect or was already used."),
            _ => (400, "Two-factor authentication is not enabled.")
        };
        return new ObjectResult(ApiResponse<object>.ErrorResult(ErrorTitles.Authentication.InvalidCredentials, status, message)) { StatusCode = status };
    }
}
