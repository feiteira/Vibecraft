using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Editor;

/// <summary>Elevation brush operation kinds.</summary>
public enum ElevationEditOp
{
    SetTier,
    Raise,
    Lower,
    SetRamp,
    ClearRamp
}

/// <summary>
/// Engine-independent editor session shared by the in-game Godot editor and the
/// headless MCP server. Every mutation is undoable, and BeginStroke/EndStroke
/// batches a drag across many cells into one undo step.
/// </summary>
public sealed class MapEditorSession
{
    public const int MaxHistoryDepth = 100;

    private sealed record Snapshot(
        MapDocument Document,
        MapSymmetryMode Symmetry,
        CampaignManifestDefinition? CampaignManifest);

    private readonly List<Snapshot> _undo = new();
    private readonly List<Snapshot> _redo = new();
    private MapDocument _document;
    private MapSymmetryMode _symmetry;
    private CampaignManifestDefinition? _campaignManifest;
    private bool _strokeActive;
    private Snapshot? _strokeBefore;
    private bool _strokeMutated;

    public MapEditorSession()
        : this(MapDocument.CreateBlank("untitled", "Untitled", 32, 32))
    {
        IsDirty = false;
    }

    public MapEditorSession(MapDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        _document = document;
        _symmetry = MapSymmetry.ParseMode(document.Metadata?.Symmetry);
        IsDirty = false;
    }

    public MapDocument Document => _document;

    public CampaignManifestDefinition? CampaignManifest => _campaignManifest;

    public string? SourcePath { get; private set; }

    public bool IsDirty { get; private set; }

    public MapSymmetryMode Symmetry
    {
        get => _symmetry;
        set
        {
            if (_symmetry == value)
            {
                return;
            }

            _symmetry = value;
            IsDirty = true;
        }
    }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public int UndoDepth => _undo.Count;

    public int RedoDepth => _redo.Count;

    public bool IsStrokeActive => _strokeActive;

    // ---------------------------------------------------------------------
    // Lifecycle
    // ---------------------------------------------------------------------

    public void NewMap(
        string id,
        string name,
        int width,
        int height,
        string biome = "hearthline_meadow",
        MapSymmetryMode symmetry = MapSymmetryMode.None)
    {
        var document = MapDocument.CreateBlank(id, name, width, height, biome);
        document.Metadata = (document.Metadata ?? new MapMetadata()) with
        {
            Layout = document.Metadata?.Layout ?? "custom",
            Symmetry = MapSymmetry.ToToken(symmetry)
        };
        _document = document;
        _symmetry = symmetry;
        _campaignManifest = null;
        SourcePath = null;
        ResetHistory();
        IsDirty = true;
    }

    public void LoadFromFile(string path, string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        var document = MapDocument.LoadFromFile(path, dataRoot);
        _document = document;
        _symmetry = MapSymmetry.ParseMode(document.Metadata?.Symmetry);
        SourcePath = Path.GetFullPath(path);
        ResetHistory();
        IsDirty = false;
    }

    public void LoadFromScenario(MatchScenario scenario, string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var document = MapDocument.FromScenario(scenario);
        _document = document;
        _symmetry = MapSymmetry.ParseMode(document.Metadata?.Symmetry);
        SourcePath = sourcePath is null ? null : Path.GetFullPath(sourcePath);
        ResetHistory();
        IsDirty = false;
    }

    public string Save(string? path = null)
    {
        var target = string.IsNullOrWhiteSpace(path) ? SourcePath : path;
        if (string.IsNullOrWhiteSpace(target))
        {
            throw new InvalidOperationException(
                "This map has no source path yet; call Save(path) or Save As with a file path.");
        }

        if (_document.Metadata is not null || _symmetry != MapSymmetryMode.None)
        {
            _document.Metadata = (_document.Metadata ?? new MapMetadata()) with
            {
                Symmetry = MapSymmetry.ToToken(_symmetry)
            };
        }

        _document.SaveToFile(target);
        SourcePath = Path.GetFullPath(target);
        IsDirty = false;
        return SourcePath;
    }

