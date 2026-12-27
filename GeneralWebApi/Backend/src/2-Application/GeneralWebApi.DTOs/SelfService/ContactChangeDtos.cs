namespace GeneralWebApi.DTOs.SelfService;

/// <summary>
/// What an employee can ask to change
/// </summary>
public class ContactDetailsDto
{
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}

public class ContactChangeDto
{
    public int Id { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }

    /// <summary>
    /// Null for what stays as it is
    /// </summary>
    public ContactDetailsDto Requested { get; set; } = new();
}

public class MyContactChangesDto
{
    /// <summary>
    /// False if the account is not linked to an employee
    /// </summary>
    public bool HasEmployee { get; set; }
    public ContactDetailsDto Current { get; set; } = new();
    public List<ContactChangeDto> Requests { get; set; } = [];
}

public class PendingContactChangeDto : ContactChangeDto
{
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public ContactDetailsDto Current { get; set; } = new();
}

public class RejectContactChangeDto
{
    public string Reason { get; set; } = string.Empty;
}

/// <summary>
/// Answer to every change. It ends up in the audit log, so it has no address
/// </summary>
public record ContactChangeSavedDto(int Id, int EmployeeId, string Status);
