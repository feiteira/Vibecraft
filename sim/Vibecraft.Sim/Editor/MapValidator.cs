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
        if (document.Starts.Count == 0)
        {
            issues.Add(new MapValidationIssue(
                MapValidationSeverity.Error,
                "start-missing",
                "Map needs at least one start location.",
                center));
        }

        var noEconomyMap = document.PlayerSlots.Count > 0 &&
                           document.PlayerSlots.All(slot => !slot.SpawnDefaultHeadquarters);
        if (document.Nodes.Count == 0)
        {
            issues.Add(new MapValidationIssue(
                noEconomyMap ? MapValidationSeverity.Warning : MapValidationSeverity.Error,
                noEconomyMap ? "no-economy-map" : "node-missing",
                noEconomyMap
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

                if (task.KillMode is not null && task.KillMode is not ("despawn" or "kill"))
                {
                    issues.Add(new MapValidationIssue(
                        MapValidationSeverity.Error,
                        "trigger-kill-mode",
                        $"Trigger '{trigger.Id}' has invalid kill mode '{task.KillMode}'."));
                }
            }
        }

        ValidateMetadataSymmetry(document, issues);

        return new MapValidationReport(issues.All(issue => issue.Severity != MapValidationSeverity.Error), issues);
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

            if (!startSlots.Contains(unit.OwnerSlot))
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

            if (!startSlots.Contains(building.OwnerSlot))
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
