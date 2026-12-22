using System.Reflection;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>A committed runtime terrain mutation within a named map area.</summary>
public sealed record TerrainMutation(
    int StoryTick,
    string AreaId,
    TerrainKind To,
    StrandedUnitPolicy StrandedPolicy);

/// <summary>Deterministic state of a single Quiet zone at the current StoryTick.</summary>
public sealed class QuietZoneState
{
    internal QuietZoneState(
        QuietZoneDefinition definition,
        bool enabled,
        float currentRadius,
        bool anchored,
        float severity,
        bool isExpanding,
        Vec2 min,
        Vec2 max)
    {
        Definition = definition;
        ZoneId = definition.Id;
        Enabled = enabled;
        CurrentRadius = currentRadius;
        Anchored = anchored;
        Severity = severity;
        IsExpanding = isExpanding;
        Min = min;
        Max = max;
    }

    public string ZoneId { get; }

    public bool Enabled { get; }

    public float CurrentRadius { get; }

    public bool Anchored { get; }

    public float Severity { get; }

    public bool IsExpanding { get; }

    public QuietZoneDefinition Definition { get; }

    public Vec2 Center => Definition.Center;

    public Vec2 Min { get; }

    public Vec2 Max { get; }

    public MapAreaShape Shape => Definition.Shape;

    public QuietZoneEffect Effect => Definition.Effect;

    public Vec2 TargetPoint => Shape == MapAreaShape.Rect
        ? new Vec2((Min.X + Max.X) * 0.5f, (Min.Y + Max.Y) * 0.5f)
        : Center;

    public bool Contains(Vec2 point) => Shape switch
    {
        MapAreaShape.Rect => point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y,
        _ => Vec2.DistanceSquared(point, Center) <= CurrentRadius * CurrentRadius
    };
}

/// <summary>
/// Deterministic living-world runtime: terrain mutations (with pathing refresh
/// and stranded-unit rescue/kill) plus expanding/anchoring Quiet zones.
/// </summary>
public sealed class DynamicWorldRuntime
{
    public const int QuietDotIntervalTicks = 30;

    private sealed class QuietZoneRuntime
    {
        public QuietZoneRuntime(QuietZoneDefinition definition)
        {
            Definition = definition;
            Enabled = definition.EnabledInitially;
            Radius = definition.Radius;
            Min = definition.Min;
            Max = definition.Max;
            ExplicitlyAnchored = false;
            AnchoredByTag = false;
        }

        public QuietZoneDefinition Definition { get; }

        public bool Enabled { get; set; }

        public float Radius { get; set; }

        public Vec2 Min { get; set; }

        public Vec2 Max { get; set; }

        public bool ExplicitlyAnchored { get; set; }

        public bool AnchoredByTag { get; set; }

        public bool Anchored => ExplicitlyAnchored || AnchoredByTag;

        public bool IsExpanding { get; set; }
    }

    private static readonly (int Dx, int Dy)[] NeighbourOrder =
    {
        (1, 0),
        (-1, 0),
        (0, 1),
        (0, -1)
    };

    private readonly TerrainGrid _grid;
    private readonly MovementTable? _movementTable;
    private readonly Dictionary<string, MapAreaDefinition> _areas;
    private readonly List<QuietZoneRuntime> _quietZones = new();
    private readonly Dictionary<string, QuietZoneRuntime> _quietZoneById = new(StringComparer.Ordinal);
    private readonly List<TerrainMutation> _terrainMutations = new();
    private readonly List<int> _lastRescuedUnitIds = new();
    private readonly List<int> _lastKilledUnitIds = new();
    private readonly List<int> _lastStrandedUnitIds = new();
    private int _lastStoryTick;
    private int _pathingRevision;
    private string? _lastRebuiltAreaId;
    private float _trialExpandMultiplier = 1f;
    private float _trialSeverityMultiplier = 1f;

    public DynamicWorldRuntime(MatchScenario scenario, IReadOnlyList<QuietZoneDefinition>? quietZones = null, MovementTable? movementTable = null)
        : this(
            scenario?.Grid ?? throw new ArgumentNullException(nameof(scenario)),
            scenario.Areas,
            quietZones,
            movementTable)
    {
    }

