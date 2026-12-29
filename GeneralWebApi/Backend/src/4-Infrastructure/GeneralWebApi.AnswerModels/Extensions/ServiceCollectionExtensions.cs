using System.Net.Http.Headers;
using Anthropic;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.AnswerModels.Extensions;

public static class ServiceCollectionExtensions
{
    // A model on this computer can be slow
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The model of Assistant:Answers:Provider. Keys come only from the environment: ANTHROPIC_API_KEY,
    /// which the SDK reads itself, and ASSISTANT_API_KEY for the others.
    /// </summary>
    public static IServiceCollection AddAnswerModels(this IServiceCollection services)
    {
        services.AddHttpClient(OpenAiCompatibleAnswerWriter.ClientName, (provider, client) =>
        {
            // With a slash at the end, otherwise the last part of the address is lost
            client.BaseAddress = new Uri(Settings(provider).OpenAiCompatible.Address.TrimEnd('/') + "/");
            client.Timeout = Timeout;
            var key = Environment.GetEnvironmentVariable("ASSISTANT_API_KEY");
            if (!string.IsNullOrWhiteSpace(key))
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
        });
        services.AddSingleton<IAnswerWriter>(provider => Settings(provider).Provider switch
        {
            AnswerProvider.Simulated => new SimulatedAnswerWriter(),
            AnswerProvider.Claude => ActivatorUtilities.CreateInstance<ClaudeAnswerWriter>(
                provider, new AnthropicClient { Timeout = Timeout }, Settings(provider).Claude.Model),
            AnswerProvider.OpenAiCompatible => ActivatorUtilities.CreateInstance<OpenAiCompatibleAnswerWriter>(
                provider, Settings(provider).OpenAiCompatible.Model),
            var other => throw new InvalidOperationException($"Unknown provider of answers: {other}")
        });
        return services;
    }

    private static AnswerSettings Settings(IServiceProvider provider) =>
        provider.GetRequiredService<IOptions<AssistantSettings>>().Value.Answers;
}
