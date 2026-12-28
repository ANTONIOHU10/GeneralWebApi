namespace GeneralWebApi.DTOs.Benefits;

public class BenefitTypeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// For the types that come with the application, whose name the frontend translates
    /// </summary>
    public string? Key { get; set; }
    public string Kind { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    /// <summary>
    /// Employees have it, so it can only be deactivated
    /// </summary>
    public bool IsUsed { get; set; }
}

public record CreateBenefitTypeDto(string Name, string Kind);

/// <param name="Name">Null leaves it as it is</param>
public record UpdateBenefitTypeDto(string? Name, bool IsActive);

public class EmployeeBenefitDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int BenefitTypeId { get; set; }
    public string TypeName { get; set; } = string.Empty;
    public string? TypeKey { get; set; }
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// The whole amount, the amount of a month, or that of one piece
    /// </summary>
    public decimal Amount { get; set; }
    public int? Quantity { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }
    public int Version { get; set; }
}

/// <summary>
/// The employees who can get a benefit at the same time
/// </summary>
public class BenefitBatchPreviewDto
{
    /// <summary>
    /// More than can be saved at once: choose a department. There are no rows then
    /// </summary>
    public bool TooMany { get; set; }

    /// <summary>
    /// The one that was entered last, such as the value of a meal voucher
    /// </summary>
    public decimal? LastAmount { get; set; }
    public List<BenefitBatchCandidateDto> Employees { get; set; } = [];
}

public class BenefitBatchCandidateDto
{
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string Currency { get; set; } = string.Empty;

    /// <summary>
    /// The days of the week on which they work are not known, so the estimate can be too high
    /// </summary>
    public bool IsPartTime { get; set; }

    /// <summary>
    /// The employee has this benefit in the same month or period
    /// </summary>
    public bool AlreadyGiven { get; set; }

    /// <summary>
    /// Only for pieces: working days of the month while employed, and on how many of them there is approved leave
    /// </summary>
    public int WorkingDays { get; set; }
    public int LeaveDays { get; set; }
}

public class SaveBenefitBatchDto
{
    public int BenefitTypeId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }
    public List<SaveBenefitBatchRowDto> Employees { get; set; } = [];
}

/// <param name="AlreadyGiven">What the preview said: nobody gets something twice without having seen it</param>
public record SaveBenefitBatchRowDto(int EmployeeId, decimal Amount, int? Quantity, bool AlreadyGiven);

/// <summary>
/// Without names and amounts: the answer goes into the audit log
/// </summary>
public record BenefitBatchSavedDto(int BenefitTypeId, DateOnly StartDate, int Count);

public class SaveEmployeeBenefitDto
{
    /// <summary>
    /// Only read when it is new
    /// </summary>
    public int EmployeeId { get; set; }
    public int BenefitTypeId { get; set; }
    public decimal Amount { get; set; }
    public int? Quantity { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }

    /// <summary>
    /// The one that was read, to not overwrite the change of someone else
    /// </summary>
    public int Version { get; set; }
}
