using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.Application.Services.Assistant.Tools;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.AnswerModels;

/// <summary>
/// Claude, through the SDK of Anthropic. The passages are sent as search results, so that the API itself
/// says which of them each sentence comes from.
/// </summary>
public class ClaudeAnswerWriter(AnthropicClient client, string model, ILogger<ClaudeAnswerWriter> logger) : IAnswerWriter
{
    // The thinking of the model counts too
    private const int MaxTokens = 8000;

    public async Task<ToolChoice> ChooseToolsAsync(string question, IReadOnlyList<ToolDefinition> tools, DateOnly today, CancellationToken cancellationToken)
    {
        var (message, tokens) = await SendAsync(new MessageCreateParams
        {
            Model = model,
            MaxTokens = MaxTokens,
            System = AnswerInstructions.ForTools(today),
            OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
            Tools = tools.Select(t => (BetaToolUnion)new BetaTool
            {
                Name = t.Name,
                Description = t.Description,
                InputSchema = new() { Properties = t.Parameters.ToDictionary() }
            }).ToList(),
            Messages = [new BetaUserMessageParam { Content = question }]
        }, cancellationToken);
        return new ToolChoice(message.StopReason == "tool_use"
            ? message.Content.Select(b => b.Value).OfType<BetaToolUseBlock>().Select(b => new ToolCall(b.Name, b.Input)).ToList()
            : [], tokens);
    }

    public async Task<WrittenAnswer> WriteAsync(string question, IReadOnlyList<Passage> passages, CancellationToken cancellationToken)
    {
        var content = passages.Select(p => (BetaContentBlockParam)new BetaSearchResultBlockParam
        {
            Source = p.Policy.Id,
            Title = $"{p.Policy.Title} › {p.Heading}",
            Content = [new() { Text = p.Text }],
            Citations = new() { Enabled = true }
        }).ToList();
        content.Add(new BetaTextBlockParam { Text = question });

        var (message, tokens) = await SendAsync(new MessageCreateParams
        {
            Model = model,
            MaxTokens = MaxTokens,
            System = AnswerInstructions.Text,
            OutputConfig = new BetaOutputConfig { Effort = Effort.Medium },
            Messages = [new BetaUserMessageParam { Content = content }]
        }, cancellationToken);

        if (message.StopReason == "refusal")
        {
            logger.LogWarning("{Model} refused a question", model);
            return new WrittenAnswer(null, [], Simulated: false, tokens);
        }
        if (message.StopReason != "end_turn")
            throw new HttpRequestException($"The answer of Claude is not complete: {message.StopReason?.Raw()}");

        var texts = message.Content.Select(b => b.Value).OfType<BetaTextBlock>().ToList();
        var cited = texts.SelectMany(t => t.Citations ?? [])
            .Select(c => c.Value).OfType<BetaCitationSearchResultLocation>()
            .Select(c => (int)c.SearchResultIndex);
        return GroundedAnswer.From(string.Concat(texts.Select(t => t.Text)), cited, passages, logger) with { Tokens = tokens };
    }

    private async Task<(BetaMessage Message, AnswerTokens Tokens)> SendAsync(MessageCreateParams request, CancellationToken cancellationToken)
    {
        // A question refused by the safety checks is answered by another model. Haiku does not have this.
        if (!model.Contains("haiku", StringComparison.OrdinalIgnoreCase))
            request = request with { Betas = ["server-side-fallback-2026-07-01"], Fallbacks = new Default() };

        BetaMessage message;
        try
        {
            message = await client.Beta.Messages.Create(request, cancellationToken);
        }
        catch (Exception ex) when (ex is AnthropicException or HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new HttpRequestException("Claude did not answer", ex);
        }

        var tokens = new AnswerTokens(message.Usage.InputTokens, message.Usage.OutputTokens);
        logger.LogInformation("Answer of {Model}: {InputTokens} tokens read, {OutputTokens} written",
            model, tokens.Read, tokens.Written);

        return (message, tokens);
    }
}
