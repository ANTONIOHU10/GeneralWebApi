namespace GeneralWebApi.DTOs.Leave;

public class LeaveRequestDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    /// <summary>
    /// Morning or Afternoon for half a day, null for whole days
    /// </summary>
    public string? DayPart { get; set; }
    public decimal WorkingDays { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }

    /// <summary>
    /// For the person who decides: annual leave left in that year with this request approved. Null for other types.
    /// </summary>
    public decimal? DaysLeft { get; set; }
}

/// <summary>
/// Leave of the current user
/// </summary>
public class MyLeaveDto
{
    /// <summary>
    /// False when the account is not linked to an employee: it cannot request leave
    /// </summary>
    public bool HasEmployee { get; set; }
    public List<LeaveRequestDto> Requests { get; set; } = [];

    /// <summary>
    /// Annual leave of this year and the next one
    /// </summary>
    public List<LeaveBalanceDto> Balances { get; set; } = [];

    /// <summary>
    /// Days that are not counted as leave, from last year to the next one
    /// </summary>
    public List<HolidayDto> Holidays { get; set; } = [];
}

public class HolidayDto
{
    public DateOnly Date { get; set; }

    /// <summary>
    /// Of a national holiday, to translate its name; null for one of the company, which has a name
    /// </summary>
    public string? Key { get; set; }
    public string? Name { get; set; }
}

public class LeaveBalanceDto
{
    public int Year { get; set; }
    public int EntitledDays { get; set; }
    public decimal UsedDays { get; set; }
    public decimal PendingDays { get; set; }

    /// <summary>
    /// What can still be requested: without the used and the pending days
    /// </summary>
    public decimal RemainingDays { get; set; }
}

public class CreateLeaveRequestDto
{
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>
    /// Morning or Afternoon for half a day, only when both dates are the same
    /// </summary>
    public string? DayPart { get; set; }
    public string? Reason { get; set; }
}

public class RejectLeaveRequestDto
{
    public string Reason { get; set; } = string.Empty;
}
