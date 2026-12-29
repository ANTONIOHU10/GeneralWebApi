using System.Net;
using System.Text;
using System.Text.Json;
using Anthropic;
using FluentAssertions;
using GeneralWebApi.AnswerModels;
using GeneralWebApi.AnswerModels.Extensions;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

/// <summary>The providers against a service that is not real: no test sends anything out</summary>
public class AnswerModelsTests
{
    private static readonly Policy Policy = new("leave", "Leave", "all", null, "");
    private static readonly Passage[] Passages = [new(Policy, "Illness", "Call before 9."), new(Policy, "Holidays", "26 days a year.")];

    private readonly FakeService _service = new();

    [Fact]
    public async Task Claude_GetsThePassagesAndGivesTheCitedOnesAsSources()
    {
        _service.Reply = Claude("""{"type":"text","text":"You have 26 days.","citations":[{"type":"search_result_location","cited_text":"26 days a year.","source":"leave","title":"Leave","search_result_index":1,"start_block_index":0,"end_block_index":1}]}""");

        var answer = await ClaudeWriter().WriteAsync("How many days?", Passages, default);

        answer.Text.Should().Be("You have 26 days.");
        answer.Sources.Should().Equal(Passages[1]);
        answer.Simulated.Should().BeFalse();
        var sent = _service.Sent.GetProperty("messages")[0].GetProperty("content");
        sent.GetArrayLength().Should().Be(3);
        sent[0].GetProperty("content")[0].GetProperty("text").GetString().Should().Be("Call before 9.");
        sent[0].GetProperty("citations").GetProperty("enabled").GetBoolean().Should().BeTrue();
        sent[2].GetProperty("text").GetString().Should().Be("How many days?");
        _service.Sent.GetProperty("model").GetString().Should().Be("claude-opus-5-6");
        _service.Sent.GetProperty("fallbacks").GetString().Should().Be("default");
    }

