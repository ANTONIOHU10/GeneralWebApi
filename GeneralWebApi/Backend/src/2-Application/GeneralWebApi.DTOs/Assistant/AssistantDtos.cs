using GeneralWebApi.DTOs.Leave;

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

    /// <summary>Why the leave cannot be requested. Without this and a proposal, the question did not say when.</summary>
    public string? Problem { get; set; }
}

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
