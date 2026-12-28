using FluentAssertions;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.RagEvaluation;

namespace GeneralWebApi.UnitTests.Services;

public class RagEvaluationTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);
    private static readonly List<Policy> Policies = EvaluationData.LoadPolicies();
    private static readonly List<Question> Questions = EvaluationData.LoadQuestions();

    [Fact]
    public void Questions_AreCompleteAndNamedOnce()
    {
        Questions.Should().HaveCount(30);
        Questions.Select(q => q.Id).Should().OnlyHaveUniqueItems();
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

    [Theory]
    [InlineData("title: Text\n")]
    [InlineData("title: Text\naccess: managers\n")]
    public void Parse_WithoutAKnownAccess_IsRefused(string header)
    {
        var parse = () => PolicyParser.Parse("a", $"---\n{header}---\n## One\nText");
        parse.Should().Throw<FormatException>();
    }

    private static Question Ask(params Evidence[] evidence) => new("q", "kind", "user", "?", evidence, "", null);

    private static Passage Passage(string document, string text, string access = "all", DateOnly? until = null) =>
        new(new Policy(document, document, access, until, text), "Heading", text);
}
