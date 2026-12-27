using System.Security.Cryptography;
using GeneralWebApi.Caching;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Users;
using GeneralWebApi.Identity.Services;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly IRedisCacheService _cacheService;
    private readonly ILogger<UserService> _logger;

    public UserService(
        IUserRepository userRepository,
        IEmployeeRepository employeeRepository,
        IRedisCacheService cacheService,
        ILogger<UserService> logger)
    {
        _userRepository = userRepository;
        _employeeRepository = employeeRepository;
        _cacheService = cacheService;
        _logger = logger;
    }

    public async Task<List<UserWithEmployeeDto>> GetUsersWithEmployeeAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting all users with employee information");

        var users = await _userRepository.GetUsersWithEmployeeAsync(cancellationToken);
        return users;
    }

    public async Task<UserWithEmployeeDto> GetUserWithEmployeeAsync(int userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting user {UserId} with employee information", userId);

        var user = await _userRepository.GetUserWithEmployeeAsync(userId, cancellationToken);
        if (user == null)
        {
            _logger.LogWarning("User with ID {UserId} not found", userId);
            throw new KeyNotFoundException($"User with ID {userId} not found");
        }

        return user;
    }

    public async Task<UserWithEmployeeDto> CreateAsync(CreateUserRequest createDto, bool callerIsAdmin, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating user with username: {Username}, email: {Email}", createDto.Username, createDto.Email);

        if (!callerIsAdmin && createDto.Role != nameof(Role.User))
        {
            _logger.LogWarning("Non-admin tried to create a user with role {Role}", createDto.Role);
            throw new UnauthorizedAccessException("Only administrators can assign roles other than User");
        }

        // Check if username already exists
        if (await _userRepository.ExistsByNameAsync(createDto.Username, cancellationToken))
        {
            _logger.LogWarning("Username {Username} already exists", createDto.Username);
            throw new InvalidOperationException($"Username '{createDto.Username}' is already taken");
        }

        // Check if email already exists
        if (await _userRepository.ExistsByEmailAsync(createDto.Email, cancellationToken))
        {
            _logger.LogWarning("Email {Email} already exists", createDto.Email);
            throw new InvalidOperationException($"Email '{createDto.Email}' is already registered");
        }

        // Generate password hash
        var passwordHash = GeneratePasswordHash(createDto.Password);

        // Create user entity
        var user = new User
        {
            Name = createDto.Username,
            Email = createDto.Email,
            PasswordHash = passwordHash,
            PhoneNumber = createDto.PhoneNumber,
            Role = createDto.Role,
            CreatedBy = "System"
        };

        // Create or link employee if employee information is provided
        if (!string.IsNullOrWhiteSpace(createDto.FirstName) || !string.IsNullOrWhiteSpace(createDto.LastName))
        {
            // Generate unique employee number
            var employeeNumber = await GenerateUniqueEmployeeNumberAsync(cancellationToken);

            var employee = new Employee
            {
                FirstName = createDto.FirstName ?? string.Empty,
                LastName = createDto.LastName ?? string.Empty,
                Email = createDto.Email,
                EmployeeNumber = employeeNumber,
                DepartmentId = createDto.DepartmentId,
                PositionId = createDto.PositionId,
                HireDate = DateTime.UtcNow,
                EmploymentStatus = "Active",
                EmploymentType = "FullTime",
                CreatedBy = "System"
            };

            var createdEmployee = await _employeeRepository.AddAsync(employee, cancellationToken);
            await _cacheService.RemoveAsync(CacheKeys.EmployeeCount);
            user.EmployeeId = createdEmployee.Id;
        }

        // Save user to database
        var createdUser = await _userRepository.RegisterUserAsync(user, cancellationToken);

        _logger.LogInformation("Successfully created user with ID: {UserId}", createdUser.Id);

        // Return user with employee information
        return await GetUserWithEmployeeAsync(createdUser.Id, cancellationToken);
    }

    public async Task<UserWithEmployeeDto> UpdateAsync(int userId, UpdateUserRequest updateDto, int? callerUserId, bool callerIsAdmin, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating user with ID: {UserId}", userId);

        // Get existing user
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            _logger.LogWarning("User with ID {UserId} not found", userId);
            throw new KeyNotFoundException($"User with ID {userId} not found");
        }

        if (!callerIsAdmin)
        {
            EnsureNonAdminCanUpdate(user, updateDto, callerUserId);
        }

        var linkChanged = updateDto.EmployeeId.HasValue && updateDto.EmployeeId.Value != (user.EmployeeId ?? 0);
        if (linkChanged)
        {
            await LinkEmployeeAsync(user, updateDto.EmployeeId!.Value, callerIsAdmin, cancellationToken);
        }

        var previousUsername = user.Name;
        var emailChanged = false;

        // Check if username is being changed and if new username already exists
        if (!string.IsNullOrWhiteSpace(updateDto.Username) && updateDto.Username != user.Name)
        {
            if (await _userRepository.ExistsByNameAsync(updateDto.Username, cancellationToken))
            {
                _logger.LogWarning("Username {Username} already exists", updateDto.Username);
                throw new InvalidOperationException($"Username '{updateDto.Username}' is already taken");
            }
            user.Name = updateDto.Username;
        }

        // Check if email is being changed and if new email already exists
        if (!string.IsNullOrWhiteSpace(updateDto.Email) && updateDto.Email != user.Email)
        {
            if (await _userRepository.ExistsByEmailAsync(updateDto.Email, cancellationToken))
            {
                _logger.LogWarning("Email {Email} already exists", updateDto.Email);
                throw new InvalidOperationException($"Email '{updateDto.Email}' is already registered");
            }
            user.Email = updateDto.Email;
            emailChanged = true;
        }

        // Update other fields if provided
        if (updateDto.PhoneNumber != null)
        {
            user.PhoneNumber = updateDto.PhoneNumber;
        }

        if (!string.IsNullOrWhiteSpace(updateDto.Role))
        {
            user.Role = updateDto.Role;
        }

        user.UpdatedBy = "System";
        user.UpdatedAt = DateTime.UtcNow;
        user.Version = user.Version + 1;

        // Update employee information if provided. With a new link it still describes the previous employee.
        if (linkChanged)
        {
            _logger.LogInformation("User {UserId} is now linked to employee {EmployeeId}", userId, user.EmployeeId);
        }
        else if (user.EmployeeId.HasValue)
        {
            var employee = await _employeeRepository.GetByIdAsync(user.EmployeeId.Value, cancellationToken);
            if (employee != null)
            {
                if (!string.IsNullOrWhiteSpace(updateDto.FirstName))
                {
                    employee.FirstName = updateDto.FirstName;
                }
                if (!string.IsNullOrWhiteSpace(updateDto.LastName))
                {
                    employee.LastName = updateDto.LastName;
                }
                if (updateDto.DepartmentId.HasValue)
                {
                    employee.DepartmentId = updateDto.DepartmentId;
                }
                if (updateDto.PositionId.HasValue)
                {
                    employee.PositionId = updateDto.PositionId;
                }
                if (emailChanged)
                {
                    employee.Email = user.Email;
                }

                employee.UpdatedBy = "System";
                employee.UpdatedAt = DateTime.UtcNow;
                employee.Version = employee.Version + 1;

                await _employeeRepository.UpdateAsync(employee, cancellationToken);
            }
        }
        else if (!string.IsNullOrWhiteSpace(updateDto.FirstName) || !string.IsNullOrWhiteSpace(updateDto.LastName))
        {
            // Create employee if it doesn't exist but employee info is provided
            var employeeNumber = await GenerateUniqueEmployeeNumberAsync(cancellationToken);
            var employee = new Employee
            {
                FirstName = updateDto.FirstName ?? string.Empty,
                LastName = updateDto.LastName ?? string.Empty,
                Email = user.Email,
                EmployeeNumber = employeeNumber,
                DepartmentId = updateDto.DepartmentId,
                PositionId = updateDto.PositionId,
                HireDate = DateTime.UtcNow,
                EmploymentStatus = "Active",
                EmploymentType = "FullTime",
                CreatedBy = "System"
            };

            var createdEmployee = await _employeeRepository.AddAsync(employee, cancellationToken);
            await _cacheService.RemoveAsync(CacheKeys.EmployeeCount);
            user.EmployeeId = createdEmployee.Id;
        }

        // Update user
        await _userRepository.UpdateAsync(user, cancellationToken);

        // Tokens are issued from the cached role and email: drop them so the change applies at the next refresh
        await _cacheService.RemoveAsync(CachedUserInfo.CacheKey(previousUsername));

        _logger.LogInformation("Successfully updated user with ID: {UserId}", userId);

        // Return updated user with employee information
        return await GetUserWithEmployeeAsync(userId, cancellationToken);
    }

    /// <summary>
    /// Links the account to an existing employee, or to none with 0. An employee has at most one account.
    /// The link decides whose leave the account requests and approves, so only admins change it.
    /// </summary>
    private async Task LinkEmployeeAsync(User user, int employeeId, bool callerIsAdmin, CancellationToken cancellationToken)
    {
        if (!callerIsAdmin)
        {
            _logger.LogWarning("Non-admin tried to change the employee of user {UserId}", user.Id);
            throw new UnauthorizedAccessException("Only administrators can link an account to an employee");
        }

        if (employeeId == 0)
        {
            user.EmployeeId = null;
            return;
        }

        var employee = await _employeeRepository.GetByIdAsync(employeeId, cancellationToken);
        var linkedUsers = await _userRepository.GetIdsByEmployeeAsync(employeeId, cancellationToken);
        if (linkedUsers.Any(id => id != user.Id))
        {
            throw new InvalidOperationException($"{employee.FirstName} {employee.LastName} is already linked to another account");
        }

        user.EmployeeId = employeeId;
    }

    /// <summary>
    /// Non-admins cannot change roles, nor edit other Admin/Manager accounts: changing such an
    /// account's email would allow taking it over through the password reset flow.
    /// </summary>
    private void EnsureNonAdminCanUpdate(User user, UpdateUserRequest updateDto, int? callerUserId)
    {
        var isPrivileged = user.Role is nameof(Role.Admin) or nameof(Role.Manager);
        if (isPrivileged && user.Id != callerUserId)
        {
            _logger.LogWarning("User {CallerId} tried to edit privileged user {UserId}", callerUserId, user.Id);
            throw new UnauthorizedAccessException("Only administrators can edit Admin or Manager accounts");
        }

        if (!string.IsNullOrWhiteSpace(updateDto.Role) && updateDto.Role != user.Role)
        {
            _logger.LogWarning("User {CallerId} tried to change the role of user {UserId}", callerUserId, user.Id);
            throw new UnauthorizedAccessException("Only administrators can change user roles");
        }
    }

    public async Task<bool> DeleteAsync(int userId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Deleting user with ID: {UserId}", userId);

        // Get existing user
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            _logger.LogWarning("User with ID {UserId} not found", userId);
            throw new KeyNotFoundException($"User with ID {userId} not found");
        }

        // The employee can have one account only: free them for another one
        user.EmployeeId = null;

        // Delete user (soft delete via base repository)
        await _userRepository.DeleteAsync(userId, cancellationToken);
        await _cacheService.RemoveAsync(CachedUserInfo.CacheKey(user.Name));

        _logger.LogInformation("Successfully deleted user with ID: {UserId}", userId);

        return true;
    }

    private string GeneratePasswordHash(string password)
    {
        // Generate a random salt to hash the password
        byte[] salt = RandomNumberGenerator.GetBytes(128 / 8);

        // Hash the password
        string hashed = Convert.ToBase64String(KeyDerivation.Pbkdf2(
            password: password,
            salt: salt,
            prf: KeyDerivationPrf.HMACSHA256,
            iterationCount: 100000,
            numBytesRequested: 256 / 8
        ));

        // Return the salt and the hashed password together
        return $"{Convert.ToBase64String(salt)}:{hashed}";
    }

    private string GenerateEmployeeNumber()
    {
        // Use fixed prefix "EMP" + first 8 characters of GUID (uppercase)
        return $"EMP{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
    }

    private async Task<string> GenerateUniqueEmployeeNumberAsync(CancellationToken cancellationToken)
    {
        string employeeNumber;
        bool exists;
        int attempts = 0;
        const int maxAttempts = 5;

        do
        {
            employeeNumber = GenerateEmployeeNumber();
            exists = await _employeeRepository.ExistsByEmployeeNumberAsync(employeeNumber, cancellationToken);
            attempts++;

            if (attempts >= maxAttempts)
            {
                throw new InvalidOperationException("Unable to generate unique employee number after maximum attempts");
            }
        } while (exists);

        return employeeNumber;
    }
}

