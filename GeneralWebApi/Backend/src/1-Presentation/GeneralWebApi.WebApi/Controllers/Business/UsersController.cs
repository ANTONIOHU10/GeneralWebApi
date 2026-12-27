using GeneralWebApi.Application.Features.Users.Commands;
using GeneralWebApi.Application.Features.Users.Queries;
using GeneralWebApi.DTOs.Users;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.Controllers.Base;
using GeneralWebApi.Identity.Helpers;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.DTOs.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GeneralWebApi.Controllers.Business;

/// <summary>
/// Controller for managing user data
/// Requires appropriate authorization for different operations
/// </summary>
[Authorize] // Require authentication for all endpoints
public class UsersController : BaseController
{
    private readonly IMediator _mediator;
    private readonly ITwoFactorService _twoFactorService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<UsersController> _logger;

    public UsersController(
        IMediator mediator,
        ITwoFactorService twoFactorService,
        INotificationService notificationService,
        ILogger<UsersController> logger)
    {
        _mediator = mediator;
        _twoFactorService = twoFactorService;
        _notificationService = notificationService;
        _logger = logger;
    }

    /// <summary>
    /// Get list of users with employee information
    /// </summary>
    /// <returns>List of users with employee information</returns>
    [HttpGet("with-employee")]
    [Authorize(Policy = "AllRoles")] // All authenticated users can view users
    public async Task<ActionResult<ApiResponse<List<UserWithEmployeeDto>>>> GetUsersWithEmployee()
    {
        return await ValidateAndExecuteAsync(new object(), async (_) =>
        {
            var query = new GetUsersWithEmployeeQuery();
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<List<UserWithEmployeeDto>>.SuccessResult(result, "Users retrieved successfully"));
        });
    }

    /// <summary>
    /// Get user by ID with employee information
    /// </summary>
    /// <param name="id">User ID</param>
    /// <returns>User with employee information</returns>
    [HttpGet("{id}/with-employee")]
    [Authorize(Policy = "AllRoles")]
    public async Task<ActionResult<ApiResponse<UserWithEmployeeDto>>> GetUserWithEmployee(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var query = new GetUserWithEmployeeQuery { UserId = validatedId };
            var result = await _mediator.Send(query);
            return Ok(ApiResponse<UserWithEmployeeDto>.SuccessResult(result, "User retrieved successfully"));
        });
    }

    /// <summary>
    /// Create new user
    /// </summary>
    /// <param name="createRequest">User creation data</param>
    /// <returns>Created user with employee information</returns>
    [HttpPost]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can create users
    public async Task<ActionResult<ApiResponse<UserWithEmployeeDto>>> CreateUser([FromBody] CreateUserRequest createRequest)
    {
        return await ValidateAndExecuteAsync(createRequest, async (validatedRequest) =>
        {
            var command = new CreateUserCommand
            {
                CreateUserRequest = validatedRequest,
                CallerIsAdmin = AuthorizationHelper.IsAdmin(User)
            };

            try
            {
                var result = await _mediator.Send(command);
                return CreatedAtAction(nameof(GetUserWithEmployee), new { id = result.UserId },
                    ApiResponse<UserWithEmployeeDto>.SuccessResult(result, "User created successfully"));
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, ApiResponse<UserWithEmployeeDto>.Forbidden(ex.Message));
            }
        });
    }

    /// <summary>
    /// Update user
    /// </summary>
    /// <param name="id">User ID</param>
    /// <param name="updateRequest">User update data</param>
    /// <returns>Updated user with employee information</returns>
    [HttpPut("{id}")]
    [Authorize(Policy = "ManagerOrAdmin")] // Only managers and admins can update users
    public async Task<ActionResult<ApiResponse<UserWithEmployeeDto>>> UpdateUser(int id, [FromBody] UpdateUserRequest updateRequest)
    {
        return await ValidateAndExecuteAsync(updateRequest, async (validatedRequest) =>
        {
            var command = new UpdateUserCommand
            {
                UserId = id,
                UpdateUserRequest = validatedRequest,
                CallerUserId = int.TryParse(AuthorizationHelper.GetUserId(User), out var callerId) ? callerId : null,
                CallerIsAdmin = AuthorizationHelper.IsAdmin(User)
            };

            try
            {
                var result = await _mediator.Send(command);
                return Ok(ApiResponse<UserWithEmployeeDto>.SuccessResult(result, "User updated successfully"));
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(403, ApiResponse<UserWithEmployeeDto>.Forbidden(ex.Message));
            }
        });
    }

    /// <summary>
    /// Delete user
    /// </summary>
    /// <param name="id">User ID</param>
    /// <returns>Deletion result</returns>
    [HttpDelete("{id}")]
    [Authorize(Policy = "AdminOnly")] // Only admins can delete users
    public async Task<ActionResult<ApiResponse<bool>>> DeleteUser(int id)
    {
        return await ValidateAndExecuteAsync(id, async (validatedId) =>
        {
            var command = new DeleteUserCommand { UserId = validatedId };
            var result = await _mediator.Send(command);
            // Service throws KeyNotFoundException if not found, handled by global exception handler
            return Ok(ApiResponse<bool>.SuccessResult(result, "User deleted successfully"));
        });
    }

    /// <summary>
    /// Tells an admin when a user has turned on two-factor authentication. It is not part of the list,
    /// which every role can read: it would show which accounts are easier to attack.
    /// </summary>
    [HttpGet("{id:int}/two-factor")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<ApiResponse<TwoFactorStatus>>> GetTwoFactor(int id, CancellationToken cancellationToken)
    {
        return Ok(ApiResponse<TwoFactorStatus>.SuccessResult(
            await _twoFactorService.GetStatusAsync(id, cancellationToken), "Status retrieved successfully"));
    }

    /// <summary>
    /// Turn off two-factor authentication of a user who has lost the phone and the recovery codes
    /// </summary>
    [HttpPost("{id:int}/two-factor/reset")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<ActionResult<ApiResponse<bool>>> ResetTwoFactor(int id, CancellationToken cancellationToken)
    {
        if (AuthorizationHelper.GetUserId(User) == id.ToString())
        {
            // Otherwise a stolen session would be enough to turn it off
            throw new InvalidOperationException("Turn off your own two-factor authentication on the security page.");
        }

        if (!await _twoFactorService.ResetAsync(id, cancellationToken))
        {
            throw new KeyNotFoundException("This user has no two-factor authentication.");
        }

        try
        {
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = id.ToString(),
                Type = "system",
                Priority = "High",
                Title = "Two-Factor Authentication Reset",
                Message = "An administrator has turned off your two-factor authentication. Please set it up again.",
                Icon = "security",
                ActionUrl = "/security",
                ActionLabel = "Security"
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            // The reset is done, so it must not be reported as failed
            _logger.LogError(ex, "Failed to notify user {UserId} about the two-factor reset", id);
        }

        return Ok(ApiResponse<bool>.SuccessResult(true, "Two-factor authentication reset successfully"));
    }
}

