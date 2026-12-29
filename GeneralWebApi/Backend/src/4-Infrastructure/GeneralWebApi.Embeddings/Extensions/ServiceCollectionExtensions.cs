using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Services.Assistant;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GeneralWebApi.Embeddings.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>The model takes some hundred MB of memory, so it is loaded only when a search needs it</summary>
    public static IServiceCollection AddEmbeddings(this IServiceCollection services)
    {
        services.AddSingleton<IEmbeddingModel>(provider =>
        {
            var folder = Path.Combine(
                provider.GetRequiredService<IHostEnvironment>().ContentRootPath,
                provider.GetRequiredService<IOptions<AssistantSettings>>().Value.ModelFolder);
            if (!File.Exists(Path.Combine(folder, "model.onnx")))
                throw new InvalidOperationException("The embedding model is not there: download it with the project RagEvaluation, or set Assistant:Search to Keywords");
            return new E5EmbeddingModel(folder);
        });
        services.AddSingleton<Func<IEmbeddingModel>>(provider => provider.GetRequiredService<IEmbeddingModel>);
        return services;
    }
}
