namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>A document of the company that the assistant can search</summary>
/// <param name="Access">Who can read it: all, or only manager</param>
/// <param name="ValidUntil">Last day of a version that was replaced</param>
public record Policy(string Id, string Title, string Access, DateOnly? ValidUntil, string Text);
