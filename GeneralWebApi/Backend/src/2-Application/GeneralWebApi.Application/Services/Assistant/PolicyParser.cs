using System.Globalization;

namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>Reads a policy written in Markdown and splits it into passages</summary>
public static class PolicyParser
{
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

    /// <summary>One passage for each section with a "## " title</summary>
    public static IEnumerable<Passage> Split(Policy policy) =>
        policy.Text.Split("## ", StringSplitOptions.RemoveEmptyEntries)
            .Select(section => section.Split('\n', 2))
            .Select(lines => new Passage(policy, lines[0].Trim(), lines[1].Trim()));
}
