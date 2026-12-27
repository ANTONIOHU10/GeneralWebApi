namespace GeneralWebApi.DTOs.Contract;

public class CreateContractDto : IContractTerms
{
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

    /// <summary>Extensions (proroghe) before the contract was added here</summary>
    public int ExtensionCount { get; set; }
    
    // Approval settings (optional - if provided, contract will be automatically submitted for approval)
    public bool SubmitForApproval { get; set; } = false;
    public string? ApprovalComments { get; set; }
    public List<ApprovalStepDto>? ApprovalSteps { get; set; }
}

public class ApprovalStepDto
{
    public int StepOrder { get; set; }
    public string StepName { get; set; } = string.Empty;
    public string? ApproverUserId { get; set; }
    public string? ApproverUserName { get; set; }
    public string? ApproverRole { get; set; }
}





