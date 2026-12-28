namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>
/// Turns a text into a vector of length 1: texts with a similar meaning get vectors that point the same way
/// </summary>
public interface IEmbeddingModel
{
    string Name { get; }

    /// <summary>Many models treat a question and a passage differently, so the two are never mixed up</summary>
    float[] EmbedQuestion(string text);
    float[] EmbedPassage(string text);
}
