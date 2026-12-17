using System.Text.Json;

namespace Vibecraft.Sim.Input;

/// <summary>
/// Client accessibility/display preferences stored locally. Normalized values are
/// safe to apply immediately; UI scale multiplies the fixed 1280x720 layout size.
/// </summary>
public sealed record AccessibilitySettings
{
    public const float MinUiScale = 0.75f;
    public const float MaxUiScale = 1.5f;

    public static readonly IReadOnlyList<float> UiScaleSteps = new[] { 0.75f, 0.85f, 1.0f, 1.1f, 1.25f, 1.5f };

    public float UiScale { get; init; } = 1.0f;

    public bool HighContrast { get; init; }

    public bool ShowCommandLog { get; init; }

    public static AccessibilitySettings Default => new();

    public AccessibilitySettings Normalize() => this with { UiScale = ClampUiScale(UiScale) };

    public static float ClampUiScale(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, MinUiScale, MaxUiScale) : 1.0f;

    public static float NextUiScale(float current)
    {
        current = ClampUiScale(current);
        foreach (var step in UiScaleSteps)
        {
            if (step > current + 0.001f)
            {
                return step;
            }
        }

        return UiScaleSteps[0];
    }

    public string ToJson()
    {
        var normalized = Normalize();
        var payload = new AccessibilityDocument
        {
            SchemaVersion = 1,
            UiScale = normalized.UiScale,
            HighContrast = normalized.HighContrast,
            ShowCommandLog = normalized.ShowCommandLog
        };
        return JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        }) + Environment.NewLine;
    }

    public static AccessibilitySettings LoadFromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Accessibility settings root must be a JSON object.");
        }

        var settings = Default;
        if (TryGetProperty(root, "uiScale", out var scaleElement))
        {
            if (scaleElement.ValueKind != JsonValueKind.Number)
            {
                throw new FormatException("Accessibility 'uiScale' must be a number.");
            }

            settings = settings with { UiScale = ClampUiScale(scaleElement.GetSingle()) };
        }

        if (TryGetProperty(root, "highContrast", out var contrastElement))
        {
            if (contrastElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new FormatException("Accessibility 'highContrast' must be a boolean.");
            }

            settings = settings with { HighContrast = contrastElement.GetBoolean() };
        }

        if (TryGetProperty(root, "showCommandLog", out var commandLogElement))
        {
            if (commandLogElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new FormatException("Accessibility 'showCommandLog' must be a boolean.");
            }

            settings = settings with { ShowCommandLog = commandLogElement.GetBoolean() };
        }

        return settings.Normalize();
    }

    public static AccessibilitySettings LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            return Default;
        }

        return LoadFromJson(File.ReadAllText(path));
    }

    public void SaveToFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, ToJson());
    }

    private static bool TryGetProperty(JsonElement root, string name, out JsonElement value)
    {
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private sealed class AccessibilityDocument
    {
        public int SchemaVersion { get; set; }
        public float UiScale { get; set; }
        public bool HighContrast { get; set; }
        public bool ShowCommandLog { get; set; }
    }
}
