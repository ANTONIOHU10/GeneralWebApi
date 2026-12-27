namespace GeneralWebApi.DTOs.Onboarding;

public class ChecklistDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string Kind { get; set; } = string.Empty;
    public DateOnly ReferenceDate { get; set; }
    public List<ChecklistItemDto> Items { get; set; } = [];
}

public class ChecklistItemDto
{
    public int Id { get; set; }

    /// <summary>
    /// Item of the template, or null for one with a title of its own
    /// </summary>
    public string? Key { get; set; }
    public string? Title { get; set; }
    public string Responsible { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CompletedBy { get; set; }

    /// <summary>
    /// Whether the current user may mark it as done
    /// </summary>
    public bool CanComplete { get; set; }
}

public class ChecklistSearchDto
{
    /// <summary>
    /// Finished ones instead of those with something left to do
    /// </summary>
    public bool Completed { get; set; }
    public int? EmployeeId { get; set; }

    /// <summary>
    /// Name of the employee
    /// </summary>
    public string? SearchTerm { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public class StartChecklistDto
{
    public int EmployeeId { get; set; }
    public string Kind { get; set; } = string.Empty;
}

public class AddChecklistItemDto
{
    public string Title { get; set; } = string.Empty;
    public string Responsible { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
}

public class CompleteChecklistItemDto
{
    public bool Done { get; set; }
}

/// <summary>
/// Answer to every change. It ends up in the audit log, so it has no names; the ID of the employee
/// is what finds the entry again when their data is deleted
/// </summary>
public record ChecklistChangedDto(int Id, int EmployeeId);
