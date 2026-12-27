using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Leave;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class LeaveService : ILeaveService
{
    private const int MaxReasonLength = 500;

    private readonly ILeaveRequestRepository _leaveRepository;
    private readonly IUserRepository _userRepository;
    private readonly INotificationService _notificationService;
    private readonly ILogger<LeaveService> _logger;

    public LeaveService(
        ILeaveRequestRepository leaveRepository,
        IUserRepository userRepository,
        INotificationService notificationService,
        ILogger<LeaveService> logger)
    {
        _leaveRepository = leaveRepository;
        _userRepository = userRepository;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<MyLeaveDto> GetMineAsync(int userId, CancellationToken cancellationToken = default)
    {
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
        if (employeeId == null)
            return new MyLeaveDto();

        var requests = await _leaveRepository.GetByEmployeeIdAsync(employeeId.Value, cancellationToken);
        return new MyLeaveDto { HasEmployee = true, Requests = requests.Select(MapToDto).ToList() };
    }

    public async Task<List<LeaveRequestDto>> GetPendingAsync(int userId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
        if (!isAdmin && employeeId == null)
            return [];

        var requests = await _leaveRepository.GetPendingAsync(isAdmin ? null : employeeId, employeeId, cancellationToken);
        return requests.Select(MapToDto).ToList();
    }

    public async Task<LeaveRequestDto> CreateAsync(int userId, CreateLeaveRequestDto createDto, CancellationToken cancellationToken = default)
    {
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken)
            ?? throw new InvalidOperationException("Your account is not linked to an employee");

        var (start, end) = (createDto.StartDate, createDto.EndDate);
        var reason = Clean(createDto.Reason);

        if (!LeaveTypes.All.Contains(createDto.Type))
            throw new ArgumentException($"Leave type must be one of: {string.Join(", ", LeaveTypes.All)}");
        if (start == default || end == default)
            throw new ArgumentException("Start and end date are required");
        if (end < start)
            throw new ArgumentException("The end date cannot be before the start date");
        if (start.Year != end.Year)
            throw new ArgumentException("A request must stay within one year: create one for each year");
        CheckLength(reason);

        var workingDays = LeaveRequest.CountWorkingDays(start, end);
        if (workingDays == 0)
            throw new ArgumentException("The period has no working day");
        if (await _leaveRepository.HasOverlapAsync(employeeId, start, end, cancellationToken))
            throw new InvalidOperationException("You already have leave requested in this period");

        var saved = await _leaveRepository.AddAsync(new LeaveRequest
        {
            EmployeeId = employeeId,
            Type = createDto.Type,
            StartDate = start,
            EndDate = end,
            WorkingDays = workingDays,
            Reason = reason
        }, cancellationToken);
        _logger.LogInformation("Leave request {LeaveRequestId} created for employee {EmployeeId}", saved.Id, employeeId);

        var request = await GetRequestAsync(saved.Id, cancellationToken);
        await NotifyApproversAsync(request, userId, cancellationToken);
        return MapToDto(request);
    }

    public async Task<LeaveRequestDto> WithdrawAsync(int id, int userId, CancellationToken cancellationToken = default)
    {
        var request = await GetRequestAsync(id, cancellationToken);
        if (request.EmployeeId != await GetEmployeeIdAsync(userId, cancellationToken))
            throw new UnauthorizedAccessException("You can only withdraw your own requests");

        await CloseAsync(request, LeaveStatuses.Withdrawn, cancellationToken);
        return MapToDto(request);
    }

    public async Task<LeaveRequestDto> ApproveAsync(int id, int userId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var request = await GetRequestToDecideAsync(id, userId, isAdmin, cancellationToken);
        await CloseAsync(request, LeaveStatuses.Approved, cancellationToken);
        await NotifyEmployeeAsync(request, cancellationToken);
        return MapToDto(request);
    }

    public async Task<LeaveRequestDto> RejectAsync(int id, int userId, bool isAdmin, string reason, CancellationToken cancellationToken = default)
    {
        var rejectionReason = Clean(reason) ?? throw new ArgumentException("A reason is required to reject a request");
        CheckLength(rejectionReason);

        var request = await GetRequestToDecideAsync(id, userId, isAdmin, cancellationToken);
        request.RejectionReason = rejectionReason;
        await CloseAsync(request, LeaveStatuses.Rejected, cancellationToken);
        await NotifyEmployeeAsync(request, cancellationToken);
        return MapToDto(request);
    }

    private async Task<int?> GetEmployeeIdAsync(int userId, CancellationToken cancellationToken) =>
        (await _userRepository.GetUserWithEmployeeAsync(userId, cancellationToken))?.EmployeeId;

    private async Task<LeaveRequest> GetRequestAsync(int id, CancellationToken cancellationToken) =>
        await _leaveRepository.GetWithEmployeeAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Leave request with ID {id} not found");

    /// <summary>
    /// Who decides follows from the organization, not from the Manager role: the direct manager, or an admin
    /// </summary>
    private async Task<LeaveRequest> GetRequestToDecideAsync(int id, int userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var request = await GetRequestAsync(id, cancellationToken);
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);

        if (request.EmployeeId == employeeId)
            throw new UnauthorizedAccessException("You cannot decide on your own request");
        if (!isAdmin && (employeeId == null || request.Employee.ManagerId != employeeId))
            throw new UnauthorizedAccessException("Only the direct manager or an admin can decide on this request");

        request.DecidedBy = userId.ToString();
        request.DecidedAt = DateTime.UtcNow;
        return request;
    }

    /// <summary>
    /// Give a pending request its final status
    /// </summary>
    private async Task CloseAsync(LeaveRequest request, string status, CancellationToken cancellationToken)
    {
        const string alreadyClosed = "This request was already processed. Please refresh the page";
        if (request.Status != LeaveStatuses.Pending)
            throw new InvalidOperationException(alreadyClosed);

        request.Status = status;
        try
        {
            await _leaveRepository.UpdateAsync(request, cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Someone else saved it after it was read here
            throw new InvalidOperationException(alreadyClosed, ex);
        }
        _logger.LogInformation("Leave request {LeaveRequestId} is now {Status}", request.Id, status);
    }

    /// <summary>
    /// The direct manager, or the admins if there is none or the manager has no account
    /// </summary>
    private async Task NotifyApproversAsync(LeaveRequest request, int requestedBy, CancellationToken cancellationToken)
    {
        var approvers = request.Employee.ManagerId is int managerId
            ? await _userRepository.GetIdsByEmployeeAsync(managerId, cancellationToken)
            : [];
        if (approvers.Count == 0)
            approvers = await _userRepository.GetIdsByRoleAsync(nameof(Role.Admin), cancellationToken);

        foreach (var approver in approvers.Where(id => id != requestedBy))
        {
            await NotifyAsync(request, approver, $"Leave Approval Required: {GetEmployeeName(request)}",
                $"{GetEmployeeName(request)} requested leave {GetPeriod(request)}.", "pending_actions", "/leave-approvals", cancellationToken);
        }
    }

    private async Task NotifyEmployeeAsync(LeaveRequest request, CancellationToken cancellationToken)
    {
        var approved = request.Status == LeaveStatuses.Approved;
        foreach (var userId in await _userRepository.GetIdsByEmployeeAsync(request.EmployeeId, cancellationToken))
        {
            await NotifyAsync(request, userId, approved ? "Leave Approved" : "Leave Rejected",
                $"Your leave {GetPeriod(request)} was {(approved ? "approved" : "rejected")}.",
                approved ? "check_circle" : "cancel", "/leave", cancellationToken);
        }
    }

    /// <summary>
    /// The request is already saved: a notification that fails must not report it as failed
    /// </summary>
    private async Task NotifyAsync(LeaveRequest request, int userId, string title, string message, string icon, string actionUrl, CancellationToken cancellationToken)
    {
        var metadata = new Dictionary<string, object> { ["employeeName"] = GetEmployeeName(request) };
        if (request.RejectionReason != null)
            metadata["rejectionReason"] = request.RejectionReason;

        try
        {
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = userId.ToString(),
                Type = "leave",
                Title = title,
                Message = message,
                Icon = icon,
                ActionUrl = actionUrl,
                ActionLabel = "View Leave",
                SourceType = nameof(LeaveRequest),
                SourceId = request.Id.ToString(),
                Metadata = metadata
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to notify user {UserId} about leave request {LeaveRequestId}", userId, request.Id);
        }
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static void CheckLength(string? reason)
    {
        if (reason?.Length > MaxReasonLength)
            throw new ArgumentException($"The reason cannot be longer than {MaxReasonLength} characters");
    }

    private static string GetPeriod(LeaveRequest request) =>
        $"from {request.StartDate:yyyy-MM-dd} to {request.EndDate:yyyy-MM-dd} ({request.WorkingDays} working days)";

    private static string GetEmployeeName(LeaveRequest request) =>
        $"{request.Employee.FirstName} {request.Employee.LastName}".Trim();

    private static LeaveRequestDto MapToDto(LeaveRequest request) => new()
    {
        Id = request.Id,
        EmployeeId = request.EmployeeId,
        EmployeeName = GetEmployeeName(request),
        Type = request.Type,
        StartDate = request.StartDate,
        EndDate = request.EndDate,
        WorkingDays = request.WorkingDays,
        Reason = request.Reason,
        Status = request.Status,
        CreatedAt = request.CreatedAt,
        DecidedAt = request.DecidedAt,
        RejectionReason = request.RejectionReason
    };
}
