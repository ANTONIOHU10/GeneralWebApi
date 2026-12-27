using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Onboarding;

public static class ChecklistResponsibles
{
    /// <summary>
    /// Admins and managers
    /// </summary>
    public const string HR = "HR";

    /// <summary>
    /// The direct manager of the employee, whatever the role of the account is
    /// </summary>
    public const string Manager = "Manager";
    public static readonly string[] All = [HR, Manager];
}

public class ChecklistItem : BaseEntity
{
    public int ChecklistId { get; set; }

    /// <summary>
    /// Item of the template, translated by the frontend. Null for an item that somebody added
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// Text of an added item
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// See <see cref="ChecklistResponsibles"/>
    /// </summary>
    public string Responsible { get; set; } = ChecklistResponsibles.HR;
    public DateOnly DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int? CompletedByUserId { get; set; }

    /// <summary>
    /// When those responsible were told that it is due. They are told once
    /// </summary>
    public DateTime? RemindedAt { get; set; }

    // Navigation
    public Checklist Checklist { get; set; } = null!;
}
