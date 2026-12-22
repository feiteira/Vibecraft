using System.Text;
using System.Text.Json;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Editor;

/// <summary>
/// Mutable, engine-independent representation of a unified v2 Vibecraft map.
/// The in-game Godot editor and the headless MCP server both edit this exact
/// document type so saves, validation and playtests stay consistent.
/// </summary>
public sealed class MapDocument
{
    public int FormatVersion { get; set; } = MatchScenario.CurrentFormatVersion;
    public string Id { get; set; } = "untitled";
    public string Name { get; set; } = "Untitled";
    public string Biome { get; set; } = "hearthline_meadow";
    public int Width { get; set; }
    public int Height { get; set; }

    public TerrainKind[] Cells { get; set; } = Array.Empty<TerrainKind>();
    public byte[] Elevation { get; set; } = Array.Empty<byte>();
    public bool[] Ramps { get; set; } = Array.Empty<bool>();
    public bool HasElevation { get; set; }

    public List<StartLocation> Starts { get; set; } = new();
    public List<Vec2> BaseSites { get; set; } = new();
    public List<ResourceNodeDefinition> Nodes { get; set; } = new();
    public List<WatchtowerDefinition> Watchtowers { get; set; } = new();
    public List<DestructibleDefinition> Destructibles { get; set; } = new();
    public List<PreplacedUnitDefinition> PreplacedUnits { get; set; } = new();
    public List<PreplacedBuildingDefinition> PreplacedBuildings { get; set; } = new();
    public List<MapAreaDefinition> Areas { get; set; } = new();
    public List<MapTriggerDefinition> Triggers { get; set; } = new();
    public List<ScenarioPlayerSlotDefinition> PlayerSlots { get; set; } = new();
    public MapMetadata? Metadata { get; set; }
    public StoryMissionDefinition? Story { get; set; }
    public List<MapPropDefinition> Props { get; set; } = new();
    public List<QuietZoneDefinition> QuietZones { get; set; } = new();
    public List<StoryObjectiveDefinition> Objectives { get; set; } = new();
    public List<CameraShotDefinition> CameraShots { get; set; } = new();
    public List<StorySequenceDefinition> StorySequences { get; set; } = new();
    public List<StoryBarkDefinition> StoryBarks { get; set; } = new();
    public Dictionary<string, JsonElement> UnknownProperties { get; set; } = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, JsonElement> UnknownRootProperties => UnknownProperties;

    public bool HasV3Content =>
        Story is not null ||
        Props.Count > 0 ||
        QuietZones.Count > 0 ||
        Objectives.Count > 0 ||
        CameraShots.Count > 0 ||
        StorySequences.Count > 0 ||
        StoryBarks.Count > 0 ||
        PlayerSlots.Any(slot => slot.Roster is not null) ||
        PreplacedUnits.Any(unit =>
            unit.DisplayName is not null ||
            unit.StoryRole is not null ||
            unit.Invulnerable ||
            unit.RevivePolicy is not null ||
            unit.HpMultiplier != 1f ||
            unit.DamageMultiplier != 1f ||
            unit.FacingDeg != 0f ||
            (unit.BossPhases is { Count: > 0 })) ||
        Triggers.Any(trigger =>
            trigger.ConditionList.Any(MatchScenario.IsV3Condition) ||
            trigger.TaskList.Any(MatchScenario.IsV3Task));

    public int EffectiveFormatVersion =>
        FormatVersion >= 3 || HasV3Content ? Math.Max(FormatVersion, 3) : Math.Max(FormatVersion, 2);

