using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Anagraphy;

/// <summary>
/// Job, pay and status of an employee from a day on, until the next change. Rows are only added, never changed:
/// of several with the same day the last one counts, so a mistake is corrected with a new row
/// </summary>
public class EmploymentChange : BaseEntity
{
    public int EmployeeId { get; set; }

    /// <summary>
    /// Null for the first row: the values before the first recorded change, since an unknown day
    /// </summary>
    public DateOnly? EffectiveDate { get; set; }

    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public int? ManagerId { get; set; }
    public string EmploymentStatus { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;
    public decimal? Salary { get; set; }
    public string? SalaryCurrency { get; set; }

    // Navigation
    public Employee Employee { get; set; } = null!;
    public Department? Department { get; set; }
    public Position? Position { get; set; }
    public Employee? Manager { get; set; }
}
