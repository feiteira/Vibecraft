using System.Text;
using System.Text.Json;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed record WatchtowerDefinition(
    string Id,
    Vec2 Position,
    double Vision,
    float CaptureRadius);

public sealed record DestructibleDefinition(
    string Id,
    Vec2 Position,
    float Radius,
    int MaxHp);

public sealed class MatchScenario
{
    public const int CurrentFormatVersion = 2;

    public MatchScenario(
        TerrainGrid grid,
        IEnumerable<StartLocation> starts,
        IEnumerable<ResourceNodeDefinition> nodes,
        string id = "custom",
        string name = "Custom",
        IEnumerable<WatchtowerDefinition>? watchtowers = null,
        IEnumerable<DestructibleDefinition>? destructibles = null,
        int formatVersion = 1,
        string? biome = null,
        IEnumerable<Vec2>? baseSites = null,
        IEnumerable<ScenarioPlayerSlotDefinition>? playerSlots = null,
        IEnumerable<PreplacedUnitDefinition>? preplacedUnits = null,
        IEnumerable<PreplacedBuildingDefinition>? preplacedBuildings = null,
        IEnumerable<MapAreaDefinition>? areas = null,
        IEnumerable<MapTriggerDefinition>? triggers = null,
        MapMetadata? metadata = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(nodes);

        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Scenario id must not be empty.", nameof(id));
        }

        Id = id;
        Name = string.IsNullOrWhiteSpace(name) ? id : name;
        Grid = grid;
        FormatVersion = formatVersion;
        Biome = biome;
        Metadata = metadata;
        var startArray = starts.ToArray();
        var nodeArray = nodes.ToArray();
        if (startArray.Length == 0)
        {
            throw new ArgumentException("A scenario needs at least one start location.", nameof(starts));
        }

        if (nodeArray.Length == 0)
        {
            throw new ArgumentException("A scenario needs at least one resource node.", nameof(nodes));
        }

        if (startArray.Select(start => start.Slot).Distinct().Count() != startArray.Length)
        {
            throw new ArgumentException("Start slot ids must be unique.", nameof(starts));
        }

        foreach (var start in startArray)
        {
            ValidatePoint(start.Center, nameof(starts));
        }

