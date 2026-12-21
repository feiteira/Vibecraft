using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Data;

public enum DataValidationSeverity
{
    Warning,
    Error
}

public sealed record DataValidationIssue(
    DataValidationSeverity Severity,
    string Code,
    string Path,
    string Message);

public sealed record DataValidationReport(
    bool Ok,
    IReadOnlyList<DataValidationIssue> Issues,
    string? SnapshotJson,
    string SnapshotHash)
{
    public int ErrorCount => Issues.Count(issue => issue.Severity == DataValidationSeverity.Error);
    public int WarningCount => Issues.Count(issue => issue.Severity == DataValidationSeverity.Warning);
}

public sealed record DataSnapshotCounts(
    int Races,
    int Units,
    int Buildings,
    int Upgrades,
    int Abilities,
    int StatusEffects,
    int Morphs,
    int Addons,
    int Scenarios,
    int CampaignMissions,
    int HotkeyActions,
    int HotkeyProfiles,
    int Maps,
    int AssetModels,
    int AssetAudio,
    int AssetPortraits,
    int AssetIcons,
    int AssetTextures);

public sealed record RaceSnapshot(
    string Id,
    string Name,
    string WorkerUnitId,
    IReadOnlyList<string> UnitIds,
    IReadOnlyList<string> BuildingIds);

public sealed record ScenarioNodeCounts(int Loam, int Lumen);

public sealed record ScenarioSnapshot(
    string Id,
    string Name,
    int Width,
    int Height,
    int Starts,
    int Nodes,
    ScenarioNodeCounts NodeKinds,
    IReadOnlyDictionary<string, int> TerrainCounts,
    string GridSha256,
    bool HasElevation,
    string? ElevationSha256,
    int Watchtowers,
    int Destructibles);

public sealed record CampaignObjectiveSnapshot(
    string Id,
    string Kind,
    bool Primary,
    int TargetTicks,
    int TargetCount,
    string? UnitTypeId,
    Vec2? RegionCenter,
    float RegionRadius,
    bool FailOnLoss,
    string? RequiresObjectiveId);

public sealed record CampaignTriggerSnapshot(
    string Id,
    string Kind,
    int AtTick,
    string? Owner,
    string? UnitTypeId,
    int Count,
    string? Spawn,
    string? ActionKind,
    Vec2? RegionCenter,
    float RegionRadius);

public sealed record CampaignOutcomeSnapshot(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<string> RequiresObjectives,
    string? NextMissionId);

public sealed record CampaignMissionSnapshot(
    string Id,
    string RaceId,
    string GroupId,
    string Name,
    string ScenarioId,
    string EnemyRace,
    int EnemyAiCount,
    string AiDifficulty,
    bool FailOnHeadquartersLoss,
    IReadOnlyList<string> RequiresMissions,
    IReadOnlyList<CampaignOutcomeSnapshot> Outcomes,
    IReadOnlyList<CampaignObjectiveSnapshot> Objectives,
    IReadOnlyList<CampaignTriggerSnapshot> Triggers,
    int DialogueLines);

public sealed record HotkeyProfileSnapshot(
    string Id,
    string Name,
    int Bindings,
    int Issues,
    string ContentSha256);

public sealed record DataSnapshot(
    string Format,
    int Version,
    int TickRate,
    DataSnapshotCounts Counts,
    IReadOnlyList<RaceSnapshot> Races,
    IReadOnlyList<ScenarioSnapshot> Scenarios,
    IReadOnlyList<CampaignMissionSnapshot> Campaign,
    IReadOnlyList<HotkeyProfileSnapshot> HotkeyProfiles,
    IReadOnlyList<string> MovementClasses,
    IReadOnlyList<string> EconomyResources,
    string CatalogSha256,
    string CampaignFileSha256,
    string HotkeyActionsSha256,
    string AssetManifestSha256);

/// <summary>
/// Deterministic validator and golden-snapshot generator for all /data content.
/// All loaders are wrapped so malformed data/map fuzz inputs become structured
/// issues instead of uncaught exceptions.
/// </summary>
public static class DataValidator
{
    public const string SnapshotFormat = "vibecraft-data-snapshot";
    public const int SnapshotVersion = 1;
    public const int MaxModelTriangles = 10000;

    // Shared base-layout rules. Keep in sync with tools/base_layout.py.
    private const float BasePadRadius = 2.7f;
    private const float MainBasePadRadius = 5.4f;
    private const float HqFootprintRadius = 1.35f;
    private const float MinMainToExpansionFreeAreaRatio = 5.0f;
    private const float MaxMainToExpansionFreeAreaRatio = 5.0f;
    private const float LoamFootprintRadius = 0.55f;
    private const float LumenFootprintRadius = 0.60f;
    private const float MinBaseNodeDistance = 3.5f;
    private const float MaxBaseNodeDistance = 5.4f;
    private const float MainMaxBaseNodeDistance = 6.5f;
    private const float MinMainBuildingNodeDistance = 3.5f;
    private const float MaxMainBuildingNodeDistance = 5.4f;
    private const float MinNodeSpacing = 1.1f;
    private const float MaxLoamArcSpanDegrees = 110.0f;
    private const float LumenEndMinGapDegrees = 5.0f;
    private const float LumenEndMaxGapDegrees = 50.0f;
    private const float BaseClusterJoinDistance = 3.0f;

