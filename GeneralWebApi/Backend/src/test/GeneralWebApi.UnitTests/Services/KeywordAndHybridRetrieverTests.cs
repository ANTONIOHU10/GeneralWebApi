using FluentAssertions;
using GeneralWebApi.Application.Services.Assistant;

namespace GeneralWebApi.UnitTests.Services;

public class KeywordAndHybridRetrieverTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Fact]
    public void Keywords_ARareWordCountsMoreThanACommonOne()
    {
        var found = Keywords(Policy("a", "form travel"), Policy("b", "form parking"), Policy("c", "form HR-207")).Search("form 207", "user", 3);

        found[0].Policy.Id.Should().Be("c");
    }

    [Fact]
    public void Keywords_AShortPassageComesBeforeALongOne()
    {
        var found = Keywords(Policy("long", "parking " + string.Join(' ', Enumerable.Repeat("office", 40))), Policy("short", "parking")).Search("parking", "user", 2);

        found.Select(p => p.Policy.Id).Should().Equal("short", "long");
    }

    [Theory]
    [InlineData("What do I do with the")]
    [InlineData("Quanto per il")]
    [InlineData("公司的笔记本电脑几年换一次？")]
    [InlineData("")]
    public void Keywords_WithoutAWordThatCounts_FindsNothing(string question) =>
        Keywords(Policy("a", "What I do with the form, per person, il")).Search(question, "user", 3).Should().BeEmpty();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Keywords_FindTheTitleOfTheDocumentOnlyWithTheContext(bool withTitle)
    {
        var milan = new Policy("milan", "Benefits of the Milan office", "all", null, "## Vouchers\n8 euro");

        new KeywordRetriever([milan], () => Today, withTitle).Search("Milan", "user", 3).Should().HaveCount(withTitle ? 1 : 0);
    }

    [Fact]
    public void Keywords_LeavesOutWhatCannotBeRead()
    {
        var keywords = Keywords(Policy("secret", "raise", "manager"), Policy("old", "raise", until: Today.AddDays(-1)));

        keywords.Search("raise", "user", 3).Should().BeEmpty();
        keywords.Search("raise", "manager", 3).Should().ContainSingle(p => p.Policy.Id == "secret");
    }

    [Fact]
    public void Hybrid_PutsWhatBothSearchesFoundFirstAndOnlyOnce()
    {
        Passage a = Passage("a"), b = Passage("b"), c = Passage("c");

        // b is never the first, but it is in both lists
        var found = new HybridRetriever(new Fixed(a, b), new Fixed(c, b)).Search("?", "user", 3);

        found.Select(p => p.Policy.Id).Should().Equal("b", "a", "c");
    }

    [Fact]
    public void Hybrid_WhenOneSearchFindsNothing_KeepsTheOrderOfTheOther() =>
        new HybridRetriever(new Fixed(Passage("a"), Passage("b")), new Fixed()).Search("?", "user", 1).Should().ContainSingle(p => p.Policy.Id == "a");

    private static KeywordRetriever Keywords(params Policy[] policies) => new(policies, () => Today);

    private static Policy Policy(string id, string text, string access = "all", DateOnly? until = null) =>
        new(id, id, access, until, $"## Part\n{text}");

    private static Passage Passage(string id) => new(Policy(id, "text"), "Part", "text");

    private sealed class Fixed(params Passage[] passages) : IRetriever
    {
        public string Name => "Fixed";
        public IReadOnlyList<Passage> Search(string question, string role, int count) => passages.Take(count).ToList();
    }
}
