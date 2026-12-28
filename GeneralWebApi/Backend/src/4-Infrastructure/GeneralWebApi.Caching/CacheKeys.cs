namespace GeneralWebApi.Caching;

/// <summary>
/// Keys of cached data that is removed by more than one service
/// </summary>
public static class CacheKeys
{
    /// <summary>First page of the department selects</summary>
    public const string DepartmentLookup = "departments:lookup";

    /// <summary>First page of the position selects; contains department names</summary>
    public const string PositionLookup = "positions:lookup";

    /// <summary>Number of employees without any filter</summary>
    public const string EmployeeCount = "employees:count";

    /// <summary>Figures of the employee reports; not removed by changes, they expire after some minutes</summary>
    public const string EmployeeStatistics = "employees:statistics";

    /// <summary>Figures of the statistics page for one choice of filters; like the reports, not removed by changes</summary>
    public static string WorkforceTrend(int split, int? departmentId, string? city) =>
        $"employees:trend:{split}:{departmentId}:{city?.ToLowerInvariant()}";
}
