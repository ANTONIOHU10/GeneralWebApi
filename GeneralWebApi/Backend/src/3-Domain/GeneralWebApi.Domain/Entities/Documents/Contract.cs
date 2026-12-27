using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Documents;

public class Contract : BaseEntity
{
    public int EmployeeId { get; set; }
    public string ContractType { get; set; } = string.Empty; // Indefinite, Fixed, PartTime
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = "Active"; // Active, Expired, Terminated
    public decimal? Salary { get; set; }
    public string? Notes { get; set; }
    public DateTime? RenewalReminderDate { get; set; }

    /// <summary>
    /// Null as long as nobody was reminded, and again when the end or the reminder day changes
    /// </summary>
    public DateTime? RenewalReminderSentAt { get; set; }

    /// <summary>
    /// National collective agreement (CCNL) and the level (livello) in it
    /// </summary>
    public string? CollectiveAgreement { get; set; }
    public string? JobLevel { get; set; }

    public int? ProbationLength { get; set; }
    public string? ProbationUnit { get; set; } // ContractProbationUnits

    /// <summary>
    /// Reason (causale) of a fixed term, one of <see cref="FixedTermReasons"/>
    /// </summary>
    public string? FixedTermReason { get; set; }
    public string? FixedTermReasonDetails { get; set; }

    /// <summary>
    /// Seasonal work has no maximum length and needs no reason
    /// </summary>
    public bool IsSeasonal { get; set; }

    /// <summary>
    /// How often the end of this contract was moved later (proroghe)
    /// </summary>
    public int ExtensionCount { get; set; }

    #region navigation properties
    public Employee Employee { get; set; } = null!;
    #endregion
}