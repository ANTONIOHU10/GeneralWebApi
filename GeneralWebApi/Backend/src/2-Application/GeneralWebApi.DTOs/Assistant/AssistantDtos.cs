using GeneralWebApi.DTOs.Benefits;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.DTOs.Leave;
using GeneralWebApi.DTOs.Onboarding;
using GeneralWebApi.DTOs.Projects;
using GeneralWebApi.DTOs.Task;

namespace GeneralWebApi.DTOs.Assistant;

public class AskAssistantDto
{
    public string Question { get; set; } = string.Empty;

    /// <summary>Only for admins: Vectors, Keywords or Hybrid instead of the configured search</summary>
    public string? Search { get; set; }

    /// <summary>Only for admins: how many passages instead of the configured number</summary>
    public int? Passages { get; set; }

    /// <summary>Only for admins: no answer, to compare searches without paying a model</summary>
    public bool OnlySearch { get; set; }
}

public class AssistantAnswerDto
{
    /// <summary>Null when the documents do not have the answer</summary>
    public string? Answer { get; set; }

    /// <summary>The answer was not written by a model</summary>
    public bool Simulated { get; set; }

    /// <summary>The passages that the answer is based on</summary>
    public List<AssistantPassageDto> Sources { get; set; } = [];

    /// <summary>Data of the user, when the question was about it. No model has read it.</summary>
    public List<AssistantToolResultDto> ToolResults { get; set; } = [];

    /// <summary>How the answer was found, only for admins</summary>
    public AssistantRunDto? Run { get; set; }
}

/// <summary>What one tool found: which of the lists is there depends on the tool</summary>
public class AssistantToolResultDto
{
    public string Tool { get; set; } = string.Empty;

    /// <summary>False when the account is not linked to an employee, so there is no data</summary>
    public bool HasEmployee { get; set; }

    public List<LeaveBalanceDto>? Balances { get; set; }

    /// <summary>The latest ones</summary>
    public List<LeaveRequestDto>? Requests { get; set; }

    /// <summary>Also those that are not in the list</summary>
    public int TotalRequests { get; set; }

    /// <summary>The filters of the requests that the model chose, null for all</summary>
    public string? Status { get; set; }
    public string? Type { get; set; }
    public int? Year { get; set; }

    /// <summary>Leave that is requested only when the user confirms it</summary>
    public LeavePreviewDto? Proposal { get; set; }

    /// <summary>Why the leave cannot be requested. Without this and a proposal, the question did not say when, or with <see cref="To"/> not from when.</summary>
    public string? Problem { get; set; }

    /// <summary>The days that the lists are limited to, null for no limit. Only <see cref="To"/> for leave without a first day</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    /// <summary>The department that was found, or the text for which none was found</summary>
    public string? Department { get; set; }

    /// <summary>Null for the whole company</summary>
    public int? DepartmentId { get; set; }

    /// <summary>Departments to choose from, when the named one was not found or could be more than one</summary>
    public List<string>? DepartmentNames { get; set; }

    /// <summary>The months that are known; the page takes those of <see cref="Year"/>. One group without <see cref="GroupBy"/></summary>
    public WorkforceTrendDto? Statistics { get; set; }

    /// <summary>Department, EmploymentType or City, null for one group</summary>
    public string? GroupBy { get; set; }

    /// <summary>This person may not see what the question asks for</summary>
    public bool IsPrivate { get; set; }

    public List<EmployeeDirectoryRowDto>? People { get; set; }
    public EmployeeMissingDataDto? MissingData { get; set; }

    public AssistantBudgetDto? Budget { get; set; }
    public List<ProjectDto>? Projects { get; set; }
    public List<EmployeeBenefitDto>? Benefits { get; set; }
    public List<TaskListDto>? Tasks { get; set; }
    public List<LeaveSearchRowDto>? TeamLeave { get; set; }
    public List<ChecklistDto>? Checklists { get; set; }

    /// <summary>How many there are of these, also those that are not in the list</summary>
    public int Total { get; set; }

    /// <summary>A task that is created only when the user confirms it</summary>
    public TaskProposalDto? Task { get; set; }

    /// <summary>The names of the tools that this person has, when the answer is what the assistant can do</summary>
    public List<string>? Abilities { get; set; }
}

public class AssistantBudgetDto
{
    /// <summary>False when there is no budget for the year: then there are only costs</summary>
    public bool Exists { get; set; }
    public string? Currency { get; set; }
    public int ContributionPercent { get; set; }

    /// <summary>First the company, then the departments with the least left. Only one when the question names it.</summary>
    public List<AssistantBudgetRowDto> Rows { get; set; } = [];
}

/// <param name="Kind">Company, Department or NoDepartment</param>
/// <param name="CostSoFar">Until the end of the present month</param>
/// <param name="ExpectedCost">The whole year</param>
public record AssistantBudgetRowDto(string Kind, string Name, decimal Budget, decimal CostSoFar, decimal ExpectedCost);

/// <param name="Id">Confirms it, once and for a short time</param>
public record TaskProposalDto(string Id, string Title, DateOnly? DueDate);

public class AssistantRunDto
{
    public string Search { get; set; } = string.Empty;

    /// <summary>Everything that was found, best first</summary>
    public List<AssistantPassageDto> Passages { get; set; } = [];
}

public class AssistantPassageDto
{
    public string Document { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Heading { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}
