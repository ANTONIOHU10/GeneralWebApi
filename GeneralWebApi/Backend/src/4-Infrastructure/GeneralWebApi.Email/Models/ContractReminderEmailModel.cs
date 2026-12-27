namespace GeneralWebApi.Email.Models;

/// <summary>
/// View model for the email about contracts to renew
/// </summary>
public class ContractReminderEmailModel
{
    public string RecipientName { get; set; } = string.Empty;
    public List<ContractReminderLine> Contracts { get; set; } = [];

    /// <summary>
    /// How many more there are than the listed ones
    /// </summary>
    public int MoreCount { get; set; }

    // Set by the email service
    public string ContractsLink { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
}

public class ContractReminderLine
{
    public int ContractId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
}
