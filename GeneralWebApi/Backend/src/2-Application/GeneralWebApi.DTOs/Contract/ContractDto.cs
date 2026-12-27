namespace GeneralWebApi.DTOs.Contract;

public class ContractDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public string? DepartmentName { get; set; } // Only filled for expiring and expired contracts
    public string ContractType { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = string.Empty;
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
    public int ExtensionCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}





