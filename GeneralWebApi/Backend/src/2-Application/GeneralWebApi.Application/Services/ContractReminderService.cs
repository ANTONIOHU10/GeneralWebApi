using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Notification;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.OutboxRepository;
using GeneralWebApi.Messaging.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Services;

public class ContractReminderService : IContractReminderService
{
    // An email with more would not be read; the page linked in it has all of them
    private const int MaxListed = 20;

    private readonly IContractRepository _contractRepository;
    private readonly IUserRepository _userRepository;
    private readonly IOutboxRepository _outboxRepository;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ContractReminderService> _logger;

    public ContractReminderService(
        IContractRepository contractRepository,
        IUserRepository userRepository,
        IOutboxRepository outboxRepository,
        INotificationService notificationService,
        ILogger<ContractReminderService> logger)
    {
        _contractRepository = contractRepository;
        _userRepository = userRepository;
        _outboxRepository = outboxRepository;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task SendDueAsync(CancellationToken cancellationToken = default)
    {
        var contracts = await _contractRepository.GetReminderDueAsync(DateTime.Today, cancellationToken);
        if (contracts.Count == 0)
            return;

        var recipients = await _userRepository.GetByRolesAsync([nameof(Role.Admin), nameof(Role.Manager)], cancellationToken);
        if (recipients.Count == 0)
            return; // Tried again when there is somebody to tell

        // One email for all contracts, saved together with the mark that they were reported
        var listed = contracts.Take(MaxListed)
            .Select(c => new ContractReminderItem(c.Id, GetEmployeeName(c), c.EndDate is DateTime end ? DateOnly.FromDateTime(end) : null))
            .ToList();
        foreach (var user in recipients.Where(u => !string.IsNullOrWhiteSpace(u.Email)))
            _outboxRepository.Enqueue(new SendContractReminderEmailMessage(user.Email, user.Name, listed, contracts.Count));

        try
        {
            await _contractRepository.SaveRemindedAsync(contracts, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another server was faster, or somebody just saved one of them: nothing was saved, the next run tries again
            _logger.LogInformation("Contract reminders postponed, because a contract was changed at the same time");
            return;
        }

        _logger.LogInformation("Reminded {Users} users of {Contracts} contracts", recipients.Count, contracts.Count);
        foreach (var user in recipients)
            await NotifyAsync(user.Id, contracts, cancellationToken);
    }

    /// <summary>
    /// The emails are already saved: a notification that fails must not stop the others
    /// </summary>
    private async Task NotifyAsync(int userId, List<Contract> contracts, CancellationToken cancellationToken)
    {
        var notification = new CreateNotificationDto
        {
            UserId = userId.ToString(),
            Type = "contract",
            Title = "Contract Renewal Reminder",
            Icon = "event_repeat",
            SourceType = nameof(Contract)
        };
        if (contracts is [var contract])
        {
            notification.Message = contract.EndDate is DateTime end
                ? $"The end date of the contract of {GetEmployeeName(contract)} is {end:yyyy-MM-dd}."
                : $"The contract of {GetEmployeeName(contract)} is due for a check. It has no end date.";
            notification.ActionUrl = $"/contracts/{contract.Id}";
            notification.ActionLabel = "View Contract";
            notification.SourceId = contract.Id.ToString();
            notification.Metadata = new Dictionary<string, object>
            {
                ["contractId"] = contract.Id,
                ["employeeName"] = GetEmployeeName(contract)
            };
        }
        else
        {
            notification.Message = $"{contracts.Count} contracts are due for renewal.";
            notification.ActionUrl = "/contract-reminders";
        }

        try
        {
            await _notificationService.CreateAsync(notification, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to notify user {UserId} about contracts to renew", userId);
        }
    }

    private static string GetEmployeeName(Contract contract) =>
        $"{contract.Employee.FirstName} {contract.Employee.LastName}".Trim();
}
