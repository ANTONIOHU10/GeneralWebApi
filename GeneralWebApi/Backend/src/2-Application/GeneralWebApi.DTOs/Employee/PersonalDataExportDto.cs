using System.Text.Json.Serialization;

namespace GeneralWebApi.DTOs.Employee;

/// <summary>
/// Everything stored about one employee, for a request of access or portability (GDPR art. 15 and 20).
/// Deleted rows are included, because they are still stored. Passwords, tokens and data of other people are not.
/// </summary>
public class PersonalDataExportDto
{
    public DateTime ExportedAt { get; set; }

    /// <summary>
    /// What the reader has to know: what is left out, and files that are missing
    /// </summary>
    public List<string> Notes { get; set; } = [];

    public ExportedEmployee Employee { get; set; } = null!;
    public List<ExportedChange> EmploymentHistory { get; set; } = [];
    public List<ExportedBenefit> Benefits { get; set; } = [];
    public List<ExportedProject> Projects { get; set; } = [];
    public List<ExportedContract> Contracts { get; set; } = [];
    public List<ExportedLeaveRequest> LeaveRequests { get; set; } = [];
    public List<ExportedLeaveBalance> LeaveBalances { get; set; } = [];
    public List<ExportedContactChange> ContactChanges { get; set; } = [];
    public List<ExportedChecklist> Checklists { get; set; } = [];
    public List<ExportedEducation> Education { get; set; } = [];
    public List<ExportedCertification> Certifications { get; set; } = [];
    public List<ExportedIdentityDocument> IdentityDocuments { get; set; } = [];
    public List<ExportedRole> Roles { get; set; } = [];
    public List<ExportedAccount> Accounts { get; set; } = [];
    public List<ExportedTask> Tasks { get; set; } = [];
    public List<ExportedNotification> Notifications { get; set; } = [];
    public List<ExportedSession> Sessions { get; set; } = [];
    public List<ExportedActivity> Activity { get; set; } = [];
}

public class ExportedEmployee
{
    public int Id { get; set; }
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string TaxCode { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string EmergencyContactName { get; set; } = string.Empty;
    public string EmergencyContactPhone { get; set; } = string.Empty;
    public string EmergencyContactRelation { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Position { get; set; }
    public string? Manager { get; set; }
    public string ManagerRole { get; set; } = string.Empty;
    public string EmploymentStatus { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;
    public int? WorkingHoursPerWeek { get; set; }
    public DateTime HireDate { get; set; }
    public DateTime? TerminationDate { get; set; }
    public decimal? Salary { get; set; }
    public string? SalaryCurrency { get; set; }
    public DateTime? LastSalaryIncreaseDate { get; set; }
    public DateTime? NextSalaryIncreaseDate { get; set; }
    public string? Remarks { get; set; }
    public string? DataHoldReason { get; set; }

    /// <summary>
    /// Path in the archive
    /// </summary>
    public string? Photo { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    [JsonIgnore]
    public string? PhotoStoragePath { get; set; }
}

/// <summary>
/// Onboarding or offboarding
/// </summary>
public class ExportedContactChange
{
    public DateTime RequestedAt { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedChecklist
{
    public string Kind { get; set; } = string.Empty;
    public DateOnly ReferenceDate { get; set; }
    public DateTime? DeletedAt { get; set; }
    public List<ExportedChecklistItem> Items { get; set; } = [];
}

public class ExportedChecklistItem
{
    public string Title { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedChange
{
    public DateOnly? EffectiveDate { get; set; }
    public string? Department { get; set; }
    public string? Position { get; set; }
    public string? Manager { get; set; }
    public string EmploymentStatus { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;
    public decimal? Salary { get; set; }
    public string? SalaryCurrency { get; set; }
    public DateTime RecordedAt { get; set; }
}

/// <summary>
/// The part of the working time that the person gives to a project
/// </summary>
public class ExportedProject
{
    public string Name { get; set; } = string.Empty;
    public int Percent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

/// <summary>
/// The amount is for once, for every month or for one piece, as the kind says
/// </summary>
public class ExportedBenefit
{
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public int? Quantity { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedContract
{
    public int Id { get; set; }
    public string ContractType { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal? Salary { get; set; }
    public string? Notes { get; set; }
    public DateTime? RenewalReminderDate { get; set; }
    public string? CollectiveAgreement { get; set; }
    public string? JobLevel { get; set; }
    public int? ProbationLength { get; set; }
    public string? ProbationUnit { get; set; }
    public string? FixedTermReason { get; set; }
    public string? FixedTermReasonDetails { get; set; }
    public bool IsSeasonal { get; set; }
    public int ExtensionCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public List<ExportedApproval> Approvals { get; set; } = [];
    public List<ExportedFile> Files { get; set; } = [];
}

public class ExportedApproval
{
    public string Status { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
    public string? Comments { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectionReason { get; set; }
    public List<ExportedApprovalStep> Steps { get; set; } = [];
}

public class ExportedApprovalStep
{
    public string Name { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Comments { get; set; }
    public DateTime? ProcessedAt { get; set; }
}

public class ExportedFile
{
    public int Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    /// <summary>
    /// Path in the archive. Null if the content does not exist any more
    /// </summary>
    public string? File { get; set; }

    [JsonIgnore]
    public string StoragePath { get; set; } = string.Empty;
}

public class ExportedLeaveRequest
{
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? DayPart { get; set; }
    public decimal WorkingDays { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedLeaveBalance
{
    public int Year { get; set; }
    public int EntitledDays { get; set; }
    public decimal UsedDays { get; set; }
}

public class ExportedEducation
{
    public string Institution { get; set; } = string.Empty;
    public string Degree { get; set; } = string.Empty;
    public string FieldOfStudy { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Grade { get; set; }
    public string? Description { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedCertification
{
    public string Name { get; set; } = string.Empty;
    public string IssuingOrganization { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string? CredentialId { get; set; }
    public string? CredentialUrl { get; set; }
    public string? Notes { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedIdentityDocument
{
    public string DocumentType { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public DateTime ExpirationDate { get; set; }
    public string IssuingAuthority { get; set; } = string.Empty;
    public string IssuingPlace { get; set; } = string.Empty;
    public string IssuingState { get; set; } = string.Empty;
    public string IssuingCountry { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedRole
{
    public string Name { get; set; } = string.Empty;
    public DateTime AssignedDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedAccount
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = string.Empty;
    public DateTime? TwoFactorEnabledAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

public class ExportedTask
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string? Category { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public decimal? EstimatedHours { get; set; }
    public decimal? ActualHours { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

/// <summary>
/// Without the text, which can be about another employee
/// </summary>
public class ExportedNotification
{
    public string Type { get; set; } = string.Empty;
    public string? SourceType { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}

public class ExportedSession
{
    /// <summary>
    /// Session, RefreshToken or PasswordReset
    /// </summary>
    public string Type { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

/// <summary>
/// An action of the person from the audit log, without the changed data, which can be about another employee
/// </summary>
public class ExportedActivity
{
    public DateTime CreatedAt { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
}
