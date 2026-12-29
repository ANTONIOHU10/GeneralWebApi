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

    /// <summary>How the answer was found, only for admins</summary>
    public AssistantRunDto? Run { get; set; }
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
