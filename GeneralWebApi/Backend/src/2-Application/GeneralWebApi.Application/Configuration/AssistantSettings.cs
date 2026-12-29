namespace GeneralWebApi.Application.Configuration;

/// <summary>How the assistant searches the passages for an answer</summary>
public enum SearchStrategy
{
    /// <summary>By meaning, also in another language</summary>
    Vectors,

    /// <summary>By the same words (BM25); needs no model</summary>
    Keywords,

    /// <summary>Both, joined with RRF</summary>
    Hybrid
}

/// <summary>Who writes the answers</summary>
public enum AnswerProvider
{
    /// <summary>No model: repeats the first passage</summary>
    Simulated,

    Claude,

    /// <summary>OpenAI and every service with the same API, also on this computer (Ollama)</summary>
    OpenAiCompatible
}

public class AnswerSettings
{
    public AnswerProvider Provider { get; set; } = AnswerProvider.Simulated;
    public ClaudeSettings Claude { get; set; } = new();
    public OpenAiCompatibleSettings OpenAiCompatible { get; set; } = new();

    /// <summary>What the chosen provider needs is there; the others are not checked</summary>
    public bool IsComplete() => Provider switch
    {
        AnswerProvider.Claude => !string.IsNullOrWhiteSpace(Claude.Model),
        AnswerProvider.OpenAiCompatible => !string.IsNullOrWhiteSpace(OpenAiCompatible.Model)
            && Uri.TryCreate(OpenAiCompatible.Address, UriKind.Absolute, out var address) && address.Scheme is "http" or "https",
        _ => true
    };
}

public class ClaudeSettings
{
    public string Model { get; set; } = string.Empty;
}

public class OpenAiCompatibleSettings
{
    /// <summary>Without /chat/completions</summary>
    public string Address { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;
}

/// <summary>Technical settings of the assistant. Folders can be relative to the folder of the API.</summary>
public class AssistantSettings
{
    public const string SectionName = "Assistant";
    public const int MaxPassages = 10;

    public SearchStrategy Search { get; set; } = SearchStrategy.Vectors;

    /// <summary>How many passages an answer is based on</summary>
    public int Passages { get; set; } = 5;

    /// <summary>The first policies of a new database, as Markdown files. Later admins change them on the page.</summary>
    public string DocumentsFolder { get; set; } = string.Empty;

    /// <summary>The embedding model, not needed for Keywords</summary>
    public string ModelFolder { get; set; } = string.Empty;

    public AnswerSettings Answers { get; set; } = new();
}
