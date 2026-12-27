using static GeneralWebApi.Domain.Entities.Onboarding.ChecklistResponsibles;

namespace GeneralWebApi.Domain.Entities.Onboarding;

/// <summary>
/// Items of a new checklist. Their texts are in the frontend (onboarding.items in assets/i18n):
/// a new key needs a text in every language
/// </summary>
public static class ChecklistTemplates
{
    /// <param name="Days">Days after the first or last day of work, negative before it</param>
    public record Item(string Key, string Responsible, int Days);

    private static readonly Item[] Onboarding =
    [
        new("contract", HR, -7),
        new("hiringNotice", HR, -1), // The authorities must know the day before (UniLav)
        new("equipment", Manager, -1),
        new("account", HR, 0),
        new("documents", HR, 0),
        new("privacyNotice", HR, 0),
        new("welcome", Manager, 0),
        new("safetyTraining", HR, 0),
        new("firstReview", Manager, 30)
    ];

    private static readonly Item[] Offboarding =
    [
        new("handover", Manager, -5),
        new("remainingLeave", HR, -5),
        new("exitInterview", HR, -3),
        new("equipmentReturn", Manager, 0),
        new("accessRemoval", HR, 0),
        new("leavingNotice", HR, 5), // The authorities must know within five days (UniLav)
        new("finalPay", HR, 30)
    ];

    public static IReadOnlyList<Item> For(string kind) => kind switch
    {
        ChecklistKinds.Onboarding => Onboarding,
        ChecklistKinds.Offboarding => Offboarding,
        _ => throw new ArgumentException($"The kind must be one of: {string.Join(", ", ChecklistKinds.All)}")
    };
}
