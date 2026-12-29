using FluentAssertions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.DTOs.Assistant;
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
        await Service().AskAsync(new AskAssistantDto { Question = "Raise?" }, role);

        _search.Role.Should().Be(expected);
    }

    [Fact]
    public async Task Ask_WithoutAChoice_UsesTheConfiguration()
    {
        await Service(SearchStrategy.Hybrid, 4).AskAsync(new AskAssistantDto { Question = " Raise? " }, "User");

        (_search.Strategy, _search.Count, _search.Question).Should().Be((SearchStrategy.Hybrid, 4, "Raise?"));
    }

    [Fact]
    public async Task Ask_AnAdminChoosesTheSearchAndSeesWhatWasFound()
    {
        var answer = await Service().AskAsync(new AskAssistantDto { Question = "Raise?", Search = "keywords", Passages = 2 }, "Admin");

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
        var ask = () => Service().AskAsync(new AskAssistantDto { Question = "Raise?", Search = search, Passages = passages, OnlySearch = onlySearch }, role);

        await ask.Should().ThrowAsync<UnauthorizedAccessException>();
        _search.Question.Should().BeNull();
    }

    [Fact]
    public async Task Ask_OthersDoNotSeeTheRun() =>
        (await Service().AskAsync(new AskAssistantDto { Question = "Raise?" }, "Manager")).Run.Should().BeNull();

    [Theory]
    [InlineData("", null, null)]
    [InlineData("   ", null, null)]
    [InlineData("Raise?", "Best", null)]
    [InlineData("Raise?", "1", null)]
    [InlineData("Raise?", null, 0)]
    [InlineData("Raise?", null, 11)]
    public async Task Ask_RefusesWhatIsNotAllowed(string question, string? search, int? passages)
    {
        var ask = () => Service().AskAsync(new AskAssistantDto { Question = question, Search = search, Passages = passages }, "Admin");

        await ask.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Ask_WhenNothingIsFound_HasNoAnswer()
    {
        _search.Found = [];

        var answer = await Service().AskAsync(new AskAssistantDto { Question = "Raise?" }, "User");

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

        var answer = await Service(writer: writer.Object).AskAsync(new AskAssistantDto { Question = "Raise?", OnlySearch = onlySearch }, "Admin");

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

    private AssistantService Service(SearchStrategy search = SearchStrategy.Vectors, int passages = 5, IAnswerWriter? writer = null) =>
        new(_search, writer ?? new SimulatedAnswerWriter(), Options.Create(new AssistantSettings { Search = search, Passages = passages }));

    private sealed class RecordingSearch : IAssistantSearch, IRetriever
    {
        private static readonly Policy Policy = new("pay", "Pay", "all", null, "## Raises\nOnce a year");

        public SearchStrategy? Strategy { get; private set; }
        public string? Question { get; private set; }
        public string? Role { get; private set; }
        public int Count { get; private set; }
        public List<Passage> Found { get; set; } = Enumerable.Range(1, 10).Select(i => new Passage(Policy, $"Part {i}", $"Text {i}")).ToList();

        public string Name => "Recording";

        public IRetriever Get(SearchStrategy strategy)
        {
            Strategy = strategy;
            return this;
        }

        public IReadOnlyList<Passage> Search(string question, string role, int count)
        {
            (Question, Role, Count) = (question, role, count);
            return Found.Take(count).ToList();
        }
    }
}
