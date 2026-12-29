using System.Security.Cryptography;

namespace GeneralWebApi.RagEvaluation;

/// <summary>
/// Downloads the embedding model (475 MB, MIT license) to Backend/models, which is not in git.
/// Always the same revision, and every file must have the expected SHA-256.
/// </summary>
public static class ModelDownload
{
    private const string Source = "https://huggingface.co/intfloat/multilingual-e5-small/resolve/614241f622f53c4eeff9890bdc4f31cfecc418b3";

    private static readonly (string Remote, string Name, string Sha256)[] Files =
    [
        ("onnx/model.onnx", "model.onnx", "ca456c06b3a9505ddfd9131408916dd79290368331e7d76bb621f1cba6bc8665"),
        ("sentencepiece.bpe.model", "sentencepiece.bpe.model", "cfc8146abe2a0488e9e2a0c56de7952f7c11ab059eca145a0a727afce0db2865")
    ];

    public static readonly string Backend = FindBackend();

    public static readonly string Folder = Path.Combine(Backend, "models", "multilingual-e5-small");

    public static bool IsReady => Files.All(f => File.Exists(Path.Combine(Folder, f.Name)));

    public static async Task RunAsync()
    {
        Directory.CreateDirectory(Folder);
        using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        foreach (var (remote, name, expected) in Files)
        {
            var path = Path.Combine(Folder, name);
            if (File.Exists(path) && await HashAsync(path) == expected)
            {
                Console.WriteLine($"{name} is already there");
                continue;
            }

            Console.WriteLine($"Downloading {name}");
            var part = $"{path}.part"; // The name without .part only for a complete file
            await using (var from = await http.GetStreamAsync($"{Source}/{remote}"))
            await using (var to = File.Create(part))
                await from.CopyToAsync(to);
            if (await HashAsync(part) != expected)
            {
                File.Delete(part);
                throw new InvalidDataException($"{name} is not the expected file");
            }
            File.Move(part, path, overwrite: true);
        }
        Console.WriteLine($"Ready in {Folder}");
    }

    private static async Task<string> HashAsync(string path)
    {
        await using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file));
    }

    // The folder of the solution
    private static string FindBackend()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "GeneralWebApi.sln")))
                return folder.FullName;
        throw new DirectoryNotFoundException("The program must run inside the repository");
    }
}
