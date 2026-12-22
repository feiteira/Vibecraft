using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Editor;

public enum MapValidationSeverity
{
    Warning,
    Error
}

public sealed record MapValidationIssue(
    MapValidationSeverity Severity,
    string Code,
    string Message,
    Vec2? FocusPoint = null);

public sealed record MapValidationReport(
    bool Ok,
    IReadOnlyList<MapValidationIssue> Issues)
{
    public int ErrorCount => Issues.Count(issue => issue.Severity == MapValidationSeverity.Error);
    public int WarningCount => Issues.Count(issue => issue.Severity == MapValidationSeverity.Warning);
    public IReadOnlyList<MapValidationIssue> Errors =>
        Issues.Where(issue => issue.Severity == MapValidationSeverity.Error).ToArray();
    public IReadOnlyList<MapValidationIssue> Warnings =>
        Issues.Where(issue => issue.Severity == MapValidationSeverity.Warning).ToArray();
}

/// <summary>
/// Validates an editable <see cref="MapDocument"/> for playability and for the
/// trigger/pre-placed entity contracts understood by <see cref="MatchSimulation"/>.
/// </summary>
public static class MapValidator
{
    public const int MinDimension = 16;
    public const int MaxDimension = 128;

    public static readonly IReadOnlySet<string> KnownBiomes = new HashSet<string>(StringComparer.Ordinal)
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

    private const float HqFootprintRadius = 1.35f;
    private const float ResourceNodeFootprintRadius = 0.55f;

    public static MapValidationReport Validate(
        MapDocument document,
        MatchCatalog catalog,
        MovementTable table)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(table);

        var issues = new List<MapValidationIssue>();
        var center = new Vec2(document.Width * 0.5f, document.Height * 0.5f);

