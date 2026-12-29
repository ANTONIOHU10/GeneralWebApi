using System.Globalization;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Leave;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.Messaging.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class LeaveService : ILeaveService
{
    private const int MaxReasonLength = 500;
    private const int MaxPageSize = 100;

    private readonly ILeaveRequestRepository _leaveRepository;
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly IUserRepository _userRepository;
    private readonly IOutboxRepository _outboxRepository;
    private readonly INotificationService _notificationService;
    private readonly ICompanySettingsService _settingsService;
    private readonly ILogger<LeaveService> _logger;
    private CompanySettings? _settings;

    public LeaveService(
        ILeaveRequestRepository leaveRepository,
        ILeaveBalanceRepository balanceRepository,
        IEmployeeRepository employeeRepository,
        IUserRepository userRepository,
        IOutboxRepository outboxRepository,
        INotificationService notificationService,
        ICompanySettingsService settingsService,
        ILogger<LeaveService> logger)
    {
        _leaveRepository = leaveRepository;
        _balanceRepository = balanceRepository;
        _employeeRepository = employeeRepository;
        _userRepository = userRepository;
        _outboxRepository = outboxRepository;
        _notificationService = notificationService;
        _settingsService = settingsService;
        _logger = logger;
    }

    public async Task<MyLeaveDto> GetMineAsync(int userId, CancellationToken cancellationToken = default)
    {
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
        if (employeeId == null)
            return new MyLeaveDto();

        var requests = await _leaveRepository.GetByEmployeeIdAsync(employeeId.Value, cancellationToken);
        var settings = await GetSettingsAsync(cancellationToken);
        return new MyLeaveDto
        {
            HasEmployee = true,
            Requests = requests.Select(MapToDto).ToList(),
            Balances = await GetBalancesAsync(employeeId.Value, cancellationToken),
            Holidays = Enumerable.Range(DateTime.Today.Year - 1, 3).SelectMany(year => GetHolidays(year, settings)).ToList()
        };
    }

    public Task<PagedResult<LeaveRequestDto>> GetPendingAsync(int userId, bool isAdmin, LeaveListDto listDto, CancellationToken cancellationToken = default) =>
        GetToDecideAsync(_leaveRepository.GetPendingAsync, userId, isAdmin, listDto, cancellationToken);

    public Task<PagedResult<LeaveRequestDto>> GetUpcomingAsync(int userId, bool isAdmin, LeaveListDto listDto, CancellationToken cancellationToken = default) =>
        GetToDecideAsync(_leaveRepository.GetUpcomingAsync, userId, isAdmin, listDto, cancellationToken);

    public async Task<List<LeaveBalanceDto>> GetBalancesAsync(int employeeId, int userId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        if (!isAdmin)
        {
            var ownId = await GetEmployeeIdAsync(userId, cancellationToken);
            if (ownId == null || (ownId != employeeId && !await _employeeRepository.IsDirectManagerAsync(ownId.Value, employeeId, cancellationToken)))
                return [];
        }
        return await GetBalancesAsync(employeeId, cancellationToken);
    }

    public async Task<PagedResult<LeaveSearchRowDto>> SearchAsync(int userId, bool isAdmin, LeaveSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        CheckPage(searchDto);
        if (isAdmin)
            return await _leaveRepository.SearchAsync(searchDto, null, cancellationToken);

        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
        return employeeId == null
            ? new PagedResult<LeaveSearchRowDto>([], 0, searchDto.PageNumber, searchDto.PageSize)
            : await _leaveRepository.SearchAsync(searchDto, employeeId, cancellationToken);
    }

    public async Task<LeaveRequestDto> CreateAsync(int userId, CreateLeaveRequestDto createDto, CancellationToken cancellationToken = default)
    {
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken)
            ?? throw new InvalidOperationException("Your account is not linked to an employee");

        var saved = await _leaveRepository.AddAsync(await CheckAsync(employeeId, createDto, cancellationToken), cancellationToken);
        _logger.LogInformation("Leave request {LeaveRequestId} created for employee {EmployeeId}", saved.Id, employeeId);

        var request = await GetRequestAsync(saved.Id, cancellationToken);
        await NotifyApproversAsync(request, userId, cancellationToken);
        return MapToDto(request);
    }

    public async Task<LeavePreviewDto?> PreviewAsync(int userId, CreateLeaveRequestDto createDto, CancellationToken cancellationToken = default)
    {
        if (await GetEmployeeIdAsync(userId, cancellationToken) is not int employeeId)
            return null;

        var request = await CheckAsync(employeeId, createDto, cancellationToken);
        return new LeavePreviewDto
        {
            Type = request.Type,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            DayPart = request.DayPart,
            WorkingDays = request.WorkingDays,
            Reason = request.Reason,
            DaysLeft = request.Type == LeaveTypes.Annual
                ? (await GetBalanceDtoAsync(employeeId, request.StartDate.Year, cancellationToken)).RemainingDays - request.WorkingDays
                : null
        };
    }

    /// <returns>The request that can be saved</returns>
    private async Task<LeaveRequest> CheckAsync(int employeeId, CreateLeaveRequestDto createDto, CancellationToken cancellationToken)
    {
        var (start, end) = (createDto.StartDate, createDto.EndDate);
        var reason = Clean(createDto.Reason);
        var dayPart = Clean(createDto.DayPart);

        if (!LeaveTypes.All.Contains(createDto.Type))
            throw new ArgumentException($"Leave type must be one of: {string.Join(", ", LeaveTypes.All)}");
        if (start == default || end == default)
            throw new ArgumentException("Start and end date are required");
        if (end < start)
            throw new ArgumentException("The end date cannot be before the start date");
        if (start.Year != end.Year)
            throw new ArgumentException("A request must stay within one year: create one for each year");
        if (dayPart != null && !DayParts.All.Contains(dayPart))
            throw new ArgumentException($"The part of the day must be one of: {string.Join(", ", DayParts.All)}");
        if (dayPart != null && start != end)
            throw new ArgumentException("Half a day must start and end on the same day");
        CheckLength(reason);

        var settings = await GetSettingsAsync(cancellationToken);
        decimal workingDays = LeaveRequest.CountWorkingDays(start, end, settings.GetHolidays(start.Year));
        if (dayPart != null)
            workingDays /= 2;
        if (workingDays == 0)
            throw new ArgumentException("The period has no working day");
        if (await _leaveRepository.HasOverlapAsync(employeeId, start, end, dayPart, cancellationToken))
            throw new InvalidOperationException("You already have leave requested in this period");
        if (createDto.Type == LeaveTypes.Annual)
            CheckDaysLeft((await GetBalanceDtoAsync(employeeId, start.Year, cancellationToken)).RemainingDays, workingDays, start.Year);

        return new LeaveRequest
        {
            EmployeeId = employeeId,
            Type = createDto.Type,
            StartDate = start,
            EndDate = end,
            DayPart = dayPart,
            WorkingDays = workingDays,
            Reason = reason
        };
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

    public async Task<LeaveRequestDto> CancelAsync(int id, int userId, bool isAdmin, CancellationToken cancellationToken = default)
    {
        var request = await GetRequestToDecideAsync(id, userId, isAdmin, cancellationToken);
        if (request.Status == LeaveStatuses.Approved && request.StartDate <= DateOnly.FromDateTime(DateTime.Today))
            throw new InvalidOperationException("Leave that has started cannot be cancelled");

        await CloseAsync(request, LeaveStatuses.Cancelled, cancellationToken);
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
    /// Give a pending request its next status, or cancel an approved one, and update the annual leave with it
    /// </summary>
    private async Task CloseAsync(LeaveRequest request, string status, CancellationToken cancellationToken)
    {
        var expected = status == LeaveStatuses.Cancelled ? LeaveStatuses.Approved : LeaveStatuses.Pending;
        if (request.Status != expected)
            throw new InvalidOperationException("This request was already processed. Please refresh the page");

        if (request.Type == LeaveTypes.Annual && status is LeaveStatuses.Approved or LeaveStatuses.Cancelled)
            await ChangeBalanceAsync(request, status == LeaveStatuses.Approved ? request.WorkingDays : -request.WorkingDays, cancellationToken);

        request.Status = status;
        if (status != LeaveStatuses.Withdrawn) // The employees do that themselves
            EnqueueEmail(request);
        try
        {
            await _leaveRepository.UpdateAsync(request, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.Entries.Any(e => e.Entity is LeaveBalance))
        {
            // Someone else saved the request or the balance after it was read here: nothing of this change is saved
            throw new InvalidOperationException("This request was already processed or the leave balance changed. Please refresh the page", ex);
        }
        _logger.LogInformation("Leave request {LeaveRequestId} is now {Status}", request.Id, status);
    }

    /// <summary>
    /// Saved together with the request too, and sent in the background: an approval never waits for the
    /// mail server, and its email is not lost when that, RabbitMQ or this application stops
    /// </summary>
    private void EnqueueEmail(LeaveRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Employee.Email))
            return;

        _outboxRepository.Enqueue(new SendLeaveDecisionEmailMessage(
            request.Employee.Email, GetEmployeeName(request), request.Status,
            request.StartDate, request.EndDate, request.WorkingDays, request.RejectionReason, request.DayPart));
    }

    /// <summary>
    /// Saved together with the request
    /// </summary>
    private async Task ChangeBalanceAsync(LeaveRequest request, decimal days, CancellationToken cancellationToken)
    {
        var year = request.StartDate.Year;
        var balance = await _balanceRepository.GetOrCreateAsync(request.EmployeeId, year, (await GetSettingsAsync(cancellationToken)).AnnualLeaveDays, cancellationToken);
        if (days > 0)
            CheckDaysLeft(balance.EntitledDays - balance.UsedDays, days, year);
        _balanceRepository.ChangeUsedDays(balance, days);
    }

    /// <summary>
    /// Read once for each request to the API
    /// </summary>
    private async Task<CompanySettings> GetSettingsAsync(CancellationToken cancellationToken) =>
        _settings ??= await _settingsService.GetAsync(cancellationToken);

    /// <summary>
    /// The national holidays and those of the company
    /// </summary>
    private static IEnumerable<HolidayDto> GetHolidays(int year, CompanySettings settings) =>
        ItalianHolidays.Get(year).Select(h => new HolidayDto { Date = h.Date, Key = h.Key })
            .Concat(settings.CompanyHolidays.Where(h => h.GetDate(year) != null)
                .Select(h => new HolidayDto { Date = h.GetDate(year)!.Value, Name = h.Name }))
            .DistinctBy(h => h.Date)
            .OrderBy(h => h.Date);

    private async Task<PagedResult<LeaveRequestDto>> GetToDecideAsync(
        Func<LeaveListDto, int?, int?, CancellationToken, Task<PagedResult<LeaveRequest>>> getPage,
        int userId, bool isAdmin, LeaveListDto listDto, CancellationToken cancellationToken)
    {
        CheckPage(listDto);
        var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
        if (!isAdmin && employeeId == null)
            return new PagedResult<LeaveRequestDto>([], 0, listDto.PageNumber, listDto.PageSize);

        var page = await getPage(listDto, isAdmin ? null : employeeId, employeeId, cancellationToken);
        return new PagedResult<LeaveRequestDto>(
            await MapWithDaysLeftAsync(page.Items, cancellationToken), page.TotalCount, page.PageNumber, page.PageSize);
    }

    private static void CheckPage(LeaveListDto listDto)
    {
        listDto.PageNumber = Math.Max(1, listDto.PageNumber);
        listDto.PageSize = Math.Clamp(listDto.PageSize, 1, MaxPageSize);
    }

    /// <summary>
    /// The balances are read together, not once for each request
    /// </summary>
    private async Task<List<LeaveRequestDto>> MapWithDaysLeftAsync(List<LeaveRequest> requests, CancellationToken cancellationToken)
    {
        var annual = requests.Where(r => r.Type == LeaveTypes.Annual).ToList();
        var balances = annual.Count == 0
            ? []
            : await _balanceRepository.GetManyAsync(
                annual.Select(r => r.EmployeeId).Distinct().ToList(),
                annual.Select(r => r.StartDate.Year).Distinct().ToList(),
                (await GetSettingsAsync(cancellationToken)).AnnualLeaveDays, cancellationToken);

        return requests.Select(request =>
        {
            var dto = MapToDto(request);
            if (request.Type == LeaveTypes.Annual)
            {
                var balance = balances[(request.EmployeeId, request.StartDate.Year)];
                var requested = request.Status == LeaveStatuses.Pending ? request.WorkingDays : 0; // Approved days are used already
                dto.DaysLeft = balance.EntitledDays - balance.UsedDays - requested;
            }
            return dto;
        }).ToList();
    }

    private async Task<List<LeaveBalanceDto>> GetBalancesAsync(int employeeId, CancellationToken cancellationToken)
    {
        var thisYear = DateTime.Today.Year;
        return
        [
            await GetBalanceDtoAsync(employeeId, thisYear, cancellationToken),
            await GetBalanceDtoAsync(employeeId, thisYear + 1, cancellationToken)
        ];
    }

    private async Task<LeaveBalanceDto> GetBalanceDtoAsync(int employeeId, int year, CancellationToken cancellationToken)
    {
        var balance = await _balanceRepository.GetOrCreateAsync(employeeId, year, (await GetSettingsAsync(cancellationToken)).AnnualLeaveDays, cancellationToken);
        var pending = await _leaveRepository.GetPendingAnnualDaysAsync(employeeId, year, cancellationToken);
        return new LeaveBalanceDto
        {
            Year = year,
            EntitledDays = balance.EntitledDays,
            UsedDays = balance.UsedDays,
            PendingDays = pending,
            RemainingDays = Math.Max(0, balance.EntitledDays - balance.UsedDays - pending)
        };
    }

    private static void CheckDaysLeft(decimal left, decimal days, int year)
    {
        if (days > left)
            throw new InvalidOperationException($"Not enough annual leave in {year}: {Format(days)} days requested, {Format(Math.Max(0, left))} left");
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
        var (title, icon) = request.Status switch
        {
            LeaveStatuses.Approved => ("Leave Approved", "check_circle"),
            LeaveStatuses.Cancelled => ("Leave Cancelled", "cancel"),
            _ => ("Leave Rejected", "cancel")
        };
        foreach (var userId in await _userRepository.GetIdsByEmployeeAsync(request.EmployeeId, cancellationToken))
        {
            await NotifyAsync(request, userId, title, $"Your leave {GetPeriod(request)} was {request.Status.ToLowerInvariant()}.",
                icon, "/leave", cancellationToken);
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
        request.DayPart != null
            ? $"on {request.StartDate:yyyy-MM-dd} in the {request.DayPart.ToLowerInvariant()}"
            : $"from {request.StartDate:yyyy-MM-dd} to {request.EndDate:yyyy-MM-dd} ({Format(request.WorkingDays)} working days)";

    private static string Format(decimal days) => days.ToString("0.#", CultureInfo.InvariantCulture);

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
        DayPart = request.DayPart,
        WorkingDays = request.WorkingDays,
        Reason = request.Reason,
        Status = request.Status,
        CreatedAt = request.CreatedAt,
        DecidedAt = request.DecidedAt,
        RejectionReason = request.RejectionReason
    };
}
