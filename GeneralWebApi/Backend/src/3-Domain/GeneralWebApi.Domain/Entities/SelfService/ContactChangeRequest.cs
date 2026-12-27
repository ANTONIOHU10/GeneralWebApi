using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.SelfService;

/// <summary>
/// A new phone number or address that an employee asks HR to save
/// </summary>
public class ContactChangeRequest : BaseEntity
{
    public int EmployeeId { get; set; }

    // Null if it stays as it is. An address is always complete, so that no old city is left with a new street
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }

    // See ContactChangeStatuses
    public string Status { get; set; } = ContactChangeStatuses.Pending;

    public int? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }

    // Navigation
    public Employee Employee { get; set; } = null!;
}

public static class ContactChangeStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Withdrawn = "Withdrawn";
}
