namespace GeneralWebApi.DTOs.Contract;

/// <summary>
/// The terms that Italian law and the collective agreements care about
/// </summary>
public interface IContractTerms
{
    /// <summary>National collective agreement (CCNL)</summary>
    string? CollectiveAgreement { get; }

    /// <summary>Level (livello) in the collective agreement</summary>
    string? JobLevel { get; }

    int? ProbationLength { get; }
    string? ProbationUnit { get; }

    /// <summary>Reason (causale) of a fixed term, needed beyond 12 months</summary>
    string? FixedTermReason { get; }
    string? FixedTermReasonDetails { get; }
    bool IsSeasonal { get; }
}
