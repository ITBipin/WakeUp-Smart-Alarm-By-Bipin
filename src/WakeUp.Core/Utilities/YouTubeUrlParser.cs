using System.Text.RegularExpressions;

namespace WakeUp.Core.Utilities;

public sealed record YouTubeUrlValidationResult(
    bool IsValid,
    string? VideoId = null,
    string? CanonicalUrl = null,
    string? EmbedUrl = null,
    string? ThumbnailUrl = null,
    string? ErrorMessage = null);

public static partial class YouTubeUrlParser
{
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "music.youtube.com",
        "youtu.be",
        "www.youtu.be",
        "youtube-nocookie.com",
        "www.youtube-nocookie.com"
    };

    [GeneratedRegex(@"^[a-zA-Z0-9_-]{11}$", RegexOptions.Compiled)]
    private static partial Regex VideoIdRegex();

    public static YouTubeUrlValidationResult Validate(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return new YouTubeUrlValidationResult(false, ErrorMessage: "Please enter a YouTube URL.");
        }

        var trimmed = rawUrl.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            return new YouTubeUrlValidationResult(false, ErrorMessage: "The URL format is invalid.");
        }

        if (uri.Scheme is not ("http" or "https"))
        {
            return new YouTubeUrlValidationResult(false, ErrorMessage: "Only HTTP and HTTPS YouTube links are supported.");
        }

        if (!AllowedHosts.Contains(uri.Host))
        {
            return new YouTubeUrlValidationResult(false, ErrorMessage: "Only official YouTube URLs are supported.");
        }

        var videoId = ExtractVideoId(uri);
        if (string.IsNullOrEmpty(videoId) || !VideoIdRegex().IsMatch(videoId))
        {
            return new YouTubeUrlValidationResult(false, ErrorMessage: "Could not find a valid 11-character YouTube video ID.");
        }

        return new YouTubeUrlValidationResult(
            IsValid: true,
            VideoId: videoId,
            CanonicalUrl: $"https://www.youtube.com/watch?v={videoId}",
            EmbedUrl: $"https://www.youtube.com/embed/{videoId}",
            ThumbnailUrl: $"https://i.ytimg.com/vi/{videoId}/hqdefault.jpg");
    }

    public static bool IsValidVideoId(string? videoId) =>
        !string.IsNullOrEmpty(videoId) && VideoIdRegex().IsMatch(videoId);

    private static string? ExtractVideoId(Uri uri)
    {
        var host = uri.Host.ToLowerInvariant();
        var segments = uri.AbsolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (host is "youtu.be" or "www.youtu.be")
        {
            return segments.Length >= 1 ? segments[0] : null;
        }

        var query = ParseQueryString(uri.Query);
        if (query.TryGetValue("v", out var vParam) && !string.IsNullOrWhiteSpace(vParam))
        {
            return vParam;
        }

        if (segments.Length >= 2)
        {
            var prefix = segments[0].ToLowerInvariant();
            if (prefix is "embed" or "shorts" or "live" or "v")
            {
                return segments[1];
            }
        }

        return null;
    }

    private static Dictionary<string, string> ParseQueryString(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(query))
            return result;

        var raw = query.StartsWith('?') ? query[1..] : query;
        foreach (var pair in raw.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            if (idx <= 0) continue;

            var key = Uri.UnescapeDataString(pair[..idx]);
            var value = Uri.UnescapeDataString(pair[(idx + 1)..]);
            result[key] = value;
        }

        return result;
    }
}
