using System.Text.Json;

namespace Vibecraft.Sim.Movement;

/// <summary>Tuning for the crowd mover and group destination planner.</summary>
public sealed class MovementSettings
{
    public float HashCellSize { get; init; } = 2.0f;

    public int CollisionIterations { get; init; } = 4;

    public float PushStiffness { get; init; } = 0.9f;

    public float CollisionSlop { get; init; } = 0.001f;

    public float WaypointArrivalRadius { get; init; } = 0.4f;

    public float HoldArrivalRadius { get; init; } = 0.08f;

    public float SlotGap { get; init; } = 0.05f;

    public float SlotSearchStep { get; init; } = 0.25f;

    public float SlotSearchMaxRadius { get; init; } = 12.0f;

    public bool LocalAvoidance { get; init; } = true;

    public float AvoidanceStrength { get; init; } = 0.85f;

    public float AvoidanceLookahead { get; init; } = 0.6f;

    public static MovementSettings LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Crowd settings root must be a JSON object.");
        }

        var settings = new MovementSettings
        {
            HashCellSize = ReadFloat(root, "hashCellSize", 2.0f),
            CollisionIterations = ReadInt(root, "collisionIterations", 4),
            PushStiffness = ReadFloat(root, "pushStiffness", 0.9f),
            CollisionSlop = ReadFloat(root, "collisionSlop", 0.001f),
            WaypointArrivalRadius = ReadFloat(root, "waypointArrivalRadius", 0.4f),
            HoldArrivalRadius = ReadFloat(root, "holdArrivalRadius", 0.08f),
            SlotGap = ReadFloat(root, "slotGap", 0.05f),
            SlotSearchStep = ReadFloat(root, "slotSearchStep", 0.25f),
            SlotSearchMaxRadius = ReadFloat(root, "slotSearchMaxRadius", 12.0f),
            LocalAvoidance = ReadBool(root, "localAvoidance", true),
            AvoidanceStrength = ReadFloat(root, "avoidanceStrength", 0.85f),
            AvoidanceLookahead = ReadFloat(root, "avoidanceLookahead", 0.6f)
        };

        settings.Validate();
        return settings;
    }

    public void Validate()
    {
        if (!float.IsFinite(HashCellSize) || HashCellSize <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(HashCellSize), "HashCellSize must be finite and positive.");
        }

        if (CollisionIterations < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(CollisionIterations), "CollisionIterations must be non-negative.");
        }

        if (!float.IsFinite(PushStiffness) || PushStiffness <= 0f || PushStiffness > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(PushStiffness), "PushStiffness must be in (0, 1].");
        }

        if (!float.IsFinite(CollisionSlop) || CollisionSlop < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(CollisionSlop), "CollisionSlop must be finite and non-negative.");
        }

        if (!float.IsFinite(WaypointArrivalRadius) || WaypointArrivalRadius <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(WaypointArrivalRadius), "WaypointArrivalRadius must be finite and positive.");
        }

        if (!float.IsFinite(HoldArrivalRadius) || HoldArrivalRadius <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(HoldArrivalRadius), "HoldArrivalRadius must be finite and positive.");
        }

        if (!float.IsFinite(SlotGap) || SlotGap < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(SlotGap), "SlotGap must be finite and non-negative.");
        }

        if (!float.IsFinite(SlotSearchStep) || SlotSearchStep <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(SlotSearchStep), "SlotSearchStep must be finite and positive.");
        }

        if (!float.IsFinite(SlotSearchMaxRadius) || SlotSearchMaxRadius <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(SlotSearchMaxRadius), "SlotSearchMaxRadius must be finite and positive.");
        }

        if (!float.IsFinite(AvoidanceStrength) || AvoidanceStrength < 0f || AvoidanceStrength > 2f)
        {
            throw new ArgumentOutOfRangeException(nameof(AvoidanceStrength), "AvoidanceStrength must be in [0, 2].");
        }

        if (!float.IsFinite(AvoidanceLookahead) || AvoidanceLookahead < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(AvoidanceLookahead), "AvoidanceLookahead must be finite and non-negative.");
        }
    }

    private static bool ReadBool(JsonElement root, string name, bool defaultValue)
    {
        if (!root.TryGetProperty(name, out var element))
        {
            return defaultValue;
        }

        if (element.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new FormatException($"Movement setting '{name}' must be a boolean.");
        }

        return element.GetBoolean();
    }

    private static float ReadFloat(JsonElement root, string name, float defaultValue)
    {
        if (!root.TryGetProperty(name, out var element))
        {
            return defaultValue;
        }

        if (element.ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Movement setting '{name}' must be a number.");
        }

        return element.GetSingle();
    }

    private static int ReadInt(JsonElement root, string name, int defaultValue)
    {
        if (!root.TryGetProperty(name, out var element))
        {
            return defaultValue;
        }

        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out var value))
        {
            throw new FormatException($"Movement setting '{name}' must be an integer.");
        }

        return value;
    }
}
