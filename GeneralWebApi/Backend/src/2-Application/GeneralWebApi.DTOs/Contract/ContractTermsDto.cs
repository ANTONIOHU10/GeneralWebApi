namespace GeneralWebApi.DTOs.Contract;

/// <summary>
/// Terms to check before they are saved
/// </summary>
public class ContractTermsDto : IContractTerms
{
    /// <summary>Null for a new contract</summary>
    public int? Id { get; set; }
    public int EmployeeId { get; set; }
    public string ContractType { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? CollectiveAgreement { get; set; }
    public string? JobLevel { get; set; }
    public int? ProbationLength { get; set; }
    public string? ProbationUnit { get; set; }
    public string? FixedTermReason { get; set; }
    public string? FixedTermReasonDetails { get; set; }
    public bool IsSeasonal { get; set; }
    public int? ExtensionCount { get; set; }
}

/// <param name="Code">Text of the frontend in contracts.issues</param>
/// <param name="IsError">False when a collective agreement can allow it, so that it only needs attention</param>
/// <param name="Values">For the text</param>
public record ContractTermIssue(string Code, bool IsError, Dictionary<string, string> Values);
