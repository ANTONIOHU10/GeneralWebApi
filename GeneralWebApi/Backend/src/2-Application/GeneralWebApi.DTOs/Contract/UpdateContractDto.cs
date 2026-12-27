namespace GeneralWebApi.DTOs.Contract;

public class UpdateContractDto : IContractTerms
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string ContractType { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = "Active";
    public decimal? Salary { get; set; }
    public string Notes { get; set; } = string.Empty;
    public DateTime? RenewalReminderDate { get; set; }
    public string? CollectiveAgreement { get; set; }
    public string? JobLevel { get; set; }
    public int? ProbationLength { get; set; }
    public string? ProbationUnit { get; set; }
    public string? FixedTermReason { get; set; }
    public string? FixedTermReasonDetails { get; set; }
    public bool IsSeasonal { get; set; }

    /// <summary>Null, or the value from before, counts by itself when an active contract ends later</summary>
    public int? ExtensionCount { get; set; }
}





