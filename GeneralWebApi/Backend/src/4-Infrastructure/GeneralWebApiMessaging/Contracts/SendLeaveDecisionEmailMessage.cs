using System.Globalization;
using GeneralWebApi.Email.Models;

namespace GeneralWebApi.Messaging.Contracts;

/// <summary>
/// Command to tell an employee by email that leave was approved, rejected or cancelled
/// </summary>
public record SendLeaveDecisionEmailMessage(
    string ToEmail,
    string ToName,
    string Status,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkingDays,
    string? Reason)
{
    /// <summary>
    /// ID of the outbox message, set when it is sent: every copy has the same one
    /// </summary>
    public int OutboxId { get; init; }

    public string DeliveryKey => $"outbox:{OutboxId}";

    public LeaveDecisionEmailModel ToLeaveDecision() => new()
    {
        RecipientName = ToName,
        Decision = Status.ToLowerInvariant(),
        Period = StartDate == EndDate ? Format(StartDate) : $"{Format(StartDate)} – {Format(EndDate)}",
        WorkingDays = WorkingDays,
        Reason = Reason
    };

    private static string Format(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
}
