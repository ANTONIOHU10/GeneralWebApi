using GeneralWebApi.Application.Services.Assistant;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.Tokenizers;

namespace GeneralWebApi.Embeddings;

/// <summary>
/// multilingual-e5-small, run on the processor of this computer: no text leaves it.
/// The folder has model.onnx and sentencepiece.bpe.model.
/// </summary>
public sealed class E5EmbeddingModel : IEmbeddingModel, IDisposable
{
    private const int MaxTokens = 512; // The model cannot read more
    private const int Start = 0, End = 2;

    private readonly InferenceSession _session;
    private readonly SentencePieceTokenizer _tokenizer;

    public E5EmbeddingModel(string folder)
    {
        using (var file = File.OpenRead(Path.Combine(folder, "sentencepiece.bpe.model")))
            _tokenizer = SentencePieceTokenizer.Create(file, addBeginningOfSentence: false, addEndOfSentence: false);
        _session = new InferenceSession(Path.Combine(folder, "model.onnx"));
    }

    public string Name => "multilingual-e5-small";

    // The model was trained with these two words before every text
    public float[] EmbedQuestion(string text) => Embed($"query: {text}");
    public float[] EmbedPassage(string text) => Embed($"passage: {text}");

    /// <summary>
    /// The numbers the model expects. They are not those of the tokenizer file: the model has one more
    /// at the beginning, and another number for an unknown piece.
    /// </summary>
    public long[] Tokenize(string text) =>
    [
        Start,
        .. _tokenizer.EncodeToIds(text).Take(MaxTokens - 2).Select(id => id == 0 ? 3L : id + 1L),
        End
    ];

    private float[] Embed(string text)
    {
        var ids = Tokenize(text);
        long[] shape = [1, ids.Length];
        using var input = OrtValue.CreateTensorValueFromMemory(ids, shape);
        using var mask = OrtValue.CreateTensorValueFromMemory(Enumerable.Repeat(1L, ids.Length).ToArray(), shape);
        using var types = OrtValue.CreateTensorValueFromMemory(new long[ids.Length], shape);
        var inputs = new Dictionary<string, OrtValue> { ["input_ids"] = input, ["attention_mask"] = mask, ["token_type_ids"] = types }
            .Where(i => _session.InputMetadata.ContainsKey(i.Key))
            .ToDictionary();

        using var options = new RunOptions();
        using var output = _session.Run(options, inputs, ["last_hidden_state"]);

        // One vector for each token: the average is the vector of the text
        var values = output[0].GetTensorDataAsSpan<float>();
        var vector = new float[values.Length / ids.Length];
        for (var i = 0; i < values.Length; i++) vector[i % vector.Length] += values[i];

        var length = MathF.Sqrt(vector.Sum(v => v * v));
        for (var i = 0; i < vector.Length; i++) vector[i] /= length;
        return vector;
    }

    public void Dispose() => _session.Dispose();
}
