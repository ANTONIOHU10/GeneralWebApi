using System.Globalization;
using System.Text.RegularExpressions;

namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>Reads a policy written in Markdown and splits it into passages</summary>
public static partial class PolicyParser
{
    // The embedding model reads at most 512 tokens and would silently leave out the rest
    private const int MaxPassageLength = 800;

    /// <summary>All Markdown files, always in the same order</summary>
    public static List<Policy> ReadFolder(string folder) =>
        Directory.GetFiles(folder, "*.md")
            .Order(StringComparer.Ordinal)
            .Select(path => Parse(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)))
            .ToList();

    /// <summary>A header with "name: value" lines between two lines of ---, then the text</summary>
    public static Policy Parse(string id, string content)
    {
        var parts = content.ReplaceLineEndings("\n").Split("---\n", 3);
        if (parts.Length != 3 || parts[0].Length > 0) throw new FormatException($"{id} has no header");
        var header = parts[1].Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(':', 2))
            .ToDictionary(pair => pair[0].Trim(), pair => pair[1].Trim());

        // Without a known access the document must not be readable by everybody
        if (header.GetValueOrDefault("access") is not ("all" or "manager")) throw new FormatException($"{id} needs the access all or manager");
        return new Policy(id, header["title"], header["access"],
            header.TryGetValue("validUntil", out var until) ? DateOnly.ParseExact(until, "yyyy-MM-dd", CultureInfo.InvariantCulture) : null,
            parts[2].Trim());
    }

    /// <summary>One passage for each section with a "## " title, more for a long one, and none without a text</summary>
    public static IEnumerable<Passage> Split(Policy policy)
    {
        // The first part is before the first title, then title and text take turns
        var parts = Heading().Split(policy.Text.ReplaceLineEndings("\n"));
        for (var i = 0; i < parts.Length; i += 2)
            foreach (var text in SplitLong(parts[i].Trim()))
                yield return new Passage(policy, i == 0 ? policy.Title : parts[i - 1].Trim(), text);
    }

    /// <summary>At the end of a paragraph, otherwise of a line, a sentence or a word</summary>
    private static IEnumerable<string> SplitLong(string text)
    {
        while (text.Length > MaxPassageLength)
        {
            var start = text[..MaxPassageLength];
            var end = new[] { "\n\n", "\n", ". ", "。", " " }
                .Select(mark => (At: start.LastIndexOf(mark, StringComparison.Ordinal), mark.Length))
                .Where(m => m.At > MaxPassageLength / 4) // No tiny passages
                .Select(m => m.At + m.Length)
                .FirstOrDefault(MaxPassageLength);
            yield return text[..end].Trim();
            text = text[end..].Trim();
        }
        if (text.Length > 0)
            yield return text;
    }

    [GeneratedRegex(@"^## +(.+)$", RegexOptions.Multiline)]
    private static partial Regex Heading();
}