    public static MapDocument CreateBlank(
        string id,
        string name,
        int width,
        int height,
        string biome = "hearthline_meadow")
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Map width must be positive.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Map height must be positive.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var cells = new TerrainKind[width * height];
        Array.Fill(cells, TerrainKind.Land);
        return new MapDocument
        {
            Id = id,
            Name = string.IsNullOrWhiteSpace(name) ? id : name,
            Biome = string.IsNullOrWhiteSpace(biome) ? "hearthline_meadow" : biome,
            Width = width,
            Height = height,
            Cells = cells,
            Elevation = new byte[width * height],
            Ramps = new bool[width * height],
            HasElevation = false,
            Metadata = new MapMetadata(Layout: "custom", Symmetry: "none")
        };
    }

    public static MapDocument FromScenario(MatchScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var grid = scenario.Grid;
        var width = grid.Width;
        var height = grid.Height;
        var cells = new TerrainKind[width * height];
        var elevation = new byte[width * height];
        var ramps = new bool[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                cells[index] = grid[x, y];
                elevation[index] = grid.GetElevation(x, y);
                ramps[index] = grid.IsRamp(x, y);
            }
        }

        return new MapDocument
        {
            FormatVersion = scenario.FormatVersion,
            Id = scenario.Id,
            Name = scenario.Name,
            Biome = scenario.Biome ?? "hearthline_meadow",
            Width = width,
            Height = height,
            Cells = cells,
            Elevation = elevation,
            Ramps = ramps,
            HasElevation = grid.HasElevation,
            Starts = scenario.Starts.Select(start => new StartLocation(start.Slot, start.Center)).ToList(),
            BaseSites = scenario.BaseSites.ToList(),
            Nodes = scenario.Nodes.Select(node => new ResourceNodeDefinition(node.Kind, node.Position, node.Amount)).ToList(),
            Watchtowers = scenario.Watchtowers.Select(tower =>
                new WatchtowerDefinition(tower.Id, tower.Position, tower.Vision, tower.CaptureRadius)).ToList(),
            Destructibles = scenario.Destructibles.Select(destructible =>
                new DestructibleDefinition(destructible.Id, destructible.Position, destructible.Radius, destructible.MaxHp)).ToList(),
            PreplacedUnits = scenario.PreplacedUnits.ToList(),
            PreplacedBuildings = scenario.PreplacedBuildings.Select(building =>
                new PreplacedBuildingDefinition(
                    building.Id, building.OwnerSlot, building.BuildingTypeId, building.Position,
                    building.IsComplete, building.Tag)).ToList(),
            Areas = scenario.Areas.Select(area =>
                new MapAreaDefinition(area.Id, area.Name, area.Shape, area.Min, area.Max, area.Center, area.Radius, area.Color)).ToList(),
            Triggers = scenario.Triggers.ToList(),
            PlayerSlots = scenario.PlayerSlots.ToList(),
            Metadata = scenario.Metadata,
            Story = scenario.Story,
            Props = scenario.Props.ToList(),
            QuietZones = scenario.QuietZones.ToList(),
            Objectives = scenario.Objectives.ToList(),
            CameraShots = scenario.CameraShots.ToList(),
            StorySequences = scenario.StorySequences.ToList(),
            StoryBarks = scenario.StoryBarks.ToList(),
            UnknownProperties = MapV3Schema.CopyUnknown(scenario.UnknownProperties)
        };
    }

    public static MapDocument LoadFromFile(string path, string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        return FromScenario(MatchScenario.LoadFromFile(path, dataRoot));
    }

    public static MapDocument FromJson(string json, string dataRoot, string? sourceName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        return FromScenario(MatchScenario.LoadFromJson(json, dataRoot, sourceName));
    }

    /// <summary>
    /// Builds a <see cref="MatchScenario"/> from this document. When
    /// <paramref name="relaxEmptyStartNodeChecks"/> is true (editor preview mode),
    /// safe fallbacks are supplied for blank maps and watchtowers/destructibles
    /// temporarily sitting on non-Land tiles during brush painting are skipped so
    /// 3D terrain previews never crash; call <see cref="MapValidator"/> to surface
    /// all authoring errors.
    /// </summary>
    public MatchScenario ToScenario(bool relaxEmptyStartNodeChecks = true)
    {
        var grid = BuildGrid();
        var v3NoEconomyStoryMap = EffectiveFormatVersion >= 3 &&
                                  PlayerSlots.Count > 0 &&
                                  PlayerSlots.All(slot => !slot.SpawnDefaultHeadquarters) &&
                                  PreplacedUnits.Count > 0 &&
                                  Objectives.Count > 0;
        var starts = Starts.Count > 0 || !relaxEmptyStartNodeChecks || v3NoEconomyStoryMap
            ? Starts.OrderBy(start => start.Slot).ToArray()
            : new[] { new StartLocation(0, new Vec2(Width * 0.5f, Height * 0.5f)) };
        var nodes = Nodes.Count > 0 || !relaxEmptyStartNodeChecks || v3NoEconomyStoryMap
            ? Nodes.ToArray()
            : new[]
            {
                new ResourceNodeDefinition(
                    ResourceKind.Loam,
                    new Vec2(MathF.Max(0.5f, Width * 0.5f - 1f), MathF.Max(0.5f, Height * 0.5f)),
                    900)
            };
        IEnumerable<WatchtowerDefinition> watchtowers = relaxEmptyStartNodeChecks
            ? Watchtowers.Where(tower =>
            {
                if (string.IsNullOrWhiteSpace(tower.Id) ||
                    !float.IsFinite(tower.Position.X) || !float.IsFinite(tower.Position.Y) ||
                    !double.IsFinite(tower.Vision) || tower.Vision <= 0.0 ||
                    !float.IsFinite(tower.CaptureRadius) || tower.CaptureRadius <= 0f)
                {
                    return false;
                }

                var cell = GridGeometry.CellOf(tower.Position);
                return grid.InBounds(cell) && grid[cell] == TerrainKind.Land;
            })
            : Watchtowers;
        IEnumerable<DestructibleDefinition> destructibles = relaxEmptyStartNodeChecks
            ? Destructibles.Where(destructible =>
            {
                if (string.IsNullOrWhiteSpace(destructible.Id) ||
                    !float.IsFinite(destructible.Position.X) || !float.IsFinite(destructible.Position.Y) ||
                    !float.IsFinite(destructible.Radius) || destructible.Radius <= 0f ||
                    destructible.MaxHp <= 0)
                {
                    return false;
                }

                var cell = GridGeometry.CellOf(destructible.Position);
                return grid.InBounds(cell) && grid[cell] == TerrainKind.Land;
            })
            : Destructibles;
        return new MatchScenario(
            grid,
            starts,
            nodes,
            Id,
            Name,
            watchtowers,
            destructibles,
            formatVersion: EffectiveFormatVersion,
            biome: Biome,
            baseSites: BaseSites,
            playerSlots: PlayerSlots,
            preplacedUnits: PreplacedUnits,
            preplacedBuildings: PreplacedBuildings,
            areas: Areas,
            triggers: Triggers,
            metadata: Metadata,
            story: Story,
            props: Props,
            quietZones: QuietZones,
            objectives: Objectives,
            cameraShots: CameraShots,
            storySequences: StorySequences,
            storyBarks: StoryBarks,
            unknownProperties: UnknownProperties);
    }

    public TerrainGrid BuildGrid()
    {
        if (Cells is null || Cells.Length != Width * Height ||
            Elevation is null || Elevation.Length != Width * Height ||
            Ramps is null || Ramps.Length != Width * Height)
        {
            throw new InvalidOperationException("Map document grid arrays do not match its dimensions.");
        }

        var cells = (TerrainKind[])Cells.Clone();
        if (HasElevation || Elevation.Any(level => level != 0) || Ramps.Any(ramp => ramp))
        {
            return new TerrainGrid(Width, Height, cells, (byte[])Elevation.Clone(), (bool[])Ramps.Clone());
        }

        return new TerrainGrid(Width, Height, cells);
    }

    public string ToJson(bool indented = true)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = indented }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", EffectiveFormatVersion);
            writer.WriteString("id", Id);
            writer.WriteString("name", Name);
            if (!string.IsNullOrWhiteSpace(Biome))
            {
                writer.WriteString("biome", Biome);
            }

            writer.WriteNumber("width", Width);
            writer.WriteNumber("height", Height);
            writer.WritePropertyName("terrain");
            writer.WriteStartArray();
            foreach (var row in RenderTerrainRows())
            {
                writer.WriteStringValue(row);
            }

            writer.WriteEndArray();
            if (HasElevation || Elevation.Any(level => level != 0) || Ramps.Any(ramp => ramp))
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
                WriteMetadata(writer, Metadata, UnknownProperties);
            }

            writer.WritePropertyName("starts");
            writer.WriteStartArray();
            foreach (var start in Starts.OrderBy(start => start.Slot))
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
                foreach (var slot in PlayerSlots.OrderBy(slot => slot.Slot))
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
                    MapV3Schema.WriteRoster(writer, slot.Roster);
                    MapV3Schema.WriteUnknownProperties(writer, UnknownProperties, "players/" + slot.Slot);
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
                    MapV3Schema.WritePreplacedUnitExtensions(writer, unit);
                    MapV3Schema.WriteUnknownProperties(writer, UnknownProperties, "preplacedUnits/" + unit.Id);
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

                    MapV3Schema.WriteUnknownProperties(writer, UnknownProperties, "preplacedBuildings/" + building.Id);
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
                    MapV3Schema.WriteUnknownProperties(writer, UnknownProperties, "areas/" + area.Id);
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
                    WriteTrigger(writer, trigger, UnknownProperties);
                }

                writer.WriteEndArray();
            }

            if (Story is not null)
            {
                writer.WritePropertyName("story");
                MapV3Schema.WriteStory(writer, Story, UnknownProperties);
            }

            if (Props.Count > 0)
            {
                writer.WritePropertyName("props");
                MapV3Schema.WriteProps(writer, Props, UnknownProperties);
            }

            if (QuietZones.Count > 0)
            {
                writer.WritePropertyName("quietZones");
                MapV3Schema.WriteQuietZones(writer, QuietZones, UnknownProperties);
            }

            if (Objectives.Count > 0)
            {
                writer.WritePropertyName("objectives");
                MapV3Schema.WriteObjectives(writer, Objectives, UnknownProperties);
            }

            if (CameraShots.Count > 0)
            {
                writer.WritePropertyName("cameraShots");
                MapV3Schema.WriteCameraShots(writer, CameraShots, UnknownProperties);
            }

            if (StorySequences.Count > 0)
            {
                writer.WritePropertyName("storySequences");
                MapV3Schema.WriteStorySequences(writer, StorySequences, UnknownProperties);
            }

            if (StoryBarks.Count > 0)
            {
                writer.WritePropertyName("storyBarks");
                MapV3Schema.WriteBarks(writer, StoryBarks, UnknownProperties);
            }

            MapV3Schema.WriteUnknownProperties(writer, UnknownProperties, string.Empty);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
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

    public MapDocument Clone()
    {
        var clone = new MapDocument
        {
            FormatVersion = FormatVersion,
            Id = Id,
            Name = Name,
            Biome = Biome,
            Width = Width,
            Height = Height,
            Cells = (TerrainKind[])Cells.Clone(),
            Elevation = (byte[])Elevation.Clone(),
            Ramps = (bool[])Ramps.Clone(),
            HasElevation = HasElevation,
            Starts = Starts.Select(start => new StartLocation(start.Slot, start.Center)).ToList(),
            BaseSites = BaseSites.ToList(),
            Nodes = Nodes.Select(node => new ResourceNodeDefinition(node.Kind, node.Position, node.Amount)).ToList(),
            Watchtowers = Watchtowers.Select(tower =>
                new WatchtowerDefinition(tower.Id, tower.Position, tower.Vision, tower.CaptureRadius)).ToList(),
            Destructibles = Destructibles.Select(destructible =>
                new DestructibleDefinition(destructible.Id, destructible.Position, destructible.Radius, destructible.MaxHp)).ToList(),
            PreplacedUnits = PreplacedUnits.Select(ClonePreplacedUnit).ToList(),
            PreplacedBuildings = PreplacedBuildings.Select(building =>
                new PreplacedBuildingDefinition(
                    building.Id, building.OwnerSlot, building.BuildingTypeId, building.Position,
                    building.IsComplete, building.Tag)).ToList(),
            Areas = Areas.Select(area =>
                new MapAreaDefinition(area.Id, area.Name, area.Shape, area.Min, area.Max, area.Center, area.Radius, area.Color)).ToList(),
            Triggers = Triggers.Select(CloneTrigger).ToList(),
            PlayerSlots = PlayerSlots.Select(ClonePlayerSlot).ToList(),
            Metadata = Metadata,
            Story = CloneStory(Story),
            Props = Props.Select(prop => prop with { }).ToList(),
            QuietZones = QuietZones.Select(zone => zone with { }).ToList(),
            Objectives = Objectives.Select(CloneObjective).ToList(),
            CameraShots = CameraShots.Select(CloneCameraShot).ToList(),
            StorySequences = StorySequences.Select(CloneSequence).ToList(),
            StoryBarks = StoryBarks.Select(bark => bark with { }).ToList(),
            UnknownProperties = MapV3Schema.CopyUnknown(UnknownProperties)
        };
        return clone;
    }

    private static PreplacedUnitDefinition ClonePreplacedUnit(PreplacedUnitDefinition unit) =>
        unit with
        {
            BossPhases = unit.BossPhases is null
                ? null
                : unit.BossPhases.Select(phase => new BossPhaseDefinition(phase.Name, phase.HealthPercentThreshold)).ToArray()
        };

    private static ScenarioPlayerSlotDefinition ClonePlayerSlot(ScenarioPlayerSlotDefinition slot) =>
        slot with
        {
            Roster = slot.Roster is null
                ? null
                : new ScenarioRosterRestriction(
                    slot.Roster.Units?.ToArray(),
                    slot.Roster.Buildings?.ToArray(),
                    slot.Roster.Upgrades?.ToArray(),
                    slot.Roster.Addons?.ToArray())
        };

    private static StoryMissionDefinition? CloneStory(StoryMissionDefinition? story)
    {
        if (story is null)
        {
            return null;
        }

        return story with
        {
            AlliedAi = story.AlliedAi?.ToArray(),
            RequiresMissions = story.RequiresMissions?.ToArray(),
            DifficultyScaling = story.DifficultyScaling is null
                ? null
                : new CampaignDifficultyScaling(
                    story.DifficultyScaling.Story is null ? null : story.DifficultyScaling.Story with { },
                    story.DifficultyScaling.Standard is null ? null : story.DifficultyScaling.Standard with { },
                    story.DifficultyScaling.Veteran is null ? null : story.DifficultyScaling.Veteran with { },
                    story.DifficultyScaling.Master is null ? null : story.DifficultyScaling.Master with { }),
            StartingResources = story.StartingResources is null ? null : story.StartingResources with { },
            StartingForces = story.StartingForces is null
                ? null
                : new StoryStartingForces(
                    story.StartingForces.Player?.ToArray(),
                    story.StartingForces.Enemy?.ToArray(),
                    story.StartingForces.Ally?.ToArray(),
                    story.StartingForces.Enemy2?.ToArray()),
            Outcomes = story.Outcomes?.Select(outcome => outcome with
            {
                RequiresObjectiveIds = outcome.RequiresObjectiveIds?.ToArray() ?? Array.Empty<string>(),
                GrantLedgerFlags = outcome.GrantLedgerFlags is null
                    ? null
                    : new Dictionary<string, int>(outcome.GrantLedgerFlags, StringComparer.Ordinal)
            }).ToArray(),
            Cast = story.Cast?.Select(member => member with { }).ToArray(),
            Mastery = story.Mastery is null ? null : story.Mastery with { }
        };
    }

    private static StoryObjectiveDefinition CloneObjective(StoryObjectiveDefinition objective) =>
        objective with { Requires = objective.Requires?.ToArray() };

    private static CameraShotDefinition CloneCameraShot(CameraShotDefinition shot) =>
        shot with
        {
            Keyframes = shot.Keyframes?.Select(frame => frame with { }).ToArray()
        };

    private static StorySequenceDefinition CloneSequence(StorySequenceDefinition sequence) =>
        sequence with
        {
            Steps = sequence.Steps?.Select(step => step with
            {
                Path = step.Path?.ToArray(),
                OptionsIds = step.OptionsIds?.ToArray(),
                RosterIds = step.RosterIds?.ToArray(),
                Options = step.Options?.Select(option => option with
                {
                    SetVariable = option.SetVariable is null ? null : option.SetVariable with { },
                    SetCampaignFlag = option.SetCampaignFlag is null ? null : option.SetCampaignFlag with { }
                }).ToArray()
            }).ToArray()
        };

    private static MapTriggerDefinition CloneTrigger(MapTriggerDefinition trigger) =>
        trigger with
        {
            Conditions = trigger.Conditions?.Select(condition => condition with { }).ToArray(),
            Tasks = trigger.Tasks?.Select(task => task with
            {
                Options = task.Options?.Select(option => option with
                {
                    SetVariable = option.SetVariable is null ? null : option.SetVariable with { },
                    SetCampaignFlag = option.SetCampaignFlag is null ? null : option.SetCampaignFlag with { }
                }).ToArray(),
                Ids = task.Ids?.ToArray()
            }).ToArray()
        };

    public string RenderAsciiTerrain()
    {
        var builder = new StringBuilder(Width);
        var rows = new string[Height];
        for (var y = 0; y < Height; y++)
        {
            builder.Clear();
            for (var x = 0; x < Width; x++)
            {
                builder.Append(Cells[y * Width + x] switch
                {
                    TerrainKind.Land => '.',
                    TerrainKind.Bridge => 'b',
                    TerrainKind.ShallowWater => 's',
                    TerrainKind.DeepWater => 'd',
                    TerrainKind.Cliff => '#',
                    _ => '.'
                });
            }

            rows[y] = builder.ToString();
        }

        return string.Join('\n', rows);
    }

    public string RenderAsciiElevation()
    {
        var builder = new StringBuilder(Width);
        var rows = new string[Height];
        for (var y = 0; y < Height; y++)
        {
            builder.Clear();
            for (var x = 0; x < Width; x++)
            {
                var index = y * Width + x;
                if (Ramps[index])
                {
                    builder.Append('r');
                    continue;
                }

                builder.Append(Elevation[index] switch
                {
                    1 => '^',
                    2 => '2',
                    3 => '3',
                    _ => '.'
                });
            }

            rows[y] = builder.ToString();
        }

        return string.Join('\n', rows);
    }

    public string RenderAsciiRegion(int x, int y, int width, int height)
    {
        var startX = Math.Clamp(x, 0, Math.Max(0, Width));
        var startY = Math.Clamp(y, 0, Math.Max(0, Height));
        var endX = Math.Clamp(x + Math.Max(0, width), 0, Width);
        var endY = Math.Clamp(y + Math.Max(0, height), 0, Height);
        if (endX <= startX || endY <= startY)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (var row = startY; row < endY; row++)
        {
            if (row > startY)
            {
                builder.Append('\n');
            }

            for (var column = startX; column < endX; column++)
            {
                builder.Append(Cells[row * Width + column] switch
                {
                    TerrainKind.Land => '.',
                    TerrainKind.Bridge => 'b',
                    TerrainKind.ShallowWater => 's',
                    TerrainKind.DeepWater => 'd',
                    TerrainKind.Cliff => '#',
                    _ => '.'
                });
            }
        }

        return builder.ToString();
    }

    private IEnumerable<string> RenderTerrainRows()
    {
        var builder = new StringBuilder(Width);
        for (var y = 0; y < Height; y++)
        {
            builder.Clear();
            for (var x = 0; x < Width; x++)
            {
                builder.Append(Cells[y * Width + x] switch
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
        var builder = new StringBuilder(Width);
        for (var y = 0; y < Height; y++)
        {
            builder.Clear();
            for (var x = 0; x < Width; x++)
            {
                var index = y * Width + x;
                if (Ramps[index])
                {
                    builder.Append('r');
                    continue;
                }

                builder.Append(Elevation[index] switch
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

    private static void WriteTrigger(
        Utf8JsonWriter writer,
        MapTriggerDefinition trigger,
        IReadOnlyDictionary<string, JsonElement>? unknown = null)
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
        var conditionIndex = 0;
        foreach (var condition in trigger.ConditionList)
        {
            WriteCondition(writer, condition, unknown, trigger.Id, conditionIndex);
            conditionIndex++;
        }

        writer.WriteEndArray();
        writer.WritePropertyName("tasks");
        writer.WriteStartArray();
        var taskIndex = 0;
        foreach (var task in trigger.TaskList)
        {
            WriteTask(writer, task, unknown, trigger.Id, taskIndex);
            taskIndex++;
        }

        writer.WriteEndArray();
        MapV3Schema.WriteUnknownProperties(writer, unknown, "triggers/" + trigger.Id);
        writer.WriteEndObject();
    }

    private static void WriteCondition(
        Utf8JsonWriter writer,
        TriggerConditionDefinition condition,
        IReadOnlyDictionary<string, JsonElement>? unknown = null,
        string triggerId = "",
        int conditionIndex = 0)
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

        MapV3Schema.WriteConditionExtension(writer, condition);
        if (!string.IsNullOrEmpty(triggerId))
        {
            MapV3Schema.WriteUnknownProperties(
                writer,
                unknown,
                $"triggers/{triggerId}/condition[{conditionIndex}]");
        }

        writer.WriteEndObject();
    }

    private static void WriteTask(
        Utf8JsonWriter writer,
        TriggerTaskDefinition task,
        IReadOnlyDictionary<string, JsonElement>? unknown = null,
        string triggerId = "",
        int taskIndex = 0)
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

        MapV3Schema.WriteTaskExtensions(writer, task);
        if (!string.IsNullOrEmpty(triggerId))
        {
            MapV3Schema.WriteUnknownProperties(writer, unknown, $"triggers/{triggerId}/task[{taskIndex}]");
        }

        writer.WriteEndObject();
    }

    private static void WriteMetadata(
        Utf8JsonWriter writer,
        MapMetadata metadata,
        IReadOnlyDictionary<string, JsonElement>? unknown = null)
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

        MapV3Schema.WriteUnknownProperties(writer, unknown, "metadata");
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

    private static string ControllerToken(ScenarioSlotController controller) => controller switch
    {
        ScenarioSlotController.Human => "human",
        ScenarioSlotController.Ai => "ai",
        ScenarioSlotController.Scripted => "scripted",
        _ => "default"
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

    private static string ConditionKindToken(TriggerConditionKind kind) =>
        MapV3Schema.ConditionKindToken(kind);

    private static string TaskKindToken(TriggerTaskKind kind) =>
        MapV3Schema.TaskKindToken(kind);
}
