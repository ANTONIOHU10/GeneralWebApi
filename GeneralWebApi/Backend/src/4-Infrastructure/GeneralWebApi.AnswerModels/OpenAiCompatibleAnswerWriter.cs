using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.AnswerModels;

/// <summary>
/// Any service with the chat completions of OpenAI: OpenAI itself, or a model on this computer (Ollama).
/// They have no citations, so the model is asked to write the numbers of the passages in its answer.
/// </summary>
public partial class OpenAiCompatibleAnswerWriter(IHttpClientFactory clients, string model, ILogger<OpenAiCompatibleAnswerWriter> logger) : IAnswerWriter
{
    /// <summary>The HTTP client with the address and the key</summary>
    public const string ClientName = "OpenAiCompatible";

    private const string Citing = "After each sentence, write the number of the passage it comes from in square brackets, for example [2].";

    public async Task<ToolChoice> ChooseToolsAsync(string question, IReadOnlyList<ToolDefinition> tools, DateOnly today, CancellationToken cancellationToken)
    {
        var (choice, tokens) = await SendAsync(new
        {
            model,
            messages = Messages(AnswerInstructions.ForTools(today), question),
            tools = tools.Select(t => new
            {
                type = "function",
                function = new { name = t.Name, description = t.Description, parameters = new { type = "object", properties = t.Parameters } }
            })
        }, cancellationToken);
        return new ToolChoice((choice.Message?.ToolCalls ?? []).Select(c => c.Function).OfType<Function>().Select(ToCall).ToList(), tokens);
    }

    public async Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken)
    {
        var message = new StringBuilder();
        for (var i = 0; i < passages.Count; i++)
            message.AppendLine($"Passage [{i + 1}]: {passages[i].Policy.Title} › {passages[i].Heading}").AppendLine(passages[i].Text).AppendLine();
        message.Append("Question: ").Append(question);

        var (choice, tokens) = await SendAsync(new { model, messages = Messages($"{AnswerInstructions.Text}\n{Citing}", message.ToString()) }, cancellationToken);
        if (choice.Message?.Content is not { } written)
            throw new HttpRequestException("The answer of the model is not complete");

        var text = Thinking().Replace(written, string.Empty);
        var cited = Citation().Matches(text).SelectMany(m => m.Groups[1].Value.Split(',')).Select(n => int.TryParse(n, out var number) ? number - 1 : -1);
        return GroundedAnswer.From(Citation().Replace(text, string.Empty), cited, passages, logger) with { Tokens = tokens };
    }

    private static object[] Messages(string instructions, string question) =>
        [new { role = "system", content = instructions }, new { role = "user", content = question }];

    private async Task<(Choice Choice, AnswerTokens Tokens)> SendAsync(object request, CancellationToken cancellationToken)
    {
        ChatResponse? response;
        try
        {
            using var client = clients.CreateClient(ClientName);
            using var reply = await client.PostAsJsonAsync("chat/completions", request, cancellationToken);
            reply.EnsureSuccessStatusCode();
            response = await reply.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new HttpRequestException("The model did not answer", ex);
        }

        var tokens = new AnswerTokens(response?.Usage?.PromptTokens ?? 0, response?.Usage?.CompletionTokens ?? 0);
        logger.LogInformation("Answer of {Model}: {InputTokens} tokens read, {OutputTokens} written",
            model, tokens.Read, tokens.Written);

        var choice = response?.Choices?.FirstOrDefault();
        return choice == null || choice.FinishReason == "length"
            ? throw new HttpRequestException("The answer of the model is not complete")
            : (choice, tokens);
    }

    private static ToolCall ToCall(Function function)
    {
        try
        {
            var arguments = string.IsNullOrWhiteSpace(function.Arguments) ? null : JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(function.Arguments);
            return new ToolCall(function.Name ?? string.Empty, arguments ?? []);
        }
        catch (JsonException ex)
        {
            // Without arguments the tool could show something else than what was asked
            throw new HttpRequestException("The model used a tool in a wrong way", ex);
        }
    }

    // Some models on this computer write their thinking before the answer
    [GeneratedRegex("<think>.*?</think>", RegexOptions.Singleline)]
    private static partial Regex Thinking();

    [GeneratedRegex(@"[ \t]*\[(\d+(?:\s*,\s*\d+)*)\]")]
    private static partial Regex Citation();

    private sealed record ChatResponse(List<Choice>? Choices, Usage? Usage);

    private sealed record Choice(Message? Message, [property: JsonPropertyName("finish_reason")] string? FinishReason);

    private sealed record Message(string? Content, [property: JsonPropertyName("tool_calls")] List<Call>? ToolCalls);

    private sealed record Call(Function? Function);

    /// <param name="Arguments">JSON inside a text</param>
    private sealed record Function(string? Name, string? Arguments);

    private sealed record Usage(
        [property: JsonPropertyName("prompt_tokens")] int? PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int? CompletionTokens);
}
