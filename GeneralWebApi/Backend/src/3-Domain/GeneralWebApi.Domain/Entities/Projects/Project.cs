using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Projects;

/// <summary>
/// Work with a start, an end and a budget for the employees who do it
/// </summary>
public class Project : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>
    /// For the whole time, not for a year
    /// </summary>
    public decimal Budget { get; set; }

    /// <summary>
    /// The most frequent currency of the salaries when it was created. Costs in others are not compared with it
    /// </summary>
    public string Currency { get; set; } = string.Empty;

    // Navigation
    public ICollection<ProjectAssignment> Assignments { get; set; } = [];
}

/// <summary>
/// The part of the working time that an employee gives to a project. On no day more than 100 % for all projects
/// </summary>
public class ProjectAssignment : BaseEntity
{
    public int ProjectId { get; set; }
    public int EmployeeId { get; set; }

    /// <summary>
    /// 1 to 100
    /// </summary>
    public int Percent { get; set; }

    /// <summary>
    /// Both days count and are within the project
    /// </summary>
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    // Navigation
    public Project Project { get; set; } = null!;
    public Employee Employee { get; set; } = null!;

    /// <summary>
    /// The highest sum on a day of the period
    /// </summary>
    public static int GetHighestPercent(IReadOnlyCollection<ProjectAssignment> assignments, DateOnly from, DateOnly until)
    {
        // The sum grows only on a day on which one begins
        var days = assignments.Select(a => a.StartDate).Where(d => d > from && d <= until).Append(from);
        return days.Max(day => assignments.Where(a => a.StartDate <= day && a.EndDate >= day).Sum(a => a.Percent));
    }
}
