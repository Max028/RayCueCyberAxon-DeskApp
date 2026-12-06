using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CyberAxonDesk;

/// <summary>A newer release. Installer* are set only when the release carries an installer GitHub gives a SHA-256 for.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string PageUrl, string? InstallerUrl = null, long InstallerSize = 0, string? InstallerSha256 = null)
{
    public bool CanInstall => InstallerUrl != null && InstallerSha256 != null && InstallerSize > 0;
}

/// <summary>
/// Looks for a newer release on GitHub and, when the user asks, downloads its installer and runs it.
/// - Only this repository's release files are accepted (URL checked), and the download must match the size and the
///   SHA-256 GitHub publishes for that file ("digest"); otherwise it is deleted and nothing runs. The installer is not
///   code-signed, so this checksum is what ties the file to the release.
/// - The request goes to api.github.com with no data but a generic User-Agent; GitHub sees the PC's IP address.
/// - The releases list is read, not /releases/latest: the betas up to 0.9.5 were pre-releases, which /latest skips, and a
///   beta-vX.Y.Z tag must keep counting for the versions that still check for it.
/// </summary>
public static partial class UpdateCheck
{
    public const string Repository = "https://github.com/Max028/RayCueCyberAxon-DeskApp";
    const string ReleasesApi = "https://api.github.com/repos/Max028/RayCueCyberAxon-DeskApp/releases?per_page=20";
    const string DownloadPrefix = Repository + "/releases/download/";

    public static Version Current => Trim(typeof(UpdateCheck).Assembly.GetName().Version ?? new Version(0, 0, 0));

    /// <summary>Where downloaded installers wait to run; emptied when the app starts.</summary>
    public static string DownloadFolder => Path.Combine(Path.GetTempPath(), "CyberAxonDesk-update");

    static HttpClient NewClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"CyberAxonDesk/{Current}");
        return http;
    }

    /// <summary>The newest published release above the running version, or null when up to date. Throws on network errors.</summary>
    public static async Task<UpdateInfo?> FindNewer(CancellationToken ct = default)
    {
        using var http = NewClient(TimeSpan.FromSeconds(10));
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return Newest(await http.GetStringAsync(ReleasesApi, ct), Current);
    }

    /// <summary>
    /// From GitHub's releases JSON, the highest published (not draft) release whose tag is beta-vX.Y.Z or vX.Y.Z and is
    /// newer than <paramref name="current"/>, with its installer when one qualifies. Separate from the network for tests.
    /// </summary>
    public static UpdateInfo? Newest(string releasesJson, Version current)
    {
        UpdateInfo? best = null;
        using var doc = JsonDocument.Parse(releasesJson);
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.TryGetProperty("draft", out var draft) && draft.GetBoolean()) continue;
            var tag = r.GetProperty("tag_name").GetString() ?? "";
            var m = TagPattern().Match(tag);
            if (!m.Success || !Version.TryParse(m.Groups[1].Value, out var v)) continue;
            v = Trim(v);
            if (v <= current || (best != null && v <= best.Version)) continue;
            var page = r.TryGetProperty("html_url", out var url) ? url.GetString() ?? Repository + "/releases" : Repository + "/releases";
            best = new UpdateInfo(v, tag, page);
            if (r.TryGetProperty("assets", out var assets))
                foreach (var a in assets.EnumerateArray())
                {
                    var name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    var link = a.TryGetProperty("browser_download_url", out var d) ? d.GetString() ?? "" : "";
                    var digest = a.TryGetProperty("digest", out var h) && h.ValueKind == JsonValueKind.String ? h.GetString() ?? "" : "";
                    long size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out var sz) ? sz : 0;
                    if (!InstallerName().IsMatch(name) || !link.StartsWith(DownloadPrefix + tag + "/", StringComparison.Ordinal)) continue;
                    if (!digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) || digest.Length != 7 + 64) continue;
                    best = best with { InstallerUrl = link, InstallerSize = size, InstallerSha256 = digest[7..].ToLowerInvariant() };
                    break;
                }
        }
        return best;
    }

    /// <summary>Downloads the installer and checks size and SHA-256; returns its path. Throws InvalidDataException on a mismatch.</summary>
    public static async Task<string> DownloadInstaller(UpdateInfo update, IProgress<double>? progress, CancellationToken ct = default)
    {
        if (!update.CanInstall) throw new InvalidOperationException("This release has no verifiable installer.");
        Directory.CreateDirectory(DownloadFolder);
        var path = Path.Combine(DownloadFolder, Path.GetFileName(new Uri(update.InstallerUrl!).LocalPath));
        using var http = NewClient(TimeSpan.FromMinutes(10));
        using (var response = await http.GetAsync(update.InstallerUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var file = File.Create(path);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, ct)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                if (done > update.InstallerSize) throw new InvalidDataException("The download is larger than the release says.");
                progress?.Report((double)done / update.InstallerSize);
            }
        }
        string hash;
        await using (var check = File.OpenRead(path)) hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(check, ct));
        if (new FileInfo(path).Length != update.InstallerSize || hash != update.InstallerSha256)
        {
            File.Delete(path);
            throw new InvalidDataException("The download does not match the release's SHA-256: it was deleted.");
        }
        return path;
    }

    /// <summary>
    /// Runs a verified installer without questions (/SILENT shows only its progress); the caller must then quit the app.
    /// /FROMAPP=1 makes Setup wait for this app to be gone before its "app is running" check, which a silent Setup
    /// would otherwise answer with Cancel. It keeps settings and keys and starts the new version when done.
    /// </summary>
    public static void RunInstaller(string path) =>
        Process.Start(new ProcessStartInfo(path, "/SILENT /SUPPRESSMSGBOXES /NORESTART /FROMAPP=1") { UseShellExecute = true })?.Dispose();

    /// <summary>Removes installers left from an earlier update (the app restarted after it).</summary>
    public static void CleanDownloads()
    {
        try { if (Directory.Exists(DownloadFolder)) Directory.Delete(DownloadFolder, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static Version Trim(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    [GeneratedRegex(@"^(?:beta-)?v(\d+\.\d+\.\d+)$")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"^CyberAxonDesk-Setup-[\w.\-]+\.exe$")]
    private static partial Regex InstallerName();
}