    [Fact]
    public async Task Claude_HaikuIsAskedWithoutAnotherModel()
    {
        _service.Reply = Claude("""{"type":"text","text":"NO_ANSWER"}""");

        await ClaudeWriter("claude-haiku-5-5").WriteAsync("How many days?", Passages, default);

        _service.Sent.TryGetProperty("fallbacks", out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("NO_ANSWER", "end_turn")]
    [InlineData("I think 30 days.", "end_turn")] // Names no passage
    [InlineData("", "refusal")]
    public async Task Claude_WithoutAGroundedAnswer_HasNone(string text, string stopReason)
    {
        _service.Reply = Claude(JsonSerializer.Serialize(new { type = "text", text }), stopReason);

        var answer = await ClaudeWriter().WriteAsync("How many days?", Passages, default);

        answer.Text.Should().BeNull();
        answer.Sources.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "end_turn")]
    [InlineData(HttpStatusCode.InternalServerError, "end_turn")]
    [InlineData(HttpStatusCode.OK, "max_tokens")]
    public async Task Claude_WhenItFails_IsAnErrorOfTheService(HttpStatusCode status, string stopReason)
    {
        _service.Reply = Claude("""{"type":"text","text":"You have"}""", stopReason);
        _service.Status = status;

        var write = () => ClaudeWriter().WriteAsync("How many days?", Passages, default);

        await write.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task OpenAiCompatible_ReadsTheNumbersOfThePassages()
    {
        _service.Reply = Chat("<think>Is it [1]?</think>You have 26 days [2]. Not more [2, 9].");

        var answer = await OpenAiWriter().WriteAsync("How many days?", Passages, default);

        answer.Text.Should().Be("You have 26 days. Not more.");
        answer.Sources.Should().Equal(Passages[1]);
        answer.Simulated.Should().BeFalse();
        _service.Address.Should().Be("http://localhost:11434/v1/chat/completions");
        _service.Sent.GetProperty("model").GetString().Should().Be("small");
        _service.Sent.GetProperty("messages")[1].GetProperty("content").GetString()
            .Should().Contain("Passage [2]: Leave › Holidays").And.Contain("26 days a year.").And.EndWith("Question: How many days?");
    }

    [Theory]
    [InlineData("NO_ANSWER")]
    [InlineData("I think 30 days.")]
    [InlineData("30 days [7].")] // No such passage
    public async Task OpenAiCompatible_WithoutAGroundedAnswer_HasNone(string text)
    {
        _service.Reply = Chat(text);

        (await OpenAiWriter().WriteAsync("How many days?", Passages, default)).Text.Should().BeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "stop")]
    [InlineData(HttpStatusCode.OK, "length")]
    public async Task OpenAiCompatible_WhenItFails_IsAnErrorOfTheService(HttpStatusCode status, string finishReason)
    {
        _service.Reply = Chat("You have [2]", finishReason);
        _service.Status = status;

        var write = () => OpenAiWriter().WriteAsync("How many days?", Passages, default);

        await write.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task Claude_ChoosesATool()
    {
        _service.Reply = Claude("""{"type":"tool_use","id":"toolu_1","name":"get_my_leave_requests","input":{"year":2025}}""", "tool_use");

        var choice = await ClaudeWriter().ChooseToolsAsync("My leave in 2025?", Tools, Today, default);

        CheckTheCall(choice);
        var sent = _service.Sent.GetProperty("tools")[0];
        sent.GetProperty("name").GetString().Should().Be("get_my_leave_requests");
        sent.GetProperty("input_schema").GetProperty("properties").GetProperty("year").GetProperty("type").GetString().Should().Be("integer");
    }

    [Fact]
    public async Task OpenAiCompatible_ChoosesATool()
    {
        _service.Reply = ChatCall("""{"year":2025}""");

        var choice = await OpenAiWriter().ChooseToolsAsync("My leave in 2025?", Tools, Today, default);

        CheckTheCall(choice);
        // The model must not know the day, or it calculates dates itself
        _service.Sent.GetProperty("messages")[0].GetProperty("content").GetString().Should().Contain("It is March 2027").And.NotContain("10");
        var sent = _service.Sent.GetProperty("tools")[0].GetProperty("function");
        sent.GetProperty("name").GetString().Should().Be("get_my_leave_requests");
        sent.GetProperty("parameters").GetProperty("properties").GetProperty("year").GetProperty("type").GetString().Should().Be("integer");
    }

    [Fact]
    public async Task WithoutNeedOfATool_NoneIsChosen()
    {
        _service.Reply = Chat("NO_TOOL");
        (await OpenAiWriter().ChooseToolsAsync("How many days?", Tools, Today, default)).Calls.Should().BeEmpty();

        _service.Reply = Claude("""{"type":"text","text":"NO_TOOL"}""");
        (await ClaudeWriter().ChooseToolsAsync("How many days?", Tools, Today, default)).Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task OpenAiCompatible_ArgumentsThatCannotBeRead_AreAnErrorOfTheService()
    {
        _service.Reply = ChatCall("{year");

        var write = () => OpenAiWriter().ChooseToolsAsync("My leave in 2025?", Tools, Today, default);

        await write.Should().ThrowAsync<HttpRequestException>();
    }

    private static readonly DateOnly Today = new(2027, 3, 10);
    private static readonly ToolDefinition[] Tools = [MyLeaveRequestsTool.Tool];

    private static void CheckTheCall(ToolChoice choice)
    {
        var call = choice.Calls.Should().ContainSingle().Subject;
        call.Name.Should().Be("get_my_leave_requests");
        call.Arguments["year"].GetInt32().Should().Be(2025);
    }

    [Theory]
    [InlineData(AnswerProvider.Simulated, typeof(SimulatedAnswerWriter))]
    [InlineData(AnswerProvider.Claude, typeof(ClaudeAnswerWriter))]
    [InlineData(AnswerProvider.OpenAiCompatible, typeof(OpenAiCompatibleAnswerWriter))]
    public void TheConfigurationChoosesTheProvider(AnswerProvider provider, Type expected) =>
        Services(provider).GetRequiredService<IAnswerWriter>().Should().BeOfType(expected);

    [Theory]
    [InlineData(AnswerProvider.Simulated, "", "", true)]
    [InlineData(AnswerProvider.Claude, "", "", false)]
    [InlineData(AnswerProvider.Claude, "claude-opus-5-6", "", true)]
    [InlineData(AnswerProvider.OpenAiCompatible, "small", "", false)]
    [InlineData(AnswerProvider.OpenAiCompatible, "small", "localhost:11434", false)]
    [InlineData(AnswerProvider.OpenAiCompatible, "", "http://localhost:11434/v1", false)]
    [InlineData(AnswerProvider.OpenAiCompatible, "small", "http://localhost:11434/v1", true)]
    public void TheChosenProviderNeedsItsSettings(AnswerProvider provider, string model, string address, bool complete) =>
        new AnswerSettings { Provider = provider, Claude = { Model = model }, OpenAiCompatible = { Model = model, Address = address } }
            .IsComplete().Should().Be(complete);

    private ClaudeAnswerWriter ClaudeWriter(string model = "claude-opus-5-6") => new(
        new AnthropicClient { ApiKey = "test", BaseUrl = "http://localhost", MaxRetries = 0, HttpClient = new System.Net.Http.HttpClient(_service) },
        model, NullLogger<ClaudeAnswerWriter>.Instance);

    private IAnswerWriter OpenAiWriter() => Services(AnswerProvider.OpenAiCompatible).GetRequiredService<IAnswerWriter>();

    private ServiceProvider Services(AnswerProvider provider)
    {
        var services = new ServiceCollection().AddLogging().AddAnswerModels();
        services.Configure<AssistantSettings>(s => s.Answers = new AnswerSettings
        {
            Provider = provider,
            Claude = { Model = "claude-opus-5-6" },
            OpenAiCompatible = { Model = "small", Address = "http://localhost:11434/v1" }
        });
        services.AddHttpClient(OpenAiCompatibleAnswerWriter.ClientName).ConfigurePrimaryHttpMessageHandler(() => _service);
        return services.BuildServiceProvider();
    }

    private static string Claude(string block, string stopReason = "end_turn") =>
        $$$"""{"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-6","content":[{{{block}}}],"stop_reason":"{{{stopReason}}}","stop_sequence":null,"usage":{"input_tokens":10,"output_tokens":5}}""";

    private static string Chat(string content, string finishReason = "stop") => JsonSerializer.Serialize(new
    {
        choices = new[] { new { message = new { role = "assistant", content }, finish_reason = finishReason } },
        usage = new { prompt_tokens = 10, completion_tokens = 5 }
    });

    private static string ChatCall(string arguments) => JsonSerializer.Serialize(new
    {
        choices = new[] { new { message = new { role = "assistant", content = "", tool_calls = new[] { new { id = "1", type = "function", function = new { name = "get_my_leave_requests", arguments } } } }, finish_reason = "tool_calls" } }
    });

    private sealed class FakeService : HttpMessageHandler
    {
        public string Reply { get; set; } = "{}";
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string? Address { get; private set; }
        public JsonElement Sent { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Address = request.RequestUri!.ToString();
            Sent = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
            return new HttpResponseMessage(Status) { Content = new StringContent(Reply, Encoding.UTF8, "application/json") };
        }
    }
}
