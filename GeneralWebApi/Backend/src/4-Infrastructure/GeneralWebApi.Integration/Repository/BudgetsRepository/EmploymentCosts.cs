namespace GeneralWebApi.Integration.Repository.BudgetsRepository;

/// <summary>
/// One row of the employment history, with the days of the employee
/// </summary>
internal sealed class EmploymentState
{
    public int EmployeeId { get; init; }
    public DateOnly? EffectiveDate { get; init; }
    public int? DepartmentId { get; init; }
    public string EmploymentStatus { get; init; } = string.Empty;
    public decimal? Salary { get; init; }
    public string? SalaryCurrency { get; init; }
    public DateTime HireDate { get; init; }
    public DateTime? TerminationDate { get; init; }
}

/// <summary>
/// The rules by which the budgets of departments and projects count salaries
/// </summary>
internal static class EmploymentCosts
{
    /// <summary>
    /// Who has one of these and no termination date left on a day nobody knows, and cannot be counted
    /// </summary>
    public static readonly string[] LeftStatuses = ["Terminated", "Inactive", "Retired"];

    /// <summary>
    /// The first and the last day count
    /// </summary>
    public static int GetWorkedDays(int year, int month, DateTime from, DateTime until)
    {
        var start = new DateTime(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        return Math.Max(((until < end ? until.Date : end) - (from > start ? from.Date : start)).Days + 1, 0);
    }

    /// <summary>
    /// A twelfth of the yearly salary, for the days of work in the month
    /// </summary>
    public static decimal GetPay(decimal salary, int year, int month, DateTime from, DateTime until) =>
        salary / 12 * GetWorkedDays(year, month, from, until) / DateTime.DaysInMonth(year, month);

    /// <param name="changes">Of one employee, the first row, without a day, before all others</param>
    /// <param name="lastDay">The greatest date for who has not left</param>
    /// <returns>False if nobody knows when the employee left</returns>
    public static bool TryGetLastDay(List<EmploymentState> changes, out DateTime lastDay)
    {
        var latest = changes[^1];
        lastDay = latest.TerminationDate ?? DateTime.MaxValue.Date;
        if (latest.TerminationDate != null || !LeftStatuses.Contains(latest.EmploymentStatus))
            return true;

        // The day on which the status changed, if it is known
        var stayed = changes.FindLastIndex(c => !LeftStatuses.Contains(c.EmploymentStatus));
        if (changes[stayed + 1].EffectiveDate is not DateOnly left)
            return false;
        lastDay = left.ToDateTime(TimeOnly.MinValue);
        return true;
    }

    /// <summary>
    /// The salary and the department at the end of the month, or on the last day of work
    /// </summary>
    public static EmploymentState GetState(List<EmploymentState> changes, int year, int month, DateTime lastDay)
    {
        var end = new DateTime(year, month, DateTime.DaysInMonth(year, month));
        var day = DateOnly.FromDateTime(lastDay < end ? lastDay : end);
        return changes.FindLast(c => c.EffectiveDate == null || c.EffectiveDate <= day) ?? changes[0];
    }
}
