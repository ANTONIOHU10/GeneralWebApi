using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Base;

namespace GeneralWebApi.Domain.Entities.Benefits;

/// <summary>
/// What an employee gets besides the salary: gross, without taxes and contributions
/// </summary>
public class EmployeeBenefit : BaseEntity
{
    public int EmployeeId { get; set; }
    public int BenefitTypeId { get; set; }

    /// <summary>
    /// The whole amount, the amount of a month, or that of one piece, see <see cref="BenefitKinds"/>
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Only for pieces
    /// </summary>
    public int? Quantity { get; set; }

    /// <summary>
    /// The currency of the salary when it was added
    /// </summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>
    /// The day of the payment, or the first one of a monthly benefit
    /// </summary>
    public DateOnly StartDate { get; set; }

    /// <summary>
    /// Only for a monthly benefit. Null: until the employee leaves
    /// </summary>
    public DateOnly? EndDate { get; set; }

    /// <summary>
    /// For example the period and the goals of a performance bonus
    /// </summary>
    public string? Note { get; set; }

    // Navigation
    public Employee Employee { get; set; } = null!;
    public BenefitType BenefitType { get; set; } = null!;
}
