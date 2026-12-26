namespace GeneralWebApi.DTOs.Employee;

/// <summary>
/// Employee in the organization chart, with the people around
/// </summary>
public class EmployeeHierarchyDto
{
    public int Id { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string EmployeeNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PositionTitle { get; set; }
    public string? DepartmentName { get; set; }
    public string? Avatar { get; set; }
    public bool IsManager { get; set; }
    public string EmploymentStatus { get; set; } = string.Empty;

    /// <summary>
    /// Number of active employees who report directly to this one
    /// </summary>
    public int DirectReportCount { get; set; }

    public int? ManagerId { get; set; }

    /// <summary>
    /// Top of the manager chain, null when the employee has no manager. Only set on the requested employee.
    /// </summary>
    public int? TopManagerId { get; set; }

    /// <summary>
    /// Direct manager with the whole team as subordinates, and the manager above
    /// </summary>
    public EmployeeHierarchyDto? Manager { get; set; }

    /// <summary>
    /// Direct reports, without their own subordinates
    /// </summary>
    public List<EmployeeHierarchyDto> Subordinates { get; set; } = new();

    /// <summary>
    /// Full name for display
    /// </summary>
    public string FullName => $"{FirstName} {LastName}";
}

