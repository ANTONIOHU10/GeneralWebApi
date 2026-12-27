namespace GeneralWebApi.DTOs.Employee;

/// <summary>
/// Job, pay and status of an employee from <see cref="EffectiveDate"/> on, until the next change
/// </summary>
public class EmploymentChangeDto
{
    public int Id { get; set; }

    /// <summary>
    /// Null for the first one: the values before the first recorded change, since an unknown day
    /// </summary>
    public DateOnly? EffectiveDate { get; set; }
    public string? DepartmentName { get; set; }
    public string? PositionTitle { get; set; }
    public string? ManagerName { get; set; }
    public string EmploymentStatus { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;
    public decimal? Salary { get; set; }
    public string? SalaryCurrency { get; set; }
}
