using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Onboarding;

public static class ChecklistKinds
{
    public const string Onboarding = "Onboarding";
    public const string Offboarding = "Offboarding";
    public static readonly string[] All = [Onboarding, Offboarding];
}

/// <summary>
/// What has to be done when an employee starts or leaves. Finished when every item is done:
/// that is not stored, so two people who do the last items at the same time cannot leave it open
/// </summary>
public class Checklist : BaseEntity
{
    public int EmployeeId { get; set; }

    /// <summary>
    /// See <see cref="ChecklistKinds"/>
    /// </summary>
    public string Kind { get; set; } = ChecklistKinds.Onboarding;

    /// <summary>
    /// First or last day of work, from which the due dates are counted
    /// </summary>
    public DateOnly ReferenceDate { get; set; }

    // Navigation
    public Employee Employee { get; set; } = null!;
    public List<ChecklistItem> Items { get; set; } = [];

    public static Checklist Create(string kind, DateOnly referenceDate) => new()
    {
        Kind = kind,
        ReferenceDate = referenceDate,
        CreatedAt = DateTime.UtcNow,
        Items = ChecklistTemplates.For(kind).Select((item, index) => new ChecklistItem
        {
            Key = item.Key,
            Responsible = item.Responsible,
            DueDate = referenceDate.AddDays(item.Days),
            SortOrder = index,
            CreatedAt = DateTime.UtcNow
        }).ToList()
    };

    /// <summary>
    /// The first or last day changed: what is still to do moves with it
    /// </summary>
    public void MoveTo(DateOnly referenceDate)
    {
        var days = referenceDate.DayNumber - ReferenceDate.DayNumber;
        ReferenceDate = referenceDate;
        UpdatedAt = DateTime.UtcNow;
        foreach (var item in Items.Where(i => i.CompletedAt == null && !i.IsDeleted))
        {
            item.DueDate = item.DueDate.AddDays(days);
            item.RemindedAt = null;
        }
    }
}
