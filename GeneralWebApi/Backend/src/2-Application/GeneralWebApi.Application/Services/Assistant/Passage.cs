namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>A part of a document, short enough to be found and given to a model</summary>
public record Passage(Policy Policy, string Heading, string Text)
{
    /// <summary>
    /// What a search reads. A passage alone often does not say what it is about: the one on the meal vouchers
    /// of Milan does not name the city, only the title of the document does.
    /// </summary>
    public string SearchText(bool withTitle) => withTitle ? $"{Policy.Title}. {Heading}. {Text}" : $"{Heading}. {Text}";
}
