using System.Text.Json;
using System.Text.Json.Serialization;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Sim.Saves;

/// <summary>Atomic JSON persistence for mid-match save games.</summary>
public static class SaveGameFile
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(SaveGameDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.Validate();
        return JsonSerializer.Serialize(document, JsonOptions) + Environment.NewLine;
    }

    public static SaveGameDocument Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        SaveGameDocument? document;
        try
        {
            using (var raw = JsonDocument.Parse(json))
            {
                ValidateRawShape(raw.RootElement);
            }

            document = JsonSerializer.Deserialize<SaveGameDocument>(json, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new FormatException($"Save file is not valid JSON: {exception.Message}", exception);
        }

        if (document is null)
        {
            throw new FormatException("Save file is empty.");
        }

        document.Validate();
        return document;
    }

    public static void Save(string path, SaveGameDocument document)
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

    public static SaveGameDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Deserialize(File.ReadAllText(path));
    }

    private static void ValidateRawShape(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Save root must be a JSON object.");
        }

        RequireProperty(root, "metadata");
        RequireProperty(root, "participants");
        RequireProperty(root, "replay");
        if (!root.TryGetProperty("metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Save metadata must be an object.");
        }

        if (!root.TryGetProperty("participants", out var participants) ||
            participants.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Save participants must be an array.");
        }

        if (!root.TryGetProperty("replay", out var replay) || replay.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Save replay history must be an object.");
        }

        RequireProperty(metadata, "format");
        RequireProperty(metadata, "formatVersion");
        RequireProperty(metadata, "scenarioId");
        RequireProperty(metadata, "tick");
        RequireProperty(metadata, "tickRate");
        RequireProperty(metadata, "determinismHash");
        RequireProperty(metadata, "savedAtUtc");

        RequireProperty(replay, "metadata");
        RequireProperty(replay, "players");
        RequireProperty(replay, "commands");
        RequireProperty(replay, "checkpoints");
        RequireProperty(replay, "observations");
    }

    private static void RequireProperty(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out _))
        {
            throw new FormatException($"Save is missing required property '{name}'.");
        }
    }
}
