using System.Text.Json;

namespace Vibecraft.Sim.Terrain;

/// <summary>
/// Data-driven terrain passability and speed table loaded from
/// /data/terrain/movement_classes.json.
/// </summary>
public sealed class MovementTable
{
    private const int MovementClassCount = 5;
    private const int TerrainKindCount = 5;
    private readonly IReadOnlyDictionary<MovementClass, IReadOnlyDictionary<TerrainKind, double>> _speedMultipliers;
    private readonly IReadOnlyDictionary<MovementClass, string> _displayNames;
    private readonly double[,] _speedByIndex = new double[MovementClassCount, TerrainKindCount];
    private readonly bool[,] _passableByIndex = new bool[MovementClassCount, TerrainKindCount];
    private readonly bool[,] _knownByIndex = new bool[MovementClassCount, TerrainKindCount];

    private MovementTable(
        IReadOnlyDictionary<MovementClass, IReadOnlyDictionary<TerrainKind, double>> speedMultipliers,
        IReadOnlyDictionary<MovementClass, string> displayNames)
    {
        _speedMultipliers = speedMultipliers;
        _displayNames = displayNames;
        foreach (var movementClass in Enum.GetValues<MovementClass>())
        {
            if (!speedMultipliers.TryGetValue(movementClass, out var terrainSpeeds))
            {
                continue;
            }

            foreach (var terrainKind in Enum.GetValues<TerrainKind>())
            {
                if (terrainSpeeds.TryGetValue(terrainKind, out var multiplier))
                {
                    _speedByIndex[(int)movementClass, (int)terrainKind] = multiplier;
                    _passableByIndex[(int)movementClass, (int)terrainKind] = multiplier > 0.0;
                    _knownByIndex[(int)movementClass, (int)terrainKind] = true;
                }
            }
        }
    }

    public IReadOnlyCollection<MovementClass> Classes => (IReadOnlyCollection<MovementClass>)_speedMultipliers.Keys;

    public static MovementTable LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });

        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("movementClasses", out var classesElement) ||
            classesElement.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Movement table must contain a 'movementClasses' object.");
        }

        var speeds = new Dictionary<MovementClass, IReadOnlyDictionary<TerrainKind, double>>();
        var displayNames = new Dictionary<MovementClass, string>();

        foreach (var classProperty in classesElement.EnumerateObject())
        {
            var movementClass = EnumParsing.ParseSnake<MovementClass>(classProperty.Name);
            if (speeds.ContainsKey(movementClass))
            {
                throw new FormatException($"Duplicate movement class '{classProperty.Name}'.");
            }

            var classElement = classProperty.Value;
            if (classElement.ValueKind != JsonValueKind.Object ||
                !classElement.TryGetProperty("speedMultipliers", out var speedsElement) ||
                speedsElement.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException($"Movement class '{classProperty.Name}' must define 'speedMultipliers'.");
            }

            var terrainSpeeds = new Dictionary<TerrainKind, double>();
            foreach (var terrainProperty in speedsElement.EnumerateObject())
            {
                var terrainKind = EnumParsing.ParseSnake<TerrainKind>(terrainProperty.Name);
                if (terrainSpeeds.ContainsKey(terrainKind))
                {
                    throw new FormatException($"Duplicate terrain kind '{terrainProperty.Name}' in '{classProperty.Name}'.");
                }

                var multiplier = terrainProperty.Value.GetDouble();
                if (!double.IsFinite(multiplier) || multiplier < 0.0)
                {
                    throw new FormatException(
                        $"Speed multiplier for '{classProperty.Name}' on '{terrainProperty.Name}' must be a finite non-negative number.");
                }

                terrainSpeeds[terrainKind] = multiplier;
            }

            foreach (var terrainKind in Enum.GetValues<TerrainKind>())
            {
                if (!terrainSpeeds.ContainsKey(terrainKind))
                {
                    throw new FormatException(
                        $"Movement class '{classProperty.Name}' is missing terrain kind '{EnumParsing.ToSnake(terrainKind)}'.");
                }
            }

            speeds[movementClass] = terrainSpeeds;
            displayNames[movementClass] =
                classElement.TryGetProperty("displayName", out var displayNameElement) &&
                displayNameElement.ValueKind == JsonValueKind.String
                    ? displayNameElement.GetString() ?? movementClass.ToString()
                    : movementClass.ToString();
        }

        foreach (var movementClass in Enum.GetValues<MovementClass>())
        {
            if (!speeds.ContainsKey(movementClass))
            {
                throw new FormatException($"Movement class '{EnumParsing.ToSnake(movementClass)}' is missing from the movement table.");
            }
        }

        return new MovementTable(speeds, displayNames);
    }

    public string GetDisplayName(MovementClass movementClass)
    {
        if (!_displayNames.TryGetValue(movementClass, out var displayName))
        {
            throw new ArgumentOutOfRangeException(nameof(movementClass), movementClass, "Unknown movement class.");
        }

        return displayName;
    }

    public double GetSpeedMultiplier(MovementClass movementClass, TerrainKind terrainKind)
    {
        var classIndex = (int)movementClass;
        var terrainIndex = (int)terrainKind;
        if ((uint)classIndex < MovementClassCount &&
            (uint)terrainIndex < TerrainKindCount &&
            _knownByIndex[classIndex, terrainIndex])
        {
            return _speedByIndex[classIndex, terrainIndex];
        }

        throw new ArgumentOutOfRangeException(
            (uint)classIndex < MovementClassCount ? nameof(terrainKind) : nameof(movementClass),
            classIndex < MovementClassCount ? terrainKind : movementClass,
            "Unknown movement class or terrain kind.");
    }

    public bool TryGetSpeedMultiplier(MovementClass movementClass, TerrainKind terrainKind, out double multiplier)
    {
        var classIndex = (int)movementClass;
        var terrainIndex = (int)terrainKind;
        if ((uint)classIndex < MovementClassCount &&
            (uint)terrainIndex < TerrainKindCount &&
            _knownByIndex[classIndex, terrainIndex])
        {
            multiplier = _speedByIndex[classIndex, terrainIndex];
            return true;
        }

        multiplier = 0.0;
        return false;
    }

    /// <summary>True when the class may occupy a cell of this terrain kind.</summary>
    public bool CanEnter(MovementClass movementClass, TerrainKind terrainKind)
    {
        var classIndex = (int)movementClass;
        var terrainIndex = (int)terrainKind;
        if ((uint)classIndex < MovementClassCount && (uint)terrainIndex < TerrainKindCount)
        {
            return _passableByIndex[classIndex, terrainIndex];
        }

        return GetSpeedMultiplier(movementClass, terrainKind) > 0.0;
    }

    /// <summary>
    /// Cost multiplier used by pathfinding. Entering a cell costs
    /// 1 / speedMultiplier, so slowed terrain costs more.
    /// </summary>
    public double GetEntryCost(MovementClass movementClass, TerrainKind terrainKind)
    {
        var multiplier = GetSpeedMultiplier(movementClass, terrainKind);
        return multiplier > 0.0 ? 1.0 / multiplier : double.PositiveInfinity;
    }
}
