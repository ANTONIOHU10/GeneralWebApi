namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>A part of a document, short enough to be found and given to a model</summary>
public record Passage(Policy Policy, string Heading, string Text);