    private const uint GlbMagic = 0x46546C67; // "glTF"
    private const uint GlbJsonChunkType = 0x4E4F534A; // "JSON"
    private const uint GlbBinChunkType = 0x004E4942; // "BIN\0"

    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static DataValidationReport ValidateDataRoot(string dataRoot, string? goldenPath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        var issues = new List<DataValidationIssue>();
        if (!Directory.Exists(dataRoot))
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                "missing-data-root",
                dataRoot,
                "Data root directory does not exist."));
            return new DataValidationReport(false, issues, null, string.Empty);
        }

        MovementTable? table = null;
        TryRun(issues, "movement-table", "terrain/movement_classes.json", () =>
        {
            table = MovementTable.LoadFromFile(Path.Combine(dataRoot, "terrain", "movement_classes.json"));
        });

        MovementSettings? settings = null;
        TryRun(issues, "movement-settings", "movement/crowd_settings.json", () =>
        {
            settings = MovementSettings.LoadFromFile(Path.Combine(dataRoot, "movement", "crowd_settings.json"));
            settings.Validate();
        });

        MatchCatalog? catalog = null;
        TryRun(issues, "match-catalog", "match/poc_match.json", () =>
        {
            catalog = MatchCatalog.LoadFromDataRoot(dataRoot);
        });

        var scenarios = new List<MatchScenario>();
        var scenarioDirectory = Path.Combine(dataRoot, "match", "scenarios");
        if (!Directory.Exists(scenarioDirectory))
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                "scenario-directory",
                "match/scenarios",
                "Scenario directory is missing."));
        }
        else
        {
            var scenarioFiles = Directory.GetFiles(scenarioDirectory, "*.json")
                .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
            if (scenarioFiles.Length == 0)
            {
                issues.Add(new DataValidationIssue(
                    DataValidationSeverity.Error,
                    "scenario-directory",
                    "match/scenarios",
                    "No scenario JSON files were found."));
            }

            var scenarioIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var scenarioFile in scenarioFiles)
            {
                var relativePath = RelativePath(dataRoot, scenarioFile);
                var fileName = Path.GetFileNameWithoutExtension(scenarioFile);
                MatchScenario? scenario = null;
                TryRun(issues, $"scenario:{fileName}", relativePath, () =>
                {
                    scenario = MatchScenario.LoadFromFile(scenarioFile, dataRoot);
                    if (table is not null)
                    {
                        scenario.ValidateTerrestrialConnectivity(table);
                        ValidateCompetitiveScenarioMetadata(scenarioFile, scenario, table);
                        ValidateScenarioBaseLayout(scenarioFile, scenario);
                    }

                    ValidateScenarioV2(scenarioFile, scenario, catalog);
                });
                if (scenario is null)
                {
                    continue;
                }

                if (!scenarioIds.Add(scenario.Id))
                {
                    issues.Add(new DataValidationIssue(
                        DataValidationSeverity.Error,
                        $"scenario:{fileName}",
                        relativePath,
                        $"Duplicate scenario id '{scenario.Id}'."));
                    continue;
                }

                scenarios.Add(scenario);
            }
        }

        // Verify each scenario can host starting bases for all its slots.
        if (catalog is not null && table is not null)
        {
            var movement = settings ?? new MovementSettings();
            foreach (var scenario in scenarios)
            {
                TryRun(issues, $"scenario-placement:{scenario.Id}", $"match/scenarios/{scenario.Id}.json", () =>
                {
                    var setups = scenario.Starts
                        .OrderBy(start => start.Slot)
                        .Select(start => new PlayerSetup(start.Slot, "earthans", start.Slot))
                        .ToArray();
                    _ = new MatchSimulation(catalog, scenario, setups, table, movement);
                });
            }
        }

        CampaignCatalog? campaign = null;
        if (catalog is not null && table is not null)
        {
            TryRun(issues, "campaign-catalog", "campaign/poc_campaign.json", () =>
            {
                var library = new MatchLibrary(catalog, scenarios.ToArray());
                campaign = CampaignCatalog.LoadFromDataRoot(dataRoot, catalog, library);
            });
        }

        if (campaign is not null && catalog is not null && table is not null)
        {
            var movement = settings ?? new MovementSettings();
            var scenarioById = scenarios.ToDictionary(scenario => scenario.Id, StringComparer.Ordinal);
            foreach (var mission in campaign.Missions)
            {
                var missionId = mission.Id;
                TryRun(issues, $"campaign-mission:{missionId}", $"campaign/poc_campaign.json#{missionId}", () =>
                {
                    if (!scenarioById.TryGetValue(mission.ScenarioId, out var scenario))
                    {
                        throw new FormatException($"Mission '{missionId}' references unloaded scenario '{mission.ScenarioId}'.");
                    }

                    var setups = mission.CreatePlayerSetups(scenario);
                    var match = new MatchSimulation(catalog, scenario, setups, table, movement);
                    _ = new CampaignMissionState(mission, match);
                });
            }
        }

        HotkeyActionCatalog? hotkeyCatalog = null;
        TryRun(issues, "hotkey-actions", "input/hotkey_actions.json", () =>
        {
            hotkeyCatalog = HotkeyActionCatalog.LoadFromFile(Path.Combine(dataRoot, "input", "hotkey_actions.json"));
        });

        var profileDirectory = Path.Combine(dataRoot, "input", "hotkey_profiles");
        if (!Directory.Exists(profileDirectory))
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                "hotkey-profiles",
                "input/hotkey_profiles",
                "Hotkey profile directory is missing."));
        }
        else
        {
            var profileFiles = Directory.GetFiles(profileDirectory, "*.json")
                .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ToArray();
            if (profileFiles.Length == 0)
            {
                issues.Add(new DataValidationIssue(
                    DataValidationSeverity.Error,
                    "hotkey-profiles",
                    "input/hotkey_profiles",
                    "No hotkey profiles were found."));
            }

            foreach (var profileFile in profileFiles)
            {
                var relativePath = RelativePath(dataRoot, profileFile);
                var fileName = Path.GetFileNameWithoutExtension(profileFile);
                HotkeyProfile? profile = null;
                TryRun(issues, $"hotkey-profile:{fileName}", relativePath, () =>
                {
                    profile = HotkeyProfile.LoadFromFile(profileFile);
                });
                if (profile is null || hotkeyCatalog is null)
                {
                    continue;
                }

                foreach (var validationIssue in HotkeyProfileValidator.Validate(profile, hotkeyCatalog))
                {
                    issues.Add(new DataValidationIssue(
                        validationIssue.Severity == HotkeyIssueSeverity.Error
                            ? DataValidationSeverity.Error
                            : DataValidationSeverity.Warning,
                        $"hotkey-profile:{fileName}",
                        relativePath,
                        $"{validationIssue.Code}: {validationIssue.Message}"));
                }
            }
        }

        TryRun(issues, "economy-resources", "economy/resources.json", () =>
        {
            ValidateEconomyResources(Path.Combine(dataRoot, "economy", "resources.json"));
        });

        ValidateAssets(dataRoot, catalog, issues);

        string? snapshotJson = null;
        var snapshotHash = string.Empty;
        try
        {
            var snapshot = BuildSnapshot(dataRoot);
            snapshotJson = SerializeSnapshot(snapshot);
            snapshotHash = Sha256Hex(snapshotJson);
        }
        catch (Exception exception)
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                "snapshot-build",
                "data",
                $"{exception.GetType().Name}: {exception.Message}"));
        }

        if (!string.IsNullOrWhiteSpace(goldenPath) && snapshotJson is not null)
        {
            if (!File.Exists(goldenPath))
            {
                issues.Add(new DataValidationIssue(
                    DataValidationSeverity.Error,
                    "golden-missing",
                    goldenPath,
                    "Golden snapshot file does not exist."));
            }
            else
            {
                var expected = NormalizeNewlines(File.ReadAllText(goldenPath));
                var actual = NormalizeNewlines(snapshotJson);
                if (!string.Equals(expected, actual, StringComparison.Ordinal))
                {
                    issues.Add(new DataValidationIssue(
                        DataValidationSeverity.Error,
                        "golden-mismatch",
                        goldenPath,
                        $"Golden snapshot mismatch (expected sha256 {Sha256Hex(expected)}, got {snapshotHash})."));
                }
            }
        }

        var ok = issues.All(issue => issue.Severity != DataValidationSeverity.Error);
        return new DataValidationReport(ok, issues, snapshotJson, snapshotHash);
    }

    private static void ValidateCompetitiveScenarioMetadata(
        string scenarioFile,
        MatchScenario scenario,
        MovementTable table)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(scenarioFile), new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        if (!root.TryGetProperty("metadata", out var metadata) ||
            metadata.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return;
        }

        if (metadata.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Scenario metadata must be an object.");
        }

        var layout = ReadCompetitiveString(metadata, "layout");
        if (layout == "pve_4p")
        {
            ValidatePve4PlayerScenarioMetadata(scenario, metadata, table);
            return;
        }

        if (layout != "competitive")
        {
            throw new FormatException($"Unsupported scenario metadata layout '{layout}'.");
        }

        var symmetry = ReadCompetitiveString(metadata, "symmetry");
        if (symmetry != "rotational_180")
        {
            throw new FormatException($"Unsupported competitive symmetry '{symmetry}'.");
        }

        var basesPerPlayer = ReadCompetitiveInt(metadata, "basesPerPlayer");
        var loamPerPlayer = ReadCompetitiveInt(metadata, "loamPerPlayer");
        var lumenPerPlayer = ReadCompetitiveInt(metadata, "lumenPerPlayer");
        var pathingTiles = ReadCompetitiveInt(metadata, "pathingTiles");
        var waterRoutes = ReadCompetitiveInt(metadata, "waterRoutes");
        if (basesPerPlayer < 2 || loamPerPlayer <= 0 || lumenPerPlayer <= 0 ||
            pathingTiles <= 0 || waterRoutes <= 0)
        {
            throw new FormatException("Competitive scenario metadata has invalid budgets or counts.");
        }

        var grid = scenario.Grid;
        var width = grid.Width;
        var height = grid.Height;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (grid[x, y] != grid[width - 1 - x, height - 1 - y])
                {
                    throw new FormatException(
                        $"Competitive map terrain is not 180-degree rotationally symmetric at ({x},{y}).");
                }

                if (grid.HasElevation &&
                    (grid.GetElevation(x, y) != grid.GetElevation(width - 1 - x, height - 1 - y) ||
                     grid.IsRamp(x, y) != grid.IsRamp(width - 1 - x, height - 1 - y)))
                {
                    throw new FormatException(
                        $"Competitive map elevation layer is not 180-degree rotationally symmetric at ({x},{y}).");
                }

                if (grid.IsRamp(x, y))
                {
                    if (grid[x, y] != TerrainKind.Land)
                    {
                        throw new FormatException($"Ramp at ({x},{y}) must sit on land.");
                    }

                    var elevation = grid.GetElevation(x, y);
                    var connectsLevels = false;
                    foreach (var next in new[]
                             {
                                 new GridPos(x + 1, y),
                                 new GridPos(x - 1, y),
                                 new GridPos(x, y + 1),
                                 new GridPos(x, y - 1)
                             })
                    {
                        if (grid.InBounds(next) && Math.Abs(grid.GetElevation(next) - elevation) == 1)
                        {
                            connectsLevels = true;
                            break;
                        }
                    }

                    if (!connectsLevels)
                    {
                        throw new FormatException(
                            $"Ramp at ({x},{y}) must be adjacent to an elevation level exactly one tier apart.");
                    }
                }
            }
        }

        if (scenario.Starts.Count != 2)
        {
            throw new FormatException("Competitive 1v1 metadata requires exactly two starts.");
        }

        var starts = scenario.Starts.OrderBy(start => start.Slot).ToArray();
        var start0 = starts[0].Center;
        var start1 = starts[1].Center;
        if (MathF.Abs(start0.X + start1.X - width) > 0.01f ||
            MathF.Abs(start0.Y + start1.Y - height) > 0.01f)
        {
            throw new FormatException("Competitive map starts are not 180-degree rotationally symmetric.");
        }

        foreach (var node in scenario.Nodes)
        {
            var mirroredX = width - node.Position.X;
            var mirroredY = height - node.Position.Y;
            var hasMirror = scenario.Nodes.Any(other =>
                other.Kind == node.Kind &&
                other.Amount == node.Amount &&
                MathF.Abs(other.Position.X - mirroredX) <= 0.01f &&
                MathF.Abs(other.Position.Y - mirroredY) <= 0.01f);
            if (!hasMirror)
            {
                throw new FormatException(
                    $"Resource node '{node.Kind}' at {node.Position} has no symmetric counterpart.");
            }
        }

        foreach (var tower in scenario.Watchtowers)
        {
            var mirroredX = width - tower.Position.X;
            var mirroredY = height - tower.Position.Y;
            var hasMirror = scenario.Watchtowers.Any(other =>
                other.Id != tower.Id &&
                MathF.Abs(other.Position.X - mirroredX) <= 0.01f &&
                MathF.Abs(other.Position.Y - mirroredY) <= 0.01f &&
                MathF.Abs((float)other.Vision - (float)tower.Vision) <= 0.01f &&
                MathF.Abs(other.CaptureRadius - tower.CaptureRadius) <= 0.01f);
            if (!hasMirror)
            {
                throw new FormatException(
                    $"Watchtower '{tower.Id}' at {tower.Position} has no symmetric counterpart.");
            }

            foreach (var start in scenario.Starts)
            {
                if (Vec2.Distance(tower.Position, start.Center) < tower.CaptureRadius + 0.5f)
                {
                    throw new FormatException(
                        $"Watchtower '{tower.Id}' overlaps start slot {start.Slot} capture area.");
                }
            }

            foreach (var node in scenario.Nodes)
            {
                if (Vec2.Distance(tower.Position, node.Position) < 0.75f)
                {
                    throw new FormatException(
                        $"Watchtower '{tower.Id}' overlaps a resource node at {node.Position}.");
                }
            }
        }

        foreach (var destructible in scenario.Destructibles)
        {
            var mirroredX = width - destructible.Position.X;
            var mirroredY = height - destructible.Position.Y;
            var hasMirror = scenario.Destructibles.Any(other =>
                other.Id != destructible.Id &&
                MathF.Abs(other.Position.X - mirroredX) <= 0.01f &&
                MathF.Abs(other.Position.Y - mirroredY) <= 0.01f &&
                MathF.Abs(other.Radius - destructible.Radius) <= 0.01f &&
                other.MaxHp == destructible.MaxHp);
            if (!hasMirror)
            {
                throw new FormatException(
                    $"Destructible '{destructible.Id}' at {destructible.Position} has no symmetric counterpart.");
            }

            var cell = GridGeometry.CellOf(destructible.Position);
            if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land || grid.IsRamp(cell))
            {
                throw new FormatException(
                    $"Destructible '{destructible.Id}' must sit on low/high land, not water or a ramp.");
            }

            foreach (var start in scenario.Starts)
            {
                if (Vec2.Distance(destructible.Position, start.Center) < destructible.Radius + 1.5f)
                {
                    throw new FormatException(
                        $"Destructible '{destructible.Id}' overlaps start slot {start.Slot}.");
                }
            }

            foreach (var node in scenario.Nodes)
            {
                if (Vec2.Distance(destructible.Position, node.Position) < destructible.Radius + 0.6f)
                {
                    throw new FormatException(
                        $"Destructible '{destructible.Id}' overlaps a resource node at {node.Position}.");
                }
            }
        }

        var loam = new int[2];
        var lumen = new int[2];
        foreach (var node in scenario.Nodes)
        {
            var owner = Vec2.DistanceSquared(node.Position, start0) <= Vec2.DistanceSquared(node.Position, start1)
                ? 0
                : 1;
            if (node.Kind == ResourceKind.Loam)
            {
                loam[owner] += node.Amount;
            }
            else
            {
                lumen[owner] += node.Amount;
            }
        }

        if (loam[0] != loam[1] || lumen[0] != lumen[1])
        {
            throw new FormatException("Competitive map start resource budgets are not equal.");
        }

        if (loam[0] != loamPerPlayer || lumen[0] != lumenPerPlayer)
        {
            throw new FormatException(
                $"Competitive resource budgets do not match metadata (loam={loam[0]}/{loamPerPlayer}, lumen={lumen[0]}/{lumenPerPlayer}).");
        }

        // Cluster nearby resource nodes (single-linkage within 3 tiles) into expansion bases.
        const float clusterJoinDistance = 3.0f;
        var nodes = scenario.Nodes;
        var visited = new bool[nodes.Count];
        var clustersByPlayer = new int[2];
        var nearestClusterDistance = new[] { float.MaxValue, float.MaxValue };
        for (var i = 0; i < nodes.Count; i++)
        {
            if (visited[i])
            {
                continue;
            }

            var cluster = new List<ResourceNodeDefinition>();
            var queue = new Queue<int>();
            visited[i] = true;
            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                cluster.Add(nodes[current]);
                for (var next = 0; next < nodes.Count; next++)
                {
                    if (!visited[next] &&
                        Vec2.DistanceSquared(nodes[current].Position, nodes[next].Position) <=
                        clusterJoinDistance * clusterJoinDistance)
                    {
                        visited[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            var loamCount = cluster.Count(node => node.Kind == ResourceKind.Loam);
            var lumenCount = cluster.Count(node => node.Kind == ResourceKind.Lumen);
            if (loamCount < 3 || lumenCount < 1)
            {
                throw new FormatException(
                    $"Expansion cluster at {cluster[0].Position} must contain at least 3 Loam and 1 Lumen node.");
            }

            var centroidX = cluster.Average(node => node.Position.X);
            var centroidY = cluster.Average(node => node.Position.Y);
            var centroid = new Vec2(centroidX, centroidY);
            var owner = Vec2.DistanceSquared(centroid, start0) <= Vec2.DistanceSquared(centroid, start1) ? 0 : 1;
            clustersByPlayer[owner]++;
            var startPosition = owner == 0 ? start0 : start1;
            nearestClusterDistance[owner] = MathF.Min(
                nearestClusterDistance[owner],
                Vec2.Distance(centroid, startPosition));
        }

        if (clustersByPlayer[0] != basesPerPlayer || clustersByPlayer[1] != basesPerPlayer)
        {
            throw new FormatException(
                $"Competitive expansion count mismatch (expected {basesPerPlayer} per player, got {clustersByPlayer[0]}/{clustersByPlayer[1]}).");
        }

        if (nearestClusterDistance[0] > 6.0f || nearestClusterDistance[1] > 6.0f)
        {
            throw new FormatException("Each player's main base cluster must be within 6 tiles of their start.");
        }

        var startCell0 = GridGeometry.CellOf(start0);
        var startCell1 = GridGeometry.CellOf(start1);
        var distances = new int[width * height];
        Array.Fill(distances, -1);
        var pathQueue = new Queue<GridPos>();
        distances[grid.Index(startCell0)] = 0;
        pathQueue.Enqueue(startCell0);
        while (pathQueue.Count > 0)
        {
            var current = pathQueue.Dequeue();
            if (current == startCell1)
            {
                break;
            }

            foreach (var next in new[]
                     {
                         new GridPos(current.X + 1, current.Y),
                         new GridPos(current.X - 1, current.Y),
                         new GridPos(current.X, current.Y + 1),
                         new GridPos(current.X, current.Y - 1)
                     })
            {
                if (!grid.InBounds(next) ||
                    !grid.IsPassable(next, MovementClass.Terrestrial, table) ||
                    !grid.CanTraverse(current, next, MovementClass.Terrestrial) ||
                    distances[grid.Index(next)] >= 0)
                {
                    continue;
                }

                distances[grid.Index(next)] = distances[grid.Index(current)] + 1;
                pathQueue.Enqueue(next);
            }
        }

        var shortestPath = distances[grid.Index(startCell1)];
        if (shortestPath <= 0 || shortestPath != pathingTiles)
        {
            throw new FormatException(
                $"Competitive pathing cost mismatch (computed {shortestPath}, metadata {pathingTiles}).");
        }

        var waterVisited = new bool[width * height];
        var discoveredWaterRoutes = 0;
        static bool IsWaterRouteCell(TerrainKind kind) =>
            kind is TerrainKind.ShallowWater or TerrainKind.DeepWater or TerrainKind.Bridge;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var cell = new GridPos(x, y);
                if (!IsWaterRouteCell(grid[cell]) || waterVisited[grid.Index(cell)])
                {
                    continue;
                }

                discoveredWaterRoutes++;
                var waterQueue = new Queue<GridPos>();
                waterQueue.Enqueue(cell);
                waterVisited[grid.Index(cell)] = true;
                while (waterQueue.Count > 0)
                {
                    var current = waterQueue.Dequeue();
                    foreach (var next in new[]
                             {
                                 new GridPos(current.X + 1, current.Y),
                                 new GridPos(current.X - 1, current.Y),
                                 new GridPos(current.X, current.Y + 1),
                                 new GridPos(current.X, current.Y - 1)
                             })
                    {
                        if (!grid.InBounds(next) ||
                            !IsWaterRouteCell(grid[next]) ||
                            waterVisited[grid.Index(next)])
                        {
                            continue;
                        }

                        waterVisited[grid.Index(next)] = true;
                        waterQueue.Enqueue(next);
                    }
                }
            }
        }

        if (discoveredWaterRoutes < 1 || discoveredWaterRoutes != waterRoutes)
        {
            throw new FormatException(
                $"Competitive water route mismatch (computed {discoveredWaterRoutes}, metadata {waterRoutes}).");
        }
    }

    private static void ValidatePve4PlayerScenarioMetadata(
        MatchScenario scenario,
        JsonElement metadata,
        MovementTable table)
    {
        var symmetry = ReadCompetitiveString(metadata, "symmetry");
        if (symmetry != "rotational_90")
        {
            throw new FormatException($"Unsupported PvE 4-player symmetry '{symmetry}'.");
        }

        var basesPerPlayer = ReadCompetitiveInt(metadata, "basesPerPlayer");
        var loamPerPlayer = ReadCompetitiveInt(metadata, "loamPerPlayer");
        var lumenPerPlayer = ReadCompetitiveInt(metadata, "lumenPerPlayer");
        var pathingTiles = ReadCompetitiveInt(metadata, "pathingTiles");
        var waterRoutes = ReadCompetitiveInt(metadata, "waterRoutes");
        if (basesPerPlayer < 2 || loamPerPlayer <= 0 || lumenPerPlayer <= 0 ||
            pathingTiles <= 0 || waterRoutes <= 0)
        {
            throw new FormatException("PvE 4-player scenario metadata has invalid budgets or counts.");
        }

        var grid = scenario.Grid;
        var width = grid.Width;
        var height = grid.Height;
        if (width != height)
        {
            throw new FormatException("PvE 4-player map must be square for 90-degree rotational symmetry.");
        }

        GridPos RotateCell(GridPos cell, int steps)
        {
            var current = cell;
            for (var step = 0; step < steps; step++)
            {
                current = new GridPos(height - 1 - current.Y, current.X);
            }

            return current;
        }

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var cell = new GridPos(x, y);
                for (var step = 1; step < 4; step++)
                {
                    var rotated = RotateCell(cell, step);
                    if (grid[x, y] != grid[rotated.X, rotated.Y])
                    {
                        throw new FormatException(
                            $"PvE 4-player map terrain is not 90-degree rotationally symmetric at ({x},{y}).");
                    }

                    if (grid.HasElevation &&
                        (grid.GetElevation(x, y) != grid.GetElevation(rotated.X, rotated.Y) ||
                         grid.IsRamp(x, y) != grid.IsRamp(rotated.X, rotated.Y)))
                    {
                        throw new FormatException(
                            $"PvE 4-player map elevation layer is not 90-degree rotationally symmetric at ({x},{y}).");
                    }
                }

                if (grid.IsRamp(x, y))
                {
                    if (grid[x, y] != TerrainKind.Land)
                    {
                        throw new FormatException($"Ramp at ({x},{y}) must sit on land.");
                    }

                    var elevation = grid.GetElevation(x, y);
                    var connectsLevels = false;
                    foreach (var next in new[]
                             {
                                 new GridPos(x + 1, y),
                                 new GridPos(x - 1, y),
                                 new GridPos(x, y + 1),
                                 new GridPos(x, y - 1)
                             })
                    {
                        if (grid.InBounds(next) && Math.Abs(grid.GetElevation(next) - elevation) == 1)
                        {
                            connectsLevels = true;
                            break;
                        }
                    }

                    if (!connectsLevels)
                    {
                        throw new FormatException(
                            $"Ramp at ({x},{y}) must be adjacent to an elevation level exactly one tier apart.");
                    }
                }
            }
        }

        if (scenario.Starts.Count != 4)
        {
            throw new FormatException("PvE 4-player metadata requires exactly four starts.");
        }

        Vec2 RotatePoint(Vec2 point, int steps)
        {
            var current = point;
            for (var step = 0; step < steps; step++)
            {
                current = new Vec2(width - current.Y, current.X);
            }

            return current;
        }

        var starts = scenario.Starts.OrderBy(start => start.Slot).ToArray();
        for (var slot = 0; slot < 4; slot++)
        {
            var expected = RotatePoint(starts[0].Center, slot);
            var actual = starts[slot].Center;
            if (MathF.Abs(expected.X - actual.X) > 0.01f ||
                MathF.Abs(expected.Y - actual.Y) > 0.01f)
            {
                throw new FormatException("PvE 4-player map starts are not 90-degree rotationally symmetric.");
            }
        }

        foreach (var node in scenario.Nodes)
        {
            for (var step = 1; step < 4; step++)
            {
                var rotated = RotatePoint(node.Position, step);
                var hasCounterpart = scenario.Nodes.Any(other =>
                    other.Kind == node.Kind &&
                    other.Amount == node.Amount &&
                    MathF.Abs(other.Position.X - rotated.X) <= 0.01f &&
                    MathF.Abs(other.Position.Y - rotated.Y) <= 0.01f);
                if (!hasCounterpart)
                {
                    throw new FormatException(
                        $"Resource node '{node.Kind}' at {node.Position} has no 90-degree symmetric counterpart.");
                }
            }
        }

        foreach (var tower in scenario.Watchtowers)
        {
            for (var step = 1; step < 4; step++)
            {
                var rotated = RotatePoint(tower.Position, step);
                var hasCounterpart = scenario.Watchtowers.Any(other =>
                    other.Id != tower.Id &&
                    MathF.Abs(other.Position.X - rotated.X) <= 0.01f &&
                    MathF.Abs(other.Position.Y - rotated.Y) <= 0.01f &&
                    MathF.Abs((float)other.Vision - (float)tower.Vision) <= 0.01f &&
                    MathF.Abs(other.CaptureRadius - tower.CaptureRadius) <= 0.01f);
                if (!hasCounterpart)
                {
                    throw new FormatException(
                        $"Watchtower '{tower.Id}' at {tower.Position} has no 90-degree symmetric counterpart.");
                }
            }

            foreach (var start in scenario.Starts)
            {
                if (Vec2.Distance(tower.Position, start.Center) < tower.CaptureRadius + 0.5f)
                {
                    throw new FormatException(
                        $"Watchtower '{tower.Id}' overlaps start slot {start.Slot} capture area.");
                }
            }

            foreach (var node in scenario.Nodes)
            {
                if (Vec2.Distance(tower.Position, node.Position) < 0.75f)
                {
                    throw new FormatException(
                        $"Watchtower '{tower.Id}' overlaps a resource node at {node.Position}.");
                }
            }
        }

        foreach (var destructible in scenario.Destructibles)
        {
            for (var step = 1; step < 4; step++)
            {
                var rotated = RotatePoint(destructible.Position, step);
                var hasCounterpart = scenario.Destructibles.Any(other =>
                    other.Id != destructible.Id &&
                    MathF.Abs(other.Position.X - rotated.X) <= 0.01f &&
                    MathF.Abs(other.Position.Y - rotated.Y) <= 0.01f &&
                    MathF.Abs(other.Radius - destructible.Radius) <= 0.01f &&
                    other.MaxHp == destructible.MaxHp);
                if (!hasCounterpart)
                {
                    throw new FormatException(
                        $"Destructible '{destructible.Id}' at {destructible.Position} has no 90-degree symmetric counterpart.");
                }
            }

            var cell = GridGeometry.CellOf(destructible.Position);
            if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land || grid.IsRamp(cell))
            {
                throw new FormatException(
                    $"Destructible '{destructible.Id}' must sit on low/high land, not water or a ramp.");
            }

            foreach (var start in scenario.Starts)
            {
                if (Vec2.Distance(destructible.Position, start.Center) < destructible.Radius + 1.5f)
                {
                    throw new FormatException(
                        $"Destructible '{destructible.Id}' overlaps start slot {start.Slot}.");
                }
            }

            foreach (var node in scenario.Nodes)
            {
                if (Vec2.Distance(destructible.Position, node.Position) < destructible.Radius + 0.6f)
                {
                    throw new FormatException(
                        $"Destructible '{destructible.Id}' overlaps a resource node at {node.Position}.");
                }
            }
        }

        var loam = new int[4];
        var lumen = new int[4];
        foreach (var node in scenario.Nodes)
        {
            var owner = 0;
            var bestDistance = Vec2.DistanceSquared(node.Position, starts[0].Center);
            for (var slot = 1; slot < 4; slot++)
            {
                var distance = Vec2.DistanceSquared(node.Position, starts[slot].Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    owner = slot;
                }
            }

            if (node.Kind == ResourceKind.Loam)
            {
                loam[owner] += node.Amount;
            }
            else
            {
                lumen[owner] += node.Amount;
            }
        }

        for (var slot = 1; slot < 4; slot++)
        {
            if (loam[slot] != loam[0] || lumen[slot] != lumen[0])
            {
                throw new FormatException("PvE 4-player map start resource budgets are not equal.");
            }
        }

        if (loam[0] != loamPerPlayer || lumen[0] != lumenPerPlayer)
        {
            throw new FormatException(
                $"PvE 4-player resource budgets do not match metadata (loam={loam[0]}/{loamPerPlayer}, lumen={lumen[0]}/{lumenPerPlayer}).");
        }

        const float clusterJoinDistance = 3.0f;
        var nodes = scenario.Nodes;
        var visited = new bool[nodes.Count];
        var clustersByPlayer = new int[4];
        var nearestClusterDistance = new[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
        for (var i = 0; i < nodes.Count; i++)
        {
            if (visited[i])
            {
                continue;
            }

            var cluster = new List<ResourceNodeDefinition>();
            var queue = new Queue<int>();
            visited[i] = true;
            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                cluster.Add(nodes[current]);
                for (var next = 0; next < nodes.Count; next++)
                {
                    if (!visited[next] &&
                        Vec2.DistanceSquared(nodes[current].Position, nodes[next].Position) <=
                        clusterJoinDistance * clusterJoinDistance)
                    {
                        visited[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            var loamCount = cluster.Count(node => node.Kind == ResourceKind.Loam);
            var lumenCount = cluster.Count(node => node.Kind == ResourceKind.Lumen);
            if (loamCount < 3 || lumenCount < 1)
            {
                throw new FormatException(
                    $"Expansion cluster at {cluster[0].Position} must contain at least 3 Loam and 1 Lumen node.");
            }

            var centroidX = cluster.Average(node => node.Position.X);
            var centroidY = cluster.Average(node => node.Position.Y);
            var centroid = new Vec2(centroidX, centroidY);
            var owner = 0;
            var bestDistance = Vec2.DistanceSquared(centroid, starts[0].Center);
            for (var slot = 1; slot < 4; slot++)
            {
                var distance = Vec2.DistanceSquared(centroid, starts[slot].Center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    owner = slot;
                }
            }

            clustersByPlayer[owner]++;
            nearestClusterDistance[owner] = MathF.Min(
                nearestClusterDistance[owner],
                Vec2.Distance(centroid, starts[owner].Center));
        }

        for (var slot = 0; slot < 4; slot++)
        {
            if (clustersByPlayer[slot] != basesPerPlayer)
            {
                throw new FormatException(
                    $"PvE 4-player expansion count mismatch (expected {basesPerPlayer} per player, got {string.Join("/", clustersByPlayer)}).");
            }

            if (nearestClusterDistance[slot] > 6.0f)
            {
                throw new FormatException("Each player's main base cluster must be within 6 tiles of their start.");
            }
        }

        for (var slot = 0; slot < 4; slot++)
        {
            var startA = GridGeometry.CellOf(starts[slot].Center);
            var startB = GridGeometry.CellOf(starts[(slot + 1) % 4].Center);
            var distance = ComputeTerrestrialDistance(grid, table, startA, startB);
            if (distance <= 0 || distance != pathingTiles)
            {
                throw new FormatException(
                    $"PvE 4-player pathing cost mismatch (computed {distance}, metadata {pathingTiles}).");
            }
        }

        var waterVisited = new bool[width * height];
        var discoveredWaterRoutes = 0;
        static bool IsWaterRouteCell(TerrainKind kind) =>
            kind is TerrainKind.ShallowWater or TerrainKind.DeepWater or TerrainKind.Bridge;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var cell = new GridPos(x, y);
                if (!IsWaterRouteCell(grid[cell]) || waterVisited[grid.Index(cell)])
                {
                    continue;
                }

                discoveredWaterRoutes++;
                var waterQueue = new Queue<GridPos>();
                waterQueue.Enqueue(cell);
                waterVisited[grid.Index(cell)] = true;
                while (waterQueue.Count > 0)
                {
                    var current = waterQueue.Dequeue();
                    foreach (var next in new[]
                             {
                                 new GridPos(current.X + 1, current.Y),
                                 new GridPos(current.X - 1, current.Y),
                                 new GridPos(current.X, current.Y + 1),
                                 new GridPos(current.X, current.Y - 1)
                             })
                    {
                        if (!grid.InBounds(next) ||
                            !IsWaterRouteCell(grid[next]) ||
                            waterVisited[grid.Index(next)])
                        {
                            continue;
                        }

                        waterVisited[grid.Index(next)] = true;
                        waterQueue.Enqueue(next);
                    }
                }
            }
        }

        if (discoveredWaterRoutes < 1 || discoveredWaterRoutes != waterRoutes)
        {
            throw new FormatException(
                $"PvE 4-player water route mismatch (computed {discoveredWaterRoutes}, metadata {waterRoutes}).");
        }
    }

    private static readonly HashSet<string> KnownBiomes = new(StringComparer.Ordinal)
    {
        "hearthline_meadow",
        "drowned_terrace",
        "highland_canal",
        "glass_flats",
        "ember_basin",
        "ninefold_sanctum",
        "origin_land",
        "heartgrove",
        "chorus_sanctum",
        "thin_margin"
    };

    /// <summary>
    /// Validates the unified v2 map fields (biome, players, pre-placed entities,
    /// named areas and triggers). Legacy v1 scenarios are skipped.
    /// </summary>
    private static void ValidateScenarioV2(string scenarioFile, MatchScenario scenario, MatchCatalog? catalog)
    {
        if (scenario.FormatVersion < 2)
        {
            return;
        }

        if (scenario.Biome is not null && !KnownBiomes.Contains(scenario.Biome))
        {
            throw new FormatException($"Unknown biome '{scenario.Biome}'.");
        }

        var startSlots = scenario.Starts.Select(start => start.Slot).ToHashSet();

        var playerSlots = new HashSet<int>();
        foreach (var slot in scenario.PlayerSlots)
        {
            if (!playerSlots.Add(slot.Slot))
            {
                throw new FormatException($"Duplicate player slot {slot.Slot}.");
            }

            if (slot.DefaultRace is not null && catalog is not null && !catalog.Races.ContainsKey(slot.DefaultRace))
            {
                throw new FormatException($"Player slot {slot.Slot} references unknown race '{slot.DefaultRace}'.");
            }

            if (slot.StartingLoam is < 0 || slot.StartingLumen is < 0)
            {
                throw new FormatException($"Player slot {slot.Slot} has negative starting resources.");
            }
        }

        var preplacedUnitIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in scenario.PreplacedUnits)
        {
            if (!preplacedUnitIds.Add(unit.Id))
            {
                throw new FormatException($"Duplicate pre-placed unit id '{unit.Id}'.");
            }

            if (!startSlots.Contains(unit.OwnerSlot))
            {
                throw new FormatException($"Pre-placed unit '{unit.Id}' owner slot {unit.OwnerSlot} has no start location.");
            }

            var cell = GridGeometry.CellOf(unit.Position);
            if (!scenario.Grid.InBounds(cell))
            {
                throw new FormatException($"Pre-placed unit '{unit.Id}' is off-map.");
            }

            if (unit.InitialOrder is not ("idle" or "hold"))
            {
                throw new FormatException($"Pre-placed unit '{unit.Id}' has invalid initial order '{unit.InitialOrder}'.");
            }

            if (catalog is not null)
            {
                if (!catalog.Units.TryGetValue(unit.UnitTypeId, out var definition))
                {
                    throw new FormatException($"Pre-placed unit '{unit.Id}' references unknown unit '{unit.UnitTypeId}'.");
                }

                if (definition.MovementClass != MovementClass.Air &&
                    scenario.Grid[cell] is TerrainKind.DeepWater or TerrainKind.Cliff)
                {
                    throw new FormatException($"Pre-placed unit '{unit.Id}' sits on impassable terrain.");
                }
            }
        }

        var preplacedBuildingIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var building in scenario.PreplacedBuildings)
        {
            if (!preplacedBuildingIds.Add(building.Id))
            {
                throw new FormatException($"Duplicate pre-placed building id '{building.Id}'.");
            }

            if (!startSlots.Contains(building.OwnerSlot))
            {
                throw new FormatException(
                    $"Pre-placed building '{building.Id}' owner slot {building.OwnerSlot} has no start location.");
            }

            var cell = GridGeometry.CellOf(building.Position);
            if (!scenario.Grid.InBounds(cell))
            {
                throw new FormatException($"Pre-placed building '{building.Id}' is off-map.");
            }

            if (catalog is not null && !catalog.Buildings.ContainsKey(building.BuildingTypeId))
            {
                throw new FormatException(
                    $"Pre-placed building '{building.Id}' references unknown building '{building.BuildingTypeId}'.");
            }
        }

        var areaIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var area in scenario.Areas)
        {
            if (!areaIds.Add(area.Id))
            {
                throw new FormatException($"Duplicate area id '{area.Id}'.");
            }

            if (area.Shape == MapAreaShape.Rect)
            {
                if (area.Min.X >= area.Max.X || area.Min.Y >= area.Max.Y)
                {
                    throw new FormatException($"Area '{area.Id}' must have Min < Max.");
                }

                if (!scenario.Grid.InBounds(GridGeometry.CellOf(area.Min)) ||
                    !scenario.Grid.InBounds(GridGeometry.CellOf(area.Max)))
                {
                    throw new FormatException($"Area '{area.Id}' extends off-map.");
                }
            }
            else
            {
                if (area.Radius <= 0f)
                {
                    throw new FormatException($"Area '{area.Id}' must have a positive radius.");
                }

                if (!scenario.Grid.InBounds(GridGeometry.CellOf(area.Center)))
                {
                    throw new FormatException($"Area '{area.Id}' center is off-map.");
                }
            }
        }

        var triggerIds = scenario.Triggers.Select(trigger => trigger.Id).ToHashSet(StringComparer.Ordinal);
        if (triggerIds.Count != scenario.Triggers.Count)
        {
            throw new FormatException("Trigger ids must be unique.");
        }

        var watchtowerIds = scenario.Watchtowers.Select(tower => tower.Id).ToHashSet(StringComparer.Ordinal);
        var destructibleIds = scenario.Destructibles.Select(destructible => destructible.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var trigger in scenario.Triggers)
        {
            foreach (var condition in trigger.ConditionList)
            {
                ValidateOwnerToken(condition.Owner, trigger.Id);
                ValidateAreaReference(condition.AreaId, areaIds, trigger.Id);
                ValidateUnitTypeReference(condition.UnitTypeId, catalog, trigger.Id);
                ValidateBuildingTypeReference(condition.BuildingTypeId, catalog, trigger.Id);
                if (condition.Kind == TriggerConditionKind.WatchtowerControlled &&
                    condition.TargetId is not null && !watchtowerIds.Contains(condition.TargetId))
                {
                    throw new FormatException($"Trigger '{trigger.Id}' references unknown watchtower '{condition.TargetId}'.");
                }

                if (condition.Kind == TriggerConditionKind.DestructibleDestroyed &&
                    condition.TargetId is not null && !destructibleIds.Contains(condition.TargetId))
                {
                    throw new FormatException($"Trigger '{trigger.Id}' references unknown destructible '{condition.TargetId}'.");
                }

                if (condition.Kind == TriggerConditionKind.TriggerFired &&
                    condition.TargetId is not null && !triggerIds.Contains(condition.TargetId))
                {
                    throw new FormatException($"Trigger '{trigger.Id}' references unknown trigger '{condition.TargetId}'.");
                }
            }

            foreach (var task in trigger.TaskList)
            {
                ValidateOwnerToken(task.Owner, trigger.Id);
                ValidateAreaReference(task.SourceAreaId, areaIds, trigger.Id);
                ValidateAreaReference(task.TargetAreaId, areaIds, trigger.Id);
                ValidateAreaReference(task.OrderTargetAreaId, areaIds, trigger.Id);
                ValidateUnitTypeReference(task.UnitTypeId, catalog, trigger.Id);
                ValidateBuildingTypeReference(task.BuildingTypeId, catalog, trigger.Id);
                if (task.TargetTriggerId is not null && !triggerIds.Contains(task.TargetTriggerId))
                {
                    throw new FormatException($"Trigger '{trigger.Id}' references unknown trigger '{task.TargetTriggerId}'.");
                }
            }
        }
    }

    private static void ValidateOwnerToken(string owner, string triggerId)
    {
        if (owner is "any" or "player" or "ally" or "enemy")
        {
            return;
        }

        if (owner.StartsWith("slot:", StringComparison.Ordinal) &&
            int.TryParse(owner.AsSpan("slot:".Length), out var slot) && slot >= 0)
        {
            return;
        }

        if (owner.StartsWith("team:", StringComparison.Ordinal) &&
            int.TryParse(owner.AsSpan("team:".Length), out var team) && team >= 0)
        {
            return;
        }

        throw new FormatException($"Trigger '{triggerId}' has invalid owner token '{owner}'.");
    }

    private static void ValidateAreaReference(string? areaId, IReadOnlySet<string> areaIds, string triggerId)
    {
        if (areaId is not null && !areaIds.Contains(areaId))
        {
            throw new FormatException($"Trigger '{triggerId}' references unknown area '{areaId}'.");
        }
    }

    private static void ValidateUnitTypeReference(string? unitTypeId, MatchCatalog? catalog, string triggerId)
    {
        if (unitTypeId is not null && catalog is not null && !catalog.Units.ContainsKey(unitTypeId))
        {
            throw new FormatException($"Trigger '{triggerId}' references unknown unit '{unitTypeId}'.");
        }
    }

    private static void ValidateBuildingTypeReference(string? buildingTypeId, MatchCatalog? catalog, string triggerId)
    {
        if (buildingTypeId is not null && catalog is not null && !catalog.Buildings.ContainsKey(buildingTypeId))
        {
            throw new FormatException($"Trigger '{triggerId}' references unknown building '{buildingTypeId}'.");
        }
    }

    private static void ValidateScenarioBaseLayout(string scenarioFile, MatchScenario scenario)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(scenarioFile), new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        if (!root.TryGetProperty("baseSites", out var sitesElement) ||
            sitesElement.ValueKind != JsonValueKind.Array || sitesElement.GetArrayLength() == 0)
        {
            throw new FormatException("Scenario is missing baseSites metadata.");
        }

        var centers = new List<Vec2>();
        foreach (var site in sitesElement.EnumerateArray())
        {
            if (site.ValueKind != JsonValueKind.Object ||
                !site.TryGetProperty("center", out var centerElement) ||
                centerElement.ValueKind != JsonValueKind.Array ||
                centerElement.GetArrayLength() != 2 ||
                centerElement[0].ValueKind != JsonValueKind.Number ||
                centerElement[1].ValueKind != JsonValueKind.Number)
            {
                throw new FormatException("Each baseSites entry must contain a numeric [x, y] center.");
            }

            var x = centerElement[0].GetSingle();
            var y = centerElement[1].GetSingle();
            if (!float.IsFinite(x) || !float.IsFinite(y))
            {
                throw new FormatException("Base site centers must be finite.");
            }

            var center = new Vec2(x, y);
            if (centers.Any(existing => Vec2.Distance(existing, center) <= 0.05f))
            {
                throw new FormatException($"Duplicate base site center at {center}.");
            }

            centers.Add(center);
        }

        // Main buildings sit inside the main-base pad, offset toward their
        // resource arc; map each start to the base site whose pad contains it.
        var mainBuildingBySite = new Dictionary<int, Vec2>();
        foreach (var start in scenario.Starts)
        {
            var nearestIndex = -1;
            var nearestDistance = float.MaxValue;
            for (var index = 0; index < centers.Count; index++)
            {
                var distance = Vec2.Distance(centers[index], start.Center);
                if (distance < nearestDistance - 1e-4f)
                {
                    nearestDistance = distance;
                    nearestIndex = index;
                }
            }

            if (nearestIndex < 0 || nearestDistance + HqFootprintRadius > MainBasePadRadius + 1e-3f)
            {
                throw new FormatException(
                    $"Start slot {start.Slot} main building at {start.Center} is not inside a " +
                    $"{MainBasePadRadius:0.0}-tile main base build pad.");
            }

            if (mainBuildingBySite.ContainsKey(nearestIndex))
            {
                throw new FormatException(
                    $"Base site {centers[nearestIndex]} has more than one start/main building.");
            }

            mainBuildingBySite[nearestIndex] = start.Center;
        }

        // Single-linkage clustering matches the map tooling's resource-cluster join distance.
        var nodes = scenario.Nodes;
        var visited = new bool[nodes.Count];
        var clusters = new List<List<ResourceNodeDefinition>>();
        for (var i = 0; i < nodes.Count; i++)
        {
            if (visited[i])
            {
                continue;
            }

            var cluster = new List<ResourceNodeDefinition>();
            var queue = new Queue<int>();
            visited[i] = true;
            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                cluster.Add(nodes[current]);
                for (var next = 0; next < nodes.Count; next++)
                {
                    if (visited[next])
                    {
                        continue;
                    }

                    var distance = Vec2.Distance(nodes[current].Position, nodes[next].Position);
                    if (distance <= BaseClusterJoinDistance + 1e-4f)
                    {
                        visited[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            clusters.Add(cluster);
        }

        if (clusters.Count != centers.Count)
        {
            // Continue with structured assignment so duplicate/missing pairs report precisely.
        }

        var unassigned = Enumerable.Range(0, centers.Count).ToList();
        var mainCount = 0;
        var expansionCount = 0;
        foreach (var cluster in clusters)
        {
            if (unassigned.Count == 0)
            {
                var centroidXEarly = cluster.Average(node => node.Position.X);
                var centroidYEarly = cluster.Average(node => node.Position.Y);
                throw new FormatException(
                    $"Resource cluster near ({centroidXEarly:0.0},{centroidYEarly:0.0}) has no base site.");
            }

            var selectedIndex = unassigned
                .OrderBy(index => cluster.Sum(node => Vec2.Distance(centers[index], node.Position)))
                .ThenBy(index => index)
                .First();
            var baseCenter = centers[selectedIndex];
            unassigned.Remove(selectedIndex);
            var centroid = new Vec2(
                cluster.Average(node => node.Position.X),
                cluster.Average(node => node.Position.Y));
            var mainBase = mainBuildingBySite.ContainsKey(selectedIndex);
            var maxNodeDistance = mainBase ? MainMaxBaseNodeDistance : MaxBaseNodeDistance;
            if (Vec2.Distance(centroid, baseCenter) > maxNodeDistance + 1.0f)
            {
                throw new FormatException(
                    $"Resource cluster near ({centroid.X:0.0},{centroid.Y:0.0}) is too far from base site {baseCenter}.");
            }
            if (mainBase)
            {
                mainCount++;
            }
            else
            {
                expansionCount++;
            }

            ValidateBaseGeometry(
                baseCenter,
                cluster,
                mainBase,
                scenario.Grid,
                mainBase ? mainBuildingBySite[selectedIndex] : null);
        }

        if (unassigned.Count > 0)
        {
            throw new FormatException($"Base site {centers[unassigned[0]]} has no nearby resource cluster.");
        }

        if (mainCount > 0 && expansionCount > 0)
        {
            static double FreeArea(float padRadius) =>
                Math.PI * Math.Max(padRadius * padRadius - HqFootprintRadius * HqFootprintRadius, 0.0);
            var ratio = FreeArea(MainBasePadRadius) / FreeArea(BasePadRadius);
            if (ratio < MinMainToExpansionFreeAreaRatio - 1e-4 ||
                ratio > MaxMainToExpansionFreeAreaRatio + 1e-4)
            {
                throw new FormatException(
                    $"Main base free build space is {ratio:0.00}x an expansion pad " +
                    $"(expected {MinMainToExpansionFreeAreaRatio:0.0}x-{MaxMainToExpansionFreeAreaRatio:0.0}x).");
            }
        }
    }

    private static void ValidateBaseGeometry(
        Vec2 center,
        IReadOnlyList<ResourceNodeDefinition> cluster,
        bool mainBase,
        TerrainGrid grid,
        Vec2? mainBuilding = null)
    {
        var padRadius = mainBase ? MainBasePadRadius : BasePadRadius;
        var centerCell = GridGeometry.CellOf(center);
        if (!grid.InBounds(centerCell) || grid[centerCell] != TerrainKind.Land || grid.IsRamp(centerCell))
        {
            throw new FormatException(
                $"Base at {center} lacks a flat same-elevation {padRadius:0.0}-tile buildable pad.");
        }

        var baseLevel = grid.GetElevation(centerCell);
        if (!IsLandFootprint(grid, center, padRadius, baseLevel))
        {
            throw new FormatException(
                $"Base at {center} lacks a flat same-elevation {padRadius:0.0}-tile buildable pad.");
        }

        if (mainBase)
        {
            if (mainBuilding is not Vec2 buildingCenter)
            {
                throw new FormatException($"Main base at {center} is missing its main building position.");
            }

            if (Vec2.Distance(center, buildingCenter) + HqFootprintRadius > padRadius + 1e-3f)
            {
                throw new FormatException(
                    $"Main building at {buildingCenter} must sit inside the {padRadius:0.0}-tile main base pad at {center}.");
            }

            if (!IsLandFootprint(grid, buildingCenter, HqFootprintRadius, baseLevel))
            {
                throw new FormatException(
                    $"Main building at {buildingCenter} must sit on flat same-elevation buildable land at base {center}.");
            }
        }

        var loamPositions = new List<Vec2>();
        var lumenPositions = new List<Vec2>();
        foreach (var node in cluster)
        {
            float footprintRadius;
            if (node.Kind == ResourceKind.Loam)
            {
                footprintRadius = LoamFootprintRadius;
                loamPositions.Add(node.Position);
            }
            else if (node.Kind == ResourceKind.Lumen)
            {
                footprintRadius = LumenFootprintRadius;
                lumenPositions.Add(node.Position);
            }
            else
            {
                throw new FormatException($"Unknown resource node kind '{node.Kind}' in base cluster at {center}.");
            }

            if (!IsLandFootprint(grid, node.Position, footprintRadius, baseLevel))
            {
                throw new FormatException(
                    $"{node.Kind} node at {node.Position} must sit on flat same-elevation buildable land near base {center}.");
            }

            var distance = Vec2.Distance(center, node.Position);
            var maxNodeDistance = mainBase ? MainMaxBaseNodeDistance : MaxBaseNodeDistance;
            if (distance < MinBaseNodeDistance - 1e-3f || distance > maxNodeDistance + 1e-3f)
            {
                throw new FormatException(
                    $"{node.Kind} node at {node.Position} is {distance:0.00} tiles from base {center} " +
                    $"(expected {MinBaseNodeDistance:0.0}-{maxNodeDistance:0.0}).");
            }

            if (mainBase && mainBuilding is Vec2 buildingForDistance)
            {
                var buildingDistance = Vec2.Distance(buildingForDistance, node.Position);
                if (buildingDistance < MinMainBuildingNodeDistance - 1e-3f ||
                    buildingDistance > MaxMainBuildingNodeDistance + 1e-3f)
                {
                    throw new FormatException(
                        $"{node.Kind} node at {node.Position} is {buildingDistance:0.00} tiles from " +
                        $"main building {buildingForDistance} (expected " +
                        $"{MinMainBuildingNodeDistance:0.0}-{MaxMainBuildingNodeDistance:0.0}).");
                }
            }
        }

        if (loamPositions.Count < 2)
        {
            throw new FormatException($"Base at {center} needs at least two Loam beds.");
        }

        if (lumenPositions.Count == 0)
        {
            throw new FormatException($"Base at {center} needs at least one Lumen Hearthwell.");
        }

        var normalizedLoamAngles = loamPositions
            .Select(position => NormalizePositiveRadians(
                Math.Atan2(position.Y - center.Y, position.X - center.X)))
            .OrderBy(angle => angle)
            .ToArray();
        double span;
        double arcCenter;
        if (normalizedLoamAngles.Length == 1)
        {
            span = 0.0;
            arcCenter = normalizedLoamAngles[0];
        }
        else
        {
            var largestGap = 0.0;
            var gapIndex = 0;
            for (var index = 0; index < normalizedLoamAngles.Length; index++)
            {
                var next = index == normalizedLoamAngles.Length - 1
                    ? normalizedLoamAngles[0] + 2.0 * Math.PI
                    : normalizedLoamAngles[index + 1];
                var gap = next - normalizedLoamAngles[index];
                if (gap > largestGap)
                {
                    largestGap = gap;
                    gapIndex = index;
                }
            }

            span = 2.0 * Math.PI - largestGap;
            var arcStart = normalizedLoamAngles[(gapIndex + 1) % normalizedLoamAngles.Length];
            arcCenter = NormalizePositiveRadians(arcStart + span / 2.0);
        }

        var spanDegrees = span * 180.0 / Math.PI;
        if (spanDegrees > MaxLoamArcSpanDegrees + 1e-3)
        {
            throw new FormatException(
                $"Loam beds around base {center} span {spanDegrees:0.0} degrees instead of a compact arc " +
                $"(max {MaxLoamArcSpanDegrees:0} degrees).");
        }

        var halfSpan = span / 2.0;
        var lumenSides = new List<int>();
        foreach (var position in lumenPositions)
        {
            var angle = Math.Atan2(position.Y - center.Y, position.X - center.X);
            var signedDelta = NormalizeSignedRadians(angle - arcCenter);
            var delta = Math.Abs(signedDelta);
            if (delta <= halfSpan + LumenEndMinGapDegrees * Math.PI / 180.0 + 1e-4)
            {
                throw new FormatException(
                    $"Lumen node at {position} sits inside/too close to the Loam arc around base {center} " +
                    "(Hearthwell must sit beyond an end of the Loam line, never between base and Loam).");
            }

            if (delta > halfSpan + LumenEndMaxGapDegrees * Math.PI / 180.0 + 1e-4)
            {
                throw new FormatException(
                    $"Lumen node at {position} is detached from the ends of the Loam line around base {center}.");
            }

            lumenSides.Add(signedDelta >= 0 ? 1 : -1);
        }

        if (lumenSides.Count == 2 && lumenSides[0] == lumenSides[1])
        {
            throw new FormatException(
                $"Two-Lumen base at {center} must place one Hearthwell at each end of the Loam line.");
        }

        var allPositions = loamPositions.Concat(lumenPositions).ToArray();
        for (var i = 0; i < allPositions.Length; i++)
        {
            for (var j = i + 1; j < allPositions.Length; j++)
            {
                var spacing = Vec2.Distance(allPositions[i], allPositions[j]);
                if (spacing < MinNodeSpacing - 1e-3f)
                {
                    throw new FormatException(
                        $"Resource nodes at {allPositions[i]} and {allPositions[j]} overlap near base {center} (spacing {spacing:0.00}).");
                }
            }
        }

        foreach (var node in cluster)
        {
            var footprintRadius = node.Kind == ResourceKind.Lumen ? LumenFootprintRadius : LoamFootprintRadius;
            var distance = Vec2.Distance(center, node.Position);
            if (distance < padRadius + footprintRadius + 0.1f - 1e-3f)
            {
                throw new FormatException(
                    $"{node.Kind} node at {node.Position} intrudes on the {padRadius:0.0}-tile buildable pad at {center}.");
            }
        }
    }

    private static double NormalizePositiveRadians(double radians)
    {
        var value = radians % (2.0 * Math.PI);
        return value < 0 ? value + 2.0 * Math.PI : value;
    }

    private static double NormalizeSignedRadians(double radians)
    {
        var value = (radians + Math.PI) % (2.0 * Math.PI);
        if (value < 0)
        {
            value += 2.0 * Math.PI;
        }

        return value - Math.PI;
    }

    private static bool IsLandFootprint(TerrainGrid grid, Vec2 center, float radius, int expectedLevel)
    {
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y))
        {
            return false;
        }

        var minX = (int)MathF.Floor(center.X - radius);
        var maxX = (int)MathF.Floor(center.X + radius);
        var minY = (int)MathF.Floor(center.Y - radius);
        var maxY = (int)MathF.Floor(center.Y + radius);
        if (minX < 0 || minY < 0 || maxX >= grid.Width || maxY >= grid.Height)
        {
            return false;
        }

        var centerCell = GridGeometry.CellOf(center);
        if (!grid.InBounds(centerCell) || grid[centerCell] != TerrainKind.Land || grid.IsRamp(centerCell))
        {
            return false;
        }

        if (grid.GetElevation(centerCell) != expectedLevel)
        {
            return false;
        }

        var radiusSquared = radius * radius;
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var closestX = Math.Clamp(center.X, x, x + 1f);
                var closestY = Math.Clamp(center.Y, y, y + 1f);
                var dx = center.X - closestX;
                var dy = center.Y - closestY;
                if (dx * dx + dy * dy < radiusSquared - 1e-6f)
                {
                    var cell = new GridPos(x, y);
                    if (grid[cell] != TerrainKind.Land || grid.IsRamp(cell) ||
                        grid.GetElevation(cell) != expectedLevel)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private static int ComputeTerrestrialDistance(
        TerrainGrid grid,
        MovementTable table,
        GridPos start,
        GridPos goal)
    {
        var width = grid.Width;
        var height = grid.Height;
        var distances = new int[width * height];
        Array.Fill(distances, -1);
        var queue = new Queue<GridPos>();
        distances[grid.Index(start)] = 0;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == goal)
            {
                return distances[grid.Index(goal)];
            }

            foreach (var next in new[]
                     {
                         new GridPos(current.X + 1, current.Y),
                         new GridPos(current.X - 1, current.Y),
                         new GridPos(current.X, current.Y + 1),
                         new GridPos(current.X, current.Y - 1)
                     })
            {
                if (!grid.InBounds(next) ||
                    !grid.IsPassable(next, MovementClass.Terrestrial, table) ||
                    !grid.CanTraverse(current, next, MovementClass.Terrestrial) ||
                    distances[grid.Index(next)] >= 0)
                {
                    continue;
                }

                distances[grid.Index(next)] = distances[grid.Index(current)] + 1;
                queue.Enqueue(next);
            }
        }

        return -1;
    }

    private static string ReadCompetitiveString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new FormatException($"Competitive scenario metadata is missing string '{name}'.");
        }

        return value.GetString()!;
    }

    private static int ReadCompetitiveInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Competitive scenario metadata is missing integer '{name}'.");
        }

        return result;
    }

    public static DataSnapshot BuildSnapshot(string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        var catalog = MatchCatalog.LoadFromDataRoot(dataRoot);
        var table = MovementTable.LoadFromFile(Path.Combine(dataRoot, "terrain", "movement_classes.json"));
        var settings = MovementSettings.LoadFromFile(Path.Combine(dataRoot, "movement", "crowd_settings.json"));
        settings.Validate();
        var library = MatchLibrary.LoadFromDataRoot(dataRoot);
        var campaign = CampaignCatalog.LoadFromDataRoot(dataRoot, catalog, library);
        var hotkeyCatalog = HotkeyActionCatalog.LoadFromFile(Path.Combine(dataRoot, "input", "hotkey_actions.json"));

        var scenarioDirectory = Path.Combine(dataRoot, "match", "scenarios");
        var scenarioSummaries = library.Scenarios
            .OrderBy(scenario => scenario.Id, StringComparer.Ordinal)
            .Select(scenario => BuildScenarioSnapshot(scenario))
            .ToArray();

        var profileDirectory = Path.Combine(dataRoot, "input", "hotkey_profiles");
        var profiles = new List<HotkeyProfileSnapshot>();
        foreach (var profileFile in Directory.GetFiles(profileDirectory, "*.json")
                     .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal))
        {
            var profile = HotkeyProfile.LoadFromFile(profileFile);
            var issues = HotkeyProfileValidator.Validate(profile, hotkeyCatalog);
            profiles.Add(new HotkeyProfileSnapshot(
                profile.Id,
                profile.Name,
                profile.Bindings.Values.Sum(bindings => bindings.Count),
                issues.Count,
                Sha256Hex(NormalizeNewlines(profile.ToJson()))));
        }

        var resourceIds = ValidateEconomyResources(Path.Combine(dataRoot, "economy", "resources.json"));
        var races = catalog.Races.Values
            .OrderBy(race => race.Id, StringComparer.Ordinal)
            .Select(race => new RaceSnapshot(
                race.Id,
                race.Name,
                race.WorkerUnitId,
                race.UnitIds.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                race.BuildingIds.OrderBy(id => id, StringComparer.Ordinal).ToArray()))
            .ToArray();
        var campaigns = campaign.Missions
            .OrderBy(mission => mission.Id, StringComparer.Ordinal)
            .Select(BuildMissionSnapshot)
            .ToArray();
        var mapCount = Directory.Exists(Path.Combine(dataRoot, "maps"))
            ? Directory.GetFiles(Path.Combine(dataRoot, "maps"), "*.txt")
                .Count(path => !path.EndsWith(".elev.txt", StringComparison.OrdinalIgnoreCase))
            : 0;
        var assetSummary = BuildAssetSummary(dataRoot);
        var counts = new DataSnapshotCounts(
            catalog.Races.Count,
            catalog.Units.Count,
            catalog.Buildings.Count,
            catalog.Upgrades.Count,
            catalog.Abilities.Count,
            catalog.StatusEffects.Count,
            catalog.Morphs.Count,
            catalog.Addons.Count,
            library.Scenarios.Count,
            campaign.Missions.Count,
            hotkeyCatalog.Count,
            profiles.Count,
            mapCount,
            assetSummary.Models,
            assetSummary.Audio,
            assetSummary.Portraits,
            assetSummary.Icons,
            assetSummary.Textures);
        return new DataSnapshot(
            SnapshotFormat,
            SnapshotVersion,
            catalog.TickRate,
            counts,
            races,
            scenarioSummaries,
            campaigns,
            profiles,
            table.Classes.Select(EnumParsing.ToSnake).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            resourceIds,
            HashRelativeFile(dataRoot, "match/poc_match.json"),
            HashRelativeFile(dataRoot, "campaign/poc_campaign.json"),
            HashRelativeFile(dataRoot, "input/hotkey_actions.json"),
            assetSummary.ManifestSha256);
    }

    public static string SerializeSnapshot(DataSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return NormalizeNewlines(JsonSerializer.Serialize(snapshot, SnapshotJsonOptions)) + "\n";
    }

    public static string NormalizeNewlines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static ScenarioSnapshot BuildScenarioSnapshot(MatchScenario scenario)
    {
        var grid = scenario.Grid;
        var terrainCounts = Enum.GetValues<TerrainKind>()
            .OrderBy(kind => kind.ToString(), StringComparer.Ordinal)
            .ToDictionary(kind => kind.ToString().ToLowerInvariant(), kind =>
            {
                var count = 0;
                for (var y = 0; y < grid.Height; y++)
                {
                    for (var x = 0; x < grid.Width; x++)
                    {
                        if (grid[x, y] == kind)
                        {
                            count++;
                        }
                    }
                }

                return count;
            });
        var gridBytes = new byte[grid.Width * grid.Height];
        var index = 0;
        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                gridBytes[index++] = (byte)grid[x, y];
            }
        }

        return new ScenarioSnapshot(
            scenario.Id,
            scenario.Name,
            grid.Width,
            grid.Height,
            scenario.Starts.Count,
            scenario.Nodes.Count,
            new ScenarioNodeCounts(
                scenario.Nodes.Count(node => node.Kind == ResourceKind.Loam),
                scenario.Nodes.Count(node => node.Kind == ResourceKind.Lumen)),
            terrainCounts,
            Convert.ToHexString(SHA256.HashData(gridBytes)).ToLowerInvariant(),
            grid.HasElevation,
            grid.HasElevation ? BuildElevationHash(grid) : null,
            scenario.Watchtowers.Count,
            scenario.Destructibles.Count);
    }

    private static string BuildElevationHash(TerrainGrid grid)
    {
        var bytes = new byte[grid.Width * grid.Height];
        var index = 0;
        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                bytes[index++] = (byte)(grid.GetElevation(x, y) * 2 + (grid.IsRamp(x, y) ? 1 : 0));
            }
        }

        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private static CampaignMissionSnapshot BuildMissionSnapshot(CampaignMissionDefinition mission) =>
        new(
            mission.Id,
            mission.RaceId,
            mission.EffectiveGroupId,
            mission.Name,
            mission.ScenarioId,
            mission.EnemyRace,
            mission.EnemyAiCount,
            mission.AiDifficulty,
            mission.FailOnHeadquartersLoss,
            mission.RequiredMissionIds.ToArray(),
            mission.MissionOutcomes.Select(outcome => new CampaignOutcomeSnapshot(
                outcome.Id,
                outcome.Name,
                outcome.Description,
                outcome.RequiresObjectiveIds.ToArray(),
                outcome.NextMissionId)).ToArray(),
            mission.Objectives.Select(objective => new CampaignObjectiveSnapshot(
                objective.Id,
                objective.Kind.ToString(),
                objective.Primary,
                objective.TargetTicks,
                objective.TargetCount,
                objective.UnitTypeId,
                objective.RegionCenter,
                objective.RegionRadius,
                objective.FailOnLoss,
                objective.RequiresObjectiveId)).ToArray(),
            (mission.Triggers ?? Array.Empty<CampaignTriggerDefinition>()).Select(trigger => new CampaignTriggerSnapshot(
                trigger.Id,
                trigger.Kind.ToString(),
                trigger.AtTick,
                trigger.Owner,
                trigger.UnitTypeId,
                trigger.Count,
                trigger.Spawn,
                trigger.Action?.Kind.ToString(),
                trigger.Region?.Center,
                trigger.Region?.Radius ?? 0f)).ToArray(),
            mission.Dialogue.Count);

    private sealed record AssetSummary(int Models, int Audio, int Portraits, int Icons, int Textures, string ManifestSha256);

    private static AssetSummary BuildAssetSummary(string dataRoot)
    {
        var manifestPath = Path.Combine(dataRoot, "assets", "manifest.json");
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath), new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        var models = root.TryGetProperty("models", out var modelsElement) && modelsElement.ValueKind == JsonValueKind.Array
            ? modelsElement.GetArrayLength()
            : 0;
        var audio = root.TryGetProperty("audio", out var audioElement) && audioElement.ValueKind == JsonValueKind.Array
            ? audioElement.GetArrayLength()
            : 0;
        var portraits = root.TryGetProperty("portraits", out var portraitsElement) && portraitsElement.ValueKind == JsonValueKind.Array
            ? portraitsElement.GetArrayLength()
            : 0;
        var icons = root.TryGetProperty("icons", out var iconsElement) && iconsElement.ValueKind == JsonValueKind.Array
            ? iconsElement.GetArrayLength()
            : 0;
        var textures = root.TryGetProperty("textures", out var texturesElement) && texturesElement.ValueKind == JsonValueKind.Array
            ? texturesElement.GetArrayLength()
            : 0;
        var manifestHash = Sha256Hex(NormalizeNewlines(File.ReadAllText(manifestPath)));
        return new AssetSummary(models, audio, portraits, icons, textures, manifestHash);
    }

    private static void ValidateAssets(string dataRoot, MatchCatalog? catalog, List<DataValidationIssue> issues)
    {
        var manifestPath = Path.Combine(dataRoot, "assets", "manifest.json");
        if (!File.Exists(manifestPath))
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                "asset-manifest",
                "assets/manifest.json",
                "Asset manifest is missing."));
            return;
        }

        JsonDocument manifestDocument;
        try
        {
            manifestDocument = JsonDocument.Parse(File.ReadAllText(manifestPath), new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                "asset-manifest",
                "assets/manifest.json",
                $"{exception.GetType().Name}: {exception.Message}"));
            return;
        }

        using (manifestDocument)
        {
            var root = manifestDocument.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                issues.Add(new DataValidationIssue(DataValidationSeverity.Error, "asset-manifest", "assets/manifest.json", "Manifest root must be an object."));
                return;
            }

            if (!root.TryGetProperty("schemaVersion", out var schema) || schema.ValueKind != JsonValueKind.Number || schema.GetInt32() is not (1 or 2))
            {
                issues.Add(new DataValidationIssue(DataValidationSeverity.Error, "asset-manifest", "assets/manifest.json", "Asset manifest schemaVersion must be 1 or 2."));
            }

            if (!root.TryGetProperty("license", out var license) || license.ValueKind != JsonValueKind.String || license.GetString() != "CC-BY-SA-4.0")
            {
                issues.Add(new DataValidationIssue(DataValidationSeverity.Error, "asset-manifest", "assets/manifest.json", "Asset manifest license must be CC-BY-SA-4.0."));
            }

            if (!root.TryGetProperty("generator", out var generator) || generator.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(generator.GetString()))
            {
                issues.Add(new DataValidationIssue(DataValidationSeverity.Error, "asset-manifest", "assets/manifest.json", "Asset manifest generator is missing."));
            }

            var portraitIds = new HashSet<string>(StringComparer.Ordinal);
            var modelIds = new HashSet<string>(StringComparer.Ordinal);
            var audioIds = new HashSet<string>(StringComparer.Ordinal);
            var iconIds = new HashSet<string>(StringComparer.Ordinal);
            var textureIds = new HashSet<string>(StringComparer.Ordinal);
            var coveredUnitModels = new HashSet<string>(StringComparer.Ordinal);
            var coveredBuildingModels = new HashSet<string>(StringComparer.Ordinal);
            ValidateAssetCollection(root, "models", dataRoot, issues, "asset-model", (entry, id, relativePath) =>
            {
                if (!modelIds.Add(id))
                {
                    throw new FormatException($"Duplicate model id '{id}'.");
                }

                if (!ValidateRelativeAssetPath(relativePath, "models/"))
                {
                    throw new FormatException($"Model path '{relativePath}' must be under models/.");
                }

                ValidateModelAsset(dataRoot, entry, id, relativePath);
                if (entry.TryGetProperty("fallback", out var fallbackElement) &&
                    fallbackElement.ValueKind == JsonValueKind.Object)
                {
                    if (!fallbackElement.TryGetProperty("file", out var fallbackFileElement) ||
                        fallbackFileElement.ValueKind != JsonValueKind.String ||
                        string.IsNullOrWhiteSpace(fallbackFileElement.GetString()))
                    {
                        throw new FormatException($"Model '{id}' fallback is missing a non-empty file path.");
                    }

                    var fallbackPath = fallbackFileElement.GetString()!;
                    if (!ValidateRelativeAssetPath(fallbackPath, "models/"))
                    {
                        throw new FormatException(
                            $"Model '{id}' fallback path '{fallbackPath}' must be under models/.");
                    }

                    ValidateModelAsset(dataRoot, fallbackElement, $"{id}:fallback", fallbackPath);
                }

                if (!entry.TryGetProperty("kind", out var kindElement) || kindElement.ValueKind != JsonValueKind.String ||
                    kindElement.GetString() is not ("resource" or "unit" or "building"))
                {
                    throw new FormatException($"Model '{id}' kind must be resource, unit, or building.");
                }

                var kind = kindElement.GetString()!;
                if (kind is "unit" or "building")
                {
                    if (!entry.TryGetProperty("gameId", out var gameIdElement) || gameIdElement.ValueKind != JsonValueKind.String ||
                        string.IsNullOrWhiteSpace(gameIdElement.GetString()))
                    {
                        throw new FormatException($"Model '{id}' of kind '{kind}' needs a non-empty gameId.");
                    }

                    var gameId = gameIdElement.GetString()!;
                    var covered = kind == "unit" ? coveredUnitModels : coveredBuildingModels;
                    if (!covered.Add(gameId))
                    {
                        throw new FormatException($"Duplicate imported {kind} model gameId '{gameId}'.");
                    }
                }
            });
            ValidateAssetCollection(root, "portraits", dataRoot, issues, "asset-portrait", (entry, id, relativePath) =>
            {
                if (!portraitIds.Add(id))
                {
                    throw new FormatException($"Duplicate portrait id '{id}'.");
                }

                if (!ValidateRelativeAssetPath(relativePath, "portraits/"))
                {
                    throw new FormatException($"Portrait path '{relativePath}' must be under portraits/.");
                }

                ValidatePortraitAsset(dataRoot, entry, id, relativePath);
            });
            ValidateAssetCollection(root, "audio", dataRoot, issues, "asset-audio", (entry, id, relativePath) =>
            {
                if (!audioIds.Add(id))
                {
                    throw new FormatException($"Duplicate audio id '{id}'.");
                }

                if (!ValidateRelativeAssetPath(relativePath, "audio/"))
                {
                    throw new FormatException($"Audio path '{relativePath}' must be under audio/.");
                }

                ValidateAudioAsset(dataRoot, entry, id, relativePath);
            });
            if (root.TryGetProperty("icons", out _))
            {
                ValidateAssetCollection(root, "icons", dataRoot, issues, "asset-icon", (entry, id, relativePath) =>
                {
                    if (!iconIds.Add(id))
                    {
                        throw new FormatException($"Duplicate icon id '{id}'.");
                    }

                    if (!ValidateRelativeAssetPath(relativePath, "icons/"))
                    {
                        throw new FormatException($"Icon path '{relativePath}' must be under icons/.");
                    }

                    ValidateIconAsset(dataRoot, entry, id, relativePath);
                });
            }
            if (root.TryGetProperty("textures", out _))
            {
                ValidateAssetCollection(root, "textures", dataRoot, issues, "asset-texture", (entry, id, relativePath) =>
                {
                    if (!textureIds.Add(id))
                    {
                        throw new FormatException($"Duplicate texture id '{id}'.");
                    }

                    if (!ValidateRelativeAssetPath(relativePath, "textures/"))
                    {
                        throw new FormatException($"Texture path '{relativePath}' must be under textures/.");
                    }

                    ValidateTextureAsset(dataRoot, entry, id, relativePath);
                });
            }

            foreach (var requiredPortrait in new[] { "earthans", "choir", "rorgh", "unwritten", "curator" })
            {
                if (!portraitIds.Contains(requiredPortrait))
                {
                    issues.Add(new DataValidationIssue(
                        DataValidationSeverity.Error,
                        "asset-portrait",
                        "assets/manifest.json",
                        $"Required portrait '{requiredPortrait}' is missing from the manifest."));
                }
            }

            foreach (var requiredAudio in new[]
                     {
                         "menu_theme", "battle_theme", "ambient_hearthline",
                         "campaign_theme", "victory_theme", "ambient_ember", "ambient_margin"
                     })
            {
                if (!audioIds.Contains(requiredAudio))
                {
                    issues.Add(new DataValidationIssue(
                        DataValidationSeverity.Error,
                        $"asset-audio:missing:{requiredAudio}",
                        "assets/manifest.json",
                        $"Required audio asset '{requiredAudio}' is missing from the manifest."));
                }
            }

            if (modelIds.Count == 0)
            {
                issues.Add(new DataValidationIssue(DataValidationSeverity.Error, "asset-manifest", "assets/manifest.json", "Asset manifest has no models."));
            }

            if (audioIds.Count == 0)
            {
                issues.Add(new DataValidationIssue(DataValidationSeverity.Error, "asset-manifest", "assets/manifest.json", "Asset manifest has no audio."));
            }

            if (catalog is not null)
            {
                foreach (var unit in catalog.Units.Values.OrderBy(unit => unit.Id, StringComparer.Ordinal))
                {
                    if (!coveredUnitModels.Contains(unit.Id))
                    {
                        issues.Add(new DataValidationIssue(
                            DataValidationSeverity.Error,
                            $"asset-model:missing:{unit.Id}",
                            "assets/manifest.json",
                            $"Missing imported unit glTF model for '{unit.Id}'."));
                    }
                }

                foreach (var building in catalog.Buildings.Values.OrderBy(building => building.Id, StringComparer.Ordinal))
                {
                    if (!coveredBuildingModels.Contains(building.Id))
                    {
                        issues.Add(new DataValidationIssue(
                            DataValidationSeverity.Error,
                            $"asset-model:missing:{building.Id}",
                            "assets/manifest.json",
                            $"Missing imported building glTF model for '{building.Id}'."));
                    }
                }
            }
        }
    }

    private static void ValidateAssetCollection(
        JsonElement root,
        string collectionName,
        string dataRoot,
        List<DataValidationIssue> issues,
        string code,
        Action<JsonElement, string, string> validate)
    {
        if (!root.TryGetProperty(collectionName, out var collection) || collection.ValueKind != JsonValueKind.Array)
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                "asset-manifest",
                "assets/manifest.json",
                $"Manifest collection '{collectionName}' must be an array."));
            return;
        }

        foreach (var entry in collection.EnumerateArray())
        {
            var id = entry.ValueKind == JsonValueKind.Object &&
                     entry.TryGetProperty("id", out var idElement) &&
                     idElement.ValueKind == JsonValueKind.String
                ? idElement.GetString() ?? string.Empty
                : string.Empty;
            var relativePath = entry.ValueKind == JsonValueKind.Object &&
                               entry.TryGetProperty("file", out var fileElement) &&
                               fileElement.ValueKind == JsonValueKind.String
                ? fileElement.GetString() ?? string.Empty
                : string.Empty;
            var issueCode = string.IsNullOrWhiteSpace(id) ? code : $"{code}:{id}";
            var issuePath = string.IsNullOrWhiteSpace(relativePath) ? "assets/manifest.json" : $"assets/{relativePath}";
            try
            {
                if (string.IsNullOrWhiteSpace(id))
                {
                    throw new FormatException($"Asset entry in '{collectionName}' is missing a non-empty id.");
                }

                if (string.IsNullOrWhiteSpace(relativePath))
                {
                    throw new FormatException($"Asset '{id}' is missing a non-empty file path.");
                }

                validate(entry, id, relativePath);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                issues.Add(new DataValidationIssue(
                    DataValidationSeverity.Error,
                    issueCode,
                    issuePath,
                    $"{exception.GetType().Name}: {exception.Message}"));
            }
        }
    }

    private static bool ValidateRelativeAssetPath(string relativePath, string requiredPrefix)
    {
        if (Path.IsPathRooted(relativePath))
        {
            return false;
        }

        var normalized = relativePath.Replace('\\', '/');
        if (normalized.Contains("..", StringComparison.Ordinal) ||
            !normalized.StartsWith(requiredPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    private static string ResolveAssetFile(string dataRoot, string relativePath)
    {
        var assetsRoot = Path.GetFullPath(Path.Combine(dataRoot, "assets"));
        var fullPath = Path.GetFullPath(Path.Combine(assetsRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!fullPath.StartsWith(assetsRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new FormatException($"Asset path '{relativePath}' escapes the assets directory.");
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Asset file '{relativePath}' does not exist.");
        }

        return fullPath;
    }

    private static void VerifyAssetHash(JsonElement entry, string fullPath, string id)
    {
        if (!entry.TryGetProperty("sha256", out var hashElement) || hashElement.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Asset '{id}' is missing sha256.");
        }

        var expected = hashElement.GetString() ?? string.Empty;
        if (expected.Length != 64)
        {
            throw new FormatException($"Asset '{id}' sha256 must be 64 hex characters.");
        }

        var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fullPath))).ToLowerInvariant();
        if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException($"Asset '{id}' sha256 mismatch (manifest {expected}, actual {actual}).");
        }
    }

    private sealed record ParsedModelDocument(JsonDocument Document, int? BinChunkLength);

    private static bool IsGlbJsonPadding(byte value) => value is 0 or 0x20 or 0x09 or 0x0A or 0x0D;

    private static ParsedModelDocument ParseModelDocument(byte[] bytes, bool isGlb, string fullPath)
    {
        if (!isGlb)
        {
            return new ParsedModelDocument(JsonDocument.Parse(File.ReadAllText(fullPath)), null);
        }

        var document = ParseGlbDocument(bytes, out var binChunkLength);
        return new ParsedModelDocument(document, binChunkLength);
    }

    private static JsonDocument ParseGlbDocument(byte[] bytes, out int? binChunkLength)
    {
        binChunkLength = null;
        if (bytes.Length < 20)
        {
            throw new FormatException("GLB is too short to contain a header and JSON chunk.");
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0, 4)) != GlbMagic)
        {
            throw new FormatException("GLB magic must be 'glTF'.");
        }

        var version = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4));
        if (version != 2)
        {
            throw new FormatException($"GLB version must be 2 (found {version}).");
        }

        var declaredLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8, 4));
        if (declaredLength != (uint)bytes.Length)
        {
            throw new FormatException(
                $"GLB header length {declaredLength} does not match actual file length {bytes.Length}.");
        }

        var offset = 12;
        var chunkIndex = 0;
        ReadOnlyMemory<byte> jsonPayload = default;
        var hasJsonChunk = false;
        while (offset < bytes.Length)
        {
            if (offset > bytes.Length - 8)
            {
                throw new FormatException("GLB chunk header is truncated.");
            }

            var chunkLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
            var chunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
            if ((chunkLength & 3u) != 0)
            {
                throw new FormatException($"GLB chunk length {chunkLength} is not 4-byte aligned.");
            }

            var dataStart = offset + 8;
            if (chunkLength > (uint)(bytes.Length - dataStart))
            {
                throw new FormatException($"GLB chunk at offset {offset} extends beyond the end of the file.");
            }

            if (chunkIndex == 0)
            {
                if (chunkType != GlbJsonChunkType)
                {
                    throw new FormatException("GLB first chunk must be JSON.");
                }

                if (chunkLength == 0)
                {
                    throw new FormatException("GLB JSON chunk must not be empty.");
                }

                var length = (int)chunkLength;
                var start = dataStart;
                while (length > 0 && IsGlbJsonPadding(bytes[start + length - 1]))
                {
                    length--;
                }

                if (length == 0)
                {
                    throw new FormatException("GLB JSON chunk is empty after trimming padding.");
                }

                jsonPayload = bytes.AsMemory(start, length);
                hasJsonChunk = true;
            }
            else if (chunkType == GlbBinChunkType && binChunkLength is null)
            {
                binChunkLength = (int)chunkLength;
            }

            offset = dataStart + (int)chunkLength;
            chunkIndex++;
        }

        if (!hasJsonChunk)
        {
            throw new FormatException("GLB is missing a JSON chunk.");
        }

        try
        {
            return JsonDocument.Parse(jsonPayload);
        }
        catch (JsonException exception)
        {
            throw new FormatException($"GLB JSON chunk is invalid: {exception.Message}", exception);
        }
    }

    private static void ValidateModelAsset(string dataRoot, JsonElement entry, string id, string relativePath)
    {
        var fullPath = ResolveAssetFile(dataRoot, relativePath);
        VerifyAssetHash(entry, fullPath, id);
        var fileBytes = File.ReadAllBytes(fullPath);
        var isGlb = Path.GetExtension(fullPath).Equals(".glb", StringComparison.OrdinalIgnoreCase) ||
                    (fileBytes.Length >= 4 &&
                     fileBytes[0] == (byte)'g' &&
                     fileBytes[1] == (byte)'l' &&
                     fileBytes[2] == (byte)'T' &&
                     fileBytes[3] == (byte)'F');
        var parsed = ParseModelDocument(fileBytes, isGlb, fullPath);
        using var document = parsed.Document;
        var binChunkLength = parsed.BinChunkLength;
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("glTF root must be an object.");
        }

        if (!root.TryGetProperty("asset", out var asset) || asset.ValueKind != JsonValueKind.Object ||
            !asset.TryGetProperty("version", out var versionElement) || versionElement.ValueKind != JsonValueKind.String ||
            !(versionElement.GetString() ?? string.Empty).StartsWith("2.", StringComparison.Ordinal))
        {
            throw new FormatException("glTF asset.version must be 2.x.");
        }

        if (!root.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array || nodes.GetArrayLength() == 0)
        {
            throw new FormatException("glTF must contain at least one node.");
        }

        if (!root.TryGetProperty("meshes", out var meshes) || meshes.ValueKind != JsonValueKind.Array || meshes.GetArrayLength() == 0)
        {
            throw new FormatException("glTF must contain at least one mesh.");
        }

        if (!root.TryGetProperty("accessors", out var accessors) ||
            accessors.ValueKind != JsonValueKind.Array ||
            accessors.GetArrayLength() == 0)
        {
            throw new FormatException("glTF must contain at least one accessor.");
        }

        if (!root.TryGetProperty("buffers", out var buffers) || buffers.ValueKind != JsonValueKind.Array || buffers.GetArrayLength() == 0)
        {
            throw new FormatException("glTF must contain a buffer.");
        }

        var bufferIndex = 0;
        foreach (var buffer in buffers.EnumerateArray())
        {
            if (buffer.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("glTF buffer must be an object.");
            }

            if (!buffer.TryGetProperty("uri", out var uriElement))
            {
                if (!isGlb || bufferIndex != 0)
                {
                    throw new FormatException("glTF buffer is missing uri.");
                }

                if (binChunkLength is not int binLength)
                {
                    throw new FormatException("GLB buffer 0 omits uri but the file has no BIN chunk.");
                }

                if (!buffer.TryGetProperty("byteLength", out var byteLengthElement) ||
                    byteLengthElement.ValueKind != JsonValueKind.Number ||
                    !byteLengthElement.TryGetInt32(out var declaredByteLength) ||
                    declaredByteLength < 0)
                {
                    throw new FormatException("GLB buffer 0 must declare a non-negative integer byteLength.");
                }

                if (declaredByteLength > binLength)
                {
                    throw new FormatException(
                        $"GLB buffer 0 byteLength {declaredByteLength} exceeds BIN chunk length {binLength}.");
                }
            }
            else
            {
                if (uriElement.ValueKind != JsonValueKind.String)
                {
                    throw new FormatException("glTF buffer uri must be a string.");
                }

                var uri = uriElement.GetString() ?? string.Empty;
                if (!uri.StartsWith("data:", StringComparison.Ordinal))
                {
                    var externalPath = Path.Combine(Path.GetDirectoryName(fullPath)!, uri);
                    if (!File.Exists(externalPath))
                    {
                        throw new FormatException($"glTF external buffer '{uri}' is missing.");
                    }
                }
            }

            bufferIndex++;
        }

        var accessorCount = accessors.GetArrayLength();
        var triangles = 0;
        foreach (var mesh in meshes.EnumerateArray())
        {
            if (!mesh.TryGetProperty("primitives", out var primitives) || primitives.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("glTF mesh has no primitives.");
            }

            foreach (var primitive in primitives.EnumerateArray())
            {
                if ((primitive.TryGetProperty("mode", out var modeElement) && modeElement.GetInt32() != 4) ||
                    !primitive.TryGetProperty("attributes", out var attributes) ||
                    !attributes.TryGetProperty("POSITION", out var positionElement))
                {
                    throw new FormatException("glTF primitive must be a triangle mesh with POSITION.");
                }

                var positionAccessor = positionElement.GetInt32();
                if (positionAccessor < 0 || positionAccessor >= accessorCount)
                {
                    throw new FormatException("glTF POSITION accessor index is out of range.");
                }

                if (primitive.TryGetProperty("indices", out var indicesElement))
                {
                    var indexAccessor = indicesElement.GetInt32();
                    if (indexAccessor < 0 || indexAccessor >= accessorCount)
                    {
                        throw new FormatException("glTF indices accessor index is out of range.");
                    }

                    triangles += accessors[indexAccessor].GetProperty("count").GetInt32() / 3;
                }
                else
                {
                    triangles += accessors[positionAccessor].GetProperty("count").GetInt32() / 3;
                }
            }
        }

        if (triangles <= 0 || triangles > MaxModelTriangles)
        {
            throw new FormatException(
                $"glTF triangle count {triangles} is outside the allowed budget 1..{MaxModelTriangles}.");
        }

        if (entry.TryGetProperty("triangles", out var triangleElement) && triangleElement.GetInt32() != triangles)
        {
            throw new FormatException($"Manifest triangle count {triangleElement.GetInt32()} does not match glTF count {triangles}.");
        }
    }

    private static void ValidateAudioAsset(string dataRoot, JsonElement entry, string id, string relativePath)
    {
        var fullPath = ResolveAssetFile(dataRoot, relativePath);
        VerifyAssetHash(entry, fullPath, id);
        var bytes = File.ReadAllBytes(fullPath);
        if (bytes.Length < 44 ||
            Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
            Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
        {
            throw new FormatException("Audio asset is not a RIFF/WAVE file.");
        }

        ushort formatTag = 0;
        ushort channels = 0;
        ushort bits = 0;
        int sampleRate = 0;
        int dataSize = 0;
        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var chunkId = Encoding.ASCII.GetString(bytes, offset, 4);
            var chunkSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
            if (chunkSize < 0 || offset + 8 + chunkSize > bytes.Length)
            {
                throw new FormatException($"WAV chunk '{chunkId}' has an invalid size.");
            }

            if (chunkId == "fmt " && chunkSize >= 16)
            {
                formatTag = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 8, 2));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 10, 2));
                sampleRate = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset + 12, 4));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 22, 2));
            }
            else if (chunkId == "data")
            {
                dataSize = chunkSize;
            }

            offset += 8 + chunkSize + (chunkSize & 1);
        }

        if (formatTag != 1 || bits != 16 || channels is < 1 or > 2 || sampleRate < 8000 || sampleRate > 48000 || dataSize <= 0)
        {
            throw new FormatException("Audio asset must be 16-bit PCM mono/stereo at 8-48 kHz with audio data.");
        }

        var duration = dataSize / (double)(channels * (bits / 8)) / sampleRate;
        if (entry.TryGetProperty("sampleRate", out var sampleRateElement) && sampleRateElement.GetInt32() != sampleRate)
        {
            throw new FormatException("Manifest sampleRate does not match WAV header.");
        }

        if (entry.TryGetProperty("channels", out var channelsElement) && channelsElement.GetInt32() != channels)
        {
            throw new FormatException("Manifest channels does not match WAV header.");
        }

        if (entry.TryGetProperty("durationSeconds", out var durationElement) &&
            Math.Abs(durationElement.GetDouble() - duration) > 0.05)
        {
            throw new FormatException("Manifest durationSeconds does not match WAV data.");
        }

        if (!entry.TryGetProperty("kind", out var kindElement) || kindElement.ValueKind != JsonValueKind.String ||
            kindElement.GetString() is not ("sfx" or "music"))
        {
            throw new FormatException("Audio asset kind must be 'sfx' or 'music'.");
        }

        if (!entry.TryGetProperty("loop", out var loopElement) || loopElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new FormatException("Audio asset loop must be a boolean.");
        }
    }

    private static void ValidatePortraitAsset(string dataRoot, JsonElement entry, string id, string relativePath)
    {
        var fullPath = ResolveAssetFile(dataRoot, relativePath);
        VerifyAssetHash(entry, fullPath, id);
        var bytes = File.ReadAllBytes(fullPath);
        if (bytes.Length < 33 ||
            bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47 ||
            bytes[4] != 0x0D || bytes[5] != 0x0A || bytes[6] != 0x1A || bytes[7] != 0x0A ||
            Encoding.ASCII.GetString(bytes, 12, 4) != "IHDR")
        {
            throw new FormatException("Portrait asset is not a valid PNG.");
        }

        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        var bitDepth = bytes[24];
        var colorType = bytes[25];
        if (width < 32 || height < 32 || width > 512 || height > 512 || bitDepth != 8 || colorType is not (2 or 6))
        {
            throw new FormatException("Portrait PNG must be 8-bit RGB/RGBA between 32 and 512 pixels.");
        }

        if (entry.TryGetProperty("width", out var widthElement) && widthElement.GetInt32() != width)
        {
            throw new FormatException("Manifest portrait width does not match PNG.");
        }

        if (entry.TryGetProperty("height", out var heightElement) && heightElement.GetInt32() != height)
        {
            throw new FormatException("Manifest portrait height does not match PNG.");
        }

        string? kind = null;
        if (entry.TryGetProperty("kind", out var kindElement))
        {
            if (kindElement.ValueKind != JsonValueKind.String)
            {
                throw new FormatException("Portrait kind must be a string.");
            }

            kind = kindElement.GetString();
            if (kind is not ("character" or "faction" or "unit" or "building" or "addon" or "resource" or "prop"))
            {
                throw new FormatException($"Portrait kind '{kind}' is not supported.");
            }
        }

        if (kind is null or "faction")
        {
            if (!entry.TryGetProperty("speakers", out var speakers) || speakers.ValueKind != JsonValueKind.Array || speakers.GetArrayLength() == 0)
            {
                throw new FormatException("Faction/legacy portrait asset must list at least one speaker.");
            }

            foreach (var speaker in speakers.EnumerateArray())
            {
                if (speaker.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(speaker.GetString()))
                {
                    throw new FormatException("Portrait speakers must be non-empty strings.");
                }
            }
        }
        else if (kind == "character")
        {
            var hasSpeaker = (entry.TryGetProperty("speaker", out var speakerElement) &&
                              speakerElement.ValueKind == JsonValueKind.String &&
                              !string.IsNullOrWhiteSpace(speakerElement.GetString())) ||
                             (entry.TryGetProperty("speakers", out var speakerArray) &&
                              speakerArray.ValueKind == JsonValueKind.Array &&
                              speakerArray.GetArrayLength() > 0);
            if (!hasSpeaker)
            {
                throw new FormatException("Character portrait asset must list a speaker.");
            }
        }
        else
        {
            if (!entry.TryGetProperty("gameId", out var gameIdElement) ||
                gameIdElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(gameIdElement.GetString()))
            {
                throw new FormatException($"Portrait asset of kind '{kind}' needs a non-empty gameId.");
            }
        }

        if (entry.TryGetProperty("video", out var videoElement))
        {
            ValidatePortraitVideoAsset(dataRoot, videoElement, id);
        }
    }

    private static void ValidatePortraitVideoAsset(string dataRoot, JsonElement video, string id)
    {
        if (video.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Portrait video must be an object.");
        }

        if (!video.TryGetProperty("file", out var fileElement) || fileElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(fileElement.GetString()))
        {
            throw new FormatException($"Portrait video for '{id}' is missing a file path.");
        }

        var relativePath = fileElement.GetString()!;
        if (!ValidateRelativeAssetPath(relativePath, "portraits/videos/"))
        {
            throw new FormatException($"Portrait video path '{relativePath}' must be under portraits/videos/.");
        }

        var fullPath = ResolveAssetFile(dataRoot, relativePath);
        VerifyAssetHash(video, fullPath, $"{id}:video");
        var bytes = File.ReadAllBytes(fullPath);
        if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8 || bytes[2] != 0xFF)
        {
            throw new FormatException("Portrait video atlas is not a valid JPEG.");
        }

        foreach (var field in new[] { "columns", "rows", "frames", "frameSize", "durationSeconds" })
        {
            if (!video.TryGetProperty(field, out var valueElement) ||
                valueElement.ValueKind != JsonValueKind.Number ||
                !valueElement.TryGetInt32(out var value) ||
                value <= 0)
            {
                throw new FormatException($"Portrait video field '{field}' must be a positive integer.");
            }
        }

        if (!video.TryGetProperty("fps", out var fpsElement) ||
            fpsElement.ValueKind != JsonValueKind.Number ||
            !fpsElement.TryGetDouble(out var fps) ||
            fps <= 0.0)
        {
            throw new FormatException("Portrait video field 'fps' must be positive.");
        }

        var columns = video.GetProperty("columns").GetInt32();
        var rows = video.GetProperty("rows").GetInt32();
        var frames = video.GetProperty("frames").GetInt32();
        if (frames > columns * rows)
        {
            throw new FormatException("Portrait video frames exceed the atlas grid capacity.");
        }

        if (!video.TryGetProperty("provenance", out var provenanceElement) ||
            provenanceElement.ValueKind != JsonValueKind.Object ||
            !provenanceElement.TryGetProperty("license", out var licenseElement) ||
            licenseElement.ValueKind != JsonValueKind.String ||
            licenseElement.GetString() != "CC-BY-SA-4.0" ||
            !provenanceElement.TryGetProperty("model", out var modelElement) ||
            modelElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(modelElement.GetString()) ||
            !provenanceElement.TryGetProperty("source", out var sourceElement) ||
            sourceElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(sourceElement.GetString()))
        {
            throw new FormatException("Portrait video provenance must include CC-BY-SA-4.0 license, model and source.");
        }
    }

    private static void ValidatePngHeader(byte[] bytes, string label, int minSize, int maxSize)
    {
        if (bytes.Length < 33 ||
            bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47 ||
            bytes[4] != 0x0D || bytes[5] != 0x0A || bytes[6] != 0x1A || bytes[7] != 0x0A ||
            Encoding.ASCII.GetString(bytes, 12, 4) != "IHDR")
        {
            throw new FormatException($"{label} asset is not a valid PNG.");
        }

        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        var bitDepth = bytes[24];
        var colorType = bytes[25];
        if (width < minSize || height < minSize || width > maxSize || height > maxSize || bitDepth != 8 || colorType is not (2 or 6))
        {
            throw new FormatException($"{label} PNG must be 8-bit RGB/RGBA between {minSize} and {maxSize} pixels.");
        }
    }

    private static void ValidateIconAsset(string dataRoot, JsonElement entry, string id, string relativePath)
    {
        var fullPath = ResolveAssetFile(dataRoot, relativePath);
        VerifyAssetHash(entry, fullPath, id);
        var bytes = File.ReadAllBytes(fullPath);
        ValidatePngHeader(bytes, "Icon", 16, 128);
        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        if (entry.TryGetProperty("width", out var widthElement) && widthElement.GetInt32() != width)
        {
            throw new FormatException("Manifest icon width does not match PNG.");
        }

        if (entry.TryGetProperty("height", out var heightElement) && heightElement.GetInt32() != height)
        {
            throw new FormatException("Manifest icon height does not match PNG.");
        }

        if (!entry.TryGetProperty("kind", out var kindElement) || kindElement.ValueKind != JsonValueKind.String ||
            kindElement.GetString() is not ("unit" or "building" or "addon" or "ability" or "upgrade" or "resource" or "prop" or "faction"))
        {
            throw new FormatException("Icon kind must be unit, building, addon, ability, upgrade, resource, prop, or faction.");
        }

        if (!entry.TryGetProperty("gameId", out var gameIdElement) || gameIdElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(gameIdElement.GetString()))
        {
            throw new FormatException("Icon asset needs a non-empty gameId.");
        }
    }

    private static void ValidateTextureAsset(string dataRoot, JsonElement entry, string id, string relativePath)
    {
        var fullPath = ResolveAssetFile(dataRoot, relativePath);
        VerifyAssetHash(entry, fullPath, id);
        var bytes = File.ReadAllBytes(fullPath);
        ValidatePngHeader(bytes, "Texture", 32, 4096);
        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        if (entry.TryGetProperty("width", out var widthElement) && widthElement.GetInt32() != width)
        {
            throw new FormatException("Manifest texture width does not match PNG.");
        }

        if (entry.TryGetProperty("height", out var heightElement) && heightElement.GetInt32() != height)
        {
            throw new FormatException("Manifest texture height does not match PNG.");
        }

        if (!entry.TryGetProperty("kind", out var kindElement) || kindElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(kindElement.GetString()))
        {
            throw new FormatException("Texture asset needs a non-empty kind.");
        }
    }

    private static string[] ValidateEconomyResources(string path)
    {
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Economy resources root must be an object.");
        }

        if (!root.TryGetProperty("schemaVersion", out var schemaVersion) ||
            schemaVersion.ValueKind != JsonValueKind.Number ||
            schemaVersion.GetInt32() != 1)
        {
            throw new FormatException("Economy resources schemaVersion must be 1.");
        }

        if (!root.TryGetProperty("supply", out var supply) ||
            supply.ValueKind != JsonValueKind.Object ||
            !supply.TryGetProperty("id", out var supplyId) ||
            supplyId.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(supplyId.GetString()))
        {
            throw new FormatException("Economy resources must define a supply object with a non-empty id.");
        }

        if (!root.TryGetProperty("resources", out var resources) ||
            resources.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Economy resources must contain a resources array.");
        }

        var ids = new List<string>();
        foreach (var resource in resources.EnumerateArray())
        {
            if (resource.ValueKind != JsonValueKind.Object ||
                !resource.TryGetProperty("id", out var idElement) ||
                idElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(idElement.GetString()))
            {
                throw new FormatException("Each economy resource must have a non-empty string id.");
            }

            var id = idElement.GetString()!;
            if (ids.Contains(id, StringComparer.Ordinal))
            {
                throw new FormatException($"Duplicate economy resource id '{id}'.");
            }

            ids.Add(id);
        }

        if (!ids.Contains("loam", StringComparer.Ordinal) || !ids.Contains("lumen", StringComparer.Ordinal))
        {
            throw new FormatException("Economy resource catalog must define loam and lumen.");
        }

        return ids.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    private static void TryRun(
        List<DataValidationIssue> issues,
        string code,
        string path,
        Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            issues.Add(new DataValidationIssue(
                DataValidationSeverity.Error,
                code,
                path,
                $"{exception.GetType().Name}: {exception.Message}"));
        }
    }

    private static string HashRelativeFile(string dataRoot, string relativePath)
    {
        var path = Path.Combine(dataRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return Sha256Hex(NormalizeNewlines(File.ReadAllText(path)));
    }

    private static string Sha256Hex(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(NormalizeNewlines(text));
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    private static string RelativePath(string root, string path) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');
}
