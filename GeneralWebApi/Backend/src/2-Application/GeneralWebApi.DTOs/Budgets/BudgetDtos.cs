namespace GeneralWebApi.DTOs.Budgets;

/// <summary>
/// The budget of a year and what the employees cost in it
/// </summary>
public class BudgetDto
{
    public int Year { get; set; }

    /// <summary>
    /// Null if there is no budget for this year yet
    /// </summary>
    public decimal? Total { get; set; }

    /// <summary>
    /// Null without a budget and without any salary
    /// </summary>
    public string? Currency { get; set; }

    /// <summary>
    /// Sent back with a change, so that nobody overwrites the change of someone else. 0 without a budget
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// How many months have begun, 0 to 12. The costs of the others are expected: they go on like today
    /// </summary>
    public int MonthsBegun { get; set; }

    /// <summary>
    /// Estimate of what the company pays on top of the salaries, already in <see cref="DepartmentCostDto.Contributions"/>
    /// </summary>
    public int ContributionPercent { get; set; }

    public List<DepartmentCostDto> Departments { get; set; } = [];
}

/// <summary>
/// One value for every month
/// </summary>
public class DepartmentCostDto
{
    /// <summary>
    /// Null for the employees without a department
    /// </summary>
    public int? DepartmentId { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Was deleted: it keeps its past, but gets no new budget
    /// </summary>
    public bool IsDeleted { get; set; }
    public decimal[] Budget { get; set; } = new decimal[12];
    public decimal[] Salaries { get; set; } = new decimal[12];
    public decimal[] Contributions { get; set; } = new decimal[12];
    public decimal[] Benefits { get; set; } = new decimal[12];
}

public class SaveBudgetDto
{
    public decimal Total { get; set; }
    public int Version { get; set; }

    /// <summary>
    /// All departments that have a part of it
    /// </summary>
    public List<SaveDepartmentBudgetDto> Departments { get; set; } = [];
}

/// <param name="Months">Twelve amounts</param>
public record SaveDepartmentBudgetDto(int DepartmentId, decimal[] Months);

/// <summary>
/// Without the costs: the answer of a change goes into the audit log, and a department can be one person
/// </summary>
public record BudgetSavedDto(int Year, int Version);
