namespace GeneralWebApi.DTOs.Leave;

/// <summary>What would be requested</summary>
public class LeavePreviewDto
{
    /// <summary>Confirms it, once and for a short time</summary>
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? DayPart { get; set; }
    public decimal WorkingDays { get; set; }
    public string? Reason { get; set; }

    /// <summary>Annual leave of the year after this request, null for other types</summary>
    public decimal? DaysLeft { get; set; }
}
