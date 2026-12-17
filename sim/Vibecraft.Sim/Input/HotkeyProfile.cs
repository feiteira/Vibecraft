using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vibecraft.Sim.Input;

/// <summary>
/// A rebindable hotkey profile. Binding strings are kept raw so an invalid entry
/// can be reported and repaired by the editor instead of failing the whole load.
/// </summary>
public sealed class HotkeyProfile
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Dictionary<string, List<string>> _bindings = new(StringComparer.Ordinal);

    public HotkeyProfile(string id, string name, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Profile id is required.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Profile name is required.", nameof(name));
        }

        Id = id;
        Name = name;
        Description = description;
    }

    public int SchemaVersion => CurrentSchemaVersion;

    public string Id { get; }

    public string Name { get; }

    public string? Description { get; }

    /// <summary>Snapshot of bindings keyed by action id, each with its raw binding strings.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Bindings =>
        _bindings.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)pair.Value.ToArray(),
            StringComparer.Ordinal);

    public IReadOnlyList<string> GetBindingStrings(string actionId)
    {
        ArgumentNullException.ThrowIfNull(actionId);
        return _bindings.TryGetValue(actionId, out var bindings)
            ? bindings.ToArray()
            : Array.Empty<string>();
    }

    public void SetBindings(string actionId, IEnumerable<string> bindings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);
        ArgumentNullException.ThrowIfNull(bindings);

        var copy = bindings.Select(binding =>
        {
            if (binding is null)
            {
                throw new ArgumentException("Binding entries must not be null.", nameof(bindings));
            }

            return binding;
        }).ToList();

        if (copy.Count == 0)
        {
            _bindings.Remove(actionId);
            return;
        }

        _bindings[actionId] = copy;
    }

    public void ClearBindings(string actionId)
    {
        ArgumentNullException.ThrowIfNull(actionId);
        _bindings.Remove(actionId);
    }

    public HotkeyProfile Clone(string? newId = null, string? newName = null)
    {
        var clone = new HotkeyProfile(newId ?? Id, newName ?? Name, Description);
        foreach (var (actionId, rawBindings) in _bindings)
        {
            clone._bindings[actionId] = rawBindings.ToList();
        }

        return clone;
    }

    public static HotkeyProfile LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return LoadFromJson(File.ReadAllText(path));
    }

    public static HotkeyProfile LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);

        using var document = JsonDocument.Parse(json, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Hotkey profile root must be a JSON object.");
        }

        var schemaVersion = 1;
        if (root.TryGetProperty("schemaVersion", out var versionElement))
        {
            if (versionElement.ValueKind != JsonValueKind.Number || !versionElement.TryGetInt32(out schemaVersion))
            {
                throw new FormatException("'schemaVersion' must be an integer.");
            }
        }

        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException(
                $"Hotkey profile schemaVersion {schemaVersion} is not supported (expected {CurrentSchemaVersion}).");
        }

        var id = RequiredString(root, "id");
        var name = RequiredString(root, "name");
        var description = OptionalString(root, "description");
        var profile = new HotkeyProfile(id, name, description);

        if (root.TryGetProperty("bindings", out var bindingsElement))
        {
            if (bindingsElement.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("'bindings' must be a JSON object mapping action ids to string arrays.");
            }

            foreach (var bindingProperty in bindingsElement.EnumerateObject())
            {
                if (bindingProperty.Value.ValueKind != JsonValueKind.Array)
                {
                    throw new FormatException(
                        $"Bindings for '{bindingProperty.Name}' must be an array of strings.");
                }

                var bindings = new List<string>();
                foreach (var entry in bindingProperty.Value.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String)
                    {
                        throw new FormatException(
                            $"Bindings for '{bindingProperty.Name}' must contain only strings.");
                    }

                    bindings.Add(entry.GetString() ?? string.Empty);
                }

                profile._bindings[bindingProperty.Name] = bindings;
            }
        }

        return profile;
    }

    public string ToJson()
    {
        var document = new ProfileDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Id = Id,
            Name = Name,
            Description = Description,
            Bindings = _bindings
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToList(), StringComparer.Ordinal)
        };

        return JsonSerializer.Serialize(document, WriteOptions) + Environment.NewLine;
    }

    public void SaveToFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllText(path, ToJson());
    }

    private static string RequiredString(JsonElement element, string propertyName)
    {
        var value = OptionalString(element, propertyName);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException($"Missing required string property '{propertyName}'.");
        }

        return value;
    }

    private static string? OptionalString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) ||
            property.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Property '{propertyName}' must be a string.");
        }

        return property.GetString();
    }

    private sealed class ProfileDocument
    {
        [JsonPropertyName("schemaVersion")]
        public int SchemaVersion { get; set; }

        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("bindings")]
        public Dictionary<string, List<string>> Bindings { get; set; } = new(StringComparer.Ordinal);
    }
}
