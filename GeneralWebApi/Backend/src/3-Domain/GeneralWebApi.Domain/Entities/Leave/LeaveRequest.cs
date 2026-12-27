using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Leave;

public class LeaveRequest : BaseEntity
{
    public int EmployeeId { get; set; }

    // See LeaveTypes
    public string Type { get; set; } = LeaveTypes.Annual;

    // Both days are included
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    // Without weekends; stored, so that later rule changes don't alter old requests
    public int WorkingDays { get; set; }

    public string? Reason { get; set; }

    // See LeaveStatuses
    public string Status { get; set; } = LeaveStatuses.Pending;

    // User ID of who approved, rejected or cancelled the request
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }

    // Navigation
    public Employee Employee { get; set; } = null!;

    /// <summary>
    /// Days from Monday to Friday in a period, first and last day included. Public holidays are not known.
    /// </summary>
    public static int CountWorkingDays(DateOnly start, DateOnly end)
    {
        var count = 0;
        for (var day = start; day <= end; day = day.AddDays(1))
        {
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                count++;
        }
        return count;
    }
}
