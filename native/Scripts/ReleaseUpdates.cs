using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Homeform;

public sealed record ReleaseAsset(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("browser_download_url")] string Url,
    [property: JsonPropertyName("size")] long Size,
    [property: JsonPropertyName("digest")] string? Digest = null);
public sealed record GithubRelease(
    [property: JsonPropertyName("tag_name")] string Tag,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("body")] string? Notes,
    [property: JsonPropertyName("draft")] bool Draft,
    [property: JsonPropertyName("prerelease")] bool Prerelease,
    [property: JsonPropertyName("assets")] ReleaseAsset[] Assets);
public sealed record ReleaseUpdate(string Kind, string Id, string Version, string Name, string Notes,
    ReleaseAsset Asset, ReleaseAsset? Checksum);

// No embedded credentials: this feed must be a public repository.
public sealed class ReleaseUpdates : IDisposable
{
    public const string Repository = "TurtleGods/IkeaDesign";
    public static string CurrentVersion => typeof(ReleaseUpdates).Assembly.GetName().Version!.ToString(3);
    private readonly HttpClient _http;
    private static readonly Regex Tag = new(@"^(?:(models|materials)-([a-z0-9-]+)-)?v(\d+\.\d+\.\d+)$");
    public ReleaseUpdates(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        _http.Timeout = Timeout.InfiniteTimeSpan;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Homeform-Updater/1.0");
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        _http.DefaultRequestHeaders.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
    }

    public async Task<List<ReleaseUpdate>> CheckAsync(string platform, IReadOnlyDictionary<string,string> installed,
        string currentVersion, CancellationToken cancellation = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        var releases = new List<GithubRelease>();
        for (int page = 1; ; page++)
        {
            if (page > 20) throw new IOException("發行版本過多，無法完成版本檢查。");
            using var response = await _http.GetAsync($"https://api.github.com/repos/{Repository}/releases?per_page=100&page={page}", timeout.Token);
            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
                throw new IOException("GitHub 暫時限制請求次數，請稍後再檢查。");
            response.EnsureSuccessStatusCode();
            var items = JsonSerializer.Deserialize<GithubRelease[]>(await response.Content.ReadAsStringAsync(timeout.Token))
                ?? throw new InvalidDataException("GitHub 回傳無效版本清單。");
            releases.AddRange(items);
            if (items.Length < 100) break;
        }
        return Select(releases, platform, installed, currentVersion);
    }

    public static List<ReleaseUpdate> Select(IEnumerable<GithubRelease> releases, string platform,
        IReadOnlyDictionary<string,string> installed, string currentVersion)
    {
        var candidates = new List<ReleaseUpdate>();
        foreach (var release in releases.Where(r => !r.Draft && !r.Prerelease))
        {
            var match = Tag.Match(release.Tag);
            if (!match.Success) continue;
            string kind = match.Groups[1].Success ? match.Groups[1].Value : "app";
            string slug = match.Groups[2].Value, version = match.Groups[3].Value;
            string id = kind == "app" ? "app" : kind == "materials" && slug == "starter" ? "homeform-surfaces" : "homeform-" + slug;
            string? current = kind == "app" ? currentVersion : installed.GetValueOrDefault(kind + ":" + id);
            if (current != null && ModelPackStore.CompareVersions(version, current) <= 0) continue;
            var assets = release.Assets ?? Array.Empty<ReleaseAsset>();
            var zips = assets.Where(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                && (kind != "app" || a.Name == $"Homeform-{platform}.zip")).ToArray();
            // Ambiguous pack releases require an explicit single installable ZIP.
            if (zips.Length != 1) continue;
            var asset = zips[0];
            var checksum = assets.FirstOrDefault(a => a.Name == asset.Name + ".sha256");
            if (checksum == null && !Regex.IsMatch(asset.Digest ?? "", @"^sha256:[a-fA-F0-9]{64}$")) continue;
            candidates.Add(new(kind, id, version, release.Name ?? release.Tag, release.Notes ?? "", asset, checksum));
        }
        return candidates.GroupBy(u => u.Kind + ":" + u.Id)
            .Select(g => g.OrderByDescending(u => u.Version, Comparer<string>.Create(ModelPackStore.CompareVersions)).First())
            .OrderBy(u => u.Kind == "app" ? 0 : 1).ThenBy(u => u.Name).ToList();
    }

    public static void ValidateDownloadUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "github.com"
            || !uri.IsDefaultPort || uri.UserInfo.Length != 0
            || !uri.AbsolutePath.StartsWith("/" + Repository + "/releases/download/", StringComparison.Ordinal))
            throw new InvalidDataException("下載網址不是指定 GitHub 專案的 Release 附件。");
    }

    public async Task<string> DownloadAsync(ReleaseUpdate update, string directory, IProgress<double>? progress,
        CancellationToken cancellation = default)
    {
        ValidateDownloadUrl(update.Asset.Url);
        long limit = update.Kind == "app" ? 1536L * 1024 * 1024 : 512L * 1024 * 1024;
        if (update.Asset.Size <= 0 || update.Asset.Size > limit) throw new InvalidDataException("更新附件大小超出限制。");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));
        string expected;
        if (Regex.IsMatch(update.Asset.Digest ?? "", @"^sha256:[a-fA-F0-9]{64}$")) expected = update.Asset.Digest![7..];
        else
        {
            if (update.Checksum == null) throw new InvalidDataException("更新缺少 SHA-256。");
            ValidateDownloadUrl(update.Checksum.Url);
            if (update.Checksum.Size > 4096) throw new InvalidDataException("校驗檔過大。");
            using var check = await _http.GetAsync(update.Checksum.Url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            check.EnsureSuccessStatusCode();
            await using var stream = await check.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[4097]; int used = 0, count;
            while (used < buffer.Length && (count = await stream.ReadAsync(buffer.AsMemory(used), timeout.Token)) > 0) used += count;
            string content = System.Text.Encoding.UTF8.GetString(buffer, 0, used).Trim();
            var match = Regex.Match(content, @"^([a-fA-F0-9]{64})(?:\s+\*?([^\r\n]+))?$");
            if (used > 4096 || !match.Success || (match.Groups[2].Success && match.Groups[2].Value != update.Asset.Name))
                throw new InvalidDataException("SHA-256 校驗檔格式或檔名不符。");
            expected = match.Groups[1].Value;
        }
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".zip");
        try
        {
            using var response = await _http.GetAsync(update.Asset.Url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync(timeout.Token))
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[81920]; long total = 0; int count; int lastPercent = -1;
                while ((count = await input.ReadAsync(buffer, timeout.Token)) > 0)
                {
                    total += count;
                    if (total > limit || total > update.Asset.Size) throw new InvalidDataException("下載大小不符。");
                    hash.AppendData(buffer, 0, count);
                    await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token);
                    int percent = (int)((double)total / update.Asset.Size * 100);
                    if (percent != lastPercent) { progress?.Report(percent); lastPercent = percent; }
                }
                if (total != update.Asset.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("更新檔 SHA-256 或大小驗證失敗。");
            }
            return path;
        }
        catch { if (File.Exists(path)) File.Delete(path); throw; }
    }
    public void Dispose() => _http.Dispose();
}