    public DynamicWorldRuntime(
        TerrainGrid grid,
        IReadOnlyList<MapAreaDefinition>? areas = null,
        IReadOnlyList<QuietZoneDefinition>? quietZones = null,
        MovementTable? movementTable = null)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _movementTable = movementTable;
        _areas = new Dictionary<string, MapAreaDefinition>(StringComparer.Ordinal);
        if (areas is not null)
        {
            foreach (var area in areas)
            {
                _areas[area.Id] = area;
            }
        }

        if (quietZones is not null)
        {
            foreach (var zone in quietZones)
            {
                AddQuietZone(zone);
            }
        }
    }

    public DynamicWorldRuntime(
        TerrainGrid grid,
        IReadOnlyList<QuietZoneDefinition> quietZones,
        MovementTable? movementTable = null)
        : this(grid, null, quietZones, movementTable)
    {
    }

    public TerrainGrid Grid => _grid;

    public IReadOnlyList<TerrainMutation> TerrainMutations => _terrainMutations;

    public IReadOnlyList<int> LastRescuedUnitIds => _lastRescuedUnitIds;

    public IReadOnlyList<int> LastKilledUnitIds => _lastKilledUnitIds;

    public IReadOnlyList<int> LastStrandedUnitIds => _lastStrandedUnitIds;

    public int PathingRevision => _pathingRevision;

    public string? LastRebuiltAreaId => _lastRebuiltAreaId;

    public float TrialExpandMultiplier => _trialExpandMultiplier;

    public float TrialSeverityMultiplier => _trialSeverityMultiplier;

    /// <summary>
    /// Applies deterministic Curator's Trial scaling to all existing and future
    /// Quiet zones (Accelerating Quiet).
    /// </summary>
    public void ApplyTrialModifiers(float expandMultiplier, float severityMultiplier)
    {
        _trialExpandMultiplier = MathF.Max(0.1f, expandMultiplier);
        _trialSeverityMultiplier = MathF.Max(0.1f, severityMultiplier);
    }

    public int LastStoryTick => _lastStoryTick;

    public IReadOnlyList<QuietZoneState> QuietZones =>
        _quietZones.Select(BuildState).ToArray();

    public IReadOnlyList<QuietZoneState> QuietZoneStates => QuietZones;

    public QuietZoneDefinition AddQuietZone(QuietZoneDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        var runtime = new QuietZoneRuntime(definition);
        if (_quietZoneById.TryGetValue(definition.Id, out var existing))
        {
            _quietZones.Remove(existing);
        }

        _quietZoneById[definition.Id] = runtime;
        _quietZones.Add(runtime);
        return definition;
    }

    public QuietZoneState? GetQuietZone(string zoneId) =>
        _quietZoneById.TryGetValue(zoneId, out var runtime) ? BuildState(runtime) : null;

    public bool SetQuietZone(string zoneId, string? action, float amount = 0f)
    {
        if (!_quietZoneById.TryGetValue(zoneId, out var runtime))
        {
            return false;
        }

        switch (action?.Trim().ToLowerInvariant())
        {
            case "enable":
            case "on":
                runtime.Enabled = true;
                break;
            case "disable":
            case "off":
                runtime.Enabled = false;
                runtime.IsExpanding = false;
                runtime.ExplicitlyAnchored = false;
                break;
            case "expand":
                ExpandZone(runtime, amount > 0f ? amount : MathF.Max(amount, runtime.Definition.ExpandPerTick));
                break;
            case "shrink":
                ShrinkZone(runtime, amount > 0f ? amount : MathF.Max(0f, runtime.Definition.ExpandPerTick));
                break;
            case "anchor":
                runtime.ExplicitlyAnchored = true;
                break;
            case "unanchor":
            case "release":
                runtime.ExplicitlyAnchored = false;
                break;
            default:
                return false;
        }

        return true;
    }

    public bool EnableQuietZone(string zoneId) => SetQuietZone(zoneId, "enable");

    public bool DisableQuietZone(string zoneId) => SetQuietZone(zoneId, "disable");

    public bool ExpandQuietZone(string zoneId, float amount = 0f) => SetQuietZone(zoneId, "expand", amount);

    public bool ShrinkQuietZone(string zoneId, float amount = 0f) => SetQuietZone(zoneId, "shrink", amount);

    public bool AnchorQuietZone(string zoneId) => SetQuietZone(zoneId, "anchor");

    public TerrainMutation ModifyTerrain(
        string areaId,
        TerrainKind to,
        StrandedUnitPolicy policy = StrandedUnitPolicy.Rescue,
        int storyTick = 0,
        MatchSimulation? match = null) =>
        ApplyTerrainMutation(areaId, to, policy, storyTick, match);

    public TerrainMutation MutateTerrain(
        string areaId,
        TerrainKind to,
        StrandedUnitPolicy policy = StrandedUnitPolicy.Rescue,
        int storyTick = 0,
        MatchSimulation? match = null) =>
        ApplyTerrainMutation(areaId, to, policy, storyTick, match);

    public TerrainMutation ApplyTerrainMutation(TerrainMutation mutation, MatchSimulation? match = null)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        return ApplyTerrainMutation(
            mutation.AreaId,
            mutation.To,
            mutation.StrandedPolicy,
            mutation.StoryTick,
            match);
    }

    public TerrainMutation ApplyTerrainMutation(
        string areaId,
        TerrainKind to,
        StrandedUnitPolicy policy = StrandedUnitPolicy.Rescue,
        int storyTick = 0,
        MatchSimulation? match = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(areaId);
        if (!_areas.TryGetValue(areaId, out var area))
        {
            throw new KeyNotFoundException($"Unknown map area '{areaId}' for modify_terrain.");
        }

        _lastStoryTick = Math.Max(_lastStoryTick, storyTick);
        var cells = GetMutableCells(_grid);
        var touchedIndices = new List<int>();
        for (var y = 0; y < _grid.Height; y++)
        {
            for (var x = 0; x < _grid.Width; x++)
            {
                var cell = new GridPos(x, y);
                if (!area.Contains(GridGeometry.CellCenter(cell)))
                {
                    continue;
                }

                var index = _grid.Index(cell);
                if (cells[index] != to)
                {
                    cells[index] = to;
                    touchedIndices.Add(index);
                }
            }
        }

        if (match is not null && !ReferenceEquals(match.Grid, _grid))
        {
            var matchCells = GetMutableCells(match.Grid);
            if (matchCells.Length == cells.Length)
            {
                Array.Copy(cells, matchCells, cells.Length);
            }
        }

        InvalidatePathfinderCache();
        _pathingRevision++;
        _lastRebuiltAreaId = area.Id;
        RebuildAffectedPathing(match, touchedIndices, area);

        _lastRescuedUnitIds.Clear();
        _lastKilledUnitIds.Clear();
        _lastStrandedUnitIds.Clear();
        ResolveStrandedUnits(match, policy);

        var mutation = new TerrainMutation(storyTick, areaId, to, policy);
        _terrainMutations.Add(mutation);
        return mutation;
    }

    public void Step(MatchSimulation? match, int storyTick) => Step(storyTick, match);

    public void Step(int storyTick, MatchSimulation? match = null)
    {
        _lastStoryTick = Math.Max(_lastStoryTick, storyTick);
        foreach (var runtime in _quietZones)
        {
            if (!runtime.Enabled)
            {
                runtime.IsExpanding = false;
                runtime.AnchoredByTag = false;
                continue;
            }

            runtime.AnchoredByTag = HasAnchorUnit(match, runtime);
            var anchored = runtime.Anchored;
            var effectiveExpand = runtime.Definition.ExpandPerTick * _trialExpandMultiplier;
            if (anchored)
            {
                runtime.IsExpanding = false;
                if (effectiveExpand > 0f)
                {
                    ShrinkZone(runtime, effectiveExpand);
                }
            }
            else if (effectiveExpand > 0f)
            {
                ExpandZone(runtime, effectiveExpand);
                runtime.IsExpanding = CanExpand(runtime);
            }
            else
            {
                runtime.IsExpanding = false;
            }
        }

        if (match is not null)
        {
            ApplyQuietZoneEffects(match, storyTick);
        }
    }

    public void Advance(int storyTick, MatchSimulation? match = null) => Step(storyTick, match);

    public void Update(int storyTick, MatchSimulation? match = null) => Step(storyTick, match);

    public bool IsPositionInQuietZone(Vec2 position, QuietZoneEffect? effect = null)
    {
        foreach (var runtime in _quietZones)
        {
            if (!runtime.Enabled)
            {
                continue;
            }

            if (effect is not null && runtime.Definition.Effect != effect.Value)
            {
                continue;
            }

            if (BuildState(runtime).Contains(position))
            {
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<QuietZoneState> GetQuietZonesAt(Vec2 position)
    {
        var result = new List<QuietZoneState>();
        foreach (var runtime in _quietZones)
        {
            if (!runtime.Enabled)
            {
                continue;
            }

            var state = BuildState(runtime);
            if (state.Contains(position))
            {
                result.Add(state);
            }
        }

        return result;
    }

    public float GetMovementSpeedMultiplier(Vec2 position)
    {
        var multiplier = 1f;
        foreach (var zone in GetQuietZonesAt(position))
        {
            if (zone.Effect == QuietZoneEffect.SlowAndMute)
            {
                multiplier *= MathF.Max(0.05f, 1f - Math.Clamp(zone.Severity, 0f, 1f) * 0.5f);
            }
        }

        return multiplier;
    }

    public float GetAttackSpeedMultiplier(Vec2 position) => GetMovementSpeedMultiplier(position);

    public float GetVisionMultiplier(Vec2 position)
    {
        var multiplier = 1f;
        foreach (var zone in GetQuietZonesAt(position))
        {
            if (zone.Effect == QuietZoneEffect.VisionBlind)
            {
                multiplier *= MathF.Max(0.1f, 1f - Math.Clamp(zone.Severity, 0f, 1f) * 0.75f);
            }
        }

        return multiplier;
    }

    public bool IsPositionSilenced(Vec2 position) =>
        GetQuietZonesAt(position).Any(zone => zone.Effect == QuietZoneEffect.SlowAndMute && zone.Severity > 0f);

    public bool IsUnitSilenced(MatchUnit unit) =>
        unit is not null && IsPositionSilenced(unit.Body.Position);

    public bool IsVisionBlind(Vec2 position) =>
        GetQuietZonesAt(position).Any(zone => zone.Effect == QuietZoneEffect.VisionBlind && zone.Severity > 0f);

    public float GetAnchorDrainRate(Vec2 position)
    {
        var total = 0f;
        foreach (var zone in GetQuietZonesAt(position))
        {
            if (zone.Effect == QuietZoneEffect.AnchorDrain && !zone.Anchored)
            {
                total += Math.Clamp(zone.Severity, 0f, 1f);
            }
        }

        return total;
    }

    public float GetErosionDamagePerPulse(Vec2 position)
    {
        var total = 0f;
        foreach (var zone in GetQuietZonesAt(position))
        {
            if (zone.Effect == QuietZoneEffect.UnhappeningDot)
            {
                total += Math.Clamp(zone.Severity, 0f, 1f);
            }
        }

        return total;
    }

    private void ApplyQuietZoneEffects(MatchSimulation match, int storyTick)
    {
        foreach (var unit in match.Units.OrderBy(candidate => candidate.Id))
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var zones = GetQuietZonesAt(unit.Body.Position);
            if (zones.Count == 0)
            {
                continue;
            }

            var speedMultiplier = 1f;
            var silenced = false;
            var erosion = 0f;
            foreach (var zone in zones)
            {
                var severity = Math.Clamp(zone.Severity, 0f, 1f);
                switch (zone.Effect)
                {
                    case QuietZoneEffect.SlowAndMute:
                        speedMultiplier *= MathF.Max(0.05f, 1f - severity * 0.5f);
                        silenced |= severity > 0f;
                        break;
                    case QuietZoneEffect.UnhappeningDot:
                        erosion += severity;
                        break;
                }
            }

            if (speedMultiplier < 1f)
            {
                unit.Body.SpeedMultiplier = MathF.Min(unit.Body.SpeedMultiplier, speedMultiplier);
            }

            if (silenced)
            {
                foreach (var key in unit.AbilityCooldowns.Keys.ToArray())
                {
                    if (unit.AbilityCooldowns[key] <= 0)
                    {
                        unit.AbilityCooldowns[key] = 1;
                    }
                }
            }

            if (erosion > 0f && storyTick > 0 && storyTick % QuietDotIntervalTicks == 0)
            {
                var damage = Math.Max(1, (int)MathF.Round(unit.MaxHp * 0.02f * erosion));
                unit.Hp = Math.Max(0, unit.Hp - damage);
                if (unit.Hp <= 0)
                {
                    unit.IsAlive = false;
                }
            }
        }

        foreach (var building in match.Buildings.OrderBy(candidate => candidate.Id))
        {
            if (!building.IsAlive)
            {
                continue;
            }

            var zones = GetQuietZonesAt(building.Position);
            if (zones.Count == 0)
            {
                continue;
            }

            var erosion = 0f;
            foreach (var zone in zones)
            {
                if (zone.Effect == QuietZoneEffect.UnhappeningDot)
                {
                    erosion += Math.Clamp(zone.Severity, 0f, 1f);
                }
            }

            if (erosion > 0f && storyTick > 0 && storyTick % QuietDotIntervalTicks == 0)
            {
                var damage = Math.Max(1, (int)MathF.Round(building.MaxHp * 0.01f * erosion));
                building.Hp = Math.Max(0, building.Hp - damage);
                if (building.Hp <= 0)
                {
                    building.IsAlive = false;
                }
            }
        }
    }

    private QuietZoneState BuildState(QuietZoneRuntime runtime)
    {
        var definition = runtime.Definition;
        return new QuietZoneState(
            definition,
            runtime.Enabled,
            definition.Shape == MapAreaShape.Rect
                ? MathF.Max(runtime.Max.X - runtime.Min.X, runtime.Max.Y - runtime.Min.Y) * 0.5f
                : runtime.Radius,
            runtime.Enabled && runtime.Anchored,
            Math.Clamp(definition.Severity * _trialSeverityMultiplier, 0f, 1f),
            runtime.Enabled && runtime.IsExpanding,
            runtime.Min,
            runtime.Max);
    }

    private bool HasAnchorUnit(MatchSimulation? match, QuietZoneRuntime runtime)
    {
        if (match is null || string.IsNullOrWhiteSpace(runtime.Definition.AnchorTag))
        {
            return false;
        }

        var state = BuildState(runtime);
        var tag = runtime.Definition.AnchorTag!;
        foreach (var unit in match.Units)
        {
            if (unit.IsAlive &&
                string.Equals(unit.Tag, tag, StringComparison.Ordinal) &&
                state.Contains(unit.Body.Position))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CanExpand(QuietZoneRuntime runtime)
    {
        if (!runtime.Enabled || runtime.Anchored)
        {
            return false;
        }

        var definition = runtime.Definition;
        if (definition.ExpandPerTick <= 0f)
        {
            return false;
        }

        if (definition.Shape == MapAreaShape.Rect)
        {
            return true;
        }

        return definition.MaxRadius is not float max || runtime.Radius < max;
    }

    private static void ExpandZone(QuietZoneRuntime runtime, float amount)
    {
        if (!runtime.Enabled || amount <= 0f)
        {
            return;
        }

        var definition = runtime.Definition;
        if (definition.Shape == MapAreaShape.Rect)
        {
            runtime.Min = new Vec2(runtime.Min.X - amount, runtime.Min.Y - amount);
            runtime.Max = new Vec2(runtime.Max.X + amount, runtime.Max.Y + amount);
            runtime.Radius += amount;
            return;
        }

        var next = runtime.Radius + amount;
        if (definition.MaxRadius is float max)
        {
            next = MathF.Min(next, max);
        }

        runtime.Radius = MathF.Max(0f, next);
    }

    private static void ShrinkZone(QuietZoneRuntime runtime, float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        var definition = runtime.Definition;
        if (definition.Shape == MapAreaShape.Rect)
        {
            runtime.Min = new Vec2(runtime.Min.X + amount, runtime.Min.Y + amount);
            runtime.Max = new Vec2(runtime.Max.X - amount, runtime.Max.Y - amount);
            if (runtime.Max.X < runtime.Min.X || runtime.Max.Y < runtime.Min.Y)
            {
                runtime.Min = definition.Min;
                runtime.Max = definition.Max;
            }

            runtime.Radius = MathF.Max(0f, runtime.Radius - amount);
            return;
        }

        runtime.Radius = MathF.Max(0f, runtime.Radius - amount);
    }

    private static TerrainKind[] GetMutableCells(TerrainGrid grid)
    {
        var field = typeof(TerrainGrid).GetField("_cells", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(grid) is TerrainKind[] cells)
        {
            return cells;
        }

        throw new InvalidOperationException("Unable to access TerrainGrid cell storage.");
    }

    private static void InvalidatePathfinderCache()
    {
        try
        {
            var type = typeof(GridPathfinder);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            type.GetField("_terrainCacheGrid", flags)?.SetValue(null, null);
            type.GetField("_terrainCacheTable", flags)?.SetValue(null, null);
            type.GetField("_terrainCaches", flags)?.SetValue(null, null);
        }
        catch
        {
            // Best-effort cache invalidation; the grid cells themselves are already mutated.
        }
    }

    private void RebuildAffectedPathing(MatchSimulation? match, List<int> touchedIndices, MapAreaDefinition area)
    {
        if (match is null)
        {
            return;
        }

        var touched = new HashSet<int>(touchedIndices);
        if (touched.Count == 0)
        {
            return;
        }

        foreach (var unit in match.Units.OrderBy(candidate => candidate.Id))
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var cell = GridGeometry.CellOf(unit.Body.Position);
            if (!_grid.InBounds(cell))
            {
                continue;
            }

            var index = _grid.Index(cell);
            if (touched.Contains(index) || area.Contains(unit.Body.Position))
            {
                // Force deterministic repath / re-validation of the affected pathing slice.
                unit.HasPathTarget = false;
                unit.RepathTicks = 0;
            }
        }
    }

    private void ResolveStrandedUnits(MatchSimulation? match, StrandedUnitPolicy policy)
    {
        if (match is null)
        {
            return;
        }

        foreach (var unit in match.Units.OrderBy(candidate => candidate.Id))
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var cell = GridGeometry.CellOf(unit.Body.Position);
            if (!_grid.InBounds(cell))
            {
                continue;
            }

            var movementClass = unit.Definition.MovementClass;
            if (movementClass == MovementClass.Air)
            {
                continue;
            }

            if (IsCellPassable(cell, movementClass))
            {
                continue;
            }

            _lastStrandedUnitIds.Add(unit.Id);
            if (policy == StrandedUnitPolicy.Kill)
            {
                KillStrandedUnit(unit);
                continue;
            }

            var safeCell = FindNearestSafeCell(cell, movementClass);
            if (safeCell is null)
            {
                KillStrandedUnit(unit);
                continue;
            }

            var position = GridGeometry.CellCenter(safeCell.Value);
            unit.Body.Position = position;
            unit.Body.Stop();
            unit.HasPathTarget = false;
            unit.RepathTicks = 0;
            _lastRescuedUnitIds.Add(unit.Id);
        }
    }

    private void KillStrandedUnit(MatchUnit unit)
    {
        unit.Hp = 0;
        unit.IsAlive = false;
        unit.Body.Stop();
        unit.HasPathTarget = false;
        _lastKilledUnitIds.Add(unit.Id);
    }

    private bool IsCellPassable(GridPos cell, MovementClass movementClass)
    {
        if (!_grid.InBounds(cell))
        {
            return false;
        }

        var kind = _grid[cell];
        if (_movementTable is not null)
        {
            return _movementTable.CanEnter(movementClass, kind);
        }

        return movementClass switch
        {
            MovementClass.Terrestrial => kind is TerrainKind.Land or TerrainKind.Bridge,
            MovementClass.Wading => kind is TerrainKind.Land or TerrainKind.Bridge or TerrainKind.ShallowWater,
            MovementClass.Aquatic => kind is TerrainKind.ShallowWater or TerrainKind.DeepWater or TerrainKind.Bridge,
            MovementClass.Hover => kind != TerrainKind.Cliff,
            _ => true
        };
    }

    private GridPos? FindNearestSafeCell(GridPos origin, MovementClass movementClass)
    {
        var visited = new bool[_grid.Width * _grid.Height];
        var queue = new Queue<GridPos>();
        queue.Enqueue(origin);
        visited[_grid.Index(origin)] = true;
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (IsCellPassable(current, movementClass) && _grid[current] != TerrainKind.DeepWater)
            {
                return current;
            }

            foreach (var (dx, dy) in NeighbourOrder)
            {
                var next = new GridPos(current.X + dx, current.Y + dy);
                if (!_grid.InBounds(next))
                {
                    continue;
                }

                var index = _grid.Index(next);
                if (visited[index])
                {
                    continue;
                }

                visited[index] = true;
                queue.Enqueue(next);
            }
        }

        return null;
    }

    /// <summary>Stable hash of terrain mutations, pathing revision and Quiet zone state.</summary>
    public string DeterminismHash()
    {
        var hasher = new WorldHashBuilder();
        hasher.AddInt(_lastStoryTick);
        hasher.AddInt(_pathingRevision);
        hasher.AddString(_lastRebuiltAreaId ?? string.Empty);
        if (MathF.Abs(_trialExpandMultiplier - 1f) > 1e-5f ||
            MathF.Abs(_trialSeverityMultiplier - 1f) > 1e-5f)
        {
            hasher.AddString("trial");
            hasher.AddFloat(_trialExpandMultiplier);
            hasher.AddFloat(_trialSeverityMultiplier);
        }
        hasher.AddInt(_grid.Width);
        hasher.AddInt(_grid.Height);
        for (var y = 0; y < _grid.Height; y++)
        {
            for (var x = 0; x < _grid.Width; x++)
            {
                hasher.AddInt((int)_grid[x, y]);
            }
        }

        hasher.AddInt(_terrainMutations.Count);
        foreach (var mutation in _terrainMutations)
        {
            hasher.AddInt(mutation.StoryTick);
            hasher.AddString(mutation.AreaId);
            hasher.AddInt((int)mutation.To);
            hasher.AddInt((int)mutation.StrandedPolicy);
        }

        hasher.AddInt(_quietZones.Count);
        foreach (var runtime in _quietZones)
        {
            var state = BuildState(runtime);
            hasher.AddString(state.ZoneId);
            hasher.AddBool(state.Enabled);
            hasher.AddFloat(state.CurrentRadius);
            hasher.AddBool(state.Anchored);
            hasher.AddFloat(state.Severity);
            hasher.AddBool(state.IsExpanding);
            hasher.AddFloat(state.Min.X);
            hasher.AddFloat(state.Min.Y);
            hasher.AddFloat(state.Max.X);
            hasher.AddFloat(state.Max.Y);
        }

        return hasher.Finish();
    }

    public string DeterministicHash() => DeterminismHash();

    private struct WorldHashBuilder
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private ulong _hash;

        private void Ensure()
        {
            if (_hash == 0)
            {
                _hash = Offset;
            }
        }

        public void AddInt(int value)
        {
            Ensure();
            _hash ^= (uint)value;
            _hash *= Prime;
            if (_hash == 0)
            {
                _hash = Offset;
            }
        }

        public void AddBool(bool value) => AddInt(value ? 1 : 0);

        public void AddFloat(float value) => AddInt(BitConverter.SingleToInt32Bits(value));

        public void AddString(string value)
        {
            Ensure();
            foreach (var character in value)
            {
                AddInt(character);
            }

            AddInt(-1);
        }

        public string Finish() => (_hash == 0 ? Offset : _hash).ToString("x16");
    }
}
