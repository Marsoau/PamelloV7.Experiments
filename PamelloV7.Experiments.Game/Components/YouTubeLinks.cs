using System;
using System.Text.RegularExpressions;

namespace PamelloV7.Experiments.Game.Components;

/// <summary>
/// Recognises YouTube videos in dropped text, however the browser hands them over, and turns them into one plain URL.
/// </summary>
public static partial class YouTubeLinks
{
    /// <summary>
    /// If <paramref name="text"/> points at a YouTube video (watch page, youtu.be, shorts, embed, live, YouTube Music,
    /// mobile site, or a thumbnail image), returns <c>https://www.youtube.com/watch?v=ID</c> without the extras
    /// (timestamp, playlist, tracking); otherwise returns <paramref name="text"/> unchanged.
    /// </summary>
    public static string Normalize(string text) => VideoId(text) is { } id ? $"https://www.youtube.com/watch?v={id}" : text;

    /// <summary>The video id <paramref name="text"/> points at, or null if it isn't a YouTube video link.</summary>
    public static string VideoId(string text) {
        text = text.Trim();

        // Browsers sometimes hand over links without the scheme.
        if (!text.Contains("://")) text = "https://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)) return null;

        string host = uri.Host.ToLowerInvariant();
        string[] path = uri.AbsolutePath.Trim('/').Split('/');

        string id = null;

        if (host is "youtu.be" or "www.youtu.be")
            id = path[0];
        else if (host.EndsWith("youtube.com") || host.EndsWith("youtube-nocookie.com")) {
            if (path[0] == "watch")
                id = queryValue(uri.Query, "v");
            else if (path.Length >= 2 && path[0] is "shorts" or "embed" or "live" or "v" or "e")
                id = path[1];
        }
        // Thumbnails: i.ytimg.com/vi/ID/hqdefault.jpg, img.youtube.com/vi/ID/maxresdefault.jpg (also "vi_webp").
        if (id == null && (host.EndsWith("ytimg.com") || host == "img.youtube.com") && path.Length >= 2 && path[0].StartsWith("vi"))
            id = path[1];

        return id != null && videoId().IsMatch(id) ? id : null;
    }

    private static string queryValue(string query, string key) {
        foreach (string part in query.TrimStart('?').Split('&')) {
            int eq = part.IndexOf('=');
            if (eq > 0 && part[..eq] == key) return Uri.UnescapeDataString(part[(eq + 1)..]);
        }

        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex videoId();
}
