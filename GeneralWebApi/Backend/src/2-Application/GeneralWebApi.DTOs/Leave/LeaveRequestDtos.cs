namespace GeneralWebApi.DTOs.Leave;

public class LeaveRequestDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int WorkingDays { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }

    /// <summary>
    /// For the person who decides: annual leave left in that year with this request approved. Null for other types.
    /// </summary>
    public int? DaysLeft { get; set; }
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
}

public class LeaveBalanceDto
{
    public int Year { get; set; }
    public int EntitledDays { get; set; }
    public int UsedDays { get; set; }
    public int PendingDays { get; set; }

    /// <summary>
    /// What can still be requested: without the used and the pending days
    /// </summary>
    public int RemainingDays { get; set; }
}

public class CreateLeaveRequestDto
{
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? Reason { get; set; }
}

public class RejectLeaveRequestDto
{
    public string Reason { get; set; } = string.Empty;
}
