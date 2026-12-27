using System.Globalization;
using GeneralWebApi.Email.Models;

namespace GeneralWebApi.Messaging.Contracts;

/// <summary>
/// Command to remind somebody by email of contracts to renew
/// </summary>
/// <param name="Contracts">The first ones of <paramref name="Total"/></param>
public record SendContractReminderEmailMessage(
    string ToEmail,
    string ToName,
    List<ContractReminderItem> Contracts,
    int Total)
{
    /// <summary>
    /// ID of the outbox message, set when it is sent: every copy has the same one
    /// </summary>
    public int OutboxId { get; init; }

    public string DeliveryKey => $"outbox:{OutboxId}";

    public ContractReminderEmailModel ToContractReminder() => new()
    {
        RecipientName = ToName,
        Contracts = Contracts.Select(c => new ContractReminderLine
        {
            ContractId = c.ContractId,
            EmployeeName = c.EmployeeName,
            EndDate = c.EndDate?.ToString("d MMM yyyy", CultureInfo.InvariantCulture) ?? "none"
        }).ToList(),
        MoreCount = Total - Contracts.Count
    };
}

public record ContractReminderItem(int ContractId, string EmployeeName, DateOnly? EndDate);