        foreach (var node in nodeArray)
        {
            ValidatePoint(node.Position, nameof(nodes));
            if (node.Amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(nodes), "Resource node amounts must be positive.");
            }
        }

        var watchtowerArray = watchtowers?.ToArray() ?? Array.Empty<WatchtowerDefinition>();
        var destructibleArray = destructibles?.ToArray() ?? Array.Empty<DestructibleDefinition>();
        if (watchtowerArray.Select(tower => tower.Id).Distinct(StringComparer.Ordinal).Count() != watchtowerArray.Length)
        {
            throw new ArgumentException("Watchtower ids must be unique.", nameof(watchtowers));
        }

        if (destructibleArray.Select(destructible => destructible.Id).Distinct(StringComparer.Ordinal).Count() != destructibleArray.Length)
        {
            throw new ArgumentException("Destructible ids must be unique.", nameof(destructibles));
        }

        foreach (var tower in watchtowerArray)
        {
            if (string.IsNullOrWhiteSpace(tower.Id) || !float.IsFinite(tower.Position.X) ||
                !float.IsFinite(tower.Position.Y) || !double.IsFinite(tower.Vision) ||
                tower.Vision <= 0.0 || !float.IsFinite(tower.CaptureRadius) || tower.CaptureRadius <= 0f)
            {
                throw new ArgumentException($"Watchtower '{tower.Id}' has invalid values.", nameof(watchtowers));
            }

            var cell = GridGeometry.CellOf(tower.Position);
            if (!Grid.InBounds(cell) || Grid[cell] != TerrainKind.Land)
            {
                throw new ArgumentException($"Watchtower '{tower.Id}' must sit on land.", nameof(watchtowers));
            }
        }

        foreach (var destructible in destructibleArray)
        {
            if (string.IsNullOrWhiteSpace(destructible.Id) ||
                !float.IsFinite(destructible.Position.X) || !float.IsFinite(destructible.Position.Y) ||
                !float.IsFinite(destructible.Radius) || destructible.Radius <= 0f ||
                destructible.MaxHp <= 0)
            {
                throw new ArgumentException($"Destructible '{destructible.Id}' has invalid values.", nameof(destructibles));
            }

            var cell = GridGeometry.CellOf(destructible.Position);
            if (!Grid.InBounds(cell) || Grid[cell] != TerrainKind.Land)
            {
                throw new ArgumentException($"Destructible '{destructible.Id}' must sit on land.", nameof(destructibles));
            }
        }

        var areaArray = areas?.ToArray() ?? Array.Empty<MapAreaDefinition>();
        if (areaArray.Select(area => area.Id).Distinct(StringComparer.Ordinal).Count() != areaArray.Length)
        {
            throw new ArgumentException("Area ids must be unique.", nameof(areas));
        }

        var triggerArray = triggers?.ToArray() ?? Array.Empty<MapTriggerDefinition>();
        if (triggerArray.Select(trigger => trigger.Id).Distinct(StringComparer.Ordinal).Count() != triggerArray.Length)
        {
            throw new ArgumentException("Trigger ids must be unique.", nameof(triggers));
        }

        Starts = Array.AsReadOnly(startArray.OrderBy(start => start.Slot).ToArray());
        Nodes = Array.AsReadOnly(nodeArray);
        Watchtowers = Array.AsReadOnly(watchtowerArray);
        Destructibles = Array.AsReadOnly(destructibleArray);
        BaseSites = Array.AsReadOnly(baseSites?.ToArray() ?? Array.Empty<Vec2>());
        PlayerSlots = Array.AsReadOnly(playerSlots?.ToArray() ?? Array.Empty<ScenarioPlayerSlotDefinition>());
        PreplacedUnits = Array.AsReadOnly(preplacedUnits?.ToArray() ?? Array.Empty<PreplacedUnitDefinition>());
        PreplacedBuildings = Array.AsReadOnly(preplacedBuildings?.ToArray() ?? Array.Empty<PreplacedBuildingDefinition>());
        Areas = Array.AsReadOnly(areaArray);
        Triggers = Array.AsReadOnly(triggerArray);
    }

    public string Id { get; }

    public string Name { get; }

    public TerrainGrid Grid { get; }

    public int FormatVersion { get; }

    public string? Biome { get; }

    public MapMetadata? Metadata { get; }

    public int MaxPlayers => Starts.Count;

    public IReadOnlyList<StartLocation> Starts { get; }

    public IReadOnlyList<ResourceNodeDefinition> Nodes { get; }

    public IReadOnlyList<WatchtowerDefinition> Watchtowers { get; }

    public IReadOnlyList<DestructibleDefinition> Destructibles { get; }

    public IReadOnlyList<Vec2> BaseSites { get; }

    public IReadOnlyList<ScenarioPlayerSlotDefinition> PlayerSlots { get; }

    public IReadOnlyList<PreplacedUnitDefinition> PreplacedUnits { get; }

    public IReadOnlyList<PreplacedBuildingDefinition> PreplacedBuildings { get; }

    public IReadOnlyList<MapAreaDefinition> Areas { get; }

    public IReadOnlyList<MapTriggerDefinition> Triggers { get; }

    public StartLocation GetStart(int slot) =>
        Starts.FirstOrDefault(start => start.Slot == slot) ??
        throw new KeyNotFoundException($"Scenario has no start slot {slot}.");

    public static MatchScenario LoadFromFile(string matchPath, string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(matchPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);

        using var stream = File.OpenRead(matchPath);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Match scenario root must be an object.");
        }

        var formatVersion = root.TryGetProperty("formatVersion", out var versionElement) &&
                            versionElement.ValueKind == JsonValueKind.Number &&
                            versionElement.TryGetInt32(out var parsedVersion)
            ? parsedVersion
            : 1;
        var hasInlineTerrain = root.TryGetProperty("terrain", out var terrainElement) &&
                               terrainElement.ValueKind == JsonValueKind.Array;
        if (formatVersion >= 2 || hasInlineTerrain)
        {
            return LoadV2(root, matchPath);
        }

        return LoadV1(root, matchPath, dataRoot);
    }

    private static MatchScenario LoadV1(JsonElement root, string matchPath, string dataRoot)
    {
        if (!root.TryGetProperty("mapFile", out var mapFileElement) ||
            mapFileElement.ValueKind != JsonValueKind.String)
        {
            throw new FormatException("Match scenario is missing 'mapFile'.");
        }

        var mapFile = mapFileElement.GetString();
        if (string.IsNullOrWhiteSpace(mapFile))
        {
            throw new FormatException("mapFile must not be empty.");
        }

        var id = root.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String
            ? idElement.GetString() ?? Path.GetFileNameWithoutExtension(matchPath)
            : Path.GetFileNameWithoutExtension(matchPath);
        var name = root.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
            ? nameElement.GetString() ?? id
            : id;

        var mapPath = Path.IsPathRooted(mapFile) ? mapFile : Path.Combine(dataRoot, mapFile);
        var grid = TerrainGrid.LoadAsciiFile(mapPath);
        if (root.TryGetProperty("elevationFile", out var elevationFileElement) &&
            elevationFileElement.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(elevationFileElement.GetString()))
        {
            var elevationFile = elevationFileElement.GetString()!;
            var elevationPath = Path.IsPathRooted(elevationFile)
                ? elevationFile
                : Path.Combine(dataRoot, elevationFile);
            grid = TerrainGrid.ApplyElevationAscii(grid, File.ReadAllText(elevationPath));
        }

        var starts = ParseStarts(root);
        var nodes = ParseNodes(root);
        var watchtowers = ParseWatchtowers(root);
        var destructibles = ParseDestructibles(root);
        var baseSites = ParseBaseSites(root);
        var metadata = ParseMetadata(root);
        return new MatchScenario(
            grid,
            starts,
            nodes,
            id,
            name,
            watchtowers,
            destructibles,
            formatVersion: 1,
            biome: root.TryGetProperty("biome", out var biomeElement) && biomeElement.ValueKind == JsonValueKind.String
                ? biomeElement.GetString()
                : null,
            baseSites: baseSites,
            metadata: metadata);
    }

    private static MatchScenario LoadV2(JsonElement root, string matchPath)
    {
        var id = root.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String
            ? idElement.GetString() ?? Path.GetFileNameWithoutExtension(matchPath)
            : Path.GetFileNameWithoutExtension(matchPath);
        var name = root.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
            ? nameElement.GetString() ?? id
            : id;

        if (!root.TryGetProperty("terrain", out var terrainElement) || terrainElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("v2 scenario is missing the inline 'terrain' array.");
        }

        var terrain = ReadStringArray(terrainElement, "terrain");
        if (terrain.Count == 0)
        {
            throw new FormatException("v2 scenario 'terrain' must contain at least one row.");
        }

        var grid = TerrainGrid.ParseAscii(string.Join('\n', terrain));
        if (root.TryGetProperty("elevation", out var elevationElement) && elevationElement.ValueKind == JsonValueKind.Array)
        {
            var elevation = ReadStringArray(elevationElement, "elevation");
            if (elevation.Count > 0)
            {
                grid = TerrainGrid.ApplyElevationAscii(grid, string.Join('\n', elevation));
            }
        }

        var starts = ParseStarts(root);
        var nodes = ParseNodes(root);
        var watchtowers = ParseWatchtowers(root);
        var destructibles = ParseDestructibles(root);
        var baseSites = ParseBaseSites(root);
        var metadata = ParseMetadata(root);
        var playerSlots = ParsePlayerSlots(root);
        var preplacedUnits = ParsePreplacedUnits(root);
        var preplacedBuildings = ParsePreplacedBuildings(root);
        var areas = ParseAreas(root);
        var triggers = ParseTriggers(root);

        return new MatchScenario(
            grid,
            starts,
            nodes,
            id,
            name,
            watchtowers,
            destructibles,
            formatVersion: CurrentFormatVersion,
            biome: root.TryGetProperty("biome", out var biomeElement) && biomeElement.ValueKind == JsonValueKind.String
                ? biomeElement.GetString()
                : null,
            baseSites: baseSites,
            playerSlots: playerSlots,
            preplacedUnits: preplacedUnits,
            preplacedBuildings: preplacedBuildings,
            areas: areas,
            triggers: triggers,
            metadata: metadata);
    }

    /// <summary>Serializes this scenario as a self-contained unified v2 map.</summary>
    public string ToJson(bool indented = true)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = indented }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", CurrentFormatVersion);
            writer.WriteString("id", Id);
            writer.WriteString("name", Name);
            if (Biome is not null)
            {
                writer.WriteString("biome", Biome);
            }

            writer.WriteNumber("width", Grid.Width);
            writer.WriteNumber("height", Grid.Height);
            writer.WritePropertyName("terrain");
            writer.WriteStartArray();
            foreach (var row in RenderTerrainRows())
            {
                writer.WriteStringValue(row);
            }

            writer.WriteEndArray();
            if (Grid.HasElevation)
            {
                writer.WritePropertyName("elevation");
                writer.WriteStartArray();
                foreach (var row in RenderElevationRows())
                {
                    writer.WriteStringValue(row);
                }

                writer.WriteEndArray();
            }

            if (Metadata is not null)
            {
                writer.WritePropertyName("metadata");
                WriteMetadata(writer, Metadata);
            }

            writer.WritePropertyName("starts");
            writer.WriteStartArray();
            foreach (var start in Starts)
            {
                writer.WriteStartObject();
                writer.WriteNumber("slot", start.Slot);
                WritePosition(writer, "center", start.Center);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WritePropertyName("nodes");
            writer.WriteStartArray();
            foreach (var node in Nodes)
            {
                writer.WriteStartObject();
                writer.WriteString("kind", node.Kind == ResourceKind.Loam ? "loam" : "lumen");
                WritePosition(writer, "position", node.Position);
                writer.WriteNumber("amount", node.Amount);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            if (BaseSites.Count > 0)
            {
                writer.WritePropertyName("baseSites");
                writer.WriteStartArray();
                foreach (var site in BaseSites)
                {
                    writer.WriteStartObject();
                    WritePosition(writer, "center", site);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (Watchtowers.Count > 0)
            {
                writer.WritePropertyName("watchtowers");
                writer.WriteStartArray();
                foreach (var tower in Watchtowers)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", tower.Id);
                    WritePosition(writer, "position", tower.Position);
                    writer.WriteNumber("vision", tower.Vision);
                    writer.WriteNumber("captureRadius", tower.CaptureRadius);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (Destructibles.Count > 0)
            {
                writer.WritePropertyName("destructibles");
                writer.WriteStartArray();
                foreach (var destructible in Destructibles)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", destructible.Id);
                    WritePosition(writer, "position", destructible.Position);
                    writer.WriteNumber("radius", destructible.Radius);
                    writer.WriteNumber("hp", destructible.MaxHp);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (PlayerSlots.Count > 0)
            {
                writer.WritePropertyName("players");
                writer.WriteStartArray();
                foreach (var slot in PlayerSlots)
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("slot", slot.Slot);
                    if (slot.DefaultRace is not null)
                    {
                        writer.WriteString("defaultRace", slot.DefaultRace);
                    }

                    if (slot.TeamId is int team)
                    {
                        writer.WriteNumber("team", team);
                    }

                    writer.WriteString("controller", ControllerToken(slot.Controller));
                    if (slot.StartingLoam is int loam)
                    {
                        writer.WriteNumber("startingLoam", loam);
                    }

                    if (slot.StartingLumen is int lumen)
                    {
                        writer.WriteNumber("startingLumen", lumen);
                    }

                    writer.WriteBoolean("spawnDefaultHeadquarters", slot.SpawnDefaultHeadquarters);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (PreplacedUnits.Count > 0)
            {
                writer.WritePropertyName("preplacedUnits");
                writer.WriteStartArray();
                foreach (var unit in PreplacedUnits)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", unit.Id);
                    writer.WriteNumber("ownerSlot", unit.OwnerSlot);
                    writer.WriteString("unitType", unit.UnitTypeId);
                    WritePosition(writer, "position", unit.Position);
                    if (unit.Tag is not null)
                    {
                        writer.WriteString("tag", unit.Tag);
                    }

                    writer.WriteString("initialOrder", unit.InitialOrder);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (PreplacedBuildings.Count > 0)
            {
                writer.WritePropertyName("preplacedBuildings");
                writer.WriteStartArray();
                foreach (var building in PreplacedBuildings)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", building.Id);
                    writer.WriteNumber("ownerSlot", building.OwnerSlot);
                    writer.WriteString("buildingType", building.BuildingTypeId);
                    WritePosition(writer, "position", building.Position);
                    writer.WriteBoolean("isComplete", building.IsComplete);
                    if (building.Tag is not null)
                    {
                        writer.WriteString("tag", building.Tag);
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (Areas.Count > 0)
            {
                writer.WritePropertyName("areas");
                writer.WriteStartArray();
                foreach (var area in Areas)
                {
                    writer.WriteStartObject();
                    writer.WriteString("id", area.Id);
                    writer.WriteString("name", area.Name);
                    writer.WriteString("shape", area.Shape == MapAreaShape.Rect ? "rect" : "circle");
                    if (area.Shape == MapAreaShape.Rect)
                    {
                        WritePosition(writer, "min", area.Min);
                        WritePosition(writer, "max", area.Max);
                    }
                    else
                    {
                        WritePosition(writer, "center", area.Center);
                        writer.WriteNumber("radius", area.Radius);
                    }

                    writer.WriteString("color", area.Color);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (Triggers.Count > 0)
            {
                writer.WritePropertyName("triggers");
                writer.WriteStartArray();
                foreach (var trigger in Triggers)
                {
                    WriteTrigger(writer, trigger);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteTrigger(Utf8JsonWriter writer, MapTriggerDefinition trigger)
    {
        writer.WriteStartObject();
        writer.WriteString("id", trigger.Id);
        writer.WriteString("name", trigger.Name);
        writer.WriteBoolean("enabled", trigger.Enabled);
        writer.WriteBoolean("repeatable", trigger.Repeatable);
        writer.WriteNumber("cooldownTicks", trigger.CooldownTicks);
        writer.WriteNumber("maxExecutions", trigger.MaxExecutions);
        writer.WriteString("conditionLogic", trigger.ConditionLogic == TriggerConditionLogic.Any ? "any" : "all");
        writer.WritePropertyName("conditions");
        writer.WriteStartArray();
        foreach (var condition in trigger.ConditionList)
        {
            WriteCondition(writer, condition);
        }

        writer.WriteEndArray();
        writer.WritePropertyName("tasks");
        writer.WriteStartArray();
        foreach (var task in trigger.TaskList)
        {
            WriteTask(writer, task);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteCondition(Utf8JsonWriter writer, TriggerConditionDefinition condition)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", ConditionKindToken(condition.Kind));
        writer.WriteString("owner", condition.Owner);
        if (condition.AreaId is not null)
        {
            writer.WriteString("areaId", condition.AreaId);
        }

        if (condition.UnitTypeId is not null)
        {
            writer.WriteString("unitTypeId", condition.UnitTypeId);
        }

        if (condition.BuildingTypeId is not null)
        {
            writer.WriteString("buildingTypeId", condition.BuildingTypeId);
        }

        if (condition.Tag is not null)
        {
            writer.WriteString("tag", condition.Tag);
        }

        writer.WriteString("operator", OperatorToken(condition.Operator));
        writer.WriteNumber("count", condition.Count);
        if (condition.Ticks != 0)
        {
            writer.WriteNumber("ticks", condition.Ticks);
        }

        if (condition.ResourceKind is not null)
        {
            writer.WriteString("resourceKind", condition.ResourceKind);
        }

        if (condition.Amount != 0)
        {
            writer.WriteNumber("amount", condition.Amount);
        }

        if (condition.TargetId is not null)
        {
            writer.WriteString("targetId", condition.TargetId);
        }

        if (condition.VariableName is not null)
        {
            writer.WriteString("variableName", condition.VariableName);
        }

        if (condition.Value != 1)
        {
            writer.WriteNumber("value", condition.Value);
        }

        if (condition.Negate)
        {
            writer.WriteBoolean("negate", true);
        }

        if (!condition.ExcludeEchoes)
        {
            writer.WriteBoolean("excludeEchoes", false);
        }

        if (condition.OnlyIdle)
        {
            writer.WriteBoolean("onlyIdle", true);
        }

        writer.WriteEndObject();
    }

    private static void WriteTask(Utf8JsonWriter writer, TriggerTaskDefinition task)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", TaskKindToken(task.Kind));
        writer.WriteString("owner", task.Owner);
        if (task.SourceAreaId is not null)
        {
            writer.WriteString("sourceAreaId", task.SourceAreaId);
        }

        if (task.TargetAreaId is not null)
        {
            writer.WriteString("targetAreaId", task.TargetAreaId);
        }

        if (task.TargetPosition is Vec2 targetPosition)
        {
            WritePosition(writer, "targetPosition", targetPosition);
        }

        if (task.UnitTypeId is not null)
        {
            writer.WriteString("unitTypeId", task.UnitTypeId);
        }

        if (task.BuildingTypeId is not null)
        {
            writer.WriteString("buildingTypeId", task.BuildingTypeId);
        }

        if (task.Tag is not null)
        {
            writer.WriteString("tag", task.Tag);
        }

        writer.WriteNumber("count", task.Count);
        writer.WriteNumber("lockTicks", task.LockTicks);
        if (task.PostSpawnOrder is not null)
        {
            writer.WriteString("postSpawnOrder", task.PostSpawnOrder);
        }

        if (task.OrderTargetAreaId is not null)
        {
            writer.WriteString("orderTargetAreaId", task.OrderTargetAreaId);
        }

        if (task.OrderTargetPosition is Vec2 orderTargetPosition)
        {
            WritePosition(writer, "orderTargetPosition", orderTargetPosition);
        }

        if (task.KillMode is not null)
        {
            writer.WriteString("killMode", task.KillMode);
        }

        if (task.Loam != 0)
        {
            writer.WriteNumber("loam", task.Loam);
        }

        if (task.Lumen != 0)
        {
            writer.WriteNumber("lumen", task.Lumen);
        }

        if (task.Speaker is not null)
        {
            writer.WriteString("speaker", task.Speaker);
        }

        if (task.Text is not null)
        {
            writer.WriteString("text", task.Text);
        }

        if (task.DurationTicks != 0)
        {
            writer.WriteNumber("durationTicks", task.DurationTicks);
        }

        if (task.PingKind is not null)
        {
            writer.WriteString("pingKind", task.PingKind);
        }

        if (task.Radius != 0f)
        {
            writer.WriteNumber("radius", task.Radius);
        }

        if (task.VariableName is not null)
        {
            writer.WriteString("variableName", task.VariableName);
        }

        if (task.VariableOp is not null)
        {
            writer.WriteString("op", task.VariableOp);
        }

        if (task.Value != 0)
        {
            writer.WriteNumber("value", task.Value);
        }

        if (task.TargetTriggerId is not null)
        {
            writer.WriteString("targetTriggerId", task.TargetTriggerId);
        }

        if (!task.EnabledValue)
        {
            writer.WriteBoolean("enabledValue", false);
        }

        if (!task.ExcludeEchoes)
        {
            writer.WriteBoolean("excludeEchoes", false);
        }

        if (task.OnlyIdle)
        {
            writer.WriteBoolean("onlyIdle", true);
        }

        writer.WriteEndObject();
    }

    private static void WriteMetadata(Utf8JsonWriter writer, MapMetadata metadata)
    {
        writer.WriteStartObject();
        if (metadata.Layout is not null)
        {
            writer.WriteString("layout", metadata.Layout);
        }

        if (metadata.Symmetry is not null)
        {
            writer.WriteString("symmetry", metadata.Symmetry);
        }

        if (metadata.Author is not null)
        {
            writer.WriteString("author", metadata.Author);
        }

        if (metadata.Description is not null)
        {
            writer.WriteString("description", metadata.Description);
        }

        if (metadata.BasesPerPlayer is int bases)
        {
            writer.WriteNumber("basesPerPlayer", bases);
        }

        if (metadata.LoamPerPlayer is int loam)
        {
            writer.WriteNumber("loamPerPlayer", loam);
        }

        if (metadata.LumenPerPlayer is int lumen)
        {
            writer.WriteNumber("lumenPerPlayer", lumen);
        }

        if (metadata.PathingTiles is int pathing)
        {
            writer.WriteNumber("pathingTiles", pathing);
        }

        if (metadata.WaterRoutes is int waterRoutes)
        {
            writer.WriteNumber("waterRoutes", waterRoutes);
        }

        writer.WriteEndObject();
    }

    private static void WritePosition(Utf8JsonWriter writer, string name, Vec2 position)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        writer.WriteNumberValue(position.X);
        writer.WriteNumberValue(position.Y);
        writer.WriteEndArray();
    }

    private IEnumerable<string> RenderTerrainRows()
    {
        var builder = new StringBuilder(Grid.Width);
        for (var y = 0; y < Grid.Height; y++)
        {
            builder.Clear();
            for (var x = 0; x < Grid.Width; x++)
            {
                builder.Append(Grid[x, y] switch
                {
                    TerrainKind.Land => '.',
                    TerrainKind.Bridge => 'b',
                    TerrainKind.ShallowWater => 's',
                    TerrainKind.DeepWater => 'd',
                    TerrainKind.Cliff => '#',
                    _ => '.'
                });
            }

            yield return builder.ToString();
        }
    }

    private IEnumerable<string> RenderElevationRows()
    {
        var builder = new StringBuilder(Grid.Width);
        for (var y = 0; y < Grid.Height; y++)
        {
            builder.Clear();
            for (var x = 0; x < Grid.Width; x++)
            {
                if (Grid.IsRamp(x, y))
                {
                    builder.Append('r');
                    continue;
                }

                builder.Append(Grid.GetElevation(x, y) switch
                {
                    1 => '^',
                    2 => '2',
                    3 => '3',
                    _ => '.'
                });
            }

            yield return builder.ToString();
        }
    }

    public void ValidateTerrestrialConnectivity(MovementTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        foreach (var start in Starts)
        {
            var startCell = GridGeometry.CellOf(start.Center);
            if (!Grid.IsPassable(startCell, MovementClass.Terrestrial, table) ||
                Grid[startCell] != TerrainKind.Land)
            {
                throw new FormatException($"Start slot {start.Slot} is not on land.");
            }
        }

        foreach (var node in Nodes)
        {
            var nodeCell = GridGeometry.CellOf(node.Position);
            if (Grid[nodeCell] != TerrainKind.Land)
            {
                throw new FormatException($"Resource node at {node.Position} is not on land.");
            }
        }

        var origin = GridGeometry.CellOf(Starts[0].Center);
        var reachable = new bool[Grid.Width * Grid.Height];
        var queue = new Queue<GridPos>();
        reachable[Grid.Index(origin)] = true;
        queue.Enqueue(origin);
        var neighbours = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var (dx, dy) in neighbours)
            {
                var next = new GridPos(current.X + dx, current.Y + dy);
                if (!Grid.IsPassable(next, MovementClass.Terrestrial, table) ||
                    !Grid.CanTraverse(current, next, MovementClass.Terrestrial) ||
                    reachable[Grid.Index(next)])
                {
                    continue;
                }

                reachable[Grid.Index(next)] = true;
                queue.Enqueue(next);
            }
        }

        foreach (var start in Starts)
        {
            var cell = GridGeometry.CellOf(start.Center);
            if (!reachable[Grid.Index(cell)])
            {
                throw new FormatException($"Start slot {start.Slot} is not Terrestrial-reachable from slot {Starts[0].Slot}.");
            }
        }

        foreach (var node in Nodes)
        {
            var cell = GridGeometry.CellOf(node.Position);
            if (!reachable[Grid.Index(cell)])
            {
                throw new FormatException($"Resource node at {node.Position} is not Terrestrial-reachable.");
            }
        }
    }

    private static List<StartLocation> ParseStarts(JsonElement root)
    {
        if (!root.TryGetProperty("starts", out var startsElement) || startsElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Match scenario is missing 'starts'.");
        }

        var starts = new List<StartLocation>();
        foreach (var startElement in startsElement.EnumerateArray())
        {
            starts.Add(new StartLocation(
                ReadRequiredInt(startElement, "slot"),
                ReadPosition(startElement, "center")));
        }

        return starts;
    }

    private static List<ResourceNodeDefinition> ParseNodes(JsonElement root)
    {
        if (!root.TryGetProperty("nodes", out var nodesElement) || nodesElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Match scenario is missing 'nodes'.");
        }

        var nodes = new List<ResourceNodeDefinition>();
        foreach (var nodeElement in nodesElement.EnumerateArray())
        {
            var kindToken = ReadRequiredString(nodeElement, "kind");
            var kind = kindToken switch
            {
                "loam" => ResourceKind.Loam,
                "lumen" => ResourceKind.Lumen,
                _ => throw new FormatException($"Unknown resource node kind '{kindToken}'.")
            };
            nodes.Add(new ResourceNodeDefinition(
                kind,
                ReadPosition(nodeElement, "position"),
                ReadRequiredInt(nodeElement, "amount")));
        }

        return nodes;
    }

    private static List<WatchtowerDefinition> ParseWatchtowers(JsonElement root)
    {
        var watchtowers = new List<WatchtowerDefinition>();
        if (root.TryGetProperty("watchtowers", out var watchtowersElement) &&
            watchtowersElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var towerElement in watchtowersElement.EnumerateArray())
            {
                watchtowers.Add(new WatchtowerDefinition(
                    ReadRequiredString(towerElement, "id"),
                    ReadPosition(towerElement, "position"),
                    ReadRequiredDouble(towerElement, "vision"),
                    (float)ReadRequiredDouble(towerElement, "captureRadius")));
            }
        }

        return watchtowers;
    }

    private static List<DestructibleDefinition> ParseDestructibles(JsonElement root)
    {
        var destructibles = new List<DestructibleDefinition>();
        if (root.TryGetProperty("destructibles", out var destructiblesElement) &&
            destructiblesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var destructibleElement in destructiblesElement.EnumerateArray())
            {
                destructibles.Add(new DestructibleDefinition(
                    ReadRequiredString(destructibleElement, "id"),
                    ReadPosition(destructibleElement, "position"),
                    (float)ReadRequiredDouble(destructibleElement, "radius"),
                    ReadRequiredInt(destructibleElement, "hp")));
            }
        }

        return destructibles;
    }

    private static List<Vec2> ParseBaseSites(JsonElement root)
    {
        var sites = new List<Vec2>();
        if (root.TryGetProperty("baseSites", out var sitesElement) && sitesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var siteElement in sitesElement.EnumerateArray())
            {
                sites.Add(ReadPosition(siteElement, "center"));
            }
        }

        return sites;
    }

    private static MapMetadata? ParseMetadata(JsonElement root)
    {
        if (!root.TryGetProperty("metadata", out var metadataElement) ||
            metadataElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new MapMetadata(
            ReadOptionalString(metadataElement, "layout"),
            ReadOptionalString(metadataElement, "symmetry"),
            ReadOptionalString(metadataElement, "author"),
            ReadOptionalString(metadataElement, "description"),
            ReadOptionalInt(metadataElement, "basesPerPlayer"),
            ReadOptionalInt(metadataElement, "loamPerPlayer"),
            ReadOptionalInt(metadataElement, "lumenPerPlayer"),
            ReadOptionalInt(metadataElement, "pathingTiles"),
            ReadOptionalInt(metadataElement, "waterRoutes"));
    }

    private static List<ScenarioPlayerSlotDefinition> ParsePlayerSlots(JsonElement root)
    {
        var slots = new List<ScenarioPlayerSlotDefinition>();
        if (!root.TryGetProperty("players", out var playersElement) || playersElement.ValueKind != JsonValueKind.Array)
        {
            return slots;
        }

        foreach (var playerElement in playersElement.EnumerateArray())
        {
            var controller = ReadOptionalString(playerElement, "controller") switch
            {
                "human" => ScenarioSlotController.Human,
                "ai" => ScenarioSlotController.Ai,
                "scripted" => ScenarioSlotController.Scripted,
                _ => ScenarioSlotController.Default
            };
            slots.Add(new ScenarioPlayerSlotDefinition(
                ReadRequiredInt(playerElement, "slot"),
                ReadOptionalString(playerElement, "defaultRace"),
                ReadOptionalInt(playerElement, "team"),
                controller,
                ReadOptionalInt(playerElement, "startingLoam"),
                ReadOptionalInt(playerElement, "startingLumen"),
                ReadOptionalBool(playerElement, "spawnDefaultHeadquarters", true)));
        }

        return slots;
    }

    private static List<PreplacedUnitDefinition> ParsePreplacedUnits(JsonElement root)
    {
        var units = new List<PreplacedUnitDefinition>();
        if (!root.TryGetProperty("preplacedUnits", out var unitsElement) || unitsElement.ValueKind != JsonValueKind.Array)
        {
            return units;
        }

        foreach (var unitElement in unitsElement.EnumerateArray())
        {
            units.Add(new PreplacedUnitDefinition(
                ReadRequiredString(unitElement, "id"),
                ReadRequiredInt(unitElement, "ownerSlot"),
                ReadRequiredString(unitElement, "unitType"),
                ReadPosition(unitElement, "position"),
                ReadOptionalString(unitElement, "tag"),
                ReadOptionalString(unitElement, "initialOrder") ?? "idle"));
        }

        return units;
    }

    private static List<PreplacedBuildingDefinition> ParsePreplacedBuildings(JsonElement root)
    {
        var buildings = new List<PreplacedBuildingDefinition>();
        if (!root.TryGetProperty("preplacedBuildings", out var buildingsElement) ||
            buildingsElement.ValueKind != JsonValueKind.Array)
        {
            return buildings;
        }

        foreach (var buildingElement in buildingsElement.EnumerateArray())
        {
            buildings.Add(new PreplacedBuildingDefinition(
                ReadRequiredString(buildingElement, "id"),
                ReadRequiredInt(buildingElement, "ownerSlot"),
                ReadRequiredString(buildingElement, "buildingType"),
                ReadPosition(buildingElement, "position"),
                ReadOptionalBool(buildingElement, "isComplete", true),
                ReadOptionalString(buildingElement, "tag")));
        }

        return buildings;
    }

    private static List<MapAreaDefinition> ParseAreas(JsonElement root)
    {
        var areas = new List<MapAreaDefinition>();
        if (!root.TryGetProperty("areas", out var areasElement) || areasElement.ValueKind != JsonValueKind.Array)
        {
            return areas;
        }

        foreach (var areaElement in areasElement.EnumerateArray())
        {
            var shapeToken = ReadOptionalString(areaElement, "shape") ?? "rect";
            var shape = shapeToken switch
            {
                "circle" => MapAreaShape.Circle,
                "rect" => MapAreaShape.Rect,
                _ => throw new FormatException($"Unknown map area shape '{shapeToken}'.")
            };
            var min = shape == MapAreaShape.Rect ? ReadPosition(areaElement, "min") : Vec2.Zero;
            var max = shape == MapAreaShape.Rect ? ReadPosition(areaElement, "max") : Vec2.Zero;
            var center = shape == MapAreaShape.Circle ? ReadPosition(areaElement, "center") : Vec2.Zero;
            var radius = shape == MapAreaShape.Circle ? (float)ReadRequiredDouble(areaElement, "radius") : 0f;
            areas.Add(new MapAreaDefinition(
                ReadRequiredString(areaElement, "id"),
                ReadOptionalString(areaElement, "name") ?? ReadRequiredString(areaElement, "id"),
                shape,
                min,
                max,
                center,
                radius,
                ReadOptionalString(areaElement, "color") ?? "#55d6ff"));
        }

        return areas;
    }

    private static List<MapTriggerDefinition> ParseTriggers(JsonElement root)
    {
        var triggers = new List<MapTriggerDefinition>();
        if (!root.TryGetProperty("triggers", out var triggersElement) || triggersElement.ValueKind != JsonValueKind.Array)
        {
            return triggers;
        }

        foreach (var triggerElement in triggersElement.EnumerateArray())
        {
            var conditions = new List<TriggerConditionDefinition>();
            if (triggerElement.TryGetProperty("conditions", out var conditionsElement) &&
                conditionsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var conditionElement in conditionsElement.EnumerateArray())
                {
                    conditions.Add(ParseCondition(conditionElement));
                }
            }

            var tasks = new List<TriggerTaskDefinition>();
            if (triggerElement.TryGetProperty("tasks", out var tasksElement) &&
                tasksElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var taskElement in tasksElement.EnumerateArray())
                {
                    tasks.Add(ParseTask(taskElement));
                }
            }

            triggers.Add(new MapTriggerDefinition(
                ReadRequiredString(triggerElement, "id"),
                ReadOptionalString(triggerElement, "name") ?? ReadRequiredString(triggerElement, "id"),
                ReadOptionalBool(triggerElement, "enabled", true),
                ReadOptionalBool(triggerElement, "repeatable", false),
                ReadOptionalInt(triggerElement, "cooldownTicks") ?? 0,
                ReadOptionalInt(triggerElement, "maxExecutions") ?? 0,
                string.Equals(ReadOptionalString(triggerElement, "conditionLogic"), "any", StringComparison.OrdinalIgnoreCase)
                    ? TriggerConditionLogic.Any
                    : TriggerConditionLogic.All,
                conditions,
                tasks));
        }

        return triggers;
    }

    private static TriggerConditionDefinition ParseCondition(JsonElement element)
    {
        return new TriggerConditionDefinition(
            ParseConditionKind(ReadRequiredString(element, "kind")),
            ReadOptionalString(element, "owner") ?? "any",
            ReadOptionalString(element, "areaId"),
            ReadOptionalString(element, "unitTypeId"),
            ReadOptionalString(element, "buildingTypeId"),
            ReadOptionalString(element, "tag"),
            ParseOperator(ReadOptionalString(element, "operator")),
            ReadOptionalInt(element, "count") ?? 1,
            ReadOptionalInt(element, "ticks") ?? 0,
            ReadOptionalString(element, "resourceKind"),
            ReadOptionalInt(element, "amount") ?? 0,
            ReadOptionalString(element, "targetId"),
            ReadOptionalString(element, "variableName"),
            ReadOptionalInt(element, "value") ?? 1,
            ReadOptionalBool(element, "negate", false),
            ReadOptionalBool(element, "excludeEchoes", true),
            ReadOptionalBool(element, "onlyIdle", false));
    }

    private static TriggerTaskDefinition ParseTask(JsonElement element)
    {
        return new TriggerTaskDefinition(
            ParseTaskKind(ReadRequiredString(element, "kind")),
            ReadOptionalString(element, "owner") ?? "any",
            ReadOptionalString(element, "sourceAreaId"),
            ReadOptionalString(element, "targetAreaId"),
            ReadOptionalPosition(element, "targetPosition"),
            ReadOptionalString(element, "unitTypeId"),
            ReadOptionalString(element, "buildingTypeId"),
            ReadOptionalString(element, "tag"),
            ReadOptionalInt(element, "count") ?? 1,
            ReadOptionalInt(element, "lockTicks") ?? 300,
            ReadOptionalString(element, "postSpawnOrder"),
            ReadOptionalString(element, "orderTargetAreaId"),
            ReadOptionalPosition(element, "orderTargetPosition"),
            ReadOptionalString(element, "killMode"),
            ReadOptionalInt(element, "loam") ?? 0,
            ReadOptionalInt(element, "lumen") ?? 0,
            ReadOptionalString(element, "speaker"),
            ReadOptionalString(element, "text"),
            ReadOptionalInt(element, "durationTicks") ?? 0,
            ReadOptionalString(element, "pingKind"),
            (float)(ReadOptionalDouble(element, "radius") ?? 0.0),
            ReadOptionalString(element, "variableName"),
            ReadOptionalString(element, "op") ?? ReadOptionalString(element, "variableOp"),
            ReadOptionalInt(element, "value") ?? 0,
            ReadOptionalString(element, "targetTriggerId"),
            ReadOptionalBool(element, "enabledValue", true),
            ReadOptionalBool(element, "excludeEchoes", true),
            ReadOptionalBool(element, "onlyIdle", false));
    }

    private static TriggerConditionKind ParseConditionKind(string token) => token switch
    {
        "unit_in_area" => TriggerConditionKind.UnitInArea,
        "building_in_area" => TriggerConditionKind.BuildingInArea,
        "elapsed_ticks" => TriggerConditionKind.ElapsedTicks,
        "unit_count" => TriggerConditionKind.UnitCount,
        "building_count" => TriggerConditionKind.BuildingCount,
        "player_resources" => TriggerConditionKind.PlayerResources,
        "watchtower_controlled" => TriggerConditionKind.WatchtowerControlled,
        "destructible_destroyed" => TriggerConditionKind.DestructibleDestroyed,
        "variable_compare" => TriggerConditionKind.VariableCompare,
        "trigger_fired" => TriggerConditionKind.TriggerFired,
        _ => throw new FormatException($"Unknown trigger condition kind '{token}'.")
    };

    private static TriggerTaskKind ParseTaskKind(string token) => token switch
    {
        "order_units_attack_move" => TriggerTaskKind.OrderUnitsAttackMove,
        "order_units_move" => TriggerTaskKind.OrderUnitsMove,
        "order_units_patrol" => TriggerTaskKind.OrderUnitsPatrol,
        "order_units_hold" => TriggerTaskKind.OrderUnitsHold,
        "order_units_stop" => TriggerTaskKind.OrderUnitsStop,
        "spawn_units" => TriggerTaskKind.SpawnUnits,
        "spawn_building" => TriggerTaskKind.SpawnBuilding,
        "remove_units" => TriggerTaskKind.RemoveUnits,
        "grant_resources" => TriggerTaskKind.GrantResources,
        "show_message" => TriggerTaskKind.ShowMessage,
        "ping_minimap" => TriggerTaskKind.PingMinimap,
        "reveal_area" => TriggerTaskKind.RevealArea,
        "set_variable" => TriggerTaskKind.SetVariable,
        "set_trigger_enabled" => TriggerTaskKind.SetTriggerEnabled,
        "end_match" => TriggerTaskKind.EndMatch,
        _ => throw new FormatException($"Unknown trigger task kind '{token}'.")
    };

    private static ComparisonOperator ParseOperator(string? token) => token switch
    {
        null or ">=" => ComparisonOperator.GreaterOrEqual,
        ">" => ComparisonOperator.Greater,
        "==" => ComparisonOperator.Equal,
        "!=" => ComparisonOperator.NotEqual,
        "<=" => ComparisonOperator.LessOrEqual,
        "<" => ComparisonOperator.Less,
        _ => throw new FormatException($"Unknown comparison operator '{token}'.")
    };

    private static string OperatorToken(ComparisonOperator op) => op switch
    {
        ComparisonOperator.GreaterOrEqual => ">=",
        ComparisonOperator.Greater => ">",
        ComparisonOperator.Equal => "==",
        ComparisonOperator.NotEqual => "!=",
        ComparisonOperator.LessOrEqual => "<=",
        ComparisonOperator.Less => "<",
        _ => ">="
    };

    private static string ControllerToken(ScenarioSlotController controller) => controller switch
    {
        ScenarioSlotController.Human => "human",
        ScenarioSlotController.Ai => "ai",
        ScenarioSlotController.Scripted => "scripted",
        _ => "default"
    };

    private static string ConditionKindToken(TriggerConditionKind kind) => kind switch
    {
        TriggerConditionKind.UnitInArea => "unit_in_area",
        TriggerConditionKind.BuildingInArea => "building_in_area",
        TriggerConditionKind.ElapsedTicks => "elapsed_ticks",
        TriggerConditionKind.UnitCount => "unit_count",
        TriggerConditionKind.BuildingCount => "building_count",
        TriggerConditionKind.PlayerResources => "player_resources",
        TriggerConditionKind.WatchtowerControlled => "watchtower_controlled",
        TriggerConditionKind.DestructibleDestroyed => "destructible_destroyed",
        TriggerConditionKind.VariableCompare => "variable_compare",
        TriggerConditionKind.TriggerFired => "trigger_fired",
        _ => "unit_in_area"
    };

    private static string TaskKindToken(TriggerTaskKind kind) => kind switch
    {
        TriggerTaskKind.OrderUnitsAttackMove => "order_units_attack_move",
        TriggerTaskKind.OrderUnitsMove => "order_units_move",
        TriggerTaskKind.OrderUnitsPatrol => "order_units_patrol",
        TriggerTaskKind.OrderUnitsHold => "order_units_hold",
        TriggerTaskKind.OrderUnitsStop => "order_units_stop",
        TriggerTaskKind.SpawnUnits => "spawn_units",
        TriggerTaskKind.SpawnBuilding => "spawn_building",
        TriggerTaskKind.RemoveUnits => "remove_units",
        TriggerTaskKind.GrantResources => "grant_resources",
        TriggerTaskKind.ShowMessage => "show_message",
        TriggerTaskKind.PingMinimap => "ping_minimap",
        TriggerTaskKind.RevealArea => "reveal_area",
        TriggerTaskKind.SetVariable => "set_variable",
        TriggerTaskKind.SetTriggerEnabled => "set_trigger_enabled",
        TriggerTaskKind.EndMatch => "end_match",
        _ => "show_message"
    };

    private static List<string> ReadStringArray(JsonElement element, string name)
    {
        var rows = new List<string>();
        foreach (var rowElement in element.EnumerateArray())
        {
            if (rowElement.ValueKind != JsonValueKind.String)
            {
                throw new FormatException($"'{name}' entries must be strings.");
            }

            rows.Add(rowElement.GetString() ?? string.Empty);
        }

        return rows;
    }

    private static Vec2 ReadPosition(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array ||
            value.GetArrayLength() != 2 ||
            value[0].ValueKind != JsonValueKind.Number || value[1].ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Property '{name}' must be an [x, y] position.");
        }

        return new Vec2(value[0].GetSingle(), value[1].GetSingle());
    }

    private static Vec2? ReadOptionalPosition(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        if (value.GetArrayLength() != 2 ||
            value[0].ValueKind != JsonValueKind.Number || value[1].ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Property '{name}' must be an [x, y] position.");
        }

        return new Vec2(value[0].GetSingle(), value[1].GetSingle());
    }

    private static int ReadRequiredInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Missing integer property '{name}'.");
        }

        return result;
    }

    private static int? ReadOptionalInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Property '{name}' must be an integer.");
        }

        return result;
    }

    private static string ReadRequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Missing string property '{name}'.");
        }

        return value.GetString() ?? string.Empty;
    }

    private static string? ReadOptionalString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    private static bool ReadOptionalBool(JsonElement element, string name, bool defaultValue)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return defaultValue;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => defaultValue
        };
    }

    private static double ReadRequiredDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetDouble(out var result) || !double.IsFinite(result))
        {
            throw new FormatException($"Missing finite number property '{name}'.");
        }

        return result;
    }

    private static double? ReadOptionalDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetDouble(out var result) || !double.IsFinite(result))
        {
            return null;
        }

        return result;
    }

    private static void ValidatePoint(Vec2 point, string name)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
        {
            throw new ArgumentException("Positions must be finite.", name);
        }
    }
}
