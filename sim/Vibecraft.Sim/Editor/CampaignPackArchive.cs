using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Editor;

public sealed record CampaignPackEntry(
    string Path,
    long UncompressedBytes,
    long CompressedBytes);

public sealed record CampaignPackValidationIssue(string Code, string Message);

public sealed record CampaignPackValidationReport(
    bool Ok,
    IReadOnlyList<CampaignPackValidationIssue> Issues,
    CampaignManifestDefinition? Manifest = null)
{
    public IReadOnlyList<CampaignPackValidationIssue> Errors => Issues;

    public int ErrorCount => Issues.Count;

    public string? FirstError => Issues.Count > 0 ? Issues[0].Message : null;
}

public sealed record CampaignPackFile(string Path, byte[] Data);

/// <summary>In-memory representation of a validated `.vccamp` pack.</summary>
public sealed class CampaignPack
{
    public CampaignManifestDefinition Manifest { get; set; } = new();

    /// <summary>Map files keyed by archive-relative path (for example maps/intro.vcmap.json).</summary>
    public Dictionary<string, string> Maps { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> MapFiles
    {
        get => Maps;
        set => Maps = value ?? new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public Dictionary<string, string> Codex { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Raw strings/&lt;locale&gt;.json payloads keyed by locale (or archive path).</summary>
    public Dictionary<string, string> LocalizationFiles { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, IReadOnlyDictionary<string, string>> LocalizationOverlays { get; set; } =
        new(StringComparer.Ordinal);

    public Dictionary<string, string> Strings { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, byte[]> Portraits { get; set; } = new(StringComparer.Ordinal);

    public Dictionary<string, byte[]> Files { get; set; } = new(StringComparer.Ordinal);

    public IReadOnlyList<CampaignPackEntry> Entries { get; set; } = Array.Empty<CampaignPackEntry>();

    public string? Locale { get; set; }

    public string? Sha256 { get; set; }

    public IReadOnlyDictionary<string, string> ResolveStrings(string? locale = null)
    {
        var chosen = string.IsNullOrWhiteSpace(locale) ? Locale ?? "en" : locale!;
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (LocalizationOverlays.TryGetValue("en", out var english))
        {
            foreach (var pair in english)
            {
                result[pair.Key] = pair.Value;
            }
        }

        if (!string.Equals(chosen, "en", StringComparison.OrdinalIgnoreCase) &&
            LocalizationOverlays.TryGetValue(chosen, out var localized))
        {
            foreach (var pair in localized)
            {
                result[pair.Key] = pair.Value;
            }
        }
        else if (LocalizationOverlays.TryGetValue(chosen, out var same))
        {
            foreach (var pair in same)
            {
                result[pair.Key] = pair.Value;
            }
        }

        return result;
    }
}

/// <summary>
/// Pure-BCL `.vccamp` campaign pack reader, writer and strict security validator
/// (RFC §7): 25 MiB pack cap, path traversal rejection, whitelisted folders and
/// extensions, PNG magic/512x512/512 KiB caps, duplicate/case collision rejection,
/// required manifest v2 and deterministic `strings/&lt;locale&gt;.json` overlays.
/// </summary>
public static class CampaignPackArchive
{
    public const string Extension = ".vccamp";
    public const long MaxPackBytes = 25L * 1024 * 1024;
    public const long MaxUnpackedBytes = MaxPackBytes;
    public const long MaxCompressedBytes = MaxPackBytes;
    public const int MaxPortraitDimension = 512;
    public const int MaxPortraitBytes = 512 * 1024;
    public const int MaxPackBytesInt = 25 * 1024 * 1024;

    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    private static readonly HashSet<string> AllowedFolders = new(StringComparer.Ordinal)
    {
        "maps",
        "codex",
        "strings",
        "portraits"
    };

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static CampaignPackValidationReport Validate(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return Invalid("path-invalid", "Pack path must not be empty.");
        }

        if (!File.Exists(path))
        {
            return Invalid("file-missing", $"Campaign pack '{path}' does not exist.");
        }

        var info = new FileInfo(path);
        if (info.Length > MaxCompressedBytes)
        {
            return Invalid("pack-too-large", $"Campaign pack exceeds the {MaxPackBytes} byte cap.");
        }

        using var stream = File.OpenRead(path);
        return Validate(stream);
    }

    public static CampaignPackValidationReport Validate(byte[] bytes)
    {
        if (bytes is null)
        {
            return Invalid("pack-null", "Campaign pack bytes are null.");
        }

        if (bytes.LongLength > MaxCompressedBytes)
        {
            return Invalid("pack-too-large", $"Campaign pack exceeds the {MaxPackBytes} byte cap.");
        }

        using var stream = new MemoryStream(bytes, writable: false);
        return Validate(stream);
    }

    public static CampaignPackValidationReport Validate(Stream stream)
    {
        if (stream is null)
        {
            return Invalid("pack-null", "Campaign pack stream is null.");
        }

        if (stream.CanSeek)
        {
            if (stream.Length > MaxCompressedBytes)
            {
                return Invalid("pack-too-large", $"Campaign pack exceeds the {MaxPackBytes} byte cap.");
            }
        }

        var startPosition = stream.CanSeek ? stream.Position : 0;
        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var issues = new List<CampaignPackValidationIssue>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalUncompressed = 0;
            long totalCompressed = 0;
            var mapCount = 0;
            var campaignCount = 0;
            CampaignManifestDefinition? manifest = null;

            foreach (var entry in archive.Entries)
            {
                var validation = ValidateEntryPath(entry.FullName);
                if (validation.ErrorCode is not null)
                {
                    issues.Add(new CampaignPackValidationIssue(validation.ErrorCode, validation.Message!));
                    continue;
                }

                if (IsSymlink(entry))
                {
                    issues.Add(new CampaignPackValidationIssue("symlink", $"Entry '{entry.FullName}' is a symbolic link."));
                    continue;
                }

                var normalized = validation.NormalizedPath!;
                if (!seenPaths.Add(normalized))
                {
                    issues.Add(new CampaignPackValidationIssue(
                        "duplicate-entry",
                        $"Duplicate or case-colliding entry '{normalized}'."));
                    continue;
                }

                if (validation.IsDirectory)
                {
                    continue;
                }

                if (entry.CompressedLength > 0)
                {
                    totalCompressed += entry.CompressedLength;
                    if (totalCompressed > MaxCompressedBytes)
                    {
                        issues.Add(new CampaignPackValidationIssue(
                            "pack-too-large",
                            $"Compressed campaign pack exceeds the {MaxPackBytes} byte cap."));
                        break;
                    }
                }

                if (normalized != "campaign.json" && normalized.StartsWith("portraits/", StringComparison.Ordinal))
                {
                    if (entry.Length > MaxPortraitBytes)
                    {
                        issues.Add(new CampaignPackValidationIssue(
                            "portrait-too-large",
                            $"Portrait '{normalized}' exceeds the {MaxPortraitBytes} byte cap."));
                        continue;
                    }
                }

                var perEntryLimit = normalized.StartsWith("portraits/", StringComparison.Ordinal)
                    ? Math.Min(MaxUnpackedBytes, MaxPortraitBytes)
                    : MaxUnpackedBytes;
                var bytes = ReadEntryBytes(entry, perEntryLimit, out var tooLarge);
                if (tooLarge || bytes is null)
                {
                    issues.Add(new CampaignPackValidationIssue(
                        normalized.StartsWith("portraits/", StringComparison.Ordinal) ? "portrait-too-large" : "pack-unpacked-too-large",
                        $"Entry '{normalized}' exceeds the size limit."));
                    continue;
                }

                totalUncompressed += bytes.LongLength;
                if (totalUncompressed > MaxUnpackedBytes)
                {
                    issues.Add(new CampaignPackValidationIssue(
                        "pack-unpacked-too-large",
                        $"Unpacked campaign pack exceeds the {MaxPackBytes} byte cap."));
                    break;
                }

                if (normalized == "campaign.json")
                {
                    campaignCount++;
                    var manifestError = TryParseManifest(bytes, out var parsedManifest);
                    if (manifestError is not null)
                    {
                        issues.Add(manifestError);
                    }
                    else
                    {
                        manifest = parsedManifest;
                    }

                    continue;
                }

                if (normalized.StartsWith("maps/", StringComparison.Ordinal))
                {
                    mapCount++;
                    if (GetFolderExtensionError(normalized, bytes) is { } mapError)
                    {
                        issues.Add(mapError);
                    }
                }
                else if (normalized.StartsWith("portraits/", StringComparison.Ordinal))
                {
                    var pngError = ValidatePng(bytes);
                    if (pngError is not null)
                    {
                        issues.Add(pngError);
                    }
                }
                else if (normalized.StartsWith("strings/", StringComparison.Ordinal))
                {
                    if (ValidateJsonOnly(normalized, bytes) is { } jsonError)
                    {
                        issues.Add(jsonError);
                    }
                    else if (TryParseStringsOverlay(bytes, out _, out var overlayError))
                    {
                        if (overlayError is not null)
                        {
                            issues.Add(overlayError);
                        }
                    }
                }
                else if (normalized.StartsWith("codex/", StringComparison.Ordinal))
                {
                    if (ValidateJsonOnly(normalized, bytes) is { } jsonError)
                    {
                        issues.Add(jsonError);
                    }
                }
            }

            if (campaignCount != 1)
            {
                issues.Add(new CampaignPackValidationIssue(
                    "campaign-invalid",
                    campaignCount == 0
                        ? "campaign.json is required."
                        : "campaign.json must appear exactly once."));
            }

            if (mapCount < 1)
            {
                issues.Add(new CampaignPackValidationIssue(
                    "maps-missing",
                    "At least one maps/*.vcmap.json file is required."));
            }

            return new CampaignPackValidationReport(issues.Count == 0, issues.ToArray(), manifest);
        }
        catch (InvalidDataException exception)
        {
            return Invalid("invalid-zip", $"Campaign pack is not a valid ZIP archive: {exception.Message}");
        }
        catch (IOException exception)
        {
            return Invalid("io-error", $"Unable to read campaign pack: {exception.Message}");
        }
        finally
        {
            if (stream.CanSeek)
            {
                stream.Position = startPosition;
            }
        }
    }

    public static CampaignPack Read(string path, string? locale = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Campaign pack was not found.", path);
        }

        var bytes = File.ReadAllBytes(path);
        return Read(bytes, locale);
    }

    public static CampaignPack Read(byte[] bytes, string? locale = null)
    {
        var report = Validate(bytes);
        if (!report.Ok)
        {
            throw new InvalidDataException(
                $"Invalid campaign pack: {string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}"))}");
        }

        var pack = new CampaignPack
        {
            Manifest = report.Manifest ?? new CampaignManifestDefinition(),
            Locale = string.IsNullOrWhiteSpace(locale) ? "en" : locale
        };
        using var stream = new MemoryStream(bytes, writable: false);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
        var overlays = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<CampaignPackEntry>();
        foreach (var entry in archive.Entries)
        {
            var validation = ValidateEntryPath(entry.FullName);
            if (validation.ErrorCode is not null || validation.IsDirectory)
            {
                continue;
            }

            var normalized = validation.NormalizedPath!;
            var data = ReadEntryBytes(entry, MaxPackBytes, out _) ?? Array.Empty<byte>();
            entries.Add(new CampaignPackEntry(normalized, data.LongLength, entry.CompressedLength));
            pack.Files[normalized] = data;
            if (normalized == "campaign.json")
            {
                continue;
            }

            if (normalized.StartsWith("maps/", StringComparison.Ordinal))
            {
                pack.Maps[normalized] = Encoding.UTF8.GetString(data);
            }
            else if (normalized.StartsWith("codex/", StringComparison.Ordinal))
            {
                pack.Codex[normalized] = Encoding.UTF8.GetString(data);
            }
            else if (normalized.StartsWith("portraits/", StringComparison.Ordinal))
            {
                pack.Portraits[normalized] = data;
            }
            else if (normalized.StartsWith("strings/", StringComparison.Ordinal))
            {
                var filename = normalized.Substring("strings/".Length);
                var localeName = Path.GetFileNameWithoutExtension(filename);
                var raw = Encoding.UTF8.GetString(data);
                pack.LocalizationFiles[localeName] = raw;
                if (TryParseStringsOverlay(data, out var overlay, out _) && overlay is not null)
                {
                    overlays[localeName] = overlay;
                }
            }
        }

        pack.Entries = entries.OrderBy(entry => entry.Path, StringComparer.Ordinal).ToArray();
        pack.LocalizationOverlays = overlays;
        pack.Locale = string.IsNullOrWhiteSpace(locale) ? "en" : locale;
        var resolved = pack.ResolveStrings(pack.Locale);
        pack.Strings = new Dictionary<string, string>(resolved, StringComparer.Ordinal);
        pack.Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        return pack;
    }

