using FluentAssertions;
using GeneralWebApi.Application.Services.Assistant;

namespace GeneralWebApi.UnitTests.Services;

public class VectorRetrieverTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Fact]
    public void Search_PutsTheNearestMeaningFirst()
    {
        var found = Retriever(Policy("work", "work"), Policy("leave", "leave")).SearchWithScores("leave", "user", 5);

        found.Select(p => p.Passage.Policy.Id).Should().Equal("leave", "work");
        found[0].Score.Should().BeApproximately(1, 0.001f);
        found[1].Score.Should().BeApproximately(0, 0.001f);
    }

    [Fact]
    public void Search_GivesNoMorePassagesThanAsked() =>
        Retriever(Policy("a", "work"), Policy("b", "work")).Search("work", "user", 1).Should().ContainSingle();

    [Fact]
    public void Search_LeavesOutWhatThePersonCannotReadBeforeItCounts()
    {
        var retriever = Retriever(Policy("secret", "leave", "manager"), Policy("open", "work"));

        // With the check after the search the one place would go to the secret passage, and nothing would be found
        retriever.Search("leave", "user", 1).Should().ContainSingle(p => p.Policy.Id == "open");
        retriever.Search("leave", "manager", 1).Should().ContainSingle(p => p.Policy.Id == "secret");
    }

    [Fact]
    public void Search_LeavesOutReplacedVersions()
    {
        var retriever = Retriever(Policy("old", "leave", until: Today.AddDays(-1)), Policy("last-day", "leave", until: Today));

        retriever.Search("leave", "user", 5).Should().ContainSingle(p => p.Policy.Id == "last-day");
    }

    private static VectorRetriever Retriever(params Policy[] policies) => new(new WordModel(), policies, () => Today);

    private static Policy Policy(string id, string text, string access = "all", DateOnly? until = null) =>
        new(id, id, access, until, $"## Part\n{text}");

    /// <summary>One direction for each of two words</summary>
    private sealed class WordModel : IEmbeddingModel
    {
        public string Name => "Words";
        public float[] EmbedQuestion(string text) => [text.Contains("leave") ? 1 : 0, text.Contains("work") ? 1 : 0];
        public float[] EmbedPassage(string text) => EmbedQuestion(text);
    }
}
