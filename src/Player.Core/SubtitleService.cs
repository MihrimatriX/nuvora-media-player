using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Player.Core;

public record SubtitleItem(
    string Id,
    string ReleaseName,
    string FileName,
    string Language,
    string LanguageCode,
    string Format,
    double Rating,
    int Downloads,
    string DownloadUrl
)
{
    public string DisplayTitle => !string.IsNullOrWhiteSpace(ReleaseName) ? ReleaseName : FileName;
    public string StatsText => $"★ {Rating:0.0} · ↓ {Downloads:N0} · {Format.ToUpperInvariant()}";
    public string LangBadge => LanguageCode.ToUpperInvariant();
}

public static class SubtitleService
{
    static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 16 * 1024 * 1024, // search results; downloads are streamed and limited separately
        DefaultRequestHeaders = { { "User-Agent", "TemporaryUserAgent" } }
    };

    /// <summary>Cleans raw file names into a clean search query (e.g., "The.Matrix.1999.1080p.BluRay.x264" -> "The Matrix 1999")</summary>
    public static string CleanTitleForSearch(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        var name = Path.GetFileNameWithoutExtension(raw);
        name = Regex.Replace(name, @"[\._\-\+]", " ");
        name = Regex.Replace(name, @"(?i)\b(1080p|720p|2160p|4k|bluray|bdrip|webrip|web-dl|x264|x265|hevc|dvdrip|aac|rarbg|yts|proper|repack)\b.*$", "");
        return Regex.Replace(name, @"\s+", " ").Trim();
    }

    public static async Task<List<SubtitleItem>> SearchAsync(string query, string lang = "tur", CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        var cleanQuery = Uri.EscapeDataString(query.Trim());
        var langParam = string.IsNullOrWhiteSpace(lang) || lang == "all" ? "all" : lang;
        var url = $"https://rest.opensubtitles.org/search/query-{cleanQuery}/sublanguageid-{langParam}";

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var res = await Client.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) return [];

            var json = await res.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];

            var list = new List<SubtitleItem>();
            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                var id = elem.TryGetProperty("IDSubtitleFile", out var idE) ? idE.GetString() ?? "" : "";
                var rel = elem.TryGetProperty("MovieReleaseName", out var relE) ? relE.GetString()?.Trim() ?? "" : "";
                var file = elem.TryGetProperty("SubFileName", out var fileE) ? fileE.GetString()?.Trim() ?? "" : "";
                var langName = elem.TryGetProperty("LanguageName", out var lE) ? lE.GetString() ?? "Türkçe" : "Türkçe";
                var langCode = elem.TryGetProperty("ISO639", out var isoE) ? isoE.GetString() ?? "tr" : "tr";
                var fmt = elem.TryGetProperty("SubFormat", out var fmtE) ? fmtE.GetString() ?? "srt" : "srt";
                var dl = elem.TryGetProperty("SubDownloadLink", out var dlE) ? dlE.GetString() ?? "" : "";

                var rating = 0.0;
                if (elem.TryGetProperty("SubRating", out var ratE))
                {
                    if (ratE.ValueKind == JsonValueKind.Number) rating = ratE.GetDouble();
                    else if (ratE.ValueKind == JsonValueKind.String && double.TryParse(ratE.GetString(), out var r)) rating = r;
                }

                var downloads = 0;
                if (elem.TryGetProperty("SubDownloadsCnt", out var downE))
                {
                    if (downE.ValueKind == JsonValueKind.Number) downloads = downE.GetInt32();
                    else if (downE.ValueKind == JsonValueKind.String && int.TryParse(downE.GetString(), out var d)) downloads = d;
                }

                if (!string.IsNullOrWhiteSpace(dl))
                {
                    list.Add(new SubtitleItem(id, rel, file, langName, langCode, fmt, rating, downloads, dl));
                }
            }

            return list;
        }
        catch
        {
            return [];
        }
    }

    /// <summary>Text formats OpenSubtitles serves and mpv reads. Anything else is saved as .srt: mpv detects the real
    /// format from the content, and a server-supplied extension never decides what kind of file lands on disk.</summary>
    static readonly HashSet<string> Formats = new(StringComparer.OrdinalIgnoreCase) { "srt", "ass", "ssa", "sub", "vtt", "smi", "txt", "mpl" };

    /// <summary>Far above any real subtitle; stops a gzip bomb from filling the disk.</summary>
    public const long MaxSubtitleBytes = 32 * 1024 * 1024;

    /// <summary>File name for a search result, built from untrusted server data: no folders, no reserved device names,
    /// and an extension from the known formats.</summary>
    public static string SafeFileName(SubtitleItem item)
    {
        var format = Formats.Contains(item.Format) ? item.Format.ToLowerInvariant() : "srt";
        var name = Sanitize(item.FileName);
        if (name.EndsWith("." + format, StringComparison.OrdinalIgnoreCase)) name = name[..^(format.Length + 1)];
        if (name.Length > 120) name = name[..120];
        name = name.Trim('.', ' ');
        if (name.Length == 0) name = $"subtitle_{Sanitize(item.Id)}";
        if (Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)", RegexOptions.IgnoreCase)) name = "_" + name;
        return $"{name}.{format}";
    }

    // Both separators and ':' on every platform, not only what the current one forbids.
    static string Sanitize(string s) =>
        string.Join("_", s.Split([.. Path.GetInvalidFileNameChars(), '/', '\\', ':'], StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The download link if it points at OpenSubtitles, always over HTTPS; null otherwise.</summary>
    public static Uri? DownloadUri(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)) return null;
        var trusted = new[] { "opensubtitles.org", "opensubtitles.com" }.Any(h =>
            uri.IdnHost.Equals(h, StringComparison.OrdinalIgnoreCase) || uri.IdnHost.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
        if (!trusted || !uri.IsDefaultPort) return null;
        return uri.Scheme == Uri.UriSchemeHttps ? uri : new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri;
    }

    /// <summary>Copies at most <paramref name="maxBytes"/>; a longer source is an error, not a truncated file.</summary>
    public static async Task CopyLimitedAsync(Stream source, Stream target, long maxBytes, CancellationToken ct = default)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > maxBytes) throw new InvalidDataException($"Subtitle is larger than {maxBytes} bytes.");
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }

    public static async Task<string?> DownloadAndDecompressAsync(SubtitleItem item, string targetDir, CancellationToken ct = default)
    {
        if (DownloadUri(item.DownloadUrl) is not { } uri) return null;
        string? partial = null;
        try
        {
            Directory.CreateDirectory(targetDir);
            using var res = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!res.IsSuccessStatusCode) return null;

            var targetFile = Path.Combine(targetDir, SafeFileName(item));
            partial = $"{targetFile}.{Guid.NewGuid():N}.part";
            await using (var stream = await res.Content.ReadAsStreamAsync(ct))
            await using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
            await using (var fs = File.Create(partial))
                await CopyLimitedAsync(gzip, fs, MaxSubtitleBytes, ct);

            File.Move(partial, targetFile, overwrite: true);
            return targetFile;
        }
        catch
        {
            try { if (partial is not null) File.Delete(partial); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            return null;
        }
    }
}
