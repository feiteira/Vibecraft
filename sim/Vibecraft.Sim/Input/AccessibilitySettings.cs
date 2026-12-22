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
    public const float MinSubtitleScale = 0.75f;
    public const float MaxSubtitleScale = 1.5f;
    public const float MinDialogueSpeed = 0.25f;
    public const float MaxDialogueSpeed = 4.0f;

    public static readonly IReadOnlyList<float> UiScaleSteps = new[] { 0.75f, 0.85f, 1.0f, 1.1f, 1.25f, 1.5f };

    public float UiScale { get; init; } = 1.0f;

    public bool HighContrast { get; init; }

    public bool ShowCommandLog { get; init; }

    public bool ReduceMotion { get; init; }

    public float CameraShakeScale { get; init; } = 1.0f;

    public float DialogueSpeed { get; init; } = 1.0f;

    public float SubtitleScale { get; init; } = 1.0f;

    public bool LetterboxEnabled { get; init; } = true;

    public bool AllowPipInset { get; init; } = true;

    public static AccessibilitySettings Default => new();

    public AccessibilitySettings Normalize() => this with
    {
        UiScale = ClampUiScale(UiScale),
        CameraShakeScale = ClampCameraShakeScale(CameraShakeScale),
        DialogueSpeed = ClampDialogueSpeed(DialogueSpeed),
        SubtitleScale = ClampSubtitleScale(SubtitleScale)
    };

    public static float ClampUiScale(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, MinUiScale, MaxUiScale) : 1.0f;

    public static float ClampCameraShakeScale(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 1.0f;

    public static float ClampDialogueSpeed(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, MinDialogueSpeed, MaxDialogueSpeed) : 1.0f;

    public static float ClampSubtitleScale(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, MinSubtitleScale, MaxSubtitleScale) : 1.0f;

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
            SchemaVersion = 2,
            UiScale = normalized.UiScale,
            HighContrast = normalized.HighContrast,
            ShowCommandLog = normalized.ShowCommandLog,
            ReduceMotion = normalized.ReduceMotion,
            CameraShakeScale = normalized.CameraShakeScale,
            DialogueSpeed = normalized.DialogueSpeed,
            SubtitleScale = normalized.SubtitleScale,
            LetterboxEnabled = normalized.LetterboxEnabled,
            AllowPipInset = normalized.AllowPipInset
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

        if (TryGetProperty(root, "reduceMotion", out var reduceMotionElement))
        {
            if (reduceMotionElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new FormatException("Accessibility 'reduceMotion' must be a boolean.");
            }

            settings = settings with { ReduceMotion = reduceMotionElement.GetBoolean() };
        }

        if (TryGetProperty(root, "cameraShakeScale", out var shakeElement))
        {
            if (shakeElement.ValueKind != JsonValueKind.Number)
            {
                throw new FormatException("Accessibility 'cameraShakeScale' must be a number.");
            }

            settings = settings with { CameraShakeScale = ClampCameraShakeScale(shakeElement.GetSingle()) };
        }

        if (TryGetProperty(root, "dialogueSpeed", out var dialogueSpeedElement))
        {
            if (dialogueSpeedElement.ValueKind != JsonValueKind.Number)
            {
                throw new FormatException("Accessibility 'dialogueSpeed' must be a number.");
            }

            settings = settings with { DialogueSpeed = ClampDialogueSpeed(dialogueSpeedElement.GetSingle()) };
        }

        if (TryGetProperty(root, "subtitleScale", out var subtitleScaleElement))
        {
            if (subtitleScaleElement.ValueKind != JsonValueKind.Number)
            {
                throw new FormatException("Accessibility 'subtitleScale' must be a number.");
            }

            settings = settings with { SubtitleScale = ClampSubtitleScale(subtitleScaleElement.GetSingle()) };
        }

        if (TryGetProperty(root, "letterboxEnabled", out var letterboxElement))
        {
            if (letterboxElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new FormatException("Accessibility 'letterboxEnabled' must be a boolean.");
            }

            settings = settings with { LetterboxEnabled = letterboxElement.GetBoolean() };
        }

        if (TryGetProperty(root, "allowPipInset", out var pipElement))
        {
            if (pipElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                throw new FormatException("Accessibility 'allowPipInset' must be a boolean.");
            }

            settings = settings with { AllowPipInset = pipElement.GetBoolean() };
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
        public bool ReduceMotion { get; set; }
        public float CameraShakeScale { get; set; } = 1.0f;
        public float DialogueSpeed { get; set; } = 1.0f;
        public float SubtitleScale { get; set; } = 1.0f;
        public bool LetterboxEnabled { get; set; } = true;
        public bool AllowPipInset { get; set; } = true;
    }
}
