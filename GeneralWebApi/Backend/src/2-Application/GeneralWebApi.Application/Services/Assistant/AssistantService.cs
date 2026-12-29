using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.DTOs.Assistant;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Application.Services.Assistant;

public interface IAssistantService
{
    /// <param name="user">Who asks: the role decides what can be found and which tools there are</param>
    Task<AssistantAnswerDto> AskAsync(AskAssistantDto asked, AssistantUser user, CancellationToken cancellationToken = default);
}

public class AssistantService(IAssistantSearch search, IAnswerWriter writer, IAssistantTools tools, IOptions<AssistantSettings> settings) : IAssistantService
{
    public const int MaxQuestionLength = 500;

    public async Task<AssistantAnswerDto> AskAsync(AskAssistantDto asked, AssistantUser user, CancellationToken cancellationToken = default)
    {
        var isAdmin = user.Role == "Admin";
        if (!isAdmin && (asked.Search != null || asked.Passages != null || asked.OnlySearch))
            throw new UnauthorizedAccessException("Only an admin can choose how the assistant searches");

        var question = asked.Question?.Trim() ?? string.Empty;
        if (question.Length is 0 or > MaxQuestionLength)
            throw new InvalidOperationException($"A question needs 1 to {MaxQuestionLength} characters");
        var passages = asked.Passages ?? settings.Value.Passages;
        if (passages is < 1 or > AssistantSettings.MaxPassages)
            throw new InvalidOperationException($"The passages must be 1 to {AssistantSettings.MaxPassages}");
        var strategy = asked.Search == null ? settings.Value.Search : Parse(asked.Search);

        // An unknown role reads only what everybody can read
        var found = (await search.GetAsync(strategy, cancellationToken)).Search(question, user.Role is "Admin" or "Manager" ? "manager" : "user", passages);
        var available = tools.For(user.Role);
        // A model costs money, so it is asked only when it has something to use or to read
        var choice = asked.OnlySearch || available.Count == 0 ? new ToolChoice([]) : await writer.ChooseToolsAsync(question, available, DateOnly.FromDateTime(DateTime.Today), cancellationToken);
        var results = await tools.RunAsync(choice.Calls, question, user, cancellationToken);
        var answer = asked.OnlySearch || results.Count > 0 || found.Count == 0
            ? new WrittenAnswer(null, [], Simulated: false)
            : await writer.WriteAsync(question, found, cancellationToken);
        return new AssistantAnswerDto
        {
            Answer = answer.Text,
            Simulated = answer.Simulated,
            ToolResults = results,
            Sources = answer.Sources.Select(ToDto).ToList(),
            Run = isAdmin ? new AssistantRunDto { Search = strategy.ToString(), Passages = found.Select(ToDto).ToList() } : null
        };
    }

    // By name: Enum.TryParse would also take a number
    private static SearchStrategy Parse(string name) =>
        Enum.GetValues<SearchStrategy>().Cast<SearchStrategy?>().FirstOrDefault(s => string.Equals(s.ToString(), name, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException($"The search must be one of: {string.Join(", ", Enum.GetNames<SearchStrategy>())}");

    private static AssistantPassageDto ToDto(Passage passage) => new()
    {
        Document = passage.Policy.Id,
        Title = passage.Policy.Title,
        Heading = passage.Heading,
        Text = passage.Text
    };
}
