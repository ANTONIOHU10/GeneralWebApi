using System.ComponentModel.DataAnnotations;

namespace GeneralWebApi.DTOs.Employee;

public static class DataRetentionSteps
{
    /// <summary>Delete what nobody needs after the end of the job</summary>
    public const string CleanUp = "CleanUp";

    /// <summary>Remove everything that tells who the person was</summary>
    public const string Anonymize = "Anonymize";
}

/// <summary>
/// The people whose data is due, longest gone first
/// </summary>
public class DataRetentionSearchDto
{
    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;
}

/// <summary>
/// A former employee with data that can be deleted now
/// </summary>
public class DataRetentionRowDto
{
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeNumber { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }

    /// <summary>
    /// End of the job, or when the employee was deleted if there is none
    /// </summary>
    public DateOnly LeftOn { get; set; }

    /// <summary>
    /// See <see cref="DataRetentionSteps"/>
    /// </summary>
    public string Step { get; set; } = string.Empty;

    /// <summary>
    /// Why the data must stay for now. Null if it need not
    /// </summary>
    public string? HoldReason { get; set; }
}

public class CleanUpDto
{
    /// <summary>
    /// What the admin confirmed. Refused if another step is due by now
    /// </summary>
    [Required, RegularExpression($"{DataRetentionSteps.CleanUp}|{DataRetentionSteps.Anonymize}")]
    public string Step { get; set; } = string.Empty;
}

public class CleanUpResultDto
{
    /// <summary>
    /// Files that could not be deleted from the disk. Their paths are in the log
    /// </summary>
    public int FilesLeft { get; set; }
}

public class DataHoldDto
{
    /// <summary>
    /// Null or empty to end the hold
    /// </summary>
    [MaxLength(500)]
    public string? Reason { get; set; }
}
