using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Leave;

/// <summary>
/// Annual leave of an employee in one year. Days that are not used are not carried over.
/// </summary>
public class LeaveBalance : BaseEntity
{
    public int EmployeeId { get; set; }
    public int Year { get; set; }
    public int EntitledDays { get; set; }

    // Days of approved requests; pending ones are not included
    public decimal UsedDays { get; set; }

    // Navigation
    public Employee Employee { get; set; } = null!;
}
