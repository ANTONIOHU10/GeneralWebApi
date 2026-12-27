using System.Text.RegularExpressions;
using GeneralWebApi.Domain.Entities.SelfService;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.DTOs.SelfService;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.SelfServiceRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public partial class ContactChangeService : IContactChangeService
{
    private const int MaxReasonLength = 500;
    private const string AlreadyProcessed = "This request was already processed. Please refresh the page";

    private readonly IContactChangeRepository _repository;
    private readonly IUserRepository _userRepository;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ContactChangeService> _logger;

    public ContactChangeService(
        IContactChangeRepository repository,
        IUserRepository userRepository,
        INotificationService notificationService,
        ILogger<ContactChangeService> logger)
    {
        _repository = repository;
        _userRepository = userRepository;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<MyContactChangesDto> GetMineAsync(int userId, CancellationToken cancellationToken = default)
    {
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
        var current = employeeId == null ? null : await _repository.GetCurrentAsync(employeeId.Value, cancellationToken);
        if (current == null)
            return new MyContactChangesDto();

        return new MyContactChangesDto
        {
            HasEmployee = true,
            Current = current,
            Requests = await _repository.GetByEmployeeAsync(employeeId!.Value, cancellationToken)
        };
    }

    public async Task<List<PendingContactChangeDto>> GetPendingAsync(int userId, CancellationToken cancellationToken = default) =>
        await _repository.GetPendingAsync(await GetEmployeeIdAsync(userId, cancellationToken), cancellationToken);

    public async Task<ContactChangeSavedDto> CreateAsync(int userId, ContactDetailsDto wanted, CancellationToken cancellationToken = default)
    {
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
        var current = (employeeId == null ? null : await _repository.GetCurrentAsync(employeeId.Value, cancellationToken))
            ?? throw new InvalidOperationException("Your account is not linked to an employee");

        var request = new ContactChangeRequest { EmployeeId = employeeId!.Value };

        var phone = Clean(wanted.PhoneNumber);
        if (phone != Clean(current.PhoneNumber))
        {
            if (!PhoneNumber().IsMatch(phone))
                throw new ArgumentException("Enter a valid phone number, for example +39 333 1234567");
            request.PhoneNumber = phone;
        }

        var (address, city, postalCode, country) = (Clean(wanted.Address), Clean(wanted.City), Clean(wanted.PostalCode), Clean(wanted.Country));
        if ((address, city, postalCode, country) != (Clean(current.Address), Clean(current.City), Clean(current.PostalCode), Clean(current.Country)))
        {
            Check(address, 200, "street");
            Check(city, 50, "city");
            Check(postalCode, 10, "postal code");
            Check(country, 50, "country");
            (request.Address, request.City, request.PostalCode, request.Country) = (address, city, postalCode, country);
        }

        if (request.PhoneNumber == null && request.Address == null)
            throw new ArgumentException("Nothing was changed");
        if (!await _repository.TryAddAsync(request, cancellationToken))
            throw new InvalidOperationException("You already have a request that waits for approval. Withdraw it first");
        _logger.LogInformation("Contact change request {RequestId} created for employee {EmployeeId}", request.Id, employeeId);

        await NotifyHrAsync(request, userId, cancellationToken);
        return Saved(request);
    }

    public async Task<ContactChangeSavedDto> WithdrawAsync(int id, int userId, CancellationToken cancellationToken = default)
    {
        var request = await FindAsync(id, cancellationToken);
        if (request.EmployeeId != await GetEmployeeIdAsync(userId, cancellationToken))
            throw new UnauthorizedAccessException("You can only withdraw your own requests");

        await CloseAsync(request, ContactChangeStatuses.Withdrawn, userId, cancellationToken);
        return Saved(request);
    }

    public async Task<ContactChangeSavedDto> ApproveAsync(int id, int userId, CancellationToken cancellationToken = default)
    {
        var request = await FindToDecideAsync(id, userId, cancellationToken);
        var employee = request.Employee;
        employee.PhoneNumber = request.PhoneNumber ?? employee.PhoneNumber;
        employee.Address = request.Address ?? employee.Address;
        employee.City = request.City ?? employee.City;
        employee.PostalCode = request.PostalCode ?? employee.PostalCode;
        employee.Country = request.Country ?? employee.Country;
        employee.UpdatedAt = DateTime.UtcNow;

        await CloseAsync(request, ContactChangeStatuses.Approved, userId, cancellationToken);
        await NotifyEmployeeAsync(request, cancellationToken);
        return Saved(request);
    }

    public async Task<ContactChangeSavedDto> RejectAsync(int id, int userId, string reason, CancellationToken cancellationToken = default)
    {
        var rejectionReason = Clean(reason);
        if (rejectionReason.Length is 0 or > MaxReasonLength)
            throw new ArgumentException($"A reason is required to reject a request and can have {MaxReasonLength} characters");

        var request = await FindToDecideAsync(id, userId, cancellationToken);
        request.RejectionReason = rejectionReason;
        await CloseAsync(request, ContactChangeStatuses.Rejected, userId, cancellationToken);
        await NotifyEmployeeAsync(request, cancellationToken);
        return Saved(request);
    }

    private async Task<int?> GetEmployeeIdAsync(int userId, CancellationToken cancellationToken) =>
        (await _userRepository.GetUserWithEmployeeAsync(userId, cancellationToken))?.EmployeeId;

    private async Task<ContactChangeRequest> FindAsync(int id, CancellationToken cancellationToken) =>
        await _repository.FindAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Request {id} not found");

    private async Task<ContactChangeRequest> FindToDecideAsync(int id, int userId, CancellationToken cancellationToken)
    {
        var request = await FindAsync(id, cancellationToken);
        if (request.EmployeeId == await GetEmployeeIdAsync(userId, cancellationToken))
            throw new UnauthorizedAccessException("You cannot decide on your own request");
        return request;
    }

    /// <summary>
    /// The new details of the employee are saved together with the request
    /// </summary>
    private async Task CloseAsync(ContactChangeRequest request, string status, int userId, CancellationToken cancellationToken)
    {
        if (request.Status != ContactChangeStatuses.Pending)
            throw new InvalidOperationException(AlreadyProcessed);

        request.Status = status;
        request.DecidedByUserId = userId;
        request.DecidedAt = DateTime.UtcNow;
        if (!await _repository.TrySaveAsync(request, cancellationToken))
            throw new InvalidOperationException(AlreadyProcessed);
        _logger.LogInformation("Contact change request {RequestId} is now {Status}", request.Id, status);
    }

    private async Task NotifyHrAsync(ContactChangeRequest request, int requestedBy, CancellationToken cancellationToken)
    {
        var name = (await _userRepository.GetUserWithEmployeeAsync(requestedBy, cancellationToken))?.EmployeeName;
        foreach (var user in await _userRepository.GetByRolesAsync([nameof(Role.Admin), nameof(Role.Manager)], cancellationToken))
        {
            if (user.Id != requestedBy && user.EmployeeId != request.EmployeeId)
                await NotifyAsync(request, user.Id, $"Contact Change: {name}", $"{name} asks for new contact details.", "contact_mail", "/contact-changes", cancellationToken);
        }
    }

    private async Task NotifyEmployeeAsync(ContactChangeRequest request, CancellationToken cancellationToken)
    {
        var approved = request.Status == ContactChangeStatuses.Approved;
        foreach (var userId in await _userRepository.GetIdsByEmployeeAsync(request.EmployeeId, cancellationToken))
        {
            await NotifyAsync(request, userId, approved ? "Contact Change Approved" : "Contact Change Rejected",
                approved ? "Your new contact details are saved." : "Your new contact details were not accepted.",
                approved ? "check_circle" : "cancel", "/my-details", cancellationToken);
        }
    }

    /// <summary>
    /// Without the address or number: others may read over the shoulder. The request is already saved, so a
    /// notification that fails must not report it as failed
    /// </summary>
    private async Task NotifyAsync(ContactChangeRequest request, int userId, string title, string message, string icon, string actionUrl, CancellationToken cancellationToken)
    {
        try
        {
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = userId.ToString(),
                Type = "employee",
                Title = title,
                Message = message,
                Icon = icon,
                ActionUrl = actionUrl,
                ActionLabel = "View Request",
                SourceType = nameof(ContactChangeRequest),
                SourceId = request.Id.ToString(),
                Metadata = request.RejectionReason == null ? null : new() { ["rejectionReason"] = request.RejectionReason }
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to notify user {UserId} about contact change request {RequestId}", userId, request.Id);
        }
    }

    private static ContactChangeSavedDto Saved(ContactChangeRequest request) => new(request.Id, request.EmployeeId, request.Status);

    private static string Clean(string? text) => text?.Trim() ?? string.Empty;

    private static void Check(string value, int maxLength, string name)
    {
        if (value.Length == 0 || value.Length > maxLength)
            throw new ArgumentException($"The {name} is required and can have {maxLength} characters");
    }

    [GeneratedRegex(@"^(?=.*\d.*\d.*\d.*\d.*\d)\+?[\d ()./-]{5,19}$")]
    private static partial Regex PhoneNumber();
}
