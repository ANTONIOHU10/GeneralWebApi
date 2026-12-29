namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>A document of the company that the assistant can search</summary>
/// <param name="Access">Who can read it: all, or only manager</param>
/// <param name="ValidUntil">Last day of a version that was replaced</param>
public record Policy(string Id, string Title, string Access, DateOnly? ValidUntil, string Text)
{
    public const string ForAll = "all", ForManagers = "manager";

    /// <summary>Every search must ask this before it looks at the text</summary>
    public bool CanBeFound(string role, DateOnly today) =>
        (Access == ForAll || role == ForManagers) && (ValidUntil == null || ValidUntil >= today);
}
