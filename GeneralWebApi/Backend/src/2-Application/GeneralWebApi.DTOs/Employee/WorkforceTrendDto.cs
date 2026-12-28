namespace GeneralWebApi.DTOs.Employee;

public enum WorkforceSplit
{
    None,
    Department,
    EmploymentType,
    City,

    /// <summary>Only has the benefits: an employee can have several types</summary>
    BenefitType
}

/// <param name="City">Only for those who may see addresses</param>
public record WorkforceTrendFilter(WorkforceSplit Split, int? DepartmentId, string? City);

/// <summary>
/// Figures of the last 36 months: at most 24 are shown, and compared with the year before.
/// They are sums that can be added up, so that the page can show months, quarters and ratios without asking again
/// </summary>
public class WorkforceTrendDto
{
    /// <summary>
    /// When the figures were calculated: they are kept in the cache for some minutes
    /// </summary>
    public DateTime GeneratedAt { get; set; }

    /// <summary>
    /// The first month. The last one is the current month, counted until today
    /// </summary>
    public int FirstYear { get; set; }
    public int FirstMonth { get; set; }

    /// <summary>
    /// The most frequent currency. Salaries in others are left out, because they cannot be added
    /// </summary>
    public string? SalaryCurrency { get; set; }

    public List<WorkforceTrendGroupDto> Groups { get; set; } = [];
}

/// <summary>
/// One value per month
/// </summary>
public class WorkforceTrendGroupDto
{
    /// <summary>
    /// Empty when the employees have no value, and for the group of the others
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Place among the largest groups of the whole company, which no filter changes. Null for all others together
    /// </summary>
    public int? Rank { get; set; }

    /// <summary>
    /// Employed at the end of the month. One value more than the others: the first one is before the first month
    /// </summary>
    public int[] Headcount { get; set; } = [];
    public int[] Hires { get; set; } = [];
    public int[] Leavers { get; set; } = [];

    // Null when the user may not see leave, salaries, benefits and contracts

    /// <summary>
    /// Approved working days, in the month in which the leave starts
    /// </summary>
    public decimal[]? LeaveDays { get; set; }

    /// <summary>
    /// Yearly salaries at the end of the month, and how many employees they belong to
    /// </summary>
    public decimal[]? SalarySum { get; set; }
    public int[]? SalaryCount { get; set; }

    public int[]? EndingContracts { get; set; }

    /// <summary>
    /// Bonuses, allowances and others besides the salary, in the same currency
    /// </summary>
    public decimal[]? Benefits { get; set; }
}
