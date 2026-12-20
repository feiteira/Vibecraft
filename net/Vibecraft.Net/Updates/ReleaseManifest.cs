using System.Text.Json;

namespace Vibecraft.Net.Updates;

public sealed record ReleaseArtifactInfo(
    string Platform,
    string PackageRoot,
    string Launcher,
    string Archive,
    string Sha256,
    long Bytes);

/// <summary>Parses the <c>release-manifest.json</c> asset published by export_release.sh.</summary>
public sealed record ReleaseManifest(
    string Version,
    string GodotTemplateVersion,
    string GeneratedAtUtc,
    IReadOnlyList<ReleaseArtifactInfo> Artifacts)
{
    public static ReleaseManifest Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new UpdateException("Release manifest was empty.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new UpdateException("Release manifest root was not an object.");
            }

            var version = ReadRequiredString(root, "version");
            var godotTemplateVersion = ReadOptionalString(root, "godotTemplateVersion");
            var generatedAt = ReadOptionalString(root, "generatedAtUtc");
            if (!root.TryGetProperty("artifacts", out var artifactsElement) ||
                artifactsElement.ValueKind != JsonValueKind.Array)
            {
                throw new UpdateException("Release manifest is missing an artifacts array.");
            }

            var artifacts = new List<ReleaseArtifactInfo>();
            foreach (var element in artifactsElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var platform = ReadRequiredString(element, "platform");
                var archive = ReadRequiredString(element, "archive");
                var sha256 = ReadRequiredString(element, "sha256");
                if (sha256.Length != 64 || !IsHex(sha256))
                {
                    throw new UpdateException($"Release manifest has an invalid sha256 for {platform}.");
                }

                var bytes = 0L;
                if (element.TryGetProperty("bytes", out var bytesElement) &&
                    bytesElement.ValueKind == JsonValueKind.Number &&
                    bytesElement.TryGetInt64(out var parsedBytes))
                {
                    bytes = parsedBytes;
                }

                if (bytes < 0)
                {
                    throw new UpdateException($"Release manifest has an invalid byte count for {platform}.");
                }

                artifacts.Add(new ReleaseArtifactInfo(
                    platform,
                    ReadOptionalString(element, "packageRoot"),
                    ReadOptionalString(element, "launcher"),
                    archive,
                    sha256.ToLowerInvariant(),
                    bytes));
            }

            if (artifacts.Count == 0)
            {
                throw new UpdateException("Release manifest contains no artifacts.");
            }

            return new ReleaseManifest(version, godotTemplateVersion, generatedAt, artifacts);
        }
        catch (JsonException exception)
        {
            throw new UpdateException("Release manifest was not valid JSON.", exception);
        }
    }

    public ReleaseArtifactInfo? FindPlatform(string platformId) =>
        Artifacts.FirstOrDefault(artifact =>
            string.Equals(artifact.Platform, platformId, StringComparison.OrdinalIgnoreCase));

    private static string ReadRequiredString(JsonElement element, string property)
    {
        var value = ReadOptionalString(element, property);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new UpdateException($"Release manifest is missing '{property}'.");
        }

        return value;
    }

    private static string ReadOptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static bool IsHex(string text)
    {
        foreach (var character in text)
        {
            if (!Uri.IsHexDigit(character))
            {
                return false;
            }
        }

        return true;
    }
}
