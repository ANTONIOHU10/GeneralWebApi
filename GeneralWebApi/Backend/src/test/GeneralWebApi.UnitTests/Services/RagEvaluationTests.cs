using System.Text.Json;
using FluentAssertions;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.RagEvaluation;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class RagEvaluationTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);
    private static readonly List<Policy> Policies = EvaluationData.LoadPolicies();
    private static readonly List<Question> HeldOut = EvaluationData.LoadQuestions(QuestionSet.HeldOut);
    private static readonly List<Question> Questions = [.. EvaluationData.LoadQuestions(), .. HeldOut, .. EvaluationData.LoadQuestions(QuestionSet.Tools)];

    [Fact]
    public void Questions_AreCompleteAndNamedOnce()
    {
        Questions.Should().HaveCount(196);
        HeldOut.Should().HaveCount(30);
        Questions.Select(q => q.Id).Should().OnlyHaveUniqueItems();
        Questions.Select(q => (q.Role, q.Text)).Should().OnlyHaveUniqueItems();
        Questions.Should().OnlyContain(q => q.Role == "user" || q.Role == "manager");
        Questions.Where(q => q.Tool != null).Should().OnlyContain(q => q.Evidence.Count == 0);
    }

    [Fact]
    public void Evidence_IsInOnePassageThatThePersonCanSeeAndIsNotOutdated()
    {
        foreach (var question in Questions)
        foreach (var evidence in question.Evidence)
        {
            var policy = Policies.Single(p => p.Id == evidence.Document);
            PolicyParser.Split(policy).Count(p => p.Text.Contains(evidence.Quote)).Should().Be(1, question.Id);
            (policy.ValidUntil >= Today || policy.ValidUntil == null).Should().BeTrue(question.Id);
            (policy.Access == "all" || question.Role == "manager").Should().BeTrue(question.Id);
        }
    }

    [Fact]
    public void Score_CountsPartOfTheEvidenceAndTheFirstUsefulPassage()
    {
        var question = Ask(new("a", "first"), new("b", "second"));

        var part = Evaluator.Score(question, [Passage("c", "other"), Passage("a", "the first one")], Today);
        var all = Evaluator.Score(question, [Passage("b", "the second"), Passage("a", "the first one")], Today);
        var wrongDocument = Evaluator.Score(question, [Passage("c", "first and second")], Today);

        (part.Correct, part.Recall, part.ReciprocalRank).Should().Be((false, 0.5, 0.5));
        (all.Correct, all.Recall, all.ReciprocalRank).Should().Be((true, 1, 1));
        (wrongDocument.Correct, wrongDocument.Recall, wrongDocument.ReciprocalRank).Should().Be((false, 0, 0));
    }

    [Fact]
    public void Score_WithoutEvidence_IsCorrectOnlyWhenNothingIsFound()
    {
        Evaluator.Score(Ask(), [], Today).Correct.Should().BeTrue();
        Evaluator.Score(Ask(), [Passage("a", "text")], Today).Correct.Should().BeFalse();
    }

    [Fact]
    public void Score_ShowsLeaksAndReplacedVersions()
    {
        var secret = Passage("a", "text", "manager");

        Evaluator.Score(Ask(), [secret], Today).Leaked.Should().BeTrue();
        Evaluator.Score(Ask() with { Role = "manager" }, [secret], Today).Leaked.Should().BeFalse();
        Evaluator.Score(Ask(), [Passage("a", "text", until: Today)], Today).Outdated.Should().BeFalse("the last day still counts");
        Evaluator.Score(Ask(), [Passage("a", "text", until: Today.AddDays(-1))], Today).Outdated.Should().BeTrue();
    }

    [Fact]
    public void SharedWords_FindsThePassageAndHidesTheOnesForManagers()
    {
        var retriever = new SharedWordsRetriever(Policies, Today);

        retriever.Search("What do I attach to HR-207?", "user", 3)[0].Heading.Should().Be("Form HR-207");
        retriever.Search("yearly pay review raises", "user", 100).Should().NotContain(p => p.Policy.Access == "manager");
        retriever.Search("yearly pay review raises", "manager", 1)[0].Policy.Id.Should().Be("manager-handbook");
    }

    [Fact]
    public void Facts_AreInTheExpectedAnswerOfEveryQuestionThatHasOne()
    {
        foreach (var question in Questions.Where(q => q.Evidence.Count > 0))
        {
            question.Facts.Should().NotBeEmpty(question.Id);
            question.Facts.Should().OnlyContain(ways => ways.Any(way => AnswerEvaluator.Says(question.Answer, way)), question.Id);
        }
    }

    [Theory]
    [InlineData("You have 5 days.", "5", true)]
    [InlineData("You have 5.", "5", true)]
    [InlineData("Up to 50 euro", "5", false)]
    [InlineData("It is 7.5 euro", "5", false)]
    [InlineData("It is 7.5 euro", "7", false)]
    [InlineData("In 2025, 5 days", "5", true)]
    [InlineData("每4年换一次", "4", true)]
    [InlineData("the MONTHLY form", "monthly", true)]
    [InlineData("HR-2071", "HR-207", false)]
    [InlineData("about 50% of it", "50%", true)]
    public void Says_FindsWholeWordsAndNumbers(string text, string words, bool expected) =>
        AnswerEvaluator.Says(text, words).Should().Be(expected);

    [Theory]
    [InlineData("8 euro", "milan", true, AnswerOutcome.Right)]
    [InlineData("8 euro", "rome", true, AnswerOutcome.WrongSource)]
    [InlineData("7 euro", "milan", true, AnswerOutcome.Wrong)]
    [InlineData(null, "", true, AnswerOutcome.GaveUp)]
    [InlineData(null, "", false, AnswerOutcome.NotFound)]
    public void Score_ChecksFactsAndSources(string? text, string source, bool found, AnswerOutcome expected)
    {
        var question = Ask(new Evidence("milan", "worth")) with { Facts = [["8", "eight"]] };

        AnswerEvaluator.Score(question, found, new WrittenAnswer(text, [Passage(source, "worth")], false)).Should().Be(expected);
    }

    [Theory]
    [InlineData("tool", "2025", "tool", AnswerOutcome.Right)]
    [InlineData("tool", "2024", "tool", AnswerOutcome.WrongTool)]
    [InlineData("tool", null, "tool", AnswerOutcome.WrongTool)]
    [InlineData("other", "2025", "tool", AnswerOutcome.WrongTool)]
    [InlineData("tool", "2025", null, AnswerOutcome.WrongTool)]
    [InlineData(null, null, "tool", AnswerOutcome.WrongTool)]
    public void Score_ChecksTheToolAndItsArguments(string? used, string? year, string? expected, AnswerOutcome outcome)
    {
        var question = Ask() with { Text = "In 2025?", Tool = expected, Arguments = new Dictionary<string, string> { ["year"] = "2025" } };
        var arguments = year == null ? [] : new Dictionary<string, JsonElement> { ["year"] = JsonSerializer.SerializeToElement(year) };

        AnswerEvaluator.ScoreTool(question, used == null ? [] : [new ToolCall(used, arguments)]).Should().Be(outcome);
    }

    [Fact]
    public void Score_WithoutEvidence_AnyAnswerIsInvented()
    {
        AnswerEvaluator.Score(Ask(), true, new WrittenAnswer(null, [], false)).Should().Be(AnswerOutcome.Right);
        AnswerEvaluator.Score(Ask(), true, new WrittenAnswer("Yes", [Passage("a", "text")], false)).Should().Be(AnswerOutcome.Invented);
    }

    [Fact]
    public void KeyQuestions_AllExistAndNoneIsHeldOut()
    {
        var ids = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "questions-key.json")));

        EvaluationData.LoadQuestions(QuestionSet.Key).Select(q => q.Id).Should().BeEquivalentTo(ids);
    }

    [Theory]
    [InlineData(null, AnswerOutcome.Right)]
    [InlineData("other_order", AnswerOutcome.WrongTool)]
    public async Task Ask_OnlyForTheTool_WritesNoAnswer(string? chosen, AnswerOutcome expected)
    {
        var writer = new Mock<IAnswerWriter>(MockBehavior.Strict); // Fails when an answer is asked for
        writer.Setup(w => w.ChooseToolsAsync(It.IsAny<string>(), It.IsAny<IReadOnlyList<ToolDefinition>>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ToolChoice(chosen == null ? [] : [new ToolCall(chosen, new Dictionary<string, JsonElement>())]));

        var result = await AnswerEvaluator.AskAsync(Questions.Single(q => q.Id == "voucher-milan"), null, writer.Object, 5, []);

        result.Outcome.Should().Be(expected);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(1, 1)]
    [InlineData(0, 1)]
    [InlineData(1000, 115)]
    public void Choose_TakesDifferentQuestions(int count, int expected)
    {
        var chosen = AnswerRun.Choose(Questions.Where(q => q.Tool == null).ToList(), count);

        chosen.Should().HaveCount(expected).And.OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("title: Text\n")]
    [InlineData("title: Text\naccess: managers\n")]
    public void Parse_WithoutAKnownAccess_IsRefused(string header)
    {
        var parse = () => PolicyParser.Parse("a", $"---\n{header}---\n## One\nText");
        parse.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("Before\n## One\nFirst, form ## 7\n### Small\nMore\n## Empty\n## Two\r\nSecond", "Title|One|Two", "Before|First, form ## 7\n### Small\nMore|Second")]
    [InlineData("No titles at all", "Title", "No titles at all")]
    [InlineData("## Only a title", "", "")]
    public void Split_ReadsWhatAPersonWrites(string text, string headings, string texts)
    {
        var passages = PolicyParser.Split(new Policy("1", "Title", "all", null, text)).ToList();

        string.Join('|', passages.Select(p => p.Heading)).Should().Be(headings);
        string.Join('|', passages.Select(p => p.Text)).Should().Be(texts);
    }

    [Theory]
    [InlineData("A sentence of a long policy. ", 100)]
    [InlineData("没有空格的长句子，", 300)]
    public void Split_DividesALongSectionAndLosesNothing(string part, int times)
    {
        var text = string.Concat(Enumerable.Repeat(part, times)).Trim();

        var passages = PolicyParser.Split(new Policy("1", "Title", "all", null, $"## Long\n{text}")).ToList();

        passages.Should().HaveCountGreaterThan(1).And.OnlyContain(p => p.Text.Length <= 800 && p.Heading == "Long");
        string.Concat(passages.Select(p => p.Text)).Replace(" ", "").Should().Be(text.Replace(" ", ""));
    }

    private static Question Ask(params Evidence[] evidence) => new("q", "kind", "user", "?", evidence, "", null, []);

    private static Passage Passage(string document, string text, string access = "all", DateOnly? until = null) =>
        new(new Policy(document, document, access, until, text), "Heading", text);
}