    public static CampaignPack Read(Stream stream, string? locale = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var bytes = CopyStreamBounded(stream, MaxCompressedBytes);
        if (bytes is null)
        {
            throw new InvalidDataException($"Campaign pack exceeds the {MaxPackBytes} byte cap.");
        }

        return Read(bytes, locale);
    }

    public static CampaignPack ReadPack(string path, string? locale = null) => Read(path, locale);

    public static CampaignPack ReadPack(byte[] bytes, string? locale = null) => Read(bytes, locale);

    public static CampaignPack ReadPack(Stream stream, string? locale = null) => Read(stream, locale);

    public static CampaignPackValidationReport ValidatePack(string path) => Validate(path);

    public static CampaignPackValidationReport ValidatePack(byte[] bytes) => Validate(bytes);

    public static CampaignPackValidationReport ValidatePack(Stream stream) => Validate(stream);

    public static CampaignManifestDefinition ReadManifest(string path)
    {
        var report = Validate(path);
        if (!report.Ok || report.Manifest is null)
        {
            throw new InvalidDataException(
                $"Invalid campaign pack: {string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}"))}");
        }

        return report.Manifest;
    }

    public static CampaignManifestDefinition ReadManifest(byte[] bytes)
    {
        var report = Validate(bytes);
        if (!report.Ok || report.Manifest is null)
        {
            throw new InvalidDataException(
                $"Invalid campaign pack: {string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}"))}");
        }

        return report.Manifest;
    }

    public static bool IsValid(string path) => Validate(path).Ok;

    public static bool IsValid(byte[] bytes) => Validate(bytes).Ok;

    public static bool TryRead(string path, out CampaignPack? pack, out CampaignPackValidationReport report, string? locale = null)
    {
        report = Validate(path);
        if (!report.Ok)
        {
            pack = null;
            return false;
        }

        try
        {
            pack = Read(path, locale);
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            pack = null;
            report = Invalid("read-failed", exception.Message);
            return false;
        }
    }

    public static byte[] CreatePack(CampaignPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var entries = new List<CampaignPackFile>();
        var writtenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "campaign.json" };
        var manifestBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(pack.Manifest, SerializerOptions));
        entries.Add(new CampaignPackFile("campaign.json", manifestBytes));

        foreach (var pair in pack.Maps.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var path = NormalizeOutputPath(pair.Key, "maps", ".vcmap.json");
            if (!writtenPaths.Add(path))
            {
                entries.RemoveAll(existing => string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
            }

            entries.Add(new CampaignPackFile(path, Encoding.UTF8.GetBytes(pair.Value)));
        }

        foreach (var pair in pack.Codex.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var path = NormalizeOutputPath(pair.Key, "codex", ".json");
            if (!writtenPaths.Add(path))
            {
                entries.RemoveAll(existing => string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
            }

            entries.Add(new CampaignPackFile(path, Encoding.UTF8.GetBytes(pair.Value)));
        }

        foreach (var pair in pack.Portraits.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var path = NormalizeOutputPath(pair.Key, "portraits", ".png");
            if (!writtenPaths.Add(path))
            {
                entries.RemoveAll(existing => string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
            }

            entries.Add(new CampaignPackFile(path, pair.Value));
        }

        var localizationWritten = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in pack.LocalizationFiles.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var path = pair.Key.StartsWith("strings/", StringComparison.Ordinal)
                ? pair.Key
                : $"strings/{pair.Key}{(pair.Key.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? string.Empty : ".json")}";
            localizationWritten.Add(path);
            if (!writtenPaths.Add(path))
            {
                entries.RemoveAll(existing => string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
            }

            entries.Add(new CampaignPackFile(path, Encoding.UTF8.GetBytes(pair.Value)));
        }

        foreach (var pair in pack.LocalizationOverlays.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var path = $"strings/{pair.Key}.json";
            if (localizationWritten.Contains(path))
            {
                continue;
            }

            var payload = new Dictionary<string, object?>
            {
                ["locale"] = pair.Key,
                ["strings"] = pair.Value.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal)
            };
            if (!writtenPaths.Add(path))
            {
                entries.RemoveAll(existing => string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
            }

            entries.Add(new CampaignPackFile(path, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, SerializerOptions))));
            localizationWritten.Add(path);
        }

        if (!localizationWritten.Any(path => string.Equals(path, "strings/en.json", StringComparison.OrdinalIgnoreCase)) &&
            pack.Strings.Count > 0)
        {
            var payload = new Dictionary<string, object?>
            {
                ["locale"] = "en",
                ["strings"] = pack.Strings.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal)
            };
            const string path = "strings/en.json";
            if (!writtenPaths.Add(path))
            {
                entries.RemoveAll(existing => string.Equals(existing.Path, path, StringComparison.OrdinalIgnoreCase));
            }

            entries.Add(new CampaignPackFile(path, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, SerializerOptions))));
        }

        foreach (var pair in pack.Files.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!writtenPaths.Add(pair.Key))
            {
                continue;
            }

            entries.Add(new CampaignPackFile(pair.Key, pair.Value));
        }

        return CreatePack(pack.Manifest, entries);
    }

    public static byte[] CreatePack(CampaignManifestDefinition manifest, IEnumerable<CampaignPackFile> files)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(files);
        var fileList = files.ToList();
        var mapFiles = new Dictionary<string, string>(StringComparer.Ordinal);
        var codex = new Dictionary<string, string>(StringComparer.Ordinal);
        var localization = new Dictionary<string, string>(StringComparer.Ordinal);
        var portraits = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var file in fileList)
        {
            var validation = ValidateEntryPath(file.Path);
            if (validation.ErrorCode is not null)
            {
                throw new InvalidDataException($"{validation.ErrorCode}: {validation.Message}");
            }

            if (file.Path == "campaign.json")
            {
                continue;
            }

            if (file.Path.StartsWith("maps/", StringComparison.Ordinal))
            {
                mapFiles[file.Path] = Encoding.UTF8.GetString(file.Data);
            }
            else if (file.Path.StartsWith("codex/", StringComparison.Ordinal))
            {
                codex[file.Path] = Encoding.UTF8.GetString(file.Data);
            }
            else if (file.Path.StartsWith("strings/", StringComparison.Ordinal))
            {
                localization[Path.GetFileNameWithoutExtension(file.Path)] = Encoding.UTF8.GetString(file.Data);
            }
            else if (file.Path.StartsWith("portraits/", StringComparison.Ordinal))
            {
                portraits[file.Path] = file.Data;
            }
            else
            {
                throw new InvalidDataException($"Entry '{file.Path}' is outside the whitelisted folders.");
            }
        }

        var pack = new CampaignPack
        {
            Manifest = manifest,
            Maps = mapFiles,
            Codex = codex,
            LocalizationFiles = localization,
            Portraits = portraits
        };
        return CreatePack(pack);
    }

    public static byte[] WriteBytes(CampaignPack pack) => CreatePack(pack);

    public static byte[] Export(CampaignPack pack) => CreatePack(pack);

    public static void Write(string path, CampaignPack pack)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var bytes = CreatePack(pack);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(path, bytes);
    }

    public static void Write(Stream stream, CampaignPack pack)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var bytes = CreatePack(pack);
        stream.Write(bytes, 0, bytes.Length);
    }

    public static void WritePack(string path, CampaignPack pack) => Write(path, pack);

    public static void WritePack(Stream stream, CampaignPack pack) => Write(stream, pack);

    public static IReadOnlyDictionary<string, string> LoadLocalizationOverlay(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var bytes = Encoding.UTF8.GetBytes(json);
        if (TryParseStringsOverlay(bytes, out var overlay, out var issue) && overlay is not null)
        {
            return overlay;
        }

        throw new FormatException(issue?.Message ?? "Invalid localization overlay.");
    }

    public static IReadOnlyDictionary<string, string> LoadStringsFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return LoadLocalizationOverlay(File.ReadAllText(path));
    }

    private static byte[] CreatePackInternal(
        string manifestJson,
        IEnumerable<CampaignPackFile> files)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var orderedEntries = new SortedDictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["campaign.json"] = Encoding.UTF8.GetBytes(manifestJson)
            };
            foreach (var file in files)
            {
                if (file.Path == "campaign.json")
                {
                    continue;
                }

                orderedEntries[file.Path] = file.Data;
            }

            foreach (var pair in orderedEntries)
            {
                var entry = archive.CreateEntry(pair.Key, CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var entryStream = entry.Open();
                entryStream.Write(pair.Value, 0, pair.Value.Length);
            }
        }

        var bytes = stream.ToArray();
        var report = Validate(bytes);
        if (!report.Ok)
        {
            throw new InvalidDataException(
                $"Pack cannot be written: {string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}"))}");
        }

        return bytes;
    }

    private static byte[] CreatePack(CampaignManifestDefinition manifest, IReadOnlyList<CampaignPackFile> files)
    {
        var manifestJson = JsonSerializer.Serialize(manifest, SerializerOptions);
        return CreatePackInternal(manifestJson, files);
    }

    private static string NormalizeOutputPath(string key, string folder, string defaultExtension)
    {
        if (key.StartsWith(folder + "/", StringComparison.Ordinal))
        {
            return key;
        }

        var filename = key;
        if (!filename.EndsWith(defaultExtension, StringComparison.OrdinalIgnoreCase) &&
            !filename.EndsWith(".json", StringComparison.OrdinalIgnoreCase) &&
            !filename.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            filename += defaultExtension;
        }

        return $"{folder}/{filename}";
    }

    private static CampaignPackValidationReport Invalid(string code, string message) =>
        new(false, new[] { new CampaignPackValidationIssue(code, message) });

    private static (string? ErrorCode, string? Message, string? NormalizedPath, bool IsDirectory) ValidateEntryPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return ("path-invalid", "Archive entry path is empty.", null, false);
        }

        if (raw.IndexOf('\0') >= 0)
        {
            return ("path-invalid", "Archive entry path contains a NUL byte.", null, false);
        }

        if (raw.Contains('\\'))
        {
            return ("path-traversal", $"Entry '{raw}' uses backslashes.", null, false);
        }

        if (raw.StartsWith('/') || Path.IsPathRooted(raw))
        {
            return ("path-traversal", $"Entry '{raw}' is an absolute path.", null, false);
        }

        if (raw.Length >= 2 && char.IsLetter(raw[0]) && raw[1] == ':')
        {
            return ("path-traversal", $"Entry '{raw}' contains a drive letter.", null, false);
        }

        var isDirectory = raw.EndsWith('/');
        var trimmed = isDirectory ? raw.TrimEnd('/') : raw;
        var segments = trimmed.Split('/');
        for (var i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.Length == 0 || segment is "." or ".." || segment.Contains(':'))
            {
                return ("path-traversal", $"Entry '{raw}' contains an unsafe path segment.", null, false);
            }
        }

        if (isDirectory)
        {
            if (segments.Length != 1 || !AllowedFolders.Contains(segments[0]))
            {
                return ("path-not-whitelisted", $"Directory entry '{raw}' is outside the whitelisted folders.", null, false);
            }

            return (null, null, segments[0] + "/", true);
        }

        if (segments.Length == 1)
        {
            if (!string.Equals(segments[0], "campaign.json", StringComparison.OrdinalIgnoreCase))
            {
                return ("path-not-whitelisted", $"Root entry '{raw}' is not campaign.json.", null, false);
            }

            return (null, null, "campaign.json", false);
        }

        if (segments.Length != 2 || !AllowedFolders.Contains(segments[0]))
        {
            return ("path-not-whitelisted", $"Entry '{raw}' is outside the whitelisted folders.", null, false);
        }

        var folder = segments[0];
        var filename = segments[1];
        if (folder == "portraits")
        {
            if (!filename.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                return ("extension-not-allowed", $"Portrait entry '{raw}' must be a .png file.", null, false);
            }
        }
        else
        {
            if (!filename.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                return ("extension-not-allowed", $"Entry '{raw}' must be a .json or .vcmap.json file.", null, false);
            }
        }

        return (null, null, string.Join("/", segments), false);
    }

    private static bool IsSymlink(ZipArchiveEntry entry)
    {
        var unixMode = (entry.ExternalAttributes >> 16) & 0xF000;
        return unixMode == 0xA000;
    }

    private static CampaignPackValidationIssue? GetFolderExtensionError(string normalized, byte[] bytes)
    {
        if (!normalized.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            return new CampaignPackValidationIssue(
                "extension-not-allowed",
                $"Map entry '{normalized}' must use the .vcmap.json extension.");
        }

        var jsonError = ValidateJsonOnly(normalized, bytes);
        return jsonError;
    }

    private static CampaignPackValidationIssue? ValidateJsonOnly(string normalized, byte[] bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes, DocumentOptions);
            if (document.RootElement.ValueKind == JsonValueKind.Undefined)
            {
                return new CampaignPackValidationIssue("json-invalid", $"Entry '{normalized}' is not valid JSON.");
            }

            return null;
        }
        catch (JsonException exception)
        {
            return new CampaignPackValidationIssue(
                "json-invalid",
                $"Entry '{normalized}' is not valid JSON: {exception.Message}");
        }
    }

    private static CampaignPackValidationIssue? TryParseManifest(
        byte[] bytes,
        out CampaignManifestDefinition? manifest)
    {
        manifest = null;
        try
        {
            using var document = JsonDocument.Parse(bytes, DocumentOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new CampaignPackValidationIssue(
                    "manifest-invalid",
                    "campaign.json must contain a JSON object.");
            }

            if (document.RootElement.TryGetProperty("schemaVersion", out var versionElement))
            {
                if (versionElement.ValueKind != JsonValueKind.Number ||
                    !versionElement.TryGetInt32(out var schemaVersion) ||
                    schemaVersion != 2)
                {
                    return new CampaignPackValidationIssue(
                        "manifest-version",
                        "campaign.json must declare schemaVersion 2.");
                }
            }

            manifest = JsonSerializer.Deserialize<CampaignManifestDefinition>(bytes, SerializerOptions);
            if (manifest is null)
            {
                return new CampaignPackValidationIssue("manifest-invalid", "campaign.json could not be parsed.");
            }

            if (manifest.SchemaVersion != 2)
            {
                return new CampaignPackValidationIssue(
                    "manifest-version",
                    "campaign.json must declare schemaVersion 2.");
            }

            return null;
        }
        catch (JsonException exception)
        {
            return new CampaignPackValidationIssue(
                "manifest-invalid",
                $"campaign.json is invalid: {exception.Message}");
        }
        catch (NotSupportedException exception)
        {
            return new CampaignPackValidationIssue(
                "manifest-invalid",
                $"campaign.json is invalid: {exception.Message}");
        }
    }

    private static bool TryParseStringsOverlay(
        byte[] bytes,
        out IReadOnlyDictionary<string, string>? overlay,
        out CampaignPackValidationIssue? issue)
    {
        overlay = null;
        issue = null;
        try
        {
            using var document = JsonDocument.Parse(bytes, DocumentOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                issue = new CampaignPackValidationIssue("strings-invalid", "Localization overlay must be a JSON object.");
                return false;
            }

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (document.RootElement.TryGetProperty("strings", out var stringsElement))
            {
                if (stringsElement.ValueKind != JsonValueKind.Object)
                {
                    issue = new CampaignPackValidationIssue("strings-invalid", "Localization 'strings' must be an object.");
                    return false;
                }

                foreach (var property in stringsElement.EnumerateObject())
                {
                    if (property.Value.ValueKind != JsonValueKind.String)
                    {
                        issue = new CampaignPackValidationIssue(
                            "strings-invalid",
                            $"Localization key '{property.Name}' must map to a string.");
                        return false;
                    }

                    result[property.Name] = property.Value.GetString() ?? string.Empty;
                }
            }

            overlay = result;
            return true;
        }
        catch (JsonException exception)
        {
            issue = new CampaignPackValidationIssue(
                "strings-invalid",
                $"Localization overlay is not valid JSON: {exception.Message}");
            return false;
        }
    }

    private static CampaignPackValidationIssue? ValidatePng(byte[] bytes)
    {
        if (bytes.Length > MaxPortraitBytes)
        {
            return new CampaignPackValidationIssue(
                "portrait-too-large",
                $"Portrait exceeds the {MaxPortraitBytes} byte cap.");
        }

        if (bytes.Length < 24)
        {
            return new CampaignPackValidationIssue("png-magic", "Portrait is too short to be a PNG.");
        }

        for (var i = 0; i < PngSignature.Length; i++)
        {
            if (bytes[i] != PngSignature[i])
            {
                return new CampaignPackValidationIssue("png-magic", "Portrait does not begin with the PNG signature.");
            }
        }

        if (bytes[12] != (byte)'I' || bytes[13] != (byte)'H' ||
            bytes[14] != (byte)'D' || bytes[15] != (byte)'R')
        {
            return new CampaignPackValidationIssue("png-ihdr", "Portrait is missing a valid IHDR chunk.");
        }

        var width = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
        var height = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
        if (width <= 0 || height <= 0 || width > MaxPortraitDimension || height > MaxPortraitDimension)
        {
            return new CampaignPackValidationIssue(
                "png-dimensions",
                $"Portrait dimensions {width}x{height} exceed the {MaxPortraitDimension}x{MaxPortraitDimension} cap.");
        }

        return null;
    }

    private static byte[]? ReadEntryBytes(ZipArchiveEntry entry, long maxBytes, out bool tooLarge)
    {
        tooLarge = false;
        try
        {
            using var input = entry.Open();
            using var memory = new MemoryStream();
            var buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > maxBytes)
                {
                    tooLarge = true;
                    return null;
                }

                memory.Write(buffer, 0, read);
            }

            return memory.ToArray();
        }
        catch (InvalidDataException)
        {
            tooLarge = true;
            return null;
        }
    }

    private static byte[]? CopyStreamBounded(Stream stream, long maxBytes)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > maxBytes)
            {
                return null;
            }

            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }
}
