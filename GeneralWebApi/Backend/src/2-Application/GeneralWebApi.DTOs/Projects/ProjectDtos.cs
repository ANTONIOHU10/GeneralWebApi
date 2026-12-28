namespace GeneralWebApi.DTOs.Projects;

/// <summary>
/// A project and what its employees cost, with the estimated contributions
/// </summary>
public class ProjectDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal Budget { get; set; }
    public string Currency { get; set; } = string.Empty;
    public int EmployeeCount { get; set; }

    /// <summary>
    /// Until the end of the present month
    /// </summary>
    public decimal CostSoFar { get; set; }

    /// <summary>
    /// Until the end of the project, if everything goes on like today
    /// </summary>
    public decimal ExpectedCost { get; set; }

    /// <summary>
    /// Sent back with a change, so that nobody overwrites the change of someone else
    /// </summary>
    public int Version { get; set; }
}

public class ProjectDetailDto : ProjectDto
{
    /// <summary>
    /// How many months of the project have begun. The costs of the others are expected
    /// </summary>
    public int MonthsBegun { get; set; }
    public int ContributionPercent { get; set; }

    // One value for every month, from that of the start
    public decimal[] Salaries { get; set; } = [];
    public decimal[] Contributions { get; set; } = [];
    public decimal[] Benefits { get; set; } = [];
    public List<ProjectAssignmentDto> Assignments { get; set; } = [];
}

public class ProjectAssignmentDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public int Percent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>
    /// For the whole period, with what is expected
    /// </summary>
    public decimal ExpectedCost { get; set; }
    public int Version { get; set; }
}

public class SaveProjectDto
{
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal Budget { get; set; }
    public int Version { get; set; }
}

public class SaveProjectAssignmentDto
{
    /// <summary>
    /// The project and the employee are only read when it is new
    /// </summary>
    public int ProjectId { get; set; }
    public int EmployeeId { get; set; }
    public int Percent { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int Version { get; set; }
}

/// <summary>
/// Without names and costs: the answer of a change goes into the audit log
/// </summary>
public record ProjectSavedDto(int Id);
