namespace GeneralWebApi.Domain.Entities.Settings;

/// <summary>
/// A rule of the company that an admin has changed. Without a row the default of the configuration applies
/// </summary>
public class SystemSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// ID of the user; the audit log has the earlier values
    /// </summary>
    public string UpdatedBy { get; set; } = string.Empty;
}