    public void Resize(int newWidth, int newHeight, float anchorX = 0.5f, float anchorY = 0.5f)
    {
        if (newWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newWidth), "Width must be positive.");
        }

        if (newHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(newHeight), "Height must be positive.");
        }

        var oldWidth = _document.Width;
        var oldHeight = _document.Height;
        if (newWidth == oldWidth && newHeight == oldHeight)
        {
            return;
        }

        ExecuteMutation(() =>
        {
            var cells = new TerrainKind[newWidth * newHeight];
            Array.Fill(cells, TerrainKind.Land);
            var elevation = new byte[newWidth * newHeight];
            var ramps = new bool[newWidth * newHeight];
            var offsetX = (int)MathF.Round((newWidth - oldWidth) * Math.Clamp(anchorX, 0f, 1f));
            var offsetY = (int)MathF.Round((newHeight - oldHeight) * Math.Clamp(anchorY, 0f, 1f));

            var hadElevation = _document.HasElevation;
            for (var y = 0; y < oldHeight; y++)
            {
                var targetY = y + offsetY;
                if (targetY < 0 || targetY >= newHeight)
                {
                    continue;
                }

                for (var x = 0; x < oldWidth; x++)
                {
                    var targetX = x + offsetX;
                    if (targetX < 0 || targetX >= newWidth)
                    {
                        continue;
                    }

                    var oldIndex = y * oldWidth + x;
                    var newIndex = targetY * newWidth + targetX;
                    cells[newIndex] = _document.Cells[oldIndex];
                    elevation[newIndex] = _document.Elevation[oldIndex];
                    ramps[newIndex] = _document.Ramps[oldIndex];
                    if (elevation[newIndex] != 0 || ramps[newIndex])
                    {
                        hadElevation = true;
                    }
                }
            }

            _document.Width = newWidth;
            _document.Height = newHeight;
            _document.Cells = cells;
            _document.Elevation = elevation;
            _document.Ramps = ramps;
            _document.HasElevation = hadElevation && (elevation.Any(level => level != 0) || ramps.Any(ramp => ramp));
            RecalculateRampBaseElevations();
        });
    }

    // ---------------------------------------------------------------------
    // Undo / redo & stroke batching
    // ---------------------------------------------------------------------

    public void BeginStroke()
    {
        if (_strokeActive)
        {
            return;
        }

        _strokeActive = true;
        _strokeBefore = Capture();
        _strokeMutated = false;
    }

    public void EndStroke()
    {
        if (!_strokeActive)
        {
            return;
        }

        if (_strokeMutated && _strokeBefore is not null)
        {
            PushUndo(_strokeBefore);
            IsDirty = true;
        }

        _strokeActive = false;
        _strokeBefore = null;
        _strokeMutated = false;
    }

    public bool Undo()
    {
        if (_strokeActive)
        {
            EndStroke();
        }

        if (_undo.Count == 0)
        {
            return false;
        }

        var previous = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(Capture());
        Restore(previous);
        IsDirty = true;
        return true;
    }

    public bool Redo()
    {
        if (_strokeActive)
        {
            EndStroke();
        }

        if (_redo.Count == 0)
        {
            return false;
        }

        var next = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(Capture());
        if (_undo.Count > MaxHistoryDepth)
        {
            _undo.RemoveAt(0);
        }

        Restore(next);
        IsDirty = true;
        return true;
    }

    // ---------------------------------------------------------------------
    // Terrain
    // ---------------------------------------------------------------------

    public void PaintTerrainCells(IEnumerable<GridPos> cells, TerrainKind kind, bool applySymmetry = true)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var targets = ExpandCells(cells, applySymmetry);
        if (targets.Count == 0)
        {
            return;
        }

        ExecuteMutation(() => ApplyTerrainCells(targets, kind));
    }

    public void PaintTerrainBrush(GridPos center, int radius, TerrainKind kind, bool applySymmetry = true)
    {
        var cells = new List<GridPos>();
        var r = Math.Max(0, radius);
        for (var y = center.Y - r; y <= center.Y + r; y++)
        {
            for (var x = center.X - r; x <= center.X + r; x++)
            {
                var dx = x - center.X;
                var dy = y - center.Y;
                if (r == 0 || dx * dx + dy * dy <= r * r)
                {
                    cells.Add(new GridPos(x, y));
                }
            }
        }

        PaintTerrainCells(cells, kind, applySymmetry);
    }

    public void PaintTerrainRect(GridPos min, GridPos max, TerrainKind kind, bool applySymmetry = true)
    {
        var minX = Math.Min(min.X, max.X);
        var maxX = Math.Max(min.X, max.X);
        var minY = Math.Min(min.Y, max.Y);
        var maxY = Math.Max(min.Y, max.Y);
        var cells = new List<GridPos>((maxX - minX + 1) * (maxY - minY + 1));
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                cells.Add(new GridPos(x, y));
            }
        }

        PaintTerrainCells(cells, kind, applySymmetry);
    }

    public void PaintTerrainLine(
        GridPos from,
        GridPos to,
        int brushRadius,
        TerrainKind kind,
        bool applySymmetry = true)
    {
        var r = Math.Max(0, brushRadius);
        var points = Bresenham(from, to);
        var cells = new HashSet<GridPos>();
        foreach (var point in points)
        {
            for (var dy = -r; dy <= r; dy++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    if (r != 0 && dx * dx + dy * dy > r * r)
                    {
                        continue;
                    }

                    cells.Add(new GridPos(point.X + dx, point.Y + dy));
                }
            }
        }

        PaintTerrainCells(cells, kind, applySymmetry);
    }

    public void FloodFillTerrain(GridPos start, TerrainKind kind)
    {
        if (!InBounds(start))
        {
            return;
        }

        var original = _document.Cells[start.Y * _document.Width + start.X];
        if (original == kind)
        {
            return;
        }

        var visited = new bool[_document.Width * _document.Height];
        var queue = new Queue<GridPos>();
        var cells = new List<GridPos>();
        visited[start.Y * _document.Width + start.X] = true;
        queue.Enqueue(start);
        var neighbors = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            cells.Add(current);
            foreach (var (dx, dy) in neighbors)
            {
                var next = new GridPos(current.X + dx, current.Y + dy);
                if (!InBounds(next))
                {
                    continue;
                }

                var index = next.Y * _document.Width + next.X;
                if (visited[index] || _document.Cells[index] != original)
                {
                    continue;
                }

                visited[index] = true;
                queue.Enqueue(next);
            }
        }

        ExecuteMutation(() => ApplyTerrainCells(cells, kind));
    }

    // ---------------------------------------------------------------------
    // Elevation & ramps
    // ---------------------------------------------------------------------

    public void PaintElevation(
        IEnumerable<GridPos> cells,
        ElevationEditOp op,
        byte targetTier = 0,
        bool applySymmetry = true)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var targets = ExpandCells(cells, applySymmetry);
        if (targets.Count == 0)
        {
            return;
        }

        var tier = Math.Clamp((int)targetTier, 0, 3);
        ExecuteMutation(() =>
        {
            foreach (var cell in targets)
            {
                var index = cell.Y * _document.Width + cell.X;
                if (_document.Cells[index] != TerrainKind.Land)
                {
                    continue;
                }

                switch (op)
                {
                    case ElevationEditOp.SetTier:
                        _document.Elevation[index] = (byte)tier;
                        _document.Ramps[index] = false;
                        break;
                    case ElevationEditOp.Raise:
                        _document.Ramps[index] = false;
                        _document.Elevation[index] = (byte)Math.Min(3, _document.Elevation[index] + 1);
                        break;
                    case ElevationEditOp.Lower:
                        _document.Ramps[index] = false;
                        _document.Elevation[index] = (byte)Math.Max(0, _document.Elevation[index] - 1);
                        break;
                    case ElevationEditOp.SetRamp:
                        _document.Ramps[index] = true;
                        break;
                    case ElevationEditOp.ClearRamp:
                        _document.Ramps[index] = false;
                        break;
                }
            }

            RecalculateRampBaseElevations();
            if (_document.Elevation.Any(level => level != 0) || _document.Ramps.Any(ramp => ramp))
            {
                _document.HasElevation = true;
            }
        });
    }

    // ---------------------------------------------------------------------
    // Starts & resource nodes
    // ---------------------------------------------------------------------

    public void UpsertStart(int slot, Vec2 center)
    {
        ExecuteMutation(() =>
        {
            var index = _document.Starts.FindIndex(start => start.Slot == slot);
            var updated = new StartLocation(slot, center);
            if (index >= 0)
            {
                _document.Starts[index] = updated;
            }
            else
            {
                _document.Starts.Add(updated);
                _document.Starts.Sort((left, right) => left.Slot.CompareTo(right.Slot));
            }
        });
    }

    public void RemoveStart(int slot)
    {
        ExecuteMutation(() => _document.Starts.RemoveAll(start => start.Slot == slot));
    }

    public void UpsertResourceNode(
        int? index,
        ResourceKind kind,
        Vec2 position,
        int amount,
        bool applySymmetry = false)
    {
        ExecuteMutation(() =>
        {
            if (index is int existingIndex)
            {
                if (existingIndex < 0 || existingIndex >= _document.Nodes.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                _document.Nodes[existingIndex] = new ResourceNodeDefinition(kind, position, amount);
            }

            var points = applySymmetry
                ? MapSymmetry.ExpandPoint(position, _document.Width, _document.Height, _symmetry)
                : new[] { position };
            foreach (var point in points)
            {
                var duplicate = _document.Nodes.Any(node =>
                    node.Kind == kind && Vec2.Distance(node.Position, point) <= 0.05f);
                if (duplicate && index is int updatedIndex &&
                    Vec2.Distance(_document.Nodes[updatedIndex].Position, point) <= 0.05f)
                {
                    continue;
                }

                if (duplicate && index is null)
                {
                    continue;
                }

                if (duplicate)
                {
                    continue;
                }

                _document.Nodes.Add(new ResourceNodeDefinition(kind, point, amount));
            }
        });
    }

    public void RemoveResourceNode(int index)
    {
        if (index < 0 || index >= _document.Nodes.Count)
        {
            return;
        }

        ExecuteMutation(() => _document.Nodes.RemoveAt(index));
    }

    public void StampBase(
        Vec2 center,
        bool isMainBase,
        float arcAngleDegrees = 0f,
        int loamCount = 8,
        int lumenCount = 2,
        bool addStartSlot = false,
        bool applySymmetry = true)
    {
        var centerCell = GridGeometry.CellOf(center);
        if (!_document.Cells.Any() || centerCell.X < 0 || centerCell.Y < 0 ||
            centerCell.X >= _document.Width || centerCell.Y >= _document.Height)
        {
            throw new ArgumentOutOfRangeException(nameof(center), "Base center must be inside the map.");
        }

        var profileViolation = BaseLayoutRules.ValidateResourceProfile(loamCount, lumenCount, isMainBase);
        if (profileViolation is not null)
        {
            throw new ArgumentException(profileViolation, nameof(loamCount));
        }

        var padRadius = isMainBase ? BaseLayoutRules.MainBasePadRadius : BaseLayoutRules.BasePadRadius;
        var generatedNodes = BaseLayoutRules.BuildBaseNodes(
            center,
            arcAngleDegrees,
            loamCount,
            lumenCount,
            isMainBase);
        var mainBuilding = isMainBase
            ? BaseLayoutRules.MainBuildingPosition(center, arcAngleDegrees, generatedNodes)
            : center;

        ExecuteMutation(() =>
        {
            var centerIndex = centerCell.Y * _document.Width + centerCell.X;
            var baseLevel = _document.Cells[centerIndex] == TerrainKind.Land && !_document.Ramps[centerIndex]
                ? _document.Elevation[centerIndex]
                : (byte)0;

            // Flatten the full footprint of the pad (and its symmetric mirrors).
            var padCells = BoundingSquare(center, padRadius);
            foreach (var cell in ExpandCells(padCells, applySymmetry))
            {
                var index = cell.Y * _document.Width + cell.X;
                _document.Cells[index] = TerrainKind.Land;
                _document.Elevation[index] = baseLevel;
                _document.Ramps[index] = false;
            }

            // Flatten every resource node footprint so DataValidator's same-level
            // land-footprint check always passes, including on water/elevation edits.
            var stampedNodes = new List<ResourceNodeDefinition>();
            foreach (var node in generatedNodes)
            {
                var points = applySymmetry
                    ? MapSymmetry.ExpandPoint(node.Position, _document.Width, _document.Height, _symmetry)
                    : new[] { node.Position };
                var footprintRadius = node.Kind == ResourceKind.Lumen ? 0.60f : 0.55f;
                foreach (var point in points)
                {
                    var footprintCells = BoundingSquare(point, footprintRadius + 0.05f);
                    foreach (var cell in footprintCells)
                    {
                        if (!InBounds(cell))
                        {
                            continue;
                        }

                        var index = cell.Y * _document.Width + cell.X;
                        _document.Cells[index] = TerrainKind.Land;
                        _document.Elevation[index] = baseLevel;
                        _document.Ramps[index] = false;
                    }

                    if (!stampedNodes.Any(existing =>
                            existing.Kind == node.Kind &&
                            Vec2.Distance(existing.Position, point) <= 0.05f))
                    {
                        stampedNodes.Add(new ResourceNodeDefinition(node.Kind, point, node.Amount));
                    }
                }
            }

            var baseCenters = applySymmetry
                ? MapSymmetry.ExpandPoint(center, _document.Width, _document.Height, _symmetry)
                : new[] { center };
            foreach (var site in baseCenters)
            {
                if (!_document.BaseSites.Any(existing => Vec2.Distance(existing, site) <= 0.05f))
                {
                    _document.BaseSites.Add(site);
                }
            }

            foreach (var node in stampedNodes)
            {
                var duplicate = _document.Nodes.Any(existing =>
                    existing.Kind == node.Kind &&
                    Vec2.Distance(existing.Position, node.Position) <= 0.05f);
                if (!duplicate)
                {
                    _document.Nodes.Add(node);
                }
            }

            if (addStartSlot)
            {
                var nextSlot = _document.Starts.Count == 0
                    ? 0
                    : _document.Starts.Max(start => start.Slot) + 1;
                var startCenters = applySymmetry
                    ? MapSymmetry.ExpandPoint(mainBuilding, _document.Width, _document.Height, _symmetry)
                    : new[] { mainBuilding };
                foreach (var startCenter in startCenters)
                {
                    if (_document.Starts.Any(existing =>
                            Vec2.Distance(existing.Center, startCenter) <= 0.05f))
                    {
                        continue;
                    }

                    _document.Starts.Add(new StartLocation(nextSlot++, startCenter));
                }

                _document.Starts.Sort((left, right) => left.Slot.CompareTo(right.Slot));
            }

            if (baseLevel != 0 || _document.Ramps.Any(ramp => ramp))
            {
                _document.HasElevation = true;
            }
        });
    }

    // ---------------------------------------------------------------------
    // Objects
    // ---------------------------------------------------------------------

    public void UpsertWatchtower(
        string id,
        Vec2 position,
        double vision = 10.0,
        float captureRadius = 3.0f,
        bool applySymmetry = false) =>
        UpsertWatchtower(new WatchtowerDefinition(id, position, vision, captureRadius), applySymmetry);

    public void UpsertWatchtower(WatchtowerDefinition tower, bool applySymmetry = false)
    {
        ArgumentNullException.ThrowIfNull(tower);
        ExecuteMutation(() =>
        {
            var points = applySymmetry
                ? MapSymmetry.ExpandPoint(tower.Position, _document.Width, _document.Height, _symmetry)
                : new[] { tower.Position };
            for (var i = 0; i < points.Count; i++)
            {
                var id = i == 0 ? tower.Id : $"{tower.Id}_sym{i}";
                var entry = new WatchtowerDefinition(id, points[i], tower.Vision, tower.CaptureRadius);
                var index = _document.Watchtowers.FindIndex(existing => existing.Id == id);
                if (index >= 0)
                {
                    _document.Watchtowers[index] = entry;
                }
                else
                {
                    _document.Watchtowers.Add(entry);
                }
            }
        });
    }

    public void RemoveWatchtower(string id)
    {
        ExecuteMutation(() => _document.Watchtowers.RemoveAll(tower => tower.Id == id));
    }

    public void UpsertDestructible(
        string id,
        Vec2 position,
        float radius = 0.55f,
        int maxHp = 240,
        bool applySymmetry = false) =>
        UpsertDestructible(new DestructibleDefinition(id, position, radius, maxHp), applySymmetry);

    public void UpsertDestructible(DestructibleDefinition destructible, bool applySymmetry = false)
    {
        ArgumentNullException.ThrowIfNull(destructible);
        ExecuteMutation(() =>
        {
            var points = applySymmetry
                ? MapSymmetry.ExpandPoint(destructible.Position, _document.Width, _document.Height, _symmetry)
                : new[] { destructible.Position };
            for (var i = 0; i < points.Count; i++)
            {
                var id = i == 0 ? destructible.Id : $"{destructible.Id}_sym{i}";
                var entry = new DestructibleDefinition(id, points[i], destructible.Radius, destructible.MaxHp);
                var index = _document.Destructibles.FindIndex(existing => existing.Id == id);
                if (index >= 0)
                {
                    _document.Destructibles[index] = entry;
                }
                else
                {
                    _document.Destructibles.Add(entry);
                }
            }
        });
    }

    public void RemoveDestructible(string id)
    {
        ExecuteMutation(() => _document.Destructibles.RemoveAll(item => item.Id == id));
    }

    public void UpsertPreplacedUnit(PreplacedUnitDefinition unit)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ExecuteMutation(() =>
        {
            var index = _document.PreplacedUnits.FindIndex(existing => existing.Id == unit.Id);
            if (index >= 0)
            {
                _document.PreplacedUnits[index] = unit;
            }
            else
            {
                _document.PreplacedUnits.Add(unit);
            }
        });
    }

    public void UpsertPreplacedUnit(
        string id,
        int ownerSlot,
        string unitTypeId,
        Vec2 position,
        string? tag = null,
        string initialOrder = "idle",
        string? displayName = null,
        StoryUnitRole? storyRole = null,
        bool invulnerable = false,
        StoryRevivePolicy? revivePolicy = null,
        float hpMultiplier = 1f,
        float damageMultiplier = 1f,
        float facingDeg = 0f,
        IReadOnlyList<BossPhaseDefinition>? bossPhases = null) =>
        UpsertPreplacedUnit(new PreplacedUnitDefinition(
            id,
            ownerSlot,
            unitTypeId,
            position,
            tag,
            initialOrder,
            displayName,
            storyRole,
            invulnerable,
            revivePolicy,
            hpMultiplier,
            damageMultiplier,
            facingDeg,
            bossPhases));

    public void RemovePreplacedUnit(string id)
    {
        ExecuteMutation(() => _document.PreplacedUnits.RemoveAll(unit => unit.Id == id));
    }

    public void UpsertPreplacedBuilding(PreplacedBuildingDefinition building)
    {
        ArgumentNullException.ThrowIfNull(building);
        ExecuteMutation(() =>
        {
            var index = _document.PreplacedBuildings.FindIndex(existing => existing.Id == building.Id);
            if (index >= 0)
            {
                _document.PreplacedBuildings[index] = building;
            }
            else
            {
                _document.PreplacedBuildings.Add(building);
            }
        });
    }

    public void UpsertPreplacedBuilding(
        string id,
        int ownerSlot,
        string buildingTypeId,
        Vec2 position,
        bool isComplete = true,
        string? tag = null) =>
        UpsertPreplacedBuilding(new PreplacedBuildingDefinition(
            id,
            ownerSlot,
            buildingTypeId,
            position,
            isComplete,
            tag));

    public void RemovePreplacedBuilding(string id)
    {
        ExecuteMutation(() => _document.PreplacedBuildings.RemoveAll(building => building.Id == id));
    }

    // ---------------------------------------------------------------------
    // Areas, triggers & players
    // ---------------------------------------------------------------------

    public void UpsertArea(MapAreaDefinition area)
    {
        ArgumentNullException.ThrowIfNull(area);
        ExecuteMutation(() =>
        {
            var index = _document.Areas.FindIndex(existing => existing.Id == area.Id);
            if (index >= 0)
            {
                _document.Areas[index] = area;
            }
            else
            {
                _document.Areas.Add(area);
            }
        });
    }

    public void RemoveArea(string id)
    {
        ExecuteMutation(() => _document.Areas.RemoveAll(area => area.Id == id));
    }

    public void UpsertTrigger(MapTriggerDefinition trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ExecuteMutation(() =>
        {
            var index = _document.Triggers.FindIndex(existing => existing.Id == trigger.Id);
            if (index >= 0)
            {
                _document.Triggers[index] = trigger;
            }
            else
            {
                _document.Triggers.Add(trigger);
            }
        });
    }

    public void RemoveTrigger(string id)
    {
        ExecuteMutation(() => _document.Triggers.RemoveAll(trigger => trigger.Id == id));
    }

    public void ReorderTrigger(string id, int newIndex)
    {
        var index = _document.Triggers.FindIndex(trigger => trigger.Id == id);
        if (index < 0)
        {
            return;
        }

        var target = Math.Clamp(newIndex, 0, Math.Max(0, _document.Triggers.Count - 1));
        if (target == index)
        {
            return;
        }

        ExecuteMutation(() =>
        {
            var trigger = _document.Triggers[index];
            _document.Triggers.RemoveAt(index);
            _document.Triggers.Insert(target, trigger);
        });
    }

    public void ConfigurePlayerSlot(ScenarioPlayerSlotDefinition slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ExecuteMutation(() =>
        {
            var index = _document.PlayerSlots.FindIndex(existing => existing.Slot == slot.Slot);
            if (index >= 0)
            {
                _document.PlayerSlots[index] = slot;
            }
            else
            {
                _document.PlayerSlots.Add(slot);
                _document.PlayerSlots.Sort((left, right) => left.Slot.CompareTo(right.Slot));
            }
        });
    }

    public void SetMetadata(MapMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ExecuteMutation(() =>
        {
            _document.Metadata = metadata;
            if (metadata.Symmetry is not null)
            {
                _symmetry = MapSymmetry.ParseMode(metadata.Symmetry);
            }
        });
    }

    public void SetMetadata(
        string? id = null,
        string? name = null,
        string? biome = null,
        string? layout = null,
        string? symmetry = null,
        string? author = null,
        string? description = null,
        int? basesPerPlayer = null,
        int? loamPerPlayer = null,
        int? lumenPerPlayer = null,
        int? pathingTiles = null,
        int? waterRoutes = null)
    {
        ExecuteMutation(() =>
        {
            if (id is not null)
            {
                _document.Id = id;
            }

            if (name is not null)
            {
                _document.Name = name;
            }

            if (biome is not null)
            {
                _document.Biome = biome;
            }

            var current = _document.Metadata ?? new MapMetadata();
            _document.Metadata = current with
            {
                Layout = layout ?? current.Layout,
                Symmetry = symmetry ?? current.Symmetry,
                Author = author ?? current.Author,
                Description = description ?? current.Description,
                BasesPerPlayer = basesPerPlayer ?? current.BasesPerPlayer,
                LoamPerPlayer = loamPerPlayer ?? current.LoamPerPlayer,
                LumenPerPlayer = lumenPerPlayer ?? current.LumenPerPlayer,
                PathingTiles = pathingTiles ?? current.PathingTiles,
                WaterRoutes = waterRoutes ?? current.WaterRoutes
            };
            if (symmetry is not null)
            {
                _symmetry = MapSymmetry.ParseMode(symmetry);
            }
        });
    }

    public void SetBiome(string biome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(biome);
        ExecuteMutation(() => _document.Biome = biome);
    }

    // ---------------------------------------------------------------------
    // Story Studio v3: mission sheet, roster, objectives, shots, sequences,
    // barks, props, quiet zones, story units, campaign manifest & packs
    // ---------------------------------------------------------------------

    public void SetMissionStory(StoryMissionDefinition story)
    {
        ArgumentNullException.ThrowIfNull(story);
        ExecuteMutation(() => _document.Story = story);
    }

    public void ClearMissionStory() => ExecuteMutation(() => _document.Story = null);

    public void SetPlayerRoster(int slot, ScenarioRosterRestriction? roster)
    {
        if (slot < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), "Player slot must be non-negative.");
        }

        ExecuteMutation(() =>
        {
            var index = _document.PlayerSlots.FindIndex(existing => existing.Slot == slot);
            if (index >= 0)
            {
                _document.PlayerSlots[index] = _document.PlayerSlots[index] with { Roster = roster };
            }
            else
            {
                _document.PlayerSlots.Add(new ScenarioPlayerSlotDefinition(slot, Roster: roster));
                _document.PlayerSlots.Sort((left, right) => left.Slot.CompareTo(right.Slot));
            }
        });
    }

    public ScenarioRosterRestriction? GetPlayerRoster(int slot) =>
        _document.PlayerSlots.FirstOrDefault(existing => existing.Slot == slot)?.Roster;

    public void UpsertObjective(StoryObjectiveDefinition objective)
    {
        ArgumentNullException.ThrowIfNull(objective);
        ExecuteMutation(() =>
        {
            var index = _document.Objectives.FindIndex(existing => existing.Id == objective.Id);
            if (index >= 0)
            {
                _document.Objectives[index] = objective;
            }
            else
            {
                _document.Objectives.Add(objective);
            }
        });
    }

    public void RemoveObjective(string id) =>
        ExecuteMutation(() => _document.Objectives.RemoveAll(item => item.Id == id));

    public void UpsertCameraShot(CameraShotDefinition shot)
    {
        ArgumentNullException.ThrowIfNull(shot);
        ExecuteMutation(() =>
        {
            var index = _document.CameraShots.FindIndex(existing => existing.Id == shot.Id);
            if (index >= 0)
            {
                _document.CameraShots[index] = shot;
            }
            else
            {
                _document.CameraShots.Add(shot);
            }
        });
    }

    public void RemoveCameraShot(string id) =>
        ExecuteMutation(() => _document.CameraShots.RemoveAll(item => item.Id == id));

    public void UpsertStorySequence(StorySequenceDefinition sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        ExecuteMutation(() =>
        {
            var index = _document.StorySequences.FindIndex(existing => existing.Id == sequence.Id);
            if (index >= 0)
            {
                _document.StorySequences[index] = sequence;
            }
            else
            {
                _document.StorySequences.Add(sequence);
            }
        });
    }

    public void RemoveStorySequence(string id) =>
        ExecuteMutation(() => _document.StorySequences.RemoveAll(item => item.Id == id));

    public void UpsertStoryBark(StoryBarkDefinition bark)
    {
        ArgumentNullException.ThrowIfNull(bark);
        ExecuteMutation(() =>
        {
            var index = _document.StoryBarks.FindIndex(existing => existing.Id == bark.Id);
            if (index >= 0)
            {
                _document.StoryBarks[index] = bark;
            }
            else
            {
                _document.StoryBarks.Add(bark);
            }
        });
    }

    public void RemoveStoryBark(string id) =>
        ExecuteMutation(() => _document.StoryBarks.RemoveAll(item => item.Id == id));

    public void UpsertNarrativeProp(MapPropDefinition prop)
    {
        ArgumentNullException.ThrowIfNull(prop);
        ExecuteMutation(() =>
        {
            var index = _document.Props.FindIndex(existing => existing.Id == prop.Id);
            if (index >= 0)
            {
                _document.Props[index] = prop;
            }
            else
            {
                _document.Props.Add(prop);
            }
        });
    }

    public void RemoveNarrativeProp(string id) =>
        ExecuteMutation(() => _document.Props.RemoveAll(item => item.Id == id));

    public void UpsertQuietZone(QuietZoneDefinition zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        ExecuteMutation(() =>
        {
            var index = _document.QuietZones.FindIndex(existing => existing.Id == zone.Id);
            if (index >= 0)
            {
                _document.QuietZones[index] = zone;
            }
            else
            {
                _document.QuietZones.Add(zone);
            }
        });
    }

    public void RemoveQuietZone(string id) =>
        ExecuteMutation(() => _document.QuietZones.RemoveAll(item => item.Id == id));

    public void SetCampaignManifest(CampaignManifestDefinition manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ExecuteMutation(() => _campaignManifest = CloneManifest(manifest));
    }

    public void ClearCampaignManifest() => ExecuteMutation(() => _campaignManifest = null);

    public void UpsertCampaignMission(CampaignManifestMission mission)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ExecuteMutation(() =>
        {
            var manifest = EnsureManifest();
            var missions = (manifest.Missions ?? Array.Empty<CampaignManifestMission>()).ToList();
            var index = missions.FindIndex(existing => existing.Id == mission.Id);
            if (index >= 0)
            {
                missions[index] = mission;
            }
            else
            {
                missions.Add(mission);
            }

            _campaignManifest = manifest with { Missions = missions.ToArray() };
        });
    }

    public void UpsertCampaignIntermission(CampaignIntermissionDefinition intermission)
    {
        ArgumentNullException.ThrowIfNull(intermission);
        ExecuteMutation(() =>
        {
            var manifest = EnsureManifest();
            var intermissions = (manifest.Intermissions ?? Array.Empty<CampaignIntermissionDefinition>()).ToList();
            var index = intermissions.FindIndex(existing => existing.Id == intermission.Id);
            if (index >= 0)
            {
                intermissions[index] = intermission;
            }
            else
            {
                intermissions.Add(intermission);
            }

            _campaignManifest = manifest with { Intermissions = intermissions.ToArray() };
        });
    }

    public void UpsertCampaignDoctrine(CampaignDoctrineDefinition doctrine)
    {
        ArgumentNullException.ThrowIfNull(doctrine);
        ExecuteMutation(() =>
        {
            var manifest = EnsureManifest();
            var doctrines = (manifest.Doctrines ?? Array.Empty<CampaignDoctrineDefinition>()).ToList();
            var index = doctrines.FindIndex(existing => existing.Id == doctrine.Id);
            if (index >= 0)
            {
                doctrines[index] = doctrine;
            }
            else
            {
                doctrines.Add(doctrine);
            }

            _campaignManifest = manifest with { Doctrines = doctrines.ToArray() };
        });
    }

    public void UpsertCampaignHingeEvent(HingeEventDefinition hingeEvent)
    {
        ArgumentNullException.ThrowIfNull(hingeEvent);
        ExecuteMutation(() =>
        {
            var manifest = EnsureManifest();
            var events = (manifest.HingeEvents ?? Array.Empty<HingeEventDefinition>()).ToList();
            var index = events.FindIndex(existing => existing.Id == hingeEvent.Id);
            if (index >= 0)
            {
                events[index] = hingeEvent;
            }
            else
            {
                events.Add(hingeEvent);
            }

            _campaignManifest = manifest with { HingeEvents = events.ToArray() };
        });
    }

    public CampaignPack BuildCampaignPack(
        CampaignManifestDefinition? manifest = null,
        IReadOnlyDictionary<string, string>? extraMaps = null,
        IReadOnlyDictionary<string, string>? codex = null,
        IReadOnlyDictionary<string, string>? localization = null,
        IReadOnlyDictionary<string, byte[]>? portraits = null)
    {
        var resolvedManifest = manifest ?? _campaignManifest ?? new CampaignManifestDefinition(
            SchemaVersion: 2,
            Title: _document.Name,
            Author: _document.Metadata?.Author ?? string.Empty);
        var maps = new Dictionary<string, string>(StringComparer.Ordinal);
        if (extraMaps is not null)
        {
            foreach (var pair in extraMaps)
            {
                maps[pair.Key] = pair.Value;
            }
        }

        var currentKey = $"maps/{SanitizePackId(_document.Id)}.vcmap.json";
        maps[currentKey] = _document.ToJson();
        var pack = new CampaignPack
        {
            Manifest = resolvedManifest,
            Maps = maps,
            Codex = codex is null
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : new Dictionary<string, string>(codex, StringComparer.Ordinal),
            LocalizationFiles = localization is null
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : new Dictionary<string, string>(localization, StringComparer.Ordinal),
            Portraits = portraits is null
                ? new Dictionary<string, byte[]>(StringComparer.Ordinal)
                : new Dictionary<string, byte[]>(portraits, StringComparer.Ordinal)
        };
        return pack;
    }

    public byte[] ExportCampaignPack(CampaignManifestDefinition? manifest = null) =>
        CampaignPackArchive.CreatePack(BuildCampaignPack(manifest));

    public void ExportCampaignPack(
        string path,
        CampaignManifestDefinition? manifest = null,
        IReadOnlyDictionary<string, string>? extraMaps = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var bytes = CampaignPackArchive.CreatePack(BuildCampaignPack(manifest, extraMaps));
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(fullPath, bytes);
    }

    public CampaignPack ImportCampaignPack(string path, string? dataRoot = null, string? mapId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var (root, resolvedMapId) = ResolveImportOptions(dataRoot, mapId);
        var pack = CampaignPackArchive.Read(path);
        return ImportCampaignPack(pack, root, resolvedMapId);
    }

    public CampaignPack ImportCampaignPack(CampaignPack pack, string? dataRoot = null, string? mapId = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var (root, resolvedMapId) = ResolveImportOptions(dataRoot, mapId);
        if (pack.Maps.Count == 0)
        {
            throw new InvalidDataException("Campaign pack contains no maps.");
        }

        var selectedKey = ResolvePackMapKey(pack, resolvedMapId);
        var mapJson = pack.Maps[selectedKey];
        var sourceName = Path.GetFileName(selectedKey);
        var document = MapDocument.FromJson(mapJson, root, sourceName);
        _document = document;
        _symmetry = MapSymmetry.ParseMode(document.Metadata?.Symmetry);
        _campaignManifest = CloneManifest(pack.Manifest);
        SourcePath = null;
        ResetHistory();
        IsDirty = false;
        return pack;
    }

    private CampaignManifestDefinition EnsureManifest() =>
        _campaignManifest ?? new CampaignManifestDefinition(
            SchemaVersion: 2,
            Title: _document.Name,
            Author: _document.Metadata?.Author ?? string.Empty);

    private static (string DataRoot, string? MapId) ResolveImportOptions(string? dataRootOrMapId, string? mapId)
    {
        string? dataRoot = null;
        var resolvedMapId = mapId;
        if (!string.IsNullOrWhiteSpace(dataRootOrMapId))
        {
            var candidate = dataRootOrMapId!;
            if (Directory.Exists(candidate) &&
                File.Exists(Path.Combine(candidate, "terrain", "movement_classes.json")))
            {
                dataRoot = candidate;
            }
            else if (resolvedMapId is null)
            {
                resolvedMapId = candidate;
            }
            else if (Directory.Exists(candidate))
            {
                dataRoot = candidate;
            }
            else
            {
                resolvedMapId ??= candidate;
            }
        }

        dataRoot ??= FindDataRootForImport();
        return (Path.GetFullPath(dataRoot), resolvedMapId);
    }

    private static string ResolvePackMapKey(CampaignPack pack, string? mapId)
    {
        if (!string.IsNullOrWhiteSpace(mapId))
        {
            var wanted = mapId!.Trim();
            foreach (var key in pack.Maps.Keys.OrderBy(entry => entry, StringComparer.Ordinal))
            {
                var file = Path.GetFileName(key);
                if (string.Equals(key, wanted, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(file, wanted, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(file.Replace(".vcmap.json", string.Empty, StringComparison.OrdinalIgnoreCase), wanted, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(file.Replace(".json", string.Empty, StringComparison.OrdinalIgnoreCase), wanted, StringComparison.OrdinalIgnoreCase))
                {
                    return key;
                }
            }

            throw new KeyNotFoundException($"Campaign pack does not contain map '{wanted}'.");
        }

        var firstMissionMap = pack.Manifest.Missions?.FirstOrDefault()?.MapId;
        if (!string.IsNullOrWhiteSpace(firstMissionMap))
        {
            foreach (var key in pack.Maps.Keys.OrderBy(entry => entry, StringComparer.Ordinal))
            {
                if (Path.GetFileName(key).StartsWith(firstMissionMap!, StringComparison.OrdinalIgnoreCase))
                {
                    return key;
                }
            }
        }

        return pack.Maps.Keys.OrderBy(entry => entry, StringComparer.Ordinal).First();
    }

    private static string FindDataRootForImport()
    {
        var candidates = new List<string>
        {
            Path.Combine(Directory.GetCurrentDirectory(), "data"),
            Path.Combine(AppContext.BaseDirectory, "data")
        };
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            candidates.Add(Path.Combine(directory.FullName, "data"));
            directory = directory.Parent;
        }

        directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            candidates.Add(Path.Combine(directory.FullName, "data"));
            directory = directory.Parent;
        }

        foreach (var candidate in candidates)
        {
            if (File.Exists(Path.Combine(candidate, "terrain", "movement_classes.json")))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return Path.GetFullPath(Directory.GetCurrentDirectory());
    }

    private static string SanitizePackId(string id)
    {
        var builder = new System.Text.StringBuilder(id.Length);
        foreach (var ch in id)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.')
            {
                builder.Append(ch);
            }
            else
            {
                builder.Append('_');
            }
        }

        return builder.Length == 0 ? "map" : builder.ToString();
    }

    private static CampaignManifestDefinition? CloneManifest(CampaignManifestDefinition? manifest)
    {
        if (manifest is null)
        {
            return null;
        }

        return manifest with
        {
            Missions = manifest.Missions?.Select(mission => mission with
            {
                RequiresMissions = mission.RequiresMissions?.ToArray(),
                RequiresOutcomes = mission.RequiresOutcomes?.Select(edge => edge with { }).ToArray()
            }).ToArray(),
            HingeEvents = manifest.HingeEvents?.Select(hinge => hinge with
            {
                Perspectives = hinge.Perspectives?.Select(perspective => perspective with { }).ToArray(),
                SharedAnchors = hinge.SharedAnchors?.ToArray()
            }).ToArray(),
            Difficulties = manifest.Difficulties?.Select(difficulty => difficulty with { }).ToArray(),
            Doctrines = manifest.Doctrines?.Select(CloneDoctrine).ToArray(),
            Intermissions = manifest.Intermissions?.Select(intermission => intermission with
            {
                Condition = intermission.Condition is null ? null : intermission.Condition with { },
                ConversationIds = intermission.ConversationIds?.ToArray()
            }).ToArray(),
            Trials = manifest.Trials?.Select(trial => trial with
            {
                Mutators = trial.Mutators?.Select(mutator => mutator with { }).ToArray()
            }).ToArray()
        };
    }

    private static CampaignDoctrineDefinition CloneDoctrine(CampaignDoctrineDefinition doctrine) =>
        doctrine with
        {
            Options = doctrine.Options.Select(option => option with
            {
                Modifiers = option.Modifiers is null
                    ? new Dictionary<string, float>(StringComparer.Ordinal)
                    : new Dictionary<string, float>(option.Modifiers, StringComparer.Ordinal)
            }).ToArray()
        };

    // ---------------------------------------------------------------------
    // Validation
    // ---------------------------------------------------------------------

    public MapValidationReport Validate(MatchCatalog catalog, MovementTable table) =>
        MapValidator.Validate(_document, catalog, table);

    // ---------------------------------------------------------------------
    // Internals
    // ---------------------------------------------------------------------

    private Snapshot Capture() => new(_document.Clone(), _symmetry, CloneManifest(_campaignManifest));

    private void Restore(Snapshot snapshot)
    {
        _document = snapshot.Document.Clone();
        _symmetry = snapshot.Symmetry;
        _campaignManifest = CloneManifest(snapshot.CampaignManifest);
    }

    private void ResetHistory()
    {
        _undo.Clear();
        _redo.Clear();
        _strokeActive = false;
        _strokeBefore = null;
        _strokeMutated = false;
    }

    private void PushUndo(Snapshot snapshot)
    {
        _undo.Add(snapshot);
        if (_undo.Count > MaxHistoryDepth)
        {
            _undo.RemoveAt(0);
        }

        _redo.Clear();
    }

    private void ExecuteMutation(Action mutation)
    {
        if (_strokeActive)
        {
            _strokeBefore ??= Capture();
            mutation();
            _strokeMutated = true;
            IsDirty = true;
            return;
        }

        var before = Capture();
        mutation();
        PushUndo(before);
        IsDirty = true;
    }

    private bool InBounds(GridPos cell) =>
        cell.X >= 0 && cell.Y >= 0 && cell.X < _document.Width && cell.Y < _document.Height;

    private List<GridPos> ExpandCells(IEnumerable<GridPos> cells, bool applySymmetry)
    {
        var result = new List<GridPos>();
        var seen = new HashSet<GridPos>();
        foreach (var cell in cells)
        {
            if (!InBounds(cell))
            {
                continue;
            }

            var expanded = applySymmetry
                ? MapSymmetry.ExpandCell(cell, _document.Width, _document.Height, _symmetry)
                : new[] { cell };
            foreach (var candidate in expanded)
            {
                if (InBounds(candidate) && seen.Add(candidate))
                {
                    result.Add(candidate);
                }
            }
        }

        return result;
    }

    private void ApplyTerrainCells(IReadOnlyList<GridPos> cells, TerrainKind kind)
    {
        foreach (var cell in cells)
        {
            var index = cell.Y * _document.Width + cell.X;
            _document.Cells[index] = kind;
            if (kind != TerrainKind.Land)
            {
                _document.Elevation[index] = 0;
                _document.Ramps[index] = false;
            }
        }

        if (cells.Count > 0)
        {
            RecalculateRampBaseElevations();
            if (!_document.Elevation.Any(level => level != 0) && !_document.Ramps.Any(ramp => ramp))
            {
                _document.HasElevation = false;
            }
        }
    }

    private void RecalculateRampBaseElevations()
    {
        var width = _document.Width;
        var height = _document.Height;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                if (!_document.Ramps[index])
                {
                    continue;
                }

                if (_document.Cells[index] != TerrainKind.Land)
                {
                    _document.Ramps[index] = false;
                    _document.Elevation[index] = 0;
                    continue;
                }

                var lowest = (byte)3;
                var found = false;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    {
                        continue;
                    }

                    var neighborIndex = ny * width + nx;
                    if (_document.Ramps[neighborIndex] ||
                        _document.Cells[neighborIndex] != TerrainKind.Land)
                    {
                        continue;
                    }

                    lowest = Math.Min(lowest, _document.Elevation[neighborIndex]);
                    found = true;
                }

                _document.Elevation[index] = found ? lowest : (byte)0;
            }
        }
    }

    private List<GridPos> BoundingSquare(Vec2 center, float radius)
    {
        var minX = (int)MathF.Floor(center.X - radius);
        var maxX = (int)MathF.Floor(center.X + radius);
        var minY = (int)MathF.Floor(center.Y - radius);
        var maxY = (int)MathF.Floor(center.Y + radius);
        var cells = new List<GridPos>();
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var cell = new GridPos(x, y);
                if (InBounds(cell))
                {
                    cells.Add(cell);
                }
            }
        }

        return cells;
    }

    private static List<GridPos> Bresenham(GridPos from, GridPos to)
    {
        var cells = new List<GridPos>();
        var x = from.X;
        var y = from.Y;
        var dx = Math.Abs(to.X - from.X);
        var dy = Math.Abs(to.Y - from.Y);
        var sx = from.X < to.X ? 1 : -1;
        var sy = from.Y < to.Y ? 1 : -1;
        var err = dx - dy;
        while (true)
        {
            cells.Add(new GridPos(x, y));
            if (x == to.X && y == to.Y)
            {
                break;
            }

            var e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                x += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y += sy;
            }
        }

        return cells;
    }

}
