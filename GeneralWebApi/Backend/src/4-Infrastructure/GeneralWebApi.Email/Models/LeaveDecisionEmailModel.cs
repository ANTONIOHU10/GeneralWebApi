namespace GeneralWebApi.Email.Models;

/// <summary>
/// View model for the email about approved, rejected or cancelled leave
/// </summary>
public class LeaveDecisionEmailModel
{
    public string RecipientName { get; set; } = string.Empty;

    /// <summary>
    /// approved, rejected or cancelled
    /// </summary>
    public string Decision { get; set; } = string.Empty;

    public string Period { get; set; } = string.Empty;
    public string WorkingDays { get; set; } = string.Empty;
    public string? Reason { get; set; }

    // Set by the email service
    public string LeaveLink { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
}
