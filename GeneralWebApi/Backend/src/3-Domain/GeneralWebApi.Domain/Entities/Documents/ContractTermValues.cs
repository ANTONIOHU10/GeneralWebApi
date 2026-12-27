namespace GeneralWebApi.Domain.Entities.Documents;

/// <summary>
/// Reasons (causali) of a fixed term, D.Lgs. 81/2015 art. 19 c. 1
/// </summary>
public static class FixedTermReasons
{
    /// <summary>A case of the collective agreement (letter a)</summary>
    public const string CollectiveAgreement = "CollectiveAgreement";

    /// <summary>Technical, organizational or production needs that employer and employee agree on (letter b)</summary>
    public const string OwnNeeds = "OwnNeeds";

    /// <summary>In place of other employees (letter b-bis)</summary>
    public const string Replacement = "Replacement";

    public static readonly string[] All = [CollectiveAgreement, OwnNeeds, Replacement];
}

public static class ContractProbationUnits
{
    /// <summary>Days of actual work</summary>
    public const string Days = "Days";
    public const string Months = "Months";

    public static readonly string[] All = [Days, Months];
}
