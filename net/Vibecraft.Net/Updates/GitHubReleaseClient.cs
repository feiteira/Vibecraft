using System.Text.Json;

namespace Vibecraft.Net.Updates;

public class UpdateException : Exception
{
    public UpdateException(string message)
        : base(message)
    {
    }

    public UpdateException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed record ReleaseAssetInfo(
    string Name,
    string BrowserDownloadUrl,
    long Size,
    string? Sha256Digest)
{
    /// <summary>Returns the digest without the <c>sha256:</c> GitHub prefix, when present.</summary>
    public string? Sha256 => Sha256Digest is { Length: 71 } digest &&
                             digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
        ? digest["sha256:".Length..]
        : null;
}

public sealed record AvailableUpdate(
    GameVersion Version,
    string VersionLabel,
    string TagName,
    string ReleaseName,
    string ReleaseUrl,
    string Notes,
    string? PublishedAt,
    IReadOnlyList<ReleaseAssetInfo> Assets)
{
    public ReleaseAssetInfo? FindAsset(string name) =>
        Assets.FirstOrDefault(asset => string.Equals(asset.Name, name, StringComparison.OrdinalIgnoreCase));
}

public sealed record ReleaseCheckResult(
    GameVersion CurrentVersion,
    AvailableUpdate? Update)
{
    public bool IsUpdateAvailable => Update is not null;
}

/// <summary>
/// Checks the public GitHub Releases API for stable Vibecraft releases. Draft
/// releases, prereleases, and the rolling nightly tag are ignored.
/// </summary>
public sealed class GitHubReleaseClient
{
    public const string DefaultOwner = "feiteira";
    public const string DefaultRepo = "Vibecraft";
    public const string DefaultReleasesUrl =
        "https://api.github.com/repos/" + DefaultOwner + "/" + DefaultRepo + "/releases?per_page=30";

    private readonly HttpClient _httpClient;
    private readonly string _releasesUrl;

    public GitHubReleaseClient(
        HttpClient? httpClient = null,
        string owner = DefaultOwner,
        string repo = DefaultRepo)
    {
        _httpClient = httpClient ?? CreateDefaultHttpClient();
        _releasesUrl = $"https://api.github.com/repos/{owner}/{repo}/releases?per_page=30";
    }

    public static HttpClient CreateDefaultHttpClient()
    {
        // Per-request timeouts are applied below so large archive downloads are
        // not cut off by the short release-metadata timeout.
        var client = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Vibecraft-Updater");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public async Task<ReleaseCheckResult> CheckForUpdateAsync(
        string currentVersion,
        CancellationToken cancellationToken = default)
    {
        if (!GameVersion.TryParse(currentVersion, out var current))
        {
            throw new ArgumentException($"Invalid current version '{currentVersion}'.", nameof(currentVersion));
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(20));
        var requestToken = timeoutCts.Token;
        using var request = new HttpRequestMessage(HttpMethod.Get, _releasesUrl);
        request.Headers.UserAgent.ParseAdd($"Vibecraft/{currentVersion}");
        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            requestToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var reason = response.StatusCode == System.Net.HttpStatusCode.Forbidden
                ? "GitHub API rate limit or access denied"
                : $"GitHub returned {(int)response.StatusCode} {response.ReasonPhrase}";
            throw new UpdateException(reason);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(requestToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: requestToken).ConfigureAwait(false);
        return EvaluateReleases(document.RootElement, current);
    }

    public static ReleaseCheckResult EvaluateReleases(string json, string currentVersion)
    {
        if (!GameVersion.TryParse(currentVersion, out var current))
        {
            throw new ArgumentException($"Invalid current version '{currentVersion}'.", nameof(currentVersion));
        }

        using var document = JsonDocument.Parse(json);
        return EvaluateReleases(document.RootElement, current);
    }

    public static ReleaseCheckResult EvaluateReleases(JsonElement root, GameVersion currentVersion)
    {
        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new UpdateException("GitHub releases response was not an array.");
        }

        AvailableUpdate? best = null;
        foreach (var release in root.EnumerateArray())
        {
            if (release.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (ReadBool(release, "draft") || ReadBool(release, "prerelease"))
            {
                continue;
            }

            var tag = ReadString(release, "tag_name") ?? string.Empty;
            var name = ReadString(release, "name") ?? string.Empty;
            if (ContainsNightly(tag) || ContainsNightly(name))
            {
                continue;
            }

            if (!GameVersion.TryParseReleaseTag(tag, out var version) || version <= currentVersion)
            {
                continue;
            }

            if (best is not null && version <= best.Version)
            {
                continue;
            }

            var assets = new List<ReleaseAssetInfo>();
            if (release.TryGetProperty("assets", out var assetsElement) &&
                assetsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var assetElement in assetsElement.EnumerateArray())
                {
                    if (assetElement.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var assetName = ReadString(assetElement, "name");
                    var url = ReadString(assetElement, "browser_download_url");
                    if (string.IsNullOrWhiteSpace(assetName) || string.IsNullOrWhiteSpace(url))
                    {
                        continue;
                    }

                    assets.Add(new ReleaseAssetInfo(
                        assetName,
                        url,
                        ReadLong(assetElement, "size"),
                        ReadString(assetElement, "digest")));
                }
            }

            best = new AvailableUpdate(
                version,
                version.ToDisplayString(),
                tag,
                string.IsNullOrWhiteSpace(name) ? tag : name,
                ReadString(release, "html_url") ?? string.Empty,
                ReadString(release, "body") ?? string.Empty,
                ReadString(release, "published_at"),
                assets);
        }

        return new ReleaseCheckResult(currentVersion, best);
    }

    private static bool ContainsNightly(string text) =>
        text.Contains("nightly", StringComparison.OrdinalIgnoreCase);

    private static bool ReadBool(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static long ReadLong(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String &&
            long.TryParse(value.GetString(), out var parsed))
        {
            return parsed;
        }

        return 0;
    }
}
