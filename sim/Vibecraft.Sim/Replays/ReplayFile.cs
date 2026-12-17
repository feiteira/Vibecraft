using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vibecraft.Sim.Replays;

/// <summary>JSON persistence for deterministic replay documents.</summary>
public static class ReplayFile
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(ReplayDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.Validate();
        return JsonSerializer.Serialize(document, JsonOptions) + Environment.NewLine;
    }

    public static ReplayDocument Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ReplayDocument? document;
        try
        {
            using (var raw = JsonDocument.Parse(json))
            {
                ValidateRawShape(raw.RootElement);
            }

            document = JsonSerializer.Deserialize<ReplayDocument>(json, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new FormatException($"Replay file is not valid JSON: {exception.Message}", exception);
        }

        if (document is null)
        {
            throw new FormatException("Replay file is empty.");
        }

        document.Validate();
        return document;
    }

    public static void Save(string path, ReplayDocument document)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(document);
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = Serialize(document);
        var temporary = fullPath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public static ReplayDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Deserialize(File.ReadAllText(path));
    }

    private static void ValidateRawShape(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Replay root must be a JSON object.");
        }

        RequireProperty(root, "metadata");
        RequireProperty(root, "players");
        RequireProperty(root, "commands");
        RequireProperty(root, "checkpoints");
        RequireProperty(root, "observations");
        if (!root.TryGetProperty("metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Replay metadata must be an object.");
        }

        RequireProperty(metadata, "format");
        RequireProperty(metadata, "formatVersion");
        RequireProperty(metadata, "scenarioId");
        RequireProperty(metadata, "tickRate");
        RequireProperty(metadata, "finalTick");
        RequireProperty(metadata, "finalHash");
    }

    private static void RequireProperty(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out _))
        {
            throw new FormatException($"Replay is missing required property '{name}'.");
        }
    }
}
