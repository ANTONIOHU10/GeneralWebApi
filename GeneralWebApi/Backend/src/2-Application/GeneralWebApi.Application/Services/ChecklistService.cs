using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.DTOs.Onboarding;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.OnboardingRepository;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class ChecklistService : IChecklistService
{
    private const int MaxPageSize = 50;
    private const int MaxTitleLength = 200;

    private readonly IChecklistRepository _checklistRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly IUserRepository _userRepository;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ChecklistService> _logger;

    public ChecklistService(
        IChecklistRepository checklistRepository,
        IEmployeeRepository employeeRepository,
        IUserRepository userRepository,
        INotificationService notificationService,
        ILogger<ChecklistService> logger)
    {
        _checklistRepository = checklistRepository;
        _employeeRepository = employeeRepository;
        _userRepository = userRepository;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<PagedResult<ChecklistDto>> SearchAsync(int userId, bool isHr, ChecklistSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        searchDto.PageNumber = Math.Max(1, searchDto.PageNumber);
        searchDto.PageSize = Math.Clamp(searchDto.PageSize, 1, MaxPageSize);

        int? managerId = null;
        if (!isHr)
        {
            managerId = await GetEmployeeIdAsync(userId, cancellationToken);
            if (managerId == null)
                return new PagedResult<ChecklistDto>([], 0, searchDto.PageNumber, searchDto.PageSize);
        }

        var result = await _checklistRepository.SearchAsync(searchDto, managerId, cancellationToken);
        foreach (var item in result.Items.SelectMany(c => c.Items))
            item.CanComplete = isHr || item.Responsible == ChecklistResponsibles.Manager;
        return result;
    }

    public async Task<ChecklistChangedDto> StartAsync(StartChecklistDto dto, CancellationToken cancellationToken = default)
    {
        if (!ChecklistKinds.All.Contains(dto.Kind))
            throw new ArgumentException($"The kind must be one of: {string.Join(", ", ChecklistKinds.All)}");

        var employee = await _employeeRepository.GetByIdAsync(dto.EmployeeId, cancellationToken);
        if (employee.AnonymizedAt != null)
            throw new InvalidOperationException("The data of this former employee was anonymized and cannot be changed");
        var date = (dto.Kind == ChecklistKinds.Onboarding ? employee.HireDate : employee.TerminationDate)
            ?? throw new InvalidOperationException("Enter the termination date of the employee first");
        if (await _checklistRepository.HasOpenAsync(employee.Id, dto.Kind, cancellationToken))
            throw new InvalidOperationException("This employee already has an open checklist of this kind");

        var checklist = Checklist.Create(dto.Kind, DateOnly.FromDateTime(date));
        checklist.EmployeeId = employee.Id;
        await _checklistRepository.AddAsync(checklist, cancellationToken);
        return Changed(checklist);
    }

    public async Task<ChecklistChangedDto> AddItemAsync(int id, AddChecklistItemDto dto, CancellationToken cancellationToken = default)
    {
        var title = dto.Title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > MaxTitleLength)
            throw new ArgumentException($"The title is required and can have {MaxTitleLength} characters");
        if (!ChecklistResponsibles.All.Contains(dto.Responsible))
            throw new ArgumentException($"The responsible must be one of: {string.Join(", ", ChecklistResponsibles.All)}");
        if (dto.DueDate == default)
            throw new ArgumentException("The due date is required");

        var checklist = await FindAsync(id, cancellationToken);
        checklist.Items.Add(new ChecklistItem
        {
            Title = title,
            Responsible = dto.Responsible,
            DueDate = dto.DueDate,
            SortOrder = checklist.Items.Count,
            CreatedAt = DateTime.UtcNow
        });
        return await SaveAsync(checklist, cancellationToken);
    }

    public async Task<ChecklistChangedDto> SetDoneAsync(int id, int itemId, bool done, int userId, bool isHr, CancellationToken cancellationToken = default)
    {
        var checklist = await FindAsync(id, cancellationToken);
        var item = FindItem(checklist, itemId);
        if (!isHr)
        {
            var employeeId = await GetEmployeeIdAsync(userId, cancellationToken);
            if (employeeId == null || checklist.Employee.ManagerId != employeeId || item.Responsible != ChecklistResponsibles.Manager)
                throw new UnauthorizedAccessException("Only HR and the direct manager can do this");
        }

        if (done == (item.CompletedAt != null))
            return Changed(checklist); // Somebody else was faster: keep who did it

        item.CompletedAt = done ? DateTime.UtcNow : null;
        item.CompletedByUserId = done ? userId : null;
        item.UpdatedAt = DateTime.UtcNow;
        return await SaveAsync(checklist, cancellationToken);
    }

    public async Task<ChecklistChangedDto> DeleteItemAsync(int id, int itemId, CancellationToken cancellationToken = default)
    {
        var checklist = await FindAsync(id, cancellationToken);
        var item = FindItem(checklist, itemId);
        if (checklist.Items.Count == 1)
            throw new InvalidOperationException("A checklist needs at least one item: delete the checklist instead");
        (item.IsDeleted, item.DeletedAt) = (true, DateTime.UtcNow);
        return await SaveAsync(checklist, cancellationToken);
    }

    public async Task<ChecklistChangedDto> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var checklist = await FindAsync(id, cancellationToken);
        (checklist.IsDeleted, checklist.DeletedAt) = (true, DateTime.UtcNow);
        return await SaveAsync(checklist, cancellationToken);
    }

    public async Task RemindAsync(CancellationToken cancellationToken = default)
    {
        // From the day before, so that nobody is told in the evening what was due in the morning
        var due = await _checklistRepository.GetReminderDueAsync(DateOnly.FromDateTime(DateTime.Today).AddDays(1), cancellationToken);
        if (due.Count == 0)
            return;

        var hr = (await _userRepository.GetByRolesAsync([nameof(Role.Admin), nameof(Role.Manager)], cancellationToken)).ConvertAll(u => u.Id);
        foreach (var items in due.GroupBy(i => i.ChecklistId))
        {
            // Marked first: rather a reminder that is lost than the same one every hour
            if (!await _checklistRepository.MarkRemindedAsync(items.Select(i => i.Id).ToList(), cancellationToken))
                continue;

            var checklist = items.First().Checklist;
            var managers = checklist.Employee.ManagerId is int managerId
                ? await _userRepository.GetIdsByEmployeeAsync(managerId, cancellationToken)
                : [];

            // Without an account of the manager HR has to know
            var recipients = items.SelectMany(i => i.Responsible == ChecklistResponsibles.Manager && managers.Count > 0 ? managers : hr);
            foreach (var recipient in recipients.GroupBy(id => id))
                await NotifyAsync(recipient.Key, checklist, recipient.Count(), cancellationToken);
        }
    }

    private async Task NotifyAsync(int userId, Checklist checklist, int count, CancellationToken cancellationToken)
    {
        try
        {
            var name = $"{checklist.Employee.FirstName} {checklist.Employee.LastName}".Trim();
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = userId.ToString(),
                Type = "task",
                Title = $"{checklist.Kind}: {name}",
                Message = count == 1 ? "1 item of the checklist is due." : $"{count} items of the checklist are due.",
                Icon = "checklist",
                ActionUrl = $"/onboarding?employeeId={checklist.EmployeeId}",
                ActionLabel = "View Checklist",
                SourceType = nameof(Checklist),
                SourceId = checklist.Id.ToString()
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            // The others must still be told
            _logger.LogError(ex, "Failed to notify user {UserId} about checklist {ChecklistId}", userId, checklist.Id);
        }
    }

    private async Task<Checklist> FindAsync(int id, CancellationToken cancellationToken) =>
        await _checklistRepository.FindAsync(id, cancellationToken) ?? throw new KeyNotFoundException($"Checklist {id} not found");

    private static ChecklistItem FindItem(Checklist checklist, int itemId) =>
        checklist.Items.Find(i => i.Id == itemId) ?? throw new KeyNotFoundException($"Item {itemId} not found");

    private async Task<ChecklistChangedDto> SaveAsync(Checklist checklist, CancellationToken cancellationToken)
    {
        await _checklistRepository.SaveAsync(cancellationToken);
        return Changed(checklist);
    }

    private static ChecklistChangedDto Changed(Checklist checklist) => new(checklist.Id, checklist.EmployeeId);

    private async Task<int?> GetEmployeeIdAsync(int userId, CancellationToken cancellationToken) =>
        (await _userRepository.GetUserWithEmployeeAsync(userId, cancellationToken))?.EmployeeId;
}