        if (document.Width < MinDimension || document.Width > MaxDimension ||
            document.Height < MinDimension || document.Height > MaxDimension)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "dimensions",
                $"Map dimensions {document.Width}x{document.Height} are outside the supported " +
                $"{MinDimension}..{MaxDimension} range.",
                center));
            if (document.Width <= 0 || document.Height <= 0)
            {
                return new MapValidationReport(false, issues);
            }
        }

        if (document.Cells is null || document.Cells.Length != document.Width * document.Height ||
            document.Elevation is null || document.Elevation.Length != document.Width * document.Height ||
            document.Ramps is null || document.Ramps.Length != document.Width * document.Height)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "grid-arrays",
                "Terrain/elevation arrays do not match the map dimensions.",
                center));
            return new MapValidationReport(false, issues);
        }

        if (string.IsNullOrWhiteSpace(document.Id))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error, "id", "Map id must not be empty.", center));
        }

        if (string.IsNullOrWhiteSpace(document.Name))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Warning, "name", "Map name is empty.", center));
        }

        if (string.IsNullOrWhiteSpace(document.Biome) || !KnownBiomes.Contains(document.Biome))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "biome",
                $"Unknown biome '{document.Biome}'.",
                center));
        }

        TerrainGrid? grid = null;
        try
        {
            grid = document.BuildGrid();
        }
        catch (Exception exception)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "grid",
                $"Terrain grid is invalid: {exception.Message}",
                center));
        }

        if (grid is null)
        {
            return new MapValidationReport(false, issues);
        }

        // Starts and nodes.
        var noEconomyMap = document.PlayerSlots.Count > 0 &&
                           document.PlayerSlots.All(slot => !slot.SpawnDefaultHeadquarters);
        var v3NoEconomyStoryMap = noEconomyMap &&
                                  (document.FormatVersion >= 3 || document.HasV3Content) &&
                                  document.PreplacedUnits.Count > 0 &&
                                  document.Objectives.Count > 0;
        if (document.Starts.Count == 0 && !v3NoEconomyStoryMap)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "start-missing",
                "Map needs at least one start location.",
                center));
        }

        if (document.Nodes.Count == 0)
        {
            issues.Add(new MapValidationIssue(
                noEconomyMap || v3NoEconomyStoryMap ? MapValidationSeverity.Warning : MapValidationSeverity.Error,
                noEconomyMap || v3NoEconomyStoryMap ? "no-economy-map" : "node-missing",
                noEconomyMap || v3NoEconomyStoryMap
                    ? "Map has no resource nodes (allowed because default headquarters are disabled)."
                    : "Map needs at least one resource node.",
                center));
        }

        var startSlots = new HashSet<int>();
        foreach (var start in document.Starts)
        {
            if (!startSlots.Add(start.Slot))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "start-duplicate-slot",
                    $"Duplicate start slot {start.Slot}.",
                    start.Center));
            }

            ValidateLandPoint(grid, start.Center, $"Start slot {start.Slot}", "start", issues);
        }

        foreach (var node in document.Nodes)
        {
            var label = $"{node.Kind} node";
            ValidateLandPoint(grid, node.Position, label, "node", issues);
            if (node.Amount <= 0)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "node-amount",
                    $"{label} at {node.Position} must have a positive amount.",
                    node.Position));
            }
        }

        if (document.BaseSites.Count > 0)
        {
            foreach (var violation in BaseLayoutRules.Validate(
                         document.Starts,
                         document.BaseSites,
                         document.Nodes,
                         grid))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    violation.Code,
                    violation.Message,
                    violation.Focus));
            }
        }

        // Watchtowers and destructibles.
        var watchtowerIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tower in document.Watchtowers)
        {
            if (string.IsNullOrWhiteSpace(tower.Id) || !watchtowerIds.Add(tower.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "watchtower-id",
                    $"Watchtower id '{tower.Id}' is empty or duplicated.",
                    tower.Position));
            }

            if (!double.IsFinite(tower.Vision) || tower.Vision <= 0.0 ||
                !float.IsFinite(tower.CaptureRadius) || tower.CaptureRadius <= 0f)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "watchtower-values",
                    $"Watchtower '{tower.Id}' has invalid vision/capture radius.",
                    tower.Position));
            }

            ValidateLandPoint(grid, tower.Position, $"Watchtower '{tower.Id}'", "watchtower", issues);
        }

        var destructibleIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var destructible in document.Destructibles)
        {
            if (string.IsNullOrWhiteSpace(destructible.Id) || !destructibleIds.Add(destructible.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "destructible-id",
                    $"Destructible id '{destructible.Id}' is empty or duplicated.",
                    destructible.Position));
            }

            if (!float.IsFinite(destructible.Radius) || destructible.Radius <= 0f || destructible.MaxHp <= 0)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "destructible-values",
                    $"Destructible '{destructible.Id}' has invalid radius/hp.",
                    destructible.Position));
            }

            ValidateLandPoint(grid, destructible.Position, $"Destructible '{destructible.Id}'", "destructible", issues);
        }

        ValidateElevationAndRamps(document, grid, issues);

        // Terrestrial connectivity from the first start to every start and resource node.
        if (document.Starts.Count > 0)
        {
            ValidateConnectivity(document, grid, table, issues);
        }

        // Default headquarters placement checks for each start slot that spawns an HQ.
        ValidateHeadquarters(document, grid, catalog, issues);

        // Pre-placed units and buildings.
        ValidatePreplacedEntities(document, grid, catalog, table, startSlots, issues);

        // Named areas.
        var areaIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var area in document.Areas)
        {
            if (string.IsNullOrWhiteSpace(area.Id) || !areaIds.Add(area.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "area-id",
                    $"Area id '{area.Id}' is empty or duplicated.",
                    area.TargetPoint));
            }

            if (area.Shape == MapAreaShape.Rect)
            {
                if (!IsFinite(area.Min) || !IsFinite(area.Max) ||
                    area.Min.X >= area.Max.X || area.Min.Y >= area.Max.Y)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "area-dimensions",
                        $"Rect area '{area.Id}' must have finite Min < Max.",
                        area.TargetPoint));
                }
                else if (!InBounds(document, area.Min) || !InBounds(document, area.Max))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "area-out-of-bounds",
                        $"Area '{area.Id}' extends off-map.",
                        area.TargetPoint));
                }
            }
            else
            {
                if (!IsFinite(area.Center) || !float.IsFinite(area.Radius) || area.Radius <= 0f)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "area-dimensions",
                        $"Circle area '{area.Id}' must have a finite center and positive radius.",
                        area.Center));
                }
                else if (!InBounds(document, area.Center))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "area-out-of-bounds",
                        $"Area '{area.Id}' center is off-map.",
                        area.Center));
                }
                else if (area.Center.X - area.Radius < -1e-4f ||
                         area.Center.Y - area.Radius < -1e-4f ||
                         area.Center.X + area.Radius > document.Width + 1e-4f ||
                         area.Center.Y + area.Radius > document.Height + 1e-4f)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "area-out-of-bounds",
                        $"Area '{area.Id}' extends off-map.",
                        area.Center));
                }
            }
        }

        // Triggers.
        var triggerIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var trigger in document.Triggers)
        {
            if (string.IsNullOrWhiteSpace(trigger.Id) || !triggerIds.Add(trigger.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "trigger-id",
                    $"Trigger id '{trigger.Id}' is empty or duplicated.",
                    null));
            }
        }

        foreach (var trigger in document.Triggers)
        {
            foreach (var condition in trigger.ConditionList)
            {
                ValidateOwnerToken(trigger.Id, condition.Owner, issues);
                ValidateAreaReference(trigger.Id, condition.AreaId, areaIds, issues);
                if (condition.UnitTypeId is not null && !catalog.Units.ContainsKey(condition.UnitTypeId))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-unit-type",
                        $"Trigger '{trigger.Id}' references unknown unit '{condition.UnitTypeId}'."));
                }

                if (condition.BuildingTypeId is not null && !catalog.Buildings.ContainsKey(condition.BuildingTypeId))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-building-type",
                        $"Trigger '{trigger.Id}' references unknown building '{condition.BuildingTypeId}'."));
                }

                switch (condition.Kind)
                {
                    case TriggerConditionKind.WatchtowerControlled:
                        if (condition.TargetId is null || !watchtowerIds.Contains(condition.TargetId))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-target-watchtower",
                                $"Trigger '{trigger.Id}' references unknown watchtower '{condition.TargetId}'."));
                        }
                        break;
                    case TriggerConditionKind.DestructibleDestroyed:
                        if (condition.TargetId is null || !destructibleIds.Contains(condition.TargetId))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-target-destructible",
                                $"Trigger '{trigger.Id}' references unknown destructible '{condition.TargetId}'."));
                        }
                        break;
                    case TriggerConditionKind.TriggerFired:
                        if (condition.TargetId is null || !triggerIds.Contains(condition.TargetId))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-target-trigger",
                                $"Trigger '{trigger.Id}' references unknown trigger '{condition.TargetId}'."));
                        }
                        break;
                    case TriggerConditionKind.PlayerResources:
                        if (condition.ResourceKind is not null &&
                            !string.Equals(condition.ResourceKind, "loam", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(condition.ResourceKind, "lumen", StringComparison.OrdinalIgnoreCase))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-resource-kind",
                                $"Trigger '{trigger.Id}' references unknown resource kind '{condition.ResourceKind}'."));
                        }
                        break;
                }
            }

            foreach (var task in trigger.TaskList)
            {
                ValidateOwnerToken(trigger.Id, task.Owner, issues);
                ValidateAreaReference(trigger.Id, task.SourceAreaId, areaIds, issues);
                ValidateAreaReference(trigger.Id, task.TargetAreaId, areaIds, issues);
                ValidateAreaReference(trigger.Id, task.OrderTargetAreaId, areaIds, issues);
                if (task.UnitTypeId is not null && !catalog.Units.ContainsKey(task.UnitTypeId))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-unit-type",
                        $"Trigger '{trigger.Id}' references unknown unit '{task.UnitTypeId}'."));
                }

                if (task.BuildingTypeId is not null && !catalog.Buildings.ContainsKey(task.BuildingTypeId))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-building-type",
                        $"Trigger '{trigger.Id}' references unknown building '{task.BuildingTypeId}'."));
                }

                if (task.TargetTriggerId is not null && !triggerIds.Contains(task.TargetTriggerId))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-target-trigger",
                        $"Trigger '{trigger.Id}' references unknown trigger '{task.TargetTriggerId}'."));
                }

                if (task.VariableOp is not null &&
                    task.VariableOp is not ("set" or "add" or "sub"))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-variable-op",
                        $"Trigger '{trigger.Id}' has invalid variable operation '{task.VariableOp}'."));
                }

                if (task.PostSpawnOrder is not null &&
                    task.PostSpawnOrder is not ("attack_move" or "move" or "patrol" or "hold"))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-post-spawn-order",
                        $"Trigger '{trigger.Id}' has invalid post-spawn order '{task.PostSpawnOrder}'."));
                }

                if (task.KillMode is not null &&
                    (task.Kind == TriggerTaskKind.ModifyTerrain
                        ? task.KillMode is not ("rescue" or "kill")
                        : task.KillMode is not ("despawn" or "kill")))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-kill-mode",
                        $"Trigger '{trigger.Id}' has invalid kill mode '{task.KillMode}'."));
                }
            }
        }

        ValidateMetadataSymmetry(document, issues);
        ValidateV3Story(document, catalog, grid, issues, startSlots, areaIds, triggerIds);

        return new MapValidationReport(issues.All(issue => issue.Severity != MapValidationSeverity.Error), issues);
    }

    private static void ValidateV3Story(
        MapDocument document,
        MatchCatalog catalog,
        TerrainGrid grid,
        List<MapValidationIssue> issues,
        HashSet<int> startSlots,
        HashSet<string> areaIds,
        HashSet<string> triggerIds)
    {
        var isV3 = document.FormatVersion >= 3 || document.HasV3Content;
        if (!isV3)
        {
            return;
        }

        var layout = document.Metadata?.Layout;
        if (CampaignDoctrineModifiers.IsCompetitiveLayout(layout))
        {
            var hasCampaignOnly = document.Story is not null ||
                                  document.Objectives.Count > 0 ||
                                  document.CameraShots.Count > 0 ||
                                  document.StorySequences.Count > 0 ||
                                  document.StoryBarks.Count > 0 ||
                                  document.QuietZones.Count > 0 ||
                                  document.PlayerSlots.Any(slot => slot.Roster is not null);
            if (hasCampaignOnly)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "competitive-story-forbidden",
                    $"Campaign story/doctrine content is forbidden on competitive layout '{layout}'.",
                    new Vec2(document.Width * 0.5f, document.Height * 0.5f)));
            }
        }

        var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
        var objectiveList = document.Objectives;
        for (var index = 0; index < objectiveList.Count; index++)
        {
            var objective = objectiveList[index];
            if (string.IsNullOrWhiteSpace(objective.Id) || !objectiveIds.Add(objective.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "objective-id",
                    $"Objective id '{objective.Id}' is empty or duplicated."));
            }

            if (objective.AreaId is not null && !areaIds.Contains(objective.AreaId))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "objective-area-missing",
                    $"Objective '{objective.Id}' references unknown area '{objective.AreaId}'."));
            }

            if (objective.UnitTypeId is not null && !catalog.Units.ContainsKey(objective.UnitTypeId))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "objective-unit-type",
                    $"Objective '{objective.Id}' references unknown unit '{objective.UnitTypeId}'."));
            }

            if (objective.BuildingTypeId is not null && !catalog.Buildings.ContainsKey(objective.BuildingTypeId))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "objective-building-type",
                    $"Objective '{objective.Id}' references unknown building '{objective.BuildingTypeId}'."));
            }

            if (objective.UpgradeId is not null && !catalog.Upgrades.ContainsKey(objective.UpgradeId))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "objective-upgrade",
                    $"Objective '{objective.Id}' references unknown upgrade '{objective.UpgradeId}'."));
            }

            switch (objective.Kind)
            {
                case StoryObjectiveKind.SurviveTicks when objective.TargetTicks <= 0:
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "objective-target-ticks",
                        $"Objective '{objective.Id}' requires targetTicks > 0."));
                    break;
                case StoryObjectiveKind.KillEnemyUnits when objective.TargetCount <= 0:
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "objective-target-count",
                        $"Objective '{objective.Id}' requires targetCount > 0."));
                    break;
                case StoryObjectiveKind.Escort:
                    if (string.IsNullOrWhiteSpace(objective.UnitTypeId) || !catalog.Units.ContainsKey(objective.UnitTypeId!))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-escort-unit",
                            $"Objective '{objective.Id}' needs a valid unitType."));
                    }

                    if (objective.AreaId is null && !objective.HasRegion)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-region",
                            $"Objective '{objective.Id}' needs an areaId or region."));
                    }
                    break;
                case StoryObjectiveKind.Capture:
                    if (objective.TargetTicks <= 0)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-target-ticks",
                            $"Objective '{objective.Id}' requires targetTicks > 0."));
                    }

                    if (objective.AreaId is null && !objective.HasRegion)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-region",
                            $"Objective '{objective.Id}' needs an areaId or region."));
                    }
                    break;
                case StoryObjectiveKind.Boss:
                    if (string.IsNullOrWhiteSpace(objective.UnitTypeId) ||
                        !catalog.Units.ContainsKey(objective.UnitTypeId!))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-boss-unit",
                            $"Objective '{objective.Id}' needs a valid boss unitType."));
                    }
                    break;
                case StoryObjectiveKind.DestroyTaggedBuildings:
                case StoryObjectiveKind.DefendTaggedBuildings:
                    if (string.IsNullOrWhiteSpace(objective.TargetTag))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-target-tag",
                            $"Objective '{objective.Id}' needs targetTag."));
                    }

                    if (objective.Kind == StoryObjectiveKind.DefendTaggedBuildings && objective.TargetTicks <= 0)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-target-ticks",
                            $"Objective '{objective.Id}' requires targetTicks > 0."));
                    }
                    break;
                case StoryObjectiveKind.ReachArea:
                    if (objective.AreaId is null && !objective.HasRegion)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-region",
                            $"Objective '{objective.Id}' needs an areaId or region."));
                    }
                    break;
                case StoryObjectiveKind.ProtectTaggedUnits:
                    if (string.IsNullOrWhiteSpace(objective.TargetTag) && objective.TargetCount <= 0)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-protect-setup",
                            $"Objective '{objective.Id}' needs targetTag or targetCount."));
                    }
                    break;
                case StoryObjectiveKind.ProduceEntity:
                    if (objective.UnitTypeId is null && objective.BuildingTypeId is null && objective.UpgradeId is null)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-produce-setup",
                            $"Objective '{objective.Id}' needs unitType, buildingType or upgradeId."));
                    }
                    break;
                case StoryObjectiveKind.CustomCounter:
                    if (objective.TargetCount <= 0)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-counter-target",
                            $"Objective '{objective.Id}' requires targetCount > 0."));
                    }
                    break;
            }

            if (objective.Requires is { Count: > 0 })
            {
                foreach (var requirement in objective.Requires)
                {
                    if (!objectiveIds.Contains(requirement))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-requires-missing",
                            $"Objective '{objective.Id}' requires unknown objective '{requirement}'."));
                        continue;
                    }

                    var requiredIndex = objectiveList.ToList().FindIndex(candidate =>
                        string.Equals(candidate.Id, requirement, StringComparison.Ordinal));
                    if (requiredIndex >= index)
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "objective-requires-order",
                            $"Objective '{objective.Id}' requires '{requirement}', which must be an earlier objective."));
                    }
                }
            }
        }

        // Cycle detection across requires edges (also catches longer cycles that
        // forward-order checks would otherwise miss).
        bool HasCycle(string id, HashSet<string> visiting, HashSet<string> visited)
        {
            if (visiting.Contains(id))
            {
                return true;
            }

            if (!visited.Add(id))
            {
                return false;
            }

            var definition = objectiveList.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, id, StringComparison.Ordinal));
            if (definition?.Requires is null)
            {
                return false;
            }

            visiting.Add(id);
            foreach (var dependency in definition.Requires)
            {
                if (HasCycle(dependency, visiting, visited))
                {
                    return true;
                }
            }
            visiting.Remove(id);
            return false;
        }

        var visitedCycle = new HashSet<string>(StringComparer.Ordinal);
        if (objectiveList.Any(objective => HasCycle(objective.Id, new HashSet<string>(StringComparer.Ordinal), visitedCycle)))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "objective-requires-cycle",
                "Objective requires graph contains a cycle."));
        }

        // Custom counter writer validation.
        foreach (var objective in objectiveList.Where(candidate => candidate.Kind == StoryObjectiveKind.CustomCounter))
        {
            var variable = objective.VariableName ?? objective.Id;
            var writtenByTrigger = document.Triggers
                .SelectMany(trigger => trigger.TaskList)
                .Any(task =>
                    (task.Kind == TriggerTaskKind.UpdateObjectiveCounter &&
                     (string.Equals(task.TargetId, objective.Id, StringComparison.Ordinal) ||
                      string.Equals(task.TargetId, variable, StringComparison.Ordinal))) ||
                    (task.Kind == TriggerTaskKind.SetVariable &&
                     string.Equals(task.VariableName, variable, StringComparison.Ordinal)));
            var writtenBySequence = document.StorySequences
                .SelectMany(sequence => sequence.StepList)
                .Any(step =>
                    (step.Kind == StorySequenceStepKind.SetVariable &&
                     string.Equals(step.VariableName, variable, StringComparison.Ordinal)) ||
                    (step.Kind == StorySequenceStepKind.SetCampaignFlag &&
                     string.Equals(step.FlagName, variable, StringComparison.Ordinal)));
            if (!writtenByTrigger && !writtenBySequence)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "objective-counter-writer",
                    $"Custom counter objective '{objective.Id}' has no writer for variable '{variable}'."));
            }
        }

        ValidateStoryMetadata(document, catalog, objectiveIds, issues);
        ValidatePropsAndQuietZones(document, grid, issues);
        var knownUnitIds = new HashSet<string>(StringComparer.Ordinal);
        var knownTags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in document.PreplacedUnits)
        {
            if (!string.IsNullOrWhiteSpace(unit.Id)) knownUnitIds.Add(unit.Id);
            if (!string.IsNullOrWhiteSpace(unit.Tag)) knownTags.Add(unit.Tag!);
        }
        foreach (var trigger in document.Triggers)
        {
            foreach (var task in trigger.TaskList)
            {
                if (task.Kind == TriggerTaskKind.SpawnUnits)
                {
                    if (!string.IsNullOrWhiteSpace(task.Tag)) knownTags.Add(task.Tag!);
                    if (!string.IsNullOrWhiteSpace(task.TargetId)) knownTags.Add(task.TargetId!);
                }
            }
        }

        var cameraShotIds = ValidateCameraShots(document, areaIds, knownUnitIds, knownTags, issues);
        var quietZoneIds = document.QuietZones.Select(zone => zone.Id).ToHashSet(StringComparer.Ordinal);
        var sequenceIds = document.StorySequences.Select(sequence => sequence.Id).ToHashSet(StringComparer.Ordinal);
        var barkIds = document.StoryBarks.Select(bark => bark.Id).ToHashSet(StringComparer.Ordinal);
        var definedFlags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var outcome in document.Story?.OutcomeList ?? Array.Empty<StoryOutcomeDefinition>())
        {
            if (outcome.GrantLedgerFlags is null) continue;
            foreach (var flag in outcome.GrantLedgerFlags.Keys) definedFlags.Add(flag);
        }
        foreach (var sequence in document.StorySequences)
        {
            foreach (var step in sequence.StepList)
            {
                if (step.Kind == StorySequenceStepKind.SetCampaignFlag && !string.IsNullOrWhiteSpace(step.FlagName))
                {
                    definedFlags.Add(step.FlagName!);
                }
                if (step.Kind == StorySequenceStepKind.Choice && step.Options is not null)
                {
                    foreach (var option in step.Options)
                    {
                        if (option.SetCampaignFlag is { } assignment && !string.IsNullOrWhiteSpace(assignment.FlagName))
                        {
                            definedFlags.Add(assignment.FlagName);
                        }
                    }
                }
            }
        }
        foreach (var trigger in document.Triggers)
        {
            foreach (var task in trigger.TaskList)
            {
                if (task.Kind == TriggerTaskKind.SetCampaignFlag)
                {
                    var flag = task.VariableName ?? task.TargetId ?? task.Text;
                    if (!string.IsNullOrWhiteSpace(flag)) definedFlags.Add(flag!);
                }
            }
        }

        ValidateStorySequences(
            document,
            catalog,
            areaIds,
            objectiveIds,
            cameraShotIds,
            quietZoneIds,
            knownUnitIds,
            knownTags,
            issues);
        ValidateStoryBarks(document, issues);
        ValidateStoryTriggers(
            document,
            catalog,
            areaIds,
            objectiveIds,
            sequenceIds,
            cameraShotIds,
            quietZoneIds,
            barkIds,
            definedFlags,
            knownTags,
            issues);
        ValidateRoster(document, catalog, issues);
    }

    /// <summary>
    /// Campaign Ledger flags are namespaced (race.flag) and may be written by an
    /// earlier mission in the campaign chain rather than inside this map.
    /// </summary>
    private static bool IsPersistentLedgerFlagReference(string flag)
    {
        var dot = flag.IndexOf('.');
        return dot > 0 && dot < flag.Length - 1 &&
               flag[..dot] is "earthans" or "choir" or "rorgh" or "unwritten" or "finale" or "campaign";
    }

    private static void ValidateStoryMetadata(
        MapDocument document,
        MatchCatalog catalog,
        HashSet<string> objectiveIds,
        List<MapValidationIssue> issues)
    {
        var story = document.Story;
        if (story is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(story.MissionId))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error, "story-mission-id", "Story missionId must not be empty."));
        }

        if (string.IsNullOrWhiteSpace(story.Title))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Warning, "story-title", "Story title is empty."));
        }

        if (!string.IsNullOrWhiteSpace(story.Race) && !catalog.Races.ContainsKey(story.Race))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error, "story-race", $"Story references unknown race '{story.Race}'."));
        }

        if (!string.IsNullOrWhiteSpace(story.EnemyRace) && !catalog.Races.ContainsKey(story.EnemyRace))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error, "story-enemy-race", $"Story references unknown enemy race '{story.EnemyRace}'."));
        }

        if (story.AiDifficulty is not ("easy" or "normal" or "hard"))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "story-ai-difficulty",
                $"Story aiDifficulty '{story.AiDifficulty}' must be easy, normal or hard."));
        }

        if (story.EnemyAiCount < 1)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "story-enemy-ai-count",
                "Story enemyAiCount must be at least 1."));
        }

        if (story.ParTicks is not null && story.Mastery is not null &&
            story.ParTicks.Value != story.Mastery.ParTicks)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Warning,
                "story-par-ticks-mismatch",
                $"Story parTicks {story.ParTicks} disagrees with mastery.parTicks {story.Mastery.ParTicks}."));
        }

        foreach (var outcome in story.OutcomeList)
        {
            foreach (var objectiveId in outcome.RequirementIds)
            {
                if (objectiveIds.Count > 0 && !objectiveIds.Contains(objectiveId))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "story-outcome-objective",
                        $"Outcome '{outcome.Id}' requires unknown objective '{objectiveId}'."));
                }
            }

            if (outcome.GrantLedgerFlags is not null)
            {
                foreach (var flag in outcome.GrantLedgerFlags.Keys)
                {
                    if (string.IsNullOrWhiteSpace(flag))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "campaign-flag-empty",
                            $"Outcome '{outcome.Id}' has an empty ledger flag name."));
                    }
                }
            }
        }

        if (story.OutcomeList.Count > 0 &&
            story.OutcomeList.All(outcome => outcome.RequirementIds.Count > 0))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "story-outcome-fallback",
                "Story outcomes need a fallback outcome with no requiresObjectives."));
        }

        if (story.Subtitle is { Length: > 220 })
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Warning,
                "subtitle-length",
                $"Story subtitle is {story.Subtitle.Length} characters (recommended <= 220)."));
        }
    }

    private static void ValidatePropsAndQuietZones(
        MapDocument document,
        TerrainGrid grid,
        List<MapValidationIssue> issues)
    {
        var propIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var prop in document.Props)
        {
            if (string.IsNullOrWhiteSpace(prop.Id) || !propIds.Add(prop.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "prop-id",
                    $"Prop id '{prop.Id}' is empty or duplicated.",
                    prop.Position));
            }

            if (string.IsNullOrWhiteSpace(prop.PropKind))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "prop-kind",
                    $"Prop '{prop.Id}' has an empty propKind.",
                    prop.Position));
            }

            if (!IsFinite(prop.Position) || !grid.InBounds(GridGeometry.CellOf(prop.Position)))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "prop-out-of-bounds",
                    $"Prop '{prop.Id}' is off-map.",
                    prop.Position));
            }
        }

        var quietIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var zone in document.QuietZones)
        {
            if (string.IsNullOrWhiteSpace(zone.Id) || !quietIds.Add(zone.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "quiet-zone-id",
                    $"Quiet zone id '{zone.Id}' is empty or duplicated.",
                    zone.TargetPoint));
            }

            if (zone.Shape == MapAreaShape.Rect)
            {
                if (!IsFinite(zone.Min) || !IsFinite(zone.Max) ||
                    zone.Min.X >= zone.Max.X || zone.Min.Y >= zone.Max.Y ||
                    !grid.InBounds(GridGeometry.CellOf(zone.Min)) ||
                    !grid.InBounds(GridGeometry.CellOf(zone.Max)))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "quiet-zone-dimensions",
                        $"Quiet zone '{zone.Id}' has invalid rectangle bounds.",
                        zone.TargetPoint));
                }
            }
            else if (!IsFinite(zone.Center) || !float.IsFinite(zone.Radius) || zone.Radius <= 0f ||
                     !grid.InBounds(GridGeometry.CellOf(zone.Center)))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "quiet-zone-dimensions",
                    $"Quiet zone '{zone.Id}' needs a finite center inside the map and positive radius.",
                    zone.TargetPoint));
            }

            if (!float.IsFinite(zone.Severity) || zone.Severity < 0f || zone.Severity > 1f)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "quiet-zone-severity",
                    $"Quiet zone '{zone.Id}' severity must be between 0 and 1.",
                    zone.TargetPoint));
            }

            if (!float.IsFinite(zone.ExpandPerTick) || zone.ExpandPerTick < 0f)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "quiet-zone-expansion",
                    $"Quiet zone '{zone.Id}' expandPerTick must be non-negative.",
                    zone.TargetPoint));
            }
        }
    }

    private static HashSet<string> ValidateCameraShots(
        MapDocument document,
        HashSet<string> areaIds,
        HashSet<string> knownUnitIds,
        HashSet<string> knownTags,
        List<MapValidationIssue> issues)
    {
        var shotIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var shot in document.CameraShots)
        {
            if (string.IsNullOrWhiteSpace(shot.Id) || !shotIds.Add(shot.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "camera-shot-id",
                    $"Camera shot id '{shot.Id}' is empty or duplicated."));
            }
        }

        foreach (var shot in document.CameraShots)
        {
            if (shot.Mode is CameraShotMode.Spline or CameraShotMode.Dolly &&
                (shot.Keyframes is null || shot.Keyframes.Count < 2))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "camera-keyframes",
                    $"Camera shot '{shot.Id}' requires at least 2 keyframes for mode '{shot.Mode}'."));
            }

            if (shot.Mode is CameraShotMode.UnitPov or CameraShotMode.OverShoulder &&
                shot.Target is null)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "camera-target-required",
                    $"Camera shot '{shot.Id}' requires a unit/tag target for mode '{shot.Mode}'."));
            }

            ValidateCameraTarget(shot.Id, shot.Target, areaIds, knownUnitIds, knownTags, document, issues);
            ValidateCameraTarget(shot.Id, shot.LookAt, areaIds, knownUnitIds, knownTags, document, issues);

            if (shot.FallbackShotId is not null && !shotIds.Contains(shot.FallbackShotId))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "camera-fallback-missing",
                    $"Camera shot '{shot.Id}' references unknown fallback shot '{shot.FallbackShotId}'."));
            }

            if (shot.Keyframes is not null)
            {
                foreach (var frame in shot.Keyframes)
                {
                    if (!float.IsFinite(frame.T) || frame.T < 0f || frame.T > 1f ||
                        !float.IsFinite(frame.Fov) || frame.Fov <= 0f ||
                        !float.IsFinite(frame.Position.X) || !float.IsFinite(frame.Position.Y) || !float.IsFinite(frame.Position.Z) ||
                        !float.IsFinite(frame.LookAt.X) || !float.IsFinite(frame.LookAt.Y) || !float.IsFinite(frame.LookAt.Z))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Error,
                            "camera-keyframe-invalid",
                            $"Camera shot '{shot.Id}' has an invalid keyframe."));
                        break;
                    }
                }
            }
        }

        return shotIds;
    }

    private static void ValidateCameraTarget(
        string shotId,
        StoryCameraTarget? target,
        HashSet<string> areaIds,
        HashSet<string> knownUnitIds,
        HashSet<string> knownTags,
        MapDocument document,
        List<MapValidationIssue> issues)
    {
        if (target is null)
        {
            return;
        }

        switch (target.Kind)
        {
            case StoryCameraTargetKind.Unit:
                if (string.IsNullOrWhiteSpace(target.UnitId) ||
                    (!knownUnitIds.Contains(target.UnitId!) && !knownTags.Contains(target.UnitId!)))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "camera-target-missing",
                        $"Camera shot '{shotId}' targets unknown unit '{target.UnitId}'."));
                }
                break;
            case StoryCameraTargetKind.Tag:
                if (string.IsNullOrWhiteSpace(target.Tag) || !knownTags.Contains(target.Tag!))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "camera-target-missing",
                        $"Camera shot '{shotId}' targets unknown tag '{target.Tag}'."));
                }
                break;
            case StoryCameraTargetKind.Area:
                if (string.IsNullOrWhiteSpace(target.AreaId) || !areaIds.Contains(target.AreaId!))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "camera-target-missing",
                        $"Camera shot '{shotId}' targets unknown area '{target.AreaId}'."));
                }
                break;
            case StoryCameraTargetKind.Prop:
                if (string.IsNullOrWhiteSpace(target.PropId) ||
                    !document.Props.Any(prop => string.Equals(prop.Id, target.PropId, StringComparison.Ordinal)))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "camera-target-missing",
                        $"Camera shot '{shotId}' targets unknown prop '{target.PropId}'."));
                }
                break;
            case StoryCameraTargetKind.Point:
                if (target.Point is null || !IsFinite(target.Point.Value))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "camera-target-missing",
                        $"Camera shot '{shotId}' has an invalid point target."));
                }
                break;
        }
    }

    private static void ValidateStorySequences(
        MapDocument document,
        MatchCatalog catalog,
        HashSet<string> areaIds,
        HashSet<string> objectiveIds,
        HashSet<string> cameraShotIds,
        HashSet<string> quietZoneIds,
        HashSet<string> knownUnitIds,
        HashSet<string> knownTags,
        List<MapValidationIssue> issues)
    {
        var sequenceIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sequence in document.StorySequences)
        {
            if (string.IsNullOrWhiteSpace(sequence.Id) || !sequenceIds.Add(sequence.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "sequence-id",
                    $"Story sequence id '{sequence.Id}' is empty or duplicated."));
            }

            var maxTick = 0;
            var stepIndex = 0;
            foreach (var step in sequence.StepList)
            {
                maxTick = Math.Max(maxTick, Math.Max(0, step.AtTick) + Math.Max(0, step.DurationTicks));
                if (step.Condition is not null)
                {
                    ValidateStepCondition(sequence.Id, stepIndex, step.Condition, objectiveIds, issues);
                }

                switch (step.Kind)
                {
                    case StorySequenceStepKind.CameraShot:
                        if (string.IsNullOrWhiteSpace(step.ShotId) ||
                            !cameraShotIds.Contains(step.ShotId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "sequence-shot-missing",
                                $"Sequence '{sequence.Id}' step {stepIndex} references unknown camera shot '{step.ShotId}'."));
                        }
                        break;
                    case StorySequenceStepKind.UnitFace:
                    case StorySequenceStepKind.UnitAnimate:
                    case StorySequenceStepKind.UnitMovePath:
                    case StorySequenceStepKind.SetUnitInvulnerable:
                    case StorySequenceStepKind.TransferOwnership:
                        ValidateChoreographyTarget(
                            sequence.Id,
                            stepIndex,
                            step.TargetTag,
                            step.UnitId ?? step.TargetId,
                            knownUnitIds,
                            knownTags,
                            issues);
                        if (step.Kind == StorySequenceStepKind.UnitFace &&
                            !string.IsNullOrWhiteSpace(step.LookAtAreaId) &&
                            !areaIds.Contains(step.LookAtAreaId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "sequence-area-missing",
                                $"Sequence '{sequence.Id}' step {stepIndex} references unknown lookAtArea '{step.LookAtAreaId}'."));
                        }
                        break;
                    case StorySequenceStepKind.ObjectiveAdd:
                    case StorySequenceStepKind.ObjectiveComplete:
                    case StorySequenceStepKind.ObjectiveFail:
                    {
                        var objectiveId = step.ObjectiveId ?? step.TargetId;
                        if (string.IsNullOrWhiteSpace(objectiveId) || !objectiveIds.Contains(objectiveId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "sequence-objective-missing",
                                $"Sequence '{sequence.Id}' step {stepIndex} references unknown objective '{objectiveId}'."));
                        }
                        break;
                    }
                    case StorySequenceStepKind.SetCampaignFlag:
                    {
                        var flag = step.FlagName ?? step.VariableName;
                        if (string.IsNullOrWhiteSpace(flag))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "campaign-flag-missing",
                                $"Sequence '{sequence.Id}' step {stepIndex} setCampaignFlag needs a flag name."));
                        }
                        break;
                    }
                    case StorySequenceStepKind.UnlockRoster:
                        if (step.RosterIds is null || step.RosterIds.Count == 0)
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Warning,
                                "sequence-roster-empty",
                                $"Sequence '{sequence.Id}' step {stepIndex} unlockRoster has no ids."));
                        }
                        break;
                    case StorySequenceStepKind.ModifyTerrain:
                    {
                        var areaId = step.AreaId ?? step.TargetId;
                        if (string.IsNullOrWhiteSpace(areaId) || !areaIds.Contains(areaId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "sequence-area-missing",
                                $"Sequence '{sequence.Id}' step {stepIndex} modifyTerrain references unknown area '{areaId}'."));
                        }
                        break;
                    }
                    case StorySequenceStepKind.SetQuietZone:
                    {
                        var zoneId = step.QuietZoneId ?? step.TargetId;
                        if (string.IsNullOrWhiteSpace(zoneId) || !quietZoneIds.Contains(zoneId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "sequence-quiet-zone-missing",
                                $"Sequence '{sequence.Id}' step {stepIndex} references unknown quiet zone '{zoneId}'."));
                        }
                        break;
                    }
                    case StorySequenceStepKind.Dialogue:
                        if (step.Text is { Length: > 220 })
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Warning,
                                "subtitle-length",
                                $"Sequence '{sequence.Id}' step {stepIndex} dialogue is {step.Text.Length} characters (recommended <= 220)."));
                        }
                        break;
                    case StorySequenceStepKind.Choice:
                        if (step.Options is { Count: > 0 })
                        {
                            foreach (var option in step.Options)
                            {
                                if (option.SetCampaignFlag is null && option.JumpToSequenceId is not null &&
                                    !sequenceIds.Contains(option.JumpToSequenceId) &&
                                    !document.StorySequences.Any(candidate => candidate.Id == option.JumpToSequenceId))
                                {
                                    issues.Add(new MapValidationIssue(
                                        MapValidationSeverity.Warning,
                                        "sequence-choice-jump",
                                        $"Sequence '{sequence.Id}' choice option '{option.Id}' jumps to unknown sequence '{option.JumpToSequenceId}'."));
                                }
                            }
                        }
                        break;
                }

                stepIndex++;
            }

            if (sequence.LockInput && !sequence.Skippable && maxTick > 150)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Warning,
                    "sequence-lock-long",
                    $"Sequence '{sequence.Id}' locks input for {maxTick} ticks and cannot be skipped."));
            }
        }
    }

    private static void ValidateStepCondition(
        string sequenceId,
        int stepIndex,
        StoryStepCondition condition,
        HashSet<string> objectiveIds,
        List<MapValidationIssue> issues)
    {
        switch (condition.Kind)
        {
            case StoryStepConditionKind.IfObjectiveState:
            {
                var id = condition.ObjectiveId ?? condition.VariableName;
                if (string.IsNullOrWhiteSpace(id) || (objectiveIds.Count > 0 && !objectiveIds.Contains(id!)))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "sequence-condition-objective",
                        $"Sequence '{sequenceId}' step {stepIndex} condition references unknown objective '{id}'."));
                }
                break;
            }
            case StoryStepConditionKind.IfVariable:
                if (string.IsNullOrWhiteSpace(condition.VariableName))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "sequence-condition-variable",
                        $"Sequence '{sequenceId}' step {stepIndex} ifVariable needs variableName."));
                }
                break;
            case StoryStepConditionKind.IfCampaignFlag:
                if (string.IsNullOrWhiteSpace(condition.FlagName ?? condition.VariableName))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "campaign-flag-missing",
                        $"Sequence '{sequenceId}' step {stepIndex} ifCampaignFlag needs a flag name."));
                }
                break;
        }
    }

    private static void ValidateChoreographyTarget(
        string sequenceId,
        int stepIndex,
        string? tag,
        string? unitId,
        HashSet<string> knownUnitIds,
        HashSet<string> knownTags,
        List<MapValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(tag) && string.IsNullOrWhiteSpace(unitId))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "choreography-target-missing",
                $"Sequence '{sequenceId}' step {stepIndex} needs targetTag or unitId."));
            return;
        }

        if (!string.IsNullOrWhiteSpace(tag) && !knownTags.Contains(tag!))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "choreography-target-missing",
                $"Sequence '{sequenceId}' step {stepIndex} targets unknown tag '{tag}'."));
        }

        if (!string.IsNullOrWhiteSpace(unitId) &&
            !knownUnitIds.Contains(unitId!) &&
            !knownTags.Contains(unitId!) &&
            !int.TryParse(unitId, out _))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "choreography-target-missing",
                $"Sequence '{sequenceId}' step {stepIndex} targets unknown unit '{unitId}'."));
        }
    }

    private static void ValidateStoryBarks(MapDocument document, List<MapValidationIssue> issues)
    {
        var barkIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var bark in document.StoryBarks)
        {
            if (string.IsNullOrWhiteSpace(bark.Id) || !barkIds.Add(bark.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "bark-id",
                    $"Bark id '{bark.Id}' is empty or duplicated."));
            }

            if (bark.Text is { Length: > 220 })
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Warning,
                    "subtitle-length",
                    $"Bark '{bark.Id}' text is {bark.Text.Length} characters (recommended <= 220)."));
            }

            if (bark.DurationTicks <= 0 || bark.MaxPlays < 0 || bark.CooldownTicks < 0)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "bark-values",
                    $"Bark '{bark.Id}' has invalid duration/cooldown/maxPlays."));
            }
        }
    }

    private static void ValidateStoryTriggers(
        MapDocument document,
        MatchCatalog catalog,
        HashSet<string> areaIds,
        HashSet<string> objectiveIds,
        HashSet<string> sequenceIds,
        HashSet<string> cameraShotIds,
        HashSet<string> quietZoneIds,
        HashSet<string> barkIds,
        HashSet<string> definedFlags,
        HashSet<string> knownTags,
        List<MapValidationIssue> issues)
    {
        foreach (var trigger in document.Triggers)
        {
            foreach (var condition in trigger.ConditionList)
            {
                switch (condition.Kind)
                {
                    case TriggerConditionKind.ObjectiveState:
                        if (string.IsNullOrWhiteSpace(condition.TargetId) || !objectiveIds.Contains(condition.TargetId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-objective-missing",
                                $"Trigger '{trigger.Id}' references unknown objective '{condition.TargetId}'."));
                        }
                        break;
                    case TriggerConditionKind.StorySequenceFinished:
                        if (string.IsNullOrWhiteSpace(condition.TargetId) ||
                            !document.StorySequences.Any(sequence => sequence.Id == condition.TargetId))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-sequence-missing",
                                $"Trigger '{trigger.Id}' references unknown sequence '{condition.TargetId}'."));
                        }
                        break;
                    case TriggerConditionKind.QuietZoneState:
                        if (string.IsNullOrWhiteSpace(condition.TargetId) || !quietZoneIds.Contains(condition.TargetId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-quiet-zone-missing",
                                $"Trigger '{trigger.Id}' references unknown quiet zone '{condition.TargetId}'."));
                        }
                        break;
                    case TriggerConditionKind.CampaignFlagCompare:
                    {
                        var flag = condition.VariableName ?? condition.TargetId;
                        if (string.IsNullOrWhiteSpace(flag))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "campaign-flag-missing",
                                $"Trigger '{trigger.Id}' campaign_flag_compare needs variableName."));
                        }
                        else if (!definedFlags.Contains(flag!) &&
                                 !IsPersistentLedgerFlagReference(flag!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "campaign-flag-unknown",
                                $"Trigger '{trigger.Id}' references campaign flag '{flag}' that is never set."));
                        }
                        break;
                    }
                    case TriggerConditionKind.DifficultyCompare:
                        if (!string.IsNullOrWhiteSpace(condition.StateToken) &&
                            condition.StateToken!.Replace("_", string.Empty).ToLowerInvariant() is not
                                ("story" or "standard" or "veteran" or "master"))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-difficulty-token",
                                $"Trigger '{trigger.Id}' has invalid difficulty token '{condition.StateToken}'."));
                        }
                        break;
                }
            }

            foreach (var task in trigger.TaskList)
            {
                switch (task.Kind)
                {
                    case TriggerTaskKind.PlayStorySequence:
                        if (string.IsNullOrWhiteSpace(task.TargetId) || !sequenceIds.Contains(task.TargetId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-sequence-missing",
                                $"Trigger '{trigger.Id}' references unknown story sequence '{task.TargetId}'."));
                        }
                        break;
                    case TriggerTaskKind.CameraShot:
                        if (string.IsNullOrWhiteSpace(task.TargetId) || !cameraShotIds.Contains(task.TargetId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-camera-shot-missing",
                                $"Trigger '{trigger.Id}' references unknown camera shot '{task.TargetId}'."));
                        }
                        break;
                    case TriggerTaskKind.PlayBark:
                        if (!string.IsNullOrWhiteSpace(task.TargetId) && !barkIds.Contains(task.TargetId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-bark-missing",
                                $"Trigger '{trigger.Id}' references unknown bark '{task.TargetId}'."));
                        }
                        break;
                    case TriggerTaskKind.AddObjective:
                    case TriggerTaskKind.CompleteObjective:
                    case TriggerTaskKind.FailObjective:
                    case TriggerTaskKind.UpdateObjectiveCounter:
                    {
                        var objectiveId = task.TargetId ?? task.Text;
                        if (string.IsNullOrWhiteSpace(objectiveId) || !objectiveIds.Contains(objectiveId!))
                        {
                            // update_objective_counter also accepts a variable name.
                            if (!(task.Kind == TriggerTaskKind.UpdateObjectiveCounter &&
                                  document.Objectives.Any(objective =>
                                      string.Equals(objective.VariableName, objectiveId, StringComparison.Ordinal))))
                            {
                                issues.Add(new MapValidationIssue(
                                    MapValidationSeverity.Error,
                                    "trigger-objective-missing",
                                    $"Trigger '{trigger.Id}' references unknown objective '{objectiveId}'."));
                            }
                        }
                        break;
                    }
                    case TriggerTaskKind.ChoreographUnits:
                        if (!string.IsNullOrWhiteSpace(task.Tag) && !knownTags.Contains(task.Tag!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "choreography-target-missing",
                                $"Trigger '{trigger.Id}' choreographs unknown tag '{task.Tag}'."));
                        }
                        if (task.UnitTypeId is not null && !catalog.Units.ContainsKey(task.UnitTypeId))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-unit-type",
                                $"Trigger '{trigger.Id}' references unknown unit '{task.UnitTypeId}'."));
                        }
                        if (task.StateToken is not null &&
                            task.StateToken.ToLowerInvariant() is not
                                ("face" or "animate" or "move_path" or "set_invulnerable" or "transfer_ownership"))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "choreography-state",
                                $"Trigger '{trigger.Id}' has invalid choreograph state '{task.StateToken}'."));
                        }
                        break;
                    case TriggerTaskKind.UnlockRoster:
                        if (task.StateToken is not null &&
                            task.StateToken.ToLowerInvariant() is not ("units" or "buildings" or "upgrades" or "addons"))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-roster-kind",
                                $"Trigger '{trigger.Id}' has invalid rosterKind '{task.StateToken}'."));
                        }
                        if ((task.Ids is null || task.Ids.Count == 0) && string.IsNullOrWhiteSpace(task.TargetId))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-roster-ids",
                                $"Trigger '{trigger.Id}' unlock_roster needs ids."));
                        }
                        break;
                    case TriggerTaskKind.SetCampaignFlag:
                    {
                        var flag = task.VariableName ?? task.TargetId ?? task.Text;
                        if (string.IsNullOrWhiteSpace(flag))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "campaign-flag-missing",
                                $"Trigger '{trigger.Id}' set_campaign_flag needs a flag name."));
                        }
                        break;
                    }
                    case TriggerTaskKind.ModifyTerrain:
                    {
                        var areaId = task.TargetAreaId ?? task.TargetId;
                        if (string.IsNullOrWhiteSpace(areaId) || !areaIds.Contains(areaId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-area-missing",
                                $"Trigger '{trigger.Id}' modify_terrain references unknown area '{areaId}'."));
                        }
                        if (task.StateToken is not null &&
                            task.StateToken.ToLowerInvariant() is not
                                ("land" or "bridge" or "shallow" or "deep" or "cliff" or "shallow_water" or "deep_water"))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-terrain-kind",
                                $"Trigger '{trigger.Id}' has invalid terrain kind '{task.StateToken}'."));
                        }
                        break;
                    }
                    case TriggerTaskKind.SetQuietZone:
                        if (string.IsNullOrWhiteSpace(task.TargetId) || !quietZoneIds.Contains(task.TargetId!))
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Error,
                                "trigger-quiet-zone-missing",
                                $"Trigger '{trigger.Id}' references unknown quiet zone '{task.TargetId}'."));
                        }
                        break;
                    case TriggerTaskKind.ShowDialogue:
                    case TriggerTaskKind.ShowMessage:
                        if (task.Text is { Length: > 220 })
                        {
                            issues.Add(new MapValidationIssue(
                                MapValidationSeverity.Warning,
                                "subtitle-length",
                                $"Trigger '{trigger.Id}' dialogue is {task.Text.Length} characters (recommended <= 220)."));
                        }
                        break;
                }
            }
        }
    }

    private static void ValidateRoster(
        MapDocument document,
        MatchCatalog catalog,
        List<MapValidationIssue> issues)
    {
        foreach (var slot in document.PlayerSlots)
        {
            var roster = slot.Roster;
            if (roster is null)
            {
                continue;
            }

            var raceId = slot.DefaultRace;
            foreach (var unitId in roster.Units ?? Array.Empty<string>())
            {
                if (!catalog.Units.TryGetValue(unitId, out var unit))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-unit-unknown",
                        $"Player slot {slot.Slot} roster references unknown unit '{unitId}'."));
                    continue;
                }

                if (raceId is not null && !string.Equals(unit.RaceId, raceId, StringComparison.Ordinal))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-unit-race",
                        $"Player slot {slot.Slot} roster unit '{unitId}' belongs to race '{unit.RaceId}', not '{raceId}'."));
                }
            }

            foreach (var buildingId in roster.Buildings ?? Array.Empty<string>())
            {
                if (!catalog.Buildings.TryGetValue(buildingId, out var building))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-building-unknown",
                        $"Player slot {slot.Slot} roster references unknown building '{buildingId}'."));
                    continue;
                }

                if (raceId is not null && !string.Equals(building.RaceId, raceId, StringComparison.Ordinal))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-building-race",
                        $"Player slot {slot.Slot} roster building '{buildingId}' belongs to race '{building.RaceId}', not '{raceId}'."));
                }
            }

            foreach (var upgradeId in roster.Upgrades ?? Array.Empty<string>())
            {
                if (!catalog.Upgrades.TryGetValue(upgradeId, out var upgrade))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-upgrade-unknown",
                        $"Player slot {slot.Slot} roster references unknown upgrade '{upgradeId}'."));
                    continue;
                }

                if (raceId is not null && !string.Equals(upgrade.RaceId, raceId, StringComparison.Ordinal))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-upgrade-race",
                        $"Player slot {slot.Slot} roster upgrade '{upgradeId}' belongs to race '{upgrade.RaceId}', not '{raceId}'."));
                }
            }

            foreach (var addonId in roster.Addons ?? Array.Empty<string>())
            {
                if (!catalog.Addons.TryGetValue(addonId, out var addon))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-addon-unknown",
                        $"Player slot {slot.Slot} roster references unknown addon '{addonId}'."));
                    continue;
                }

                if (raceId is not null && !string.Equals(addon.RaceId, raceId, StringComparison.Ordinal))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "roster-addon-race",
                        $"Player slot {slot.Slot} roster addon '{addonId}' belongs to race '{addon.RaceId}', not '{raceId}'."));
                }
            }

            if (roster.Units is { Count: > 0 })
            {
                foreach (var unitId in roster.Units)
                {
                    var producers = catalog.Buildings.Values
                        .Where(building => building.Trains.Contains(unitId, StringComparer.Ordinal))
                        .ToArray();
                    if (producers.Length == 0)
                    {
                        continue;
                    }

                    if (roster.Buildings is not null &&
                        !producers.Any(building => roster.Buildings.Contains(building.Id, StringComparer.Ordinal)) &&
                        !document.PreplacedBuildings.Any(building =>
                            producers.Any(producer => producer.Id == building.BuildingTypeId && building.OwnerSlot == slot.Slot)))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Warning,
                            "roster-producer",
                            $"Player slot {slot.Slot} allows unit '{unitId}' but no allowed producer building trains it."));
                    }
                }
            }

            if (roster.Buildings is { Count: > 0 })
            {
                var allowedIds = roster.Buildings;
                foreach (var buildingId in allowedIds)
                {
                    if (!catalog.Buildings.TryGetValue(buildingId, out var building) ||
                        building.RequiresBuildingId is null)
                    {
                        continue;
                    }

                    if (!allowedIds.Contains(building.RequiresBuildingId, StringComparer.Ordinal) &&
                        !document.PreplacedBuildings.Any(placed =>
                            placed.OwnerSlot == slot.Slot &&
                            placed.BuildingTypeId == building.RequiresBuildingId))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Warning,
                            "roster-building-prerequisite",
                            $"Player slot {slot.Slot} roster building '{buildingId}' requires '{building.RequiresBuildingId}', which is not allowed."));
                    }
                }

                bool HasOtherCanopySource(string buildingId) =>
                    allowedIds.Any(id => !string.Equals(id, buildingId, StringComparison.Ordinal) &&
                                         catalog.Buildings.TryGetValue(id, out var definition) &&
                                         (definition.CanopyRadius >= 5f || definition.Role == BuildingRole.Headquarters)) ||
                    document.PreplacedBuildings.Any(placed =>
                        placed.OwnerSlot == slot.Slot &&
                        catalog.Buildings.TryGetValue(placed.BuildingTypeId, out var placedDef) &&
                        (placedDef.CanopyRadius >= 5f || placedDef.Role == BuildingRole.Headquarters));
                bool HasOtherProcessionSource(string buildingId) =>
                    allowedIds.Any(id => !string.Equals(id, buildingId, StringComparison.Ordinal) &&
                                         catalog.Buildings.TryGetValue(id, out var definition) &&
                                         definition.ProcessionRadius >= 7f) ||
                    document.PreplacedBuildings.Any(placed =>
                        placed.OwnerSlot == slot.Slot &&
                        catalog.Buildings.TryGetValue(placed.BuildingTypeId, out var placedDef) &&
                        placedDef.ProcessionRadius >= 7f);

                foreach (var buildingId in allowedIds)
                {
                    if (!catalog.Buildings.TryGetValue(buildingId, out var building))
                    {
                        continue;
                    }

                    if (building.RequiresCanopy && !HasOtherCanopySource(buildingId))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Warning,
                            "roster-canopy",
                            $"Player slot {slot.Slot} roster allows '{buildingId}' which requires Living Canopy but no allowed building projects canopy."));
                    }

                    if (building.RequiresProcessionPower && !HasOtherProcessionSource(buildingId))
                    {
                        issues.Add(new MapValidationIssue(
                            MapValidationSeverity.Warning,
                            "roster-relay",
                            $"Player slot {slot.Slot} roster allows '{buildingId}' which requires Procession power but no allowed Relay/Reliquary is present."));
                    }
                }
            }
        }
    }

    private static void ValidateLandPoint(
        TerrainGrid grid,
        Vec2 point,
        string label,
        string codePrefix,
        List<MapValidationIssue> issues)
    {
        if (!IsFinite(point))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                $"{codePrefix}-invalid",
                $"{label} has a non-finite position.",
                point));
            return;
        }

        var cell = GridGeometry.CellOf(point);
        if (!grid.InBounds(cell))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                $"{codePrefix}-out-of-bounds",
                $"{label} at {point} is off-map.",
                point));
            return;
        }

        if (grid[cell] != TerrainKind.Land)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                $"{codePrefix}-not-land",
                $"{label} at {point} must sit on land.",
                point));
        }
    }

    private static void ValidateElevationAndRamps(
        MapDocument document,
        TerrainGrid grid,
        List<MapValidationIssue> issues)
    {
        var visitedRamps = new bool[document.Width * document.Height];
        for (var y = 0; y < document.Height; y++)
        {
            for (var x = 0; x < document.Width; x++)
            {
                var index = y * document.Width + x;
                var cell = new GridPos(x, y);
                var terrain = document.Cells[index];
                var level = document.Elevation[index];
                var ramp = document.Ramps[index];
                if (terrain != TerrainKind.Land && (level != 0 || ramp))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "elevation-not-land",
                        $"Elevation/ramp at ({x},{y}) must sit on land.",
                        GridGeometry.CellCenter(cell)));
                    continue;
                }

                if (!ramp || visitedRamps[index])
                {
                    continue;
                }

                // Validate a connected ramp run: it must either bridge a one-tier
                // step somewhere along the run, or sit along a map edge / non-land
                // boundary (cliffside and shoreline ramps in existing maps).
                var queue = new Queue<GridPos>();
                queue.Enqueue(cell);
                visitedRamps[index] = true;
                var bridgesTier = false;
                var boundaryRamp = false;
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    var currentIndex = current.Y * document.Width + current.X;
                    var currentLevel = document.Elevation[currentIndex];
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var next = new GridPos(current.X + dx, current.Y + dy);
                        if (!grid.InBounds(next))
                        {
                            boundaryRamp = true;
                            continue;
                        }

                        var nextIndex = next.Y * document.Width + next.X;
                        if (document.Cells[nextIndex] != TerrainKind.Land)
                        {
                            boundaryRamp = true;
                            continue;
                        }

                        if (document.Ramps[nextIndex])
                        {
                            if (!visitedRamps[nextIndex])
                            {
                                visitedRamps[nextIndex] = true;
                                queue.Enqueue(next);
                            }

                            continue;
                        }

                        if (Math.Abs(document.Elevation[nextIndex] - currentLevel) == 1)
                        {
                            bridgesTier = true;
                        }
                    }
                }

                if (!bridgesTier && !boundaryRamp)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "ramp-invalid",
                        $"Ramp at ({x},{y}) must bridge adjacent land tiers differing by exactly one.",
                        GridGeometry.CellCenter(cell)));
                }
            }
        }
    }

    private static void ValidateConnectivity(
        MapDocument document,
        TerrainGrid grid,
        MovementTable table,
        List<MapValidationIssue> issues)
    {
        var origin = GridGeometry.CellOf(document.Starts[0].Center);
        if (!grid.InBounds(origin))
        {
            return;
        }

        var reachable = new bool[document.Width * document.Height];
        var queue = new Queue<GridPos>();
        reachable[grid.Index(origin)] = true;
        queue.Enqueue(origin);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var next in new[]
                     {
                         new GridPos(current.X + 1, current.Y),
                         new GridPos(current.X - 1, current.Y),
                         new GridPos(current.X, current.Y + 1),
                         new GridPos(current.X, current.Y - 1)
                     })
            {
                if (!grid.InBounds(next) ||
                    reachable[grid.Index(next)] ||
                    !grid.IsPassable(next, MovementClass.Terrestrial, table) ||
                    !grid.CanTraverse(current, next, MovementClass.Terrestrial))
                {
                    continue;
                }

                reachable[grid.Index(next)] = true;
                queue.Enqueue(next);
            }
        }

        foreach (var start in document.Starts)
        {
            if (!IsFinite(start.Center) || !InBounds(document, start.Center))
            {
                continue;
            }

            var cell = GridGeometry.CellOf(start.Center);
            if (!reachable[grid.Index(cell)])
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "connectivity",
                    $"Start slot {start.Slot} is not Terrestrial-reachable from slot {document.Starts[0].Slot}.",
                    start.Center));
            }
        }

        foreach (var node in document.Nodes)
        {
            if (!IsFinite(node.Position) || !InBounds(document, node.Position))
            {
                continue;
            }

            var cell = GridGeometry.CellOf(node.Position);
            if (!reachable[grid.Index(cell)])
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "connectivity",
                    $"Resource node at {node.Position} is not Terrestrial-reachable.",
                    node.Position));
            }
        }
    }

    private static void ValidateHeadquarters(
        MapDocument document,
        TerrainGrid grid,
        MatchCatalog catalog,
        List<MapValidationIssue> issues)
    {
        var occupiedStarts = new List<Vec2>();
        foreach (var start in document.Starts)
        {
            if (!IsFinite(start.Center) || !InBounds(document, start.Center))
            {
                continue;
            }

            var slot = document.PlayerSlots.FirstOrDefault(candidate => candidate.Slot == start.Slot);
            if (slot is { SpawnDefaultHeadquarters: false })
            {
                continue;
            }

            var raceId = slot?.DefaultRace ?? "earthans";
            if (!catalog.Races.ContainsKey(raceId))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "headquarters-race",
                    $"Start slot {start.Slot} references unknown race '{raceId}'.",
                    start.Center));
                continue;
            }

            var hq = catalog.GetBuildingsForRace(raceId)
                .FirstOrDefault(building => building.Role == BuildingRole.Headquarters);
            if (hq is null)
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "headquarters-definition",
                    $"Race '{raceId}' has no headquarters building.",
                    start.Center));
                continue;
            }

            var cell = GridGeometry.CellOf(start.Center);
            var expectedLevel = grid.GetElevation(cell);
            if (!IsLandFootprint(grid, start.Center, hq.Radius, expectedLevel))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "headquarters-placement",
                    $"Headquarters for start slot {start.Slot} at {start.Center} cannot be placed on a flat land footprint.",
                    start.Center));
            }

            foreach (var node in document.Nodes)
            {
                var minDistance = hq.Radius + ResourceNodeFootprintRadius;
                if (Vec2.DistanceSquared(start.Center, node.Position) < minDistance * minDistance)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "headquarters-placement",
                        $"Headquarters for start slot {start.Slot} overlaps a resource node at {node.Position}.",
                        start.Center));
                    break;
                }
            }

            foreach (var other in occupiedStarts)
            {
                var minDistance = hq.Radius * 2f + 0.1f;
                if (Vec2.DistanceSquared(start.Center, other) < minDistance * minDistance)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "headquarters-placement",
                        $"Headquarters for start slot {start.Slot} overlaps another start at {other}.",
                        start.Center));
                    break;
                }
            }

            occupiedStarts.Add(start.Center);
        }
    }

    private static void ValidatePreplacedEntities(
        MapDocument document,
        TerrainGrid grid,
        MatchCatalog catalog,
        MovementTable table,
        HashSet<int> startSlots,
        List<MapValidationIssue> issues)
    {
        var unitIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var unit in document.PreplacedUnits)
        {
            if (string.IsNullOrWhiteSpace(unit.Id) || !unitIds.Add(unit.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-unit-id",
                    $"Pre-placed unit id '{unit.Id}' is empty or duplicated.",
                    unit.Position));
            }

            if (!startSlots.Contains(unit.OwnerSlot) &&
                !(document.FormatVersion >= 3 &&
                  document.PlayerSlots.Any(slot => slot.Slot == unit.OwnerSlot)))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-unit-owner",
                    $"Pre-placed unit '{unit.Id}' owner slot {unit.OwnerSlot} has no start location.",
                    unit.Position));
            }

            if (unit.InitialOrder is not ("idle" or "hold"))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-unit-order",
                    $"Pre-placed unit '{unit.Id}' has invalid initial order '{unit.InitialOrder}'.",
                    unit.Position));
            }

            if (!catalog.Units.TryGetValue(unit.UnitTypeId, out var definition))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-unit-type",
                    $"Pre-placed unit '{unit.Id}' references unknown unit '{unit.UnitTypeId}'.",
                    unit.Position));
                ValidateLandPoint(grid, unit.Position, $"Pre-placed unit '{unit.Id}'", "preplaced-unit", issues);
                continue;
            }

            if (!IsFinite(unit.Position))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-unit-out-of-bounds",
                    $"Pre-placed unit '{unit.Id}' has a non-finite position.",
                    unit.Position));
                continue;
            }

            var cell = GridGeometry.CellOf(unit.Position);
            if (!grid.InBounds(cell))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-unit-out-of-bounds",
                    $"Pre-placed unit '{unit.Id}' is off-map.",
                    unit.Position));
                continue;
            }

            if (!grid.IsPassable(cell, definition.MovementClass, table))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-unit-terrain",
                    $"Pre-placed unit '{unit.Id}' at {unit.Position} is on impassable terrain for {definition.MovementClass}.",
                    unit.Position));
            }
        }

        var buildingIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var building in document.PreplacedBuildings)
        {
            if (string.IsNullOrWhiteSpace(building.Id) || !buildingIds.Add(building.Id))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-building-id",
                    $"Pre-placed building id '{building.Id}' is empty or duplicated.",
                    building.Position));
            }

            if (!startSlots.Contains(building.OwnerSlot) &&
                !(document.FormatVersion >= 3 &&
                  document.PlayerSlots.Any(slot => slot.Slot == building.OwnerSlot)))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-building-owner",
                    $"Pre-placed building '{building.Id}' owner slot {building.OwnerSlot} has no start location.",
                    building.Position));
            }

            if (!catalog.Buildings.TryGetValue(building.BuildingTypeId, out var definition))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-building-type",
                    $"Pre-placed building '{building.Id}' references unknown building '{building.BuildingTypeId}'.",
                    building.Position));
                ValidateLandPoint(grid, building.Position, $"Pre-placed building '{building.Id}'", "preplaced-building", issues);
                continue;
            }

            if (!IsFinite(building.Position))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-building-out-of-bounds",
                    $"Pre-placed building '{building.Id}' has a non-finite position.",
                    building.Position));
                continue;
            }

            var cell = GridGeometry.CellOf(building.Position);
            if (!grid.InBounds(cell))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-building-out-of-bounds",
                    $"Pre-placed building '{building.Id}' is off-map.",
                    building.Position));
                continue;
            }

            var level = grid.GetElevation(cell);
            if (!IsLandFootprint(grid, building.Position, definition.Radius, level))
            {
                issues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "preplaced-building-footprint",
                    $"Pre-placed building '{building.Id}' must sit on flat same-elevation land.",
                    building.Position));
            }
        }
    }

    private static void ValidateOwnerToken(string triggerId, string owner, List<MapValidationIssue> issues)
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

        issues.Add(new MapValidationIssue(
            MapValidationSeverity.Error,
            "trigger-owner-token",
            $"Trigger '{triggerId}' has invalid owner token '{owner}'."));
    }

    private static void ValidateAreaReference(
        string triggerId,
        string? areaId,
        HashSet<string> areaIds,
        List<MapValidationIssue> issues)
    {
        if (areaId is not null && !areaIds.Contains(areaId))
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "trigger-area-missing",
                $"Trigger '{triggerId}' references unknown area '{areaId}'."));
        }
    }

    private static void ValidateMetadataSymmetry(MapDocument document, List<MapValidationIssue> issues)
    {
        var metadata = document.Metadata;
        if (metadata is null)
        {
            return;
        }

        if (string.Equals(metadata.Symmetry, "rotational_90", StringComparison.OrdinalIgnoreCase) &&
            MapSymmetry.GetWarning(document.Width, document.Height, MapSymmetryMode.Rotational90) is { } warning)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Warning,
                "symmetry-90-non-square",
                warning,
                new Vec2(document.Width * 0.5f, document.Height * 0.5f)));
        }

        MapSymmetryMode mode;
        if (string.Equals(metadata.Layout, "competitive", StringComparison.Ordinal))
        {
            mode = MapSymmetryMode.Rotational180;
        }
        else if (string.Equals(metadata.Layout, "pve_4p", StringComparison.Ordinal))
        {
            mode = MapSymmetryMode.Rotational90;
        }
        else
        {
            return;
        }

        var terrainSymmetric = true;
        var elevationSymmetric = true;
        Vec2? terrainFocus = null;
        Vec2? elevationFocus = null;
        for (var y = 0; y < document.Height && (terrainSymmetric || elevationSymmetric); y++)
        {
            for (var x = 0; x < document.Width && (terrainSymmetric || elevationSymmetric); x++)
            {
                var cell = new GridPos(x, y);
                var index = y * document.Width + x;
                foreach (var other in MapSymmetry.ExpandCell(cell, document.Width, document.Height, mode))
                {
                    var otherIndex = other.Y * document.Width + other.X;
                    if (terrainSymmetric && document.Cells[index] != document.Cells[otherIndex])
                    {
                        terrainSymmetric = false;
                        terrainFocus = GridGeometry.CellCenter(cell);
                    }

                    if (elevationSymmetric &&
                        (document.Elevation[index] != document.Elevation[otherIndex] ||
                         document.Ramps[index] != document.Ramps[otherIndex]))
                    {
                        elevationSymmetric = false;
                        elevationFocus = GridGeometry.CellCenter(cell);
                    }
                }
            }
        }

        if (!terrainSymmetric)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "symmetry-terrain",
                "Map terrain is not rotationally symmetric as declared by metadata.",
                terrainFocus));
        }

        if (!elevationSymmetric)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "symmetry-elevation",
                "Map elevation layer is not rotationally symmetric as declared by metadata.",
                elevationFocus));
        }

        bool HasPoint(IEnumerable<Vec2> points, Vec2 target) =>
            points.Any(point => Vec2.Distance(point, target) <= 0.05f);

        var startPoints = document.Starts.Select(start => start.Center).ToArray();
        foreach (var start in document.Starts)
        {
            foreach (var mirrored in MapSymmetry.ExpandPoint(start.Center, document.Width, document.Height, mode))
            {
                if (!HasPoint(startPoints, mirrored))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "symmetry-starts",
                        $"Start slot {start.Slot} at {start.Center} has no symmetric counterpart.",
                        start.Center));
                    break;
                }
            }
        }

        foreach (var node in document.Nodes)
        {
            foreach (var mirrored in MapSymmetry.ExpandPoint(node.Position, document.Width, document.Height, mode))
            {
                var found = document.Nodes.Any(other =>
                    other.Kind == node.Kind &&
                    other.Amount == node.Amount &&
                    Vec2.Distance(other.Position, mirrored) <= 0.05f);
                if (!found)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "symmetry-nodes",
                        $"Resource node at {node.Position} has no symmetric counterpart.",
                        node.Position));
                    break;
                }
            }
        }

        foreach (var baseSite in document.BaseSites)
        {
            foreach (var mirrored in MapSymmetry.ExpandPoint(baseSite, document.Width, document.Height, mode))
            {
                if (!HasPoint(document.BaseSites, mirrored))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "symmetry-base-sites",
                        $"Base site at {baseSite} has no symmetric counterpart.",
                        baseSite));
                    break;
                }
            }
        }

        foreach (var tower in document.Watchtowers)
        {
            foreach (var mirrored in MapSymmetry.ExpandPoint(tower.Position, document.Width, document.Height, mode))
            {
                if (Vec2.Distance(tower.Position, mirrored) <= 0.05f)
                {
                    continue;
                }

                var found = document.Watchtowers.Any(other =>
                    !ReferenceEquals(other, tower) &&
                    Vec2.Distance(other.Position, mirrored) <= 0.05f &&
                    Math.Abs(other.Vision - tower.Vision) <= 1e-3 &&
                    Math.Abs(other.CaptureRadius - tower.CaptureRadius) <= 1e-3f);
                if (!found)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "symmetry-watchtowers",
                        $"Watchtower '{tower.Id}' has no symmetric counterpart.",
                        tower.Position));
                    break;
                }
            }
        }

        foreach (var destructible in document.Destructibles)
        {
            foreach (var mirrored in MapSymmetry.ExpandPoint(destructible.Position, document.Width, document.Height, mode))
            {
                if (Vec2.Distance(destructible.Position, mirrored) <= 0.05f)
                {
                    continue;
                }

                var found = document.Destructibles.Any(other =>
                    !ReferenceEquals(other, destructible) &&
                    Vec2.Distance(other.Position, mirrored) <= 0.05f &&
                    Math.Abs(other.Radius - destructible.Radius) <= 1e-3f &&
                    other.MaxHp == destructible.MaxHp);
                if (!found)
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "symmetry-destructibles",
                        $"Destructible '{destructible.Id}' has no symmetric counterpart.",
                        destructible.Position));
                    break;
                }
            }
        }
    }

    internal static bool IsLandFootprint(TerrainGrid grid, Vec2 center, float radius, int expectedLevel)
    {
        if (!IsFinite(center) || !float.IsFinite(radius) || radius <= 0f)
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

    private static bool IsFinite(Vec2 point) => float.IsFinite(point.X) && float.IsFinite(point.Y);

    private static bool InBounds(MapDocument document, Vec2 point)
    {
        if (!IsFinite(point))
        {
            return false;
        }

        var cell = GridGeometry.CellOf(point);
        return cell.X >= 0 && cell.Y >= 0 && cell.X < document.Width && cell.Y < document.Height;
    }
}
