namespace GeneralWebApi.DTOs.Benefits;

public class BenefitTypeDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// For the types that come with the application, whose name the frontend translates
    /// </summary>
    public string? Key { get; set; }
    public string Kind { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    /// <summary>
    /// Employees have it, so it can only be deactivated
    /// </summary>
    public bool IsUsed { get; set; }
}

public record CreateBenefitTypeDto(string Name, string Kind);

/// <param name="Name">Null leaves it as it is</param>
public record UpdateBenefitTypeDto(string? Name, bool IsActive);

public class EmployeeBenefitDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int BenefitTypeId { get; set; }
    public string TypeName { get; set; } = string.Empty;
    public string? TypeKey { get; set; }
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// The whole amount, the amount of a month, or that of one piece
    /// </summary>
    public decimal Amount { get; set; }
    public int? Quantity { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }
    public int Version { get; set; }
}

public class SaveEmployeeBenefitDto
{
    /// <summary>
    /// Only read when it is new
    /// </summary>
    public int EmployeeId { get; set; }
    public int BenefitTypeId { get; set; }
    public decimal Amount { get; set; }
    public int? Quantity { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? Note { get; set; }

    /// <summary>
    /// The one that was read, to not overwrite the change of someone else
    /// </summary>
    public int Version { get; set; }
}
