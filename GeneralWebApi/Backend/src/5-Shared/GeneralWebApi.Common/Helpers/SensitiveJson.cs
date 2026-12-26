using System.Text.RegularExpressions;

namespace GeneralWebApi.Common.Helpers;

/// <summary>
/// Hides passwords and tokens in JSON text, so that it can be stored in or read from the audit log
/// </summary>
public static partial class SensitiveJson
{
    // Works on the text because a long request body is stored cut off, which is no longer valid JSON
    [GeneratedRegex("""("[^"]*(?:password|token|secret|apikey)[^"]*"\s*:\s*)"(?:[^"\\]|\\.)*"?""", RegexOptions.IgnoreCase)]
    private static partial Regex SensitiveValue();

    public static string? Mask(string? json) =>
        json is null ? null : SensitiveValue().Replace(json, "$1\"***\"");
}
