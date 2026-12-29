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

/// <summary>Technical settings of the assistant. Folders can be relative to the folder of the API.</summary>
public class AssistantSettings
{
    public const string SectionName = "Assistant";
    public const int MaxPassages = 10;

    public SearchStrategy Search { get; set; } = SearchStrategy.Vectors;

    /// <summary>How many passages an answer is based on</summary>
    public int Passages { get; set; } = 5;

    /// <summary>The policies, as Markdown files. Empty: there is no assistant.</summary>
    public string DocumentsFolder { get; set; } = string.Empty;

    /// <summary>The embedding model, not needed for Keywords</summary>
    public string ModelFolder { get; set; } = string.Empty;
}
