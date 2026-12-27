namespace GeneralWebApi.Application.Configuration;

public class LeaveSettings
{
    public const string SectionName = "Leave";

    /// <summary>
    /// Annual leave per year. A change only applies to balances that are not created yet.
    /// </summary>
    public int AnnualDays { get; set; } = 20;
}
