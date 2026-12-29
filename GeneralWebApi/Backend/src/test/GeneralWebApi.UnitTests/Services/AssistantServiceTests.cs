using System.Text.Json;
using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Assistant;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class AssistantServiceTests
{
    private readonly RecordingSearch _search = new();

    [Theory]
    [InlineData("Admin", "manager")]
    [InlineData("Manager", "manager")]
    [InlineData("User", "user")]
    [InlineData("Unknown", "user")]
    [InlineData(null, "user")]
    public async Task Ask_SearchesOnlyWhatTheRoleCanRead(string? role, string expected)
    {
        await Service().AskAsync(new AskAssistantDto { Question = "Raise?" }, new(1, role));

        _search.Role.Should().Be(expected);
    }

    [Fact]
    public async Task Ask_WithoutAChoice_UsesTheConfiguration()
    {
        await Service(SearchStrategy.Hybrid, 4).AskAsync(new AskAssistantDto { Question = " Raise? " }, new(1, "User"));

        (_search.Strategy, _search.Count, _search.Question).Should().Be((SearchStrategy.Hybrid, 4, "Raise?"));
    }

    [Fact]
    public async Task Ask_AnAdminChoosesTheSearchAndSeesWhatWasFound()
    {
        var answer = await Service().AskAsync(new AskAssistantDto { Question = "Raise?", Search = "keywords", Passages = 2 }, new(1, "Admin"));

        (_search.Strategy, _search.Count).Should().Be((SearchStrategy.Keywords, 2));
        answer.Run!.Search.Should().Be("Keywords");
        answer.Run.Passages.Should().HaveCount(2);
        answer.Sources.Should().ContainSingle();
        answer.Simulated.Should().BeTrue();
    }

    [Theory]
    [InlineData("User", "Keywords", null, false)]
    [InlineData("Manager", null, 3, false)]
    [InlineData("Manager", null, null, true)]
    public async Task Ask_OthersCannotChoose(string role, string? search, int? passages, bool onlySearch)
    {
        var ask = () => Service().AskAsync(new AskAssistantDto { Question = "Raise?", Search = search, Passages = passages, OnlySearch = onlySearch }, new(1, role));

        await ask.Should().ThrowAsync<UnauthorizedAccessException>();
        _search.Question.Should().BeNull();
    }

    [Fact]
    public async Task Ask_OthersDoNotSeeTheRun() =>
        (await Service().AskAsync(new AskAssistantDto { Question = "Raise?" }, new(1, "Manager"))).Run.Should().BeNull();

    [Theory]
    [InlineData("", null, null)]
    [InlineData("   ", null, null)]
    [InlineData("Raise?", "Best", null)]
    [InlineData("Raise?", "1", null)]
    [InlineData("Raise?", null, 0)]
    [InlineData("Raise?", null, 11)]
    public async Task Ask_RefusesWhatIsNotAllowed(string question, string? search, int? passages)
    {
        var ask = () => Service().AskAsync(new AskAssistantDto { Question = question, Search = search, Passages = passages }, new(1, "Admin"));

        await ask.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Ask_WhenNothingIsFound_HasNoAnswer()
    {
        _search.Found = [];

        var answer = await Service().AskAsync(new AskAssistantDto { Question = "Raise?" }, new(1, "User"));

        answer.Answer.Should().BeNull();
        answer.Sources.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 0)]
    public async Task Ask_WithoutNeedOfAnAnswer_DoesNotAskTheModel(bool onlySearch, int found)
    {
        _search.Found = _search.Found.Take(found).ToList();
        var writer = new Mock<IAnswerWriter>(MockBehavior.Strict); // Fails when it is called

        var answer = await Service(writer: writer.Object).AskAsync(new AskAssistantDto { Question = "Raise?", OnlySearch = onlySearch }, new(1, "Admin"));

        answer.Answer.Should().BeNull();
        answer.Run!.Passages.Should().HaveCount(found);
    }

    [Fact]
    public void Search_ADocumentThatEndsWhileTheApiRuns_IsNoLongerFound()
    {
        var today = new DateOnly(2026, 12, 31);
        var policy = new Policy("old", "Old", "all", today, "## Part\nraise");
        var keywords = new KeywordRetriever([policy], () => today);
        keywords.Search("raise", "user", 1).Should().ContainSingle();

        today = today.AddDays(1);

        keywords.Search("raise", "user", 1).Should().BeEmpty();
    }

    [Fact]
    public async Task Ask_ShowsWhatAToolFindsForTheUser()
    {
        var tool = new RecordingTool([Role.User]);

        var answer = await Service(writer: Choosing("tool", "tool"), tools: tool).AskAsync(new AskAssistantDto { Question = "My leave?" }, new(7, "User"));

        answer.ToolResults.Should().ContainSingle("the same tool is used once").Which.Tool.Should().Be("tool");
        tool.User.Should().Be(new AssistantUser(7, "User"));
        answer.Answer.Should().BeNull();
    }

    [Theory]
    [InlineData("tool", "User")] // Of another role
    [InlineData("tool", null)]
    [InlineData("unknown", "Admin")]
    public async Task Ask_AToolThatTheUserDoesNotHave_IsNotUsed(string chosen, string? role)
    {
        var tool = new RecordingTool([Role.Admin]);
        var writer = Choosing(chosen);

        var answer = await Service(writer: writer, tools: tool).AskAsync(new AskAssistantDto { Question = "My leave?" }, new(7, role));

        answer.ToolResults.Should().BeEmpty();
        answer.Answer.Should().Be("From the passages");
        tool.User.Should().BeNull();
        writer.Offered.Should().HaveCount(role == "Admin" ? 1 : 0);
    }

    private static ChoosingWriter Choosing(params string[] names) => new(names);

    private sealed class ChoosingWriter(string[] names) : IAnswerWriter
    {
        public IReadOnlyList<ToolDefinition> Offered { get; private set; } = [];

        public Task<ToolChoice> ChooseToolsAsync(string question, IReadOnlyList<ToolDefinition> tools, DateOnly today, CancellationToken cancellationToken)
        {
            Offered = tools;
            return Task.FromResult(new ToolChoice(names.Select(n => new ToolCall(n, new Dictionary<string, JsonElement>())).ToList()));
        }

        public Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken) =>
            Task.FromResult(new WrittenAnswer("From the passages", passages, false));
    }

    private sealed class RecordingTool(Role[] roles) : IAssistantTool
    {
        public AssistantUser? User { get; private set; }
        public ToolDefinition Definition { get; } = new("tool", "", new Dictionary<string, JsonElement>());
        public IReadOnlyList<Role> Roles => roles;

        public Task<AssistantToolResultDto> RunAsync(IReadOnlyDictionary<string, JsonElement> arguments, string question, AssistantUser user, CancellationToken cancellationToken)
        {
            User = user;
            return Task.FromResult(new AssistantToolResultDto { Tool = "tool" });
        }
    }

    private AssistantService Service(SearchStrategy search = SearchStrategy.Vectors, int passages = 5, IAnswerWriter? writer = null, params IAssistantTool[] tools) =>
        new(_search, writer ?? new SimulatedAnswerWriter(), new AssistantTools(tools, NullLogger<AssistantTools>.Instance), Options.Create(new AssistantSettings { Search = search, Passages = passages }));

    private sealed class RecordingSearch : IAssistantSearch, IRetriever
    {
        private static readonly Policy Policy = new("pay", "Pay", "all", null, "## Raises\nOnce a year");

        public SearchStrategy? Strategy { get; private set; }
        public string? Question { get; private set; }
        public string? Role { get; private set; }
        public int Count { get; private set; }
        public List<Passage> Found { get; set; } = Enumerable.Range(1, 10).Select(i => new Passage(Policy, $"Part {i}", $"Text {i}")).ToList();

        public string Name => "Recording";

        public Task<IRetriever> GetAsync(SearchStrategy strategy, CancellationToken cancellationToken)
        {
            Strategy = strategy;
            return Task.FromResult<IRetriever>(this);
        }

        public IReadOnlyList<Passage> Search(string question, string role, int count)
        {
            (Question, Role, Count) = (question, role, count);
            return Found.Take(count).ToList();
        }
    }
}
