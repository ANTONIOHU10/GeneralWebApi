namespace GeneralWebApi.Application.Configuration;

/// <summary>
/// Defaults. What applies is in <see cref="CompanySettings"/>
/// </summary>
public class LeaveSettings
{
    public const string SectionName = "Leave";

    /// <summary>
    /// Annual leave per year. A change only applies to balances that are not created yet.
    /// </summary>
    public int AnnualDays { get; set; } = 20;
}
