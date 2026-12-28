using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Budgets;

/// <summary>
/// What the company wants to spend for its employees in a year
/// </summary>
public class Budget : BaseEntity
{
    public int Year { get; set; }
    public decimal Total { get; set; }

    /// <summary>
    /// The most frequent currency of the salaries when it was created. Costs in others are not compared with it
    /// </summary>
    public string Currency { get; set; } = string.Empty;

    // Navigation
    public ICollection<DepartmentBudget> Departments { get; set; } = [];
}

/// <summary>
/// The part of a budget for one department in one month. There is no row without an amount
/// </summary>
public class DepartmentBudget
{
    public int BudgetId { get; set; }
    public int DepartmentId { get; set; }

    /// <summary>
    /// 1 to 12
    /// </summary>
    public int Month { get; set; }
    public decimal Amount { get; set; }

    // Navigation
    public Budget Budget { get; set; } = null!;
    public Department Department { get; set; } = null!;
}
