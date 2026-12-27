using System.Text.RegularExpressions;

namespace GeneralWebApi.Extensions;

public static partial class StaticFilesExtension
{
    // The Angular build puts a hash in these names (main-A4F7HFA3.js): new content, new name
    [GeneratedRegex(@"-[A-Z0-9]{8}\.\w+$")]
    private static partial Regex HashedFileName();

    /// <summary>
    /// Cache rules of the Angular site. Without them the browser decides by itself how long to keep
    /// a file, and can show the texts of the previous version after a deployment.
    /// </summary>
    public static StaticFileOptions CreateOptions() => new()
    {
        OnPrepareResponse = context =>
            context.Context.Response.Headers.CacheControl = HashedFileName().IsMatch(context.File.Name)
                ? "public, max-age=31536000, immutable"
                : "no-cache" // stored, but checked with the server before each use
    };
}
