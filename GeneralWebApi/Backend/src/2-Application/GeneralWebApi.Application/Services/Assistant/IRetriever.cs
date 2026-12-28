namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>
/// What every search strategy must do: the best passages for a question, best first, and none when nothing fits.
/// What the role cannot read and replaced versions are left out before the search, never after it.
/// </summary>
public interface IRetriever
{
    string Name { get; }
    IReadOnlyList<Passage> Search(string question, string role, int count);
}
