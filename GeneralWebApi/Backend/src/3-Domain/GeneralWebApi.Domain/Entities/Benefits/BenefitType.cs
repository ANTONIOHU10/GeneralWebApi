using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Benefits;

/// <summary>
/// Something that employees get besides the salary. Admins add their own; one that is not active
/// stays with those who have it, but cannot be given anymore
/// </summary>
public class BenefitType : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Only for the types that come with the application, whose name the frontend translates. A new name removes it
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// See <see cref="BenefitKinds"/>. Never changes, because it says what the stored amounts mean
    /// </summary>
    public string Kind { get; set; } = BenefitKinds.OneTime;
}

public static class BenefitKinds
{
    /// <summary>Paid once, on a day</summary>
    public const string OneTime = "OneTime";

    /// <summary>The same amount every month, from a day until another</summary>
    public const string Monthly = "Monthly";

    /// <summary>A number of pieces in a month, such as meal vouchers. The amount is for one of them</summary>
    public const string Units = "Units";

    public static readonly string[] All = [OneTime, Monthly, Units];
}
