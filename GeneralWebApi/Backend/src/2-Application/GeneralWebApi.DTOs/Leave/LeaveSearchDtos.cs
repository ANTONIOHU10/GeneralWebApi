namespace GeneralWebApi.DTOs.Leave;

/// <summary>
/// One page of a list of leave
/// </summary>
public class LeaveListDto
{
    /// <summary>
    /// Part of the name of the employee
    /// </summary>
    public string? SearchTerm { get; set; }

    /// <summary>
    /// employeeName, type, startDate (default), workingDays or status
    /// </summary>
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; }

    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class LeaveSearchDto : LeaveListDto
{
    public string? Type { get; set; }
    public string? Status { get; set; }

    /// <summary>
    /// Leave with at least one day in the period; each end can be left open
    /// </summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

/// <summary>
/// Only what the table shows: the query reads these columns and not the whole request and employee
/// </summary>
public class LeaveSearchRowDto
{
    public int Id { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? DayPart { get; set; }
    public decimal WorkingDays { get; set; }
    public string Status { get; set; } = string.Empty;
}
