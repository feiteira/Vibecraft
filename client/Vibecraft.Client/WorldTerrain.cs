using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client;

/// <summary>
/// Continuous procedural heightfield, smoothed terrain mask, auto-generated road
/// causeways and triangulated terrain mesh built over the deterministic
/// simulation TerrainGrid. The simulation still reads the integer grid; the
/// presentation layer uses this continuous sculpted landscape.
/// </summary>
internal sealed class TerrainField
{
    public const int Subdivision = 2;
    public const int SkirtTiles = 20;
    public const int PixelsPerTile = 4;
    public const float WaterLevel = -0.08f;
    public const float DeepBed = -0.85f;
    public const float ShallowBed = -0.24f;
    public const float TierStep = 0.72f;

    private readonly TerrainGrid _grid;
    private readonly int _w;
    private readonly int _h;
    private readonly TerrainKind[] _kind;
    private readonly byte[] _elev;
    private readonly bool[] _ramp;
    private readonly float[] _solidCell;
    private readonly float[] _bedCell;
    private readonly float[] _cliffCell;
    private readonly float[] _signedCell;
    private readonly float[] _dampCell;
    private readonly int[] _bridgeComponent;
    private readonly List<BridgeSpan> _bridges = new();
    private readonly List<(Vector2 A, Vector2 B)> _roadSegments = new();
    private readonly float _seed;
    private byte[]? _topographicBasePixels;
    private int _topographicBaseScale;
    private string? _topographicBaseScenarioId;
    private BiomeLook? _topographicBaseLook;

    internal readonly record struct BridgeSpan(int Id, bool Horizontal, float CenterAlong, float HalfSpan, float MinX, float MaxX, float MinY, float MaxY);

    public TerrainField(TerrainGrid grid, MatchScenario scenario)
    {
        _grid = grid;
        _w = grid.Width;
        _h = grid.Height;
        _seed = StableSeed(scenario.Id);
        var count = _w * _h;
        _kind = new TerrainKind[count];
        _elev = new byte[count];
        _ramp = new bool[count];
        _solidCell = new float[count];
        _bedCell = new float[count];
        _cliffCell = new float[count];
        _signedCell = new float[count];
        _dampCell = new float[count];
        _bridgeComponent = new int[count];
        Array.Fill(_bridgeComponent, -1);

        for (var y = 0; y < _h; y++)
        {
            for (var x = 0; x < _w; x++)
            {
                var i = y * _w + x;
                _kind[i] = grid[x, y];
                _elev[i] = grid.HasElevation ? grid.GetElevation(x, y) : (byte)0;
                _ramp[i] = grid.HasElevation && grid.IsRamp(x, y);
            }
        }

        // Cell base heights: tiered land, ramp midpoints, water beds and rugged cliff crags.
        for (var y = 0; y < _h; y++)
        {
            for (var x = 0; x < _w; x++)
            {
                var i = y * _w + x;
                switch (_kind[i])
                {
                    case TerrainKind.Land:
                        _solidCell[i] = _ramp[i]
                            ? (_elev[i] + 0.5f) * TierStep
                            : _elev[i] * TierStep;
                        _bedCell[i] = 0f;
                        break;
                    case TerrainKind.ShallowWater:
                        _solidCell[i] = 0f;
                        _bedCell[i] = ShallowBed;
                        break;
                    case TerrainKind.DeepWater:
                        _solidCell[i] = 0f;
                        _bedCell[i] = DeepBed;
                        break;
                    case TerrainKind.Bridge:
                        _solidCell[i] = 0f;
                        _bedCell[i] = ShallowBed - 0.04f;
                        break;
                    default:
                        _solidCell[i] = 0f;
                        _bedCell[i] = 0f;
                        break;
                }
            }
        }

        for (var y = 0; y < _h; y++)
        {
            for (var x = 0; x < _w; x++)
            {
                var i = y * _w + x;
                if (_kind[i] != TerrainKind.Cliff)
                {
                    continue;
                }

                var maxNeighbor = 0f;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                        {
                            continue;
                        }

                        var nx = x + dx;
                        var ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= _w || ny >= _h)
                        {
                            continue;
                        }

                        var ni = ny * _w + nx;
                        if (_kind[ni] == TerrainKind.Land)
                        {
                            var h = _ramp[ni] ? (_elev[ni] + 0.5f) * TierStep : _elev[ni] * TierStep;
                            maxNeighbor = MathF.Max(maxNeighbor, h);
                        }
                    }
                }

                var hash = Hash2D(x, y, _seed * 13.7f);
                _solidCell[i] = maxNeighbor + 1.15f + 0.70f * hash;
                _bedCell[i] = 0f;
            }
        }

        // Cliff / rock-strata mask at cell resolution.
        for (var y = 0; y < _h; y++)
        {
            for (var x = 0; x < _w; x++)
            {
                var i = y * _w + x;
                if (_kind[i] == TerrainKind.Cliff)
                {
                    _cliffCell[i] = 1f;
                    continue;
                }

                if (_kind[i] != TerrainKind.Land)
                {
                    continue;
                }

                var factor = 0f;
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                        {
                            continue;
                        }

                        var nx = x + dx;
                        var ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= _w || ny >= _h)
                        {
                            continue;
                        }

                        var ni = ny * _w + nx;
                        if (_kind[ni] == TerrainKind.Cliff)
                        {
                            factor = MathF.Max(factor, 0.72f);
                        }
                        else if (_kind[ni] == TerrainKind.Land && !_ramp[ni] && !_ramp[i] &&
                                 MathF.Abs(_elev[ni] - _elev[i]) >= 1)
                        {
                            factor = MathF.Max(factor, 0.55f);
                        }
                    }
                }

                _cliffCell[i] = factor;
            }
        }

        BuildSignedWaterField();
        BuildBridgeSpans();
        BuildDampingField(scenario);
        BuildRoadNetwork(scenario);
    }

    public TerrainGrid Grid => _grid;
    public int Width => _w;
    public int Height => _h;
    public string? LastTopographicScenarioId => _topographicBaseScenarioId;

    public static float StableSeed(string id)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (var c in id)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return (hash & 0xFFFF) / 65535f;
        }
    }

    private void BuildSignedWaterField()
    {
        const float Inf = 1e6f;
        var distLand = new float[_w * _h];
        var distWater = new float[_w * _h];
        const float Diag = 1.41421356f;
        for (var i = 0; i < distLand.Length; i++)
        {
            var isVisualWater = _kind[i] is TerrainKind.ShallowWater or TerrainKind.DeepWater or TerrainKind.Bridge;
            distLand[i] = isVisualWater ? Inf : 0f;
            distWater[i] = isVisualWater ? 0f : Inf;
        }

        static bool IsVisualWater(TerrainKind k) => k is TerrainKind.ShallowWater or TerrainKind.DeepWater or TerrainKind.Bridge;
        foreach (var (dist, wantWater) in new[] { (distLand, false), (distWater, true) })
        {
            for (var y = 0; y < _h; y++)
            {
                for (var x = 0; x < _w; x++)
                {
                    var i = y * _w + x;
                    if ((!wantWater && !IsVisualWater(_kind[i]))) continue;
                    if ((wantWater && IsVisualWater(_kind[i]))) continue;
                    var best = dist[i];
                    if (x > 0) best = MathF.Min(best, dist[i - 1] + 1f);
                    if (y > 0) best = MathF.Min(best, dist[i - _w] + 1f);
                    if (x > 0 && y > 0) best = MathF.Min(best, dist[i - _w - 1] + Diag);
                    if (x + 1 < _w && y > 0) best = MathF.Min(best, dist[i - _w + 1] + Diag);
                    dist[i] = best;
                }
            }

            for (var y = _h - 1; y >= 0; y--)
            {
                for (var x = _w - 1; x >= 0; x--)
                {
                    var i = y * _w + x;
                    if ((!wantWater && !IsVisualWater(_kind[i]))) continue;
                    if ((wantWater && IsVisualWater(_kind[i]))) continue;
                    var best = dist[i];
                    if (x + 1 < _w) best = MathF.Min(best, dist[i + 1] + 1f);
                    if (y + 1 < _h) best = MathF.Min(best, dist[i + _w] + 1f);
                    if (x + 1 < _w && y + 1 < _h) best = MathF.Min(best, dist[i + _w + 1] + Diag);
                    if (x > 0 && y + 1 < _h) best = MathF.Min(best, dist[i + _w - 1] + Diag);
                    dist[i] = best;
                }
            }
        }

        for (var i = 0; i < _w * _h; i++)
        {
            var isWater = IsVisualWater(_kind[i]);
            _signedCell[i] = isWater ? -distLand[i] : distWater[i];
        }
    }

    private void BuildBridgeSpans()
    {
        var visited = new bool[_w * _h];
        var queue = new Queue<int>();
        var nextId = 0;
        for (var y = 0; y < _h; y++)
        {
            for (var x = 0; x < _w; x++)
            {
                var start = y * _w + x;
                if (_kind[start] != TerrainKind.Bridge || visited[start])
                {
                    continue;
                }

                visited[start] = true;
                queue.Clear();
                queue.Enqueue(start);
                var minX = x;
                var maxX = x;
                var minY = y;
                var maxY = y;
                var cells = new List<int>();
                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    cells.Add(current);
                    var cx = current % _w;
                    var cy = current / _w;
                    minX = Math.Min(minX, cx);
                    maxX = Math.Max(maxX, cx);
                    minY = Math.Min(minY, cy);
                    maxY = Math.Max(maxY, cy);
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var nx = cx + dx;
                        var ny = cy + dy;
                        if (nx < 0 || ny < 0 || nx >= _w || ny >= _h)
                        {
                            continue;
                        }

                        var ni = ny * _w + nx;
                        if (_kind[ni] != TerrainKind.Bridge || visited[ni])
                        {
                            continue;
                        }

                        visited[ni] = true;
                        queue.Enqueue(ni);
                    }
                }

                var horizontal = (maxX - minX) >= (maxY - minY);
                var minAlong = horizontal ? minX : minY;
                var maxAlong = horizontal ? maxX : maxY;
                var centerAlong = (minAlong + maxAlong + 1) * 0.5f;
                var halfSpan = MathF.Max(0.75f, (maxAlong - minAlong + 1) * 0.5f);
                var span = new BridgeSpan(nextId, horizontal, centerAlong, halfSpan, minX, maxX, minY, maxY);
                _bridges.Add(span);
                foreach (var cell in cells)
                {
                    _bridgeComponent[cell] = nextId;
                }

                nextId++;
            }
        }
    }

    private void BuildDampingField(MatchScenario scenario)
    {
        const float Inf = 1e6f;
        var dist = new float[_w * _h];
        Array.Fill(dist, Inf);
        void Mark(float px, float py)
        {
            var cx = Math.Clamp((int)MathF.Floor(px), 0, _w - 1);
            var cy = Math.Clamp((int)MathF.Floor(py), 0, _h - 1);
            dist[cy * _w + cx] = 0f;
        }

        foreach (var start in scenario.Starts)
        {
            Mark(start.Center.X, start.Center.Y);
        }

        foreach (var node in scenario.Nodes)
        {
            Mark(node.Position.X, node.Position.Y);
        }

        foreach (var tower in scenario.Watchtowers)
        {
            Mark(tower.Position.X, tower.Position.Y);
        }

        foreach (var destructible in scenario.Destructibles)
        {
            Mark(destructible.Position.X, destructible.Position.Y);
        }

        for (var i = 0; i < _w * _h; i++)
        {
            if (_ramp[i] || _kind[i] == TerrainKind.Bridge)
            {
                dist[i] = 0f;
            }
        }

        const float Diag = 1.41421356f;
        for (var y = 0; y < _h; y++)
        {
            for (var x = 0; x < _w; x++)
            {
                var i = y * _w + x;
                var best = dist[i];
                if (x > 0) best = MathF.Min(best, dist[i - 1] + 1f);
                if (y > 0) best = MathF.Min(best, dist[i - _w] + 1f);
                if (x > 0 && y > 0) best = MathF.Min(best, dist[i - _w - 1] + Diag);
                if (x + 1 < _w && y > 0) best = MathF.Min(best, dist[i - _w + 1] + Diag);
                dist[i] = best;
            }
        }

        for (var y = _h - 1; y >= 0; y--)
        {
            for (var x = _w - 1; x >= 0; x--)
            {
                var i = y * _w + x;
                var best = dist[i];
                if (x + 1 < _w) best = MathF.Min(best, dist[i + 1] + 1f);
                if (y + 1 < _h) best = MathF.Min(best, dist[i + _w] + 1f);
                if (x + 1 < _w && y + 1 < _h) best = MathF.Min(best, dist[i + _w + 1] + Diag);
                if (x > 0 && y + 1 < _h) best = MathF.Min(best, dist[i + _w - 1] + Diag);
                dist[i] = best;
            }
        }

        for (var i = 0; i < _w * _h; i++)
        {
            _dampCell[i] = SmoothStep(0f, 1.8f, dist[i]);
        }
    }

    private bool IsWalkable(int x, int y) =>
        x >= 0 && y >= 0 && x < _w && y < _h &&
        _kind[y * _w + x] is TerrainKind.Land or TerrainKind.Bridge;

    private GridPos SnapWalkable(Vec2 position)
    {
        var cx = Math.Clamp((int)MathF.Floor(position.X), 0, _w - 1);
        var cy = Math.Clamp((int)MathF.Floor(position.Y), 0, _h - 1);
        if (IsWalkable(cx, cy))
        {
            return new GridPos(cx, cy);
        }

        GridPos best = new(cx, cy);
        var bestDist = float.MaxValue;
        for (var r = 1; r <= 4; r++)
        {
            for (var dy = -r; dy <= r; dy++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    var nx = cx + dx;
                    var ny = cy + dy;
                    if (!IsWalkable(nx, ny))
                    {
                        continue;
                    }

                    var d = MathF.Abs(nx + 0.5f - position.X) + MathF.Abs(ny + 0.5f - position.Y);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = new GridPos(nx, ny);
                    }
                }
            }

            if (bestDist < float.MaxValue)
            {
                return best;
            }
        }

        return best;
    }

    private void BuildRoadNetwork(MatchScenario scenario)
    {
        var anchorCells = new List<GridPos>();
        void AddAnchor(Vec2 p)
        {
            var cell = SnapWalkable(p);
            if (IsWalkable(cell.X, cell.Y) && !anchorCells.Contains(cell))
            {
                anchorCells.Add(cell);
            }
        }

        foreach (var start in scenario.Starts)
        {
            AddAnchor(start.Center);
        }

        // Resource cluster centroids (single-linkage within 3 tiles).
        var nodes = scenario.Nodes;
        var visited = new bool[nodes.Count];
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
                var cur = queue.Dequeue();
                cluster.Add(nodes[cur]);
                for (var j = 0; j < nodes.Count; j++)
                {
                    if (!visited[j] &&
                        Vec2.DistanceSquared(nodes[cur].Position, nodes[j].Position) <= 9f)
                    {
                        visited[j] = true;
                        queue.Enqueue(j);
                    }
                }
            }

            var cx = cluster.Average(n => n.Position.X);
            var cy = cluster.Average(n => n.Position.Y);
            AddAnchor(new Vec2(cx, cy));
        }

        foreach (var tower in scenario.Watchtowers)
        {
            AddAnchor(tower.Position);
        }

        foreach (var destructible in scenario.Destructibles)
        {
            AddAnchor(destructible.Position);
        }

        // Bridgeheads (land cells touching bridge cells; grouped components pick a few).
        for (var c = 0; c < _bridges.Count; c++)
        {
            var bridgeNeighbors = new List<GridPos>();
            for (var y = 0; y < _h; y++)
            {
                for (var x = 0; x < _w; x++)
                {
                    if (_bridgeComponent[y * _w + x] != c)
                    {
                        continue;
                    }

                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var nx = x + dx;
                        var ny = y + dy;
                        if (IsWalkable(nx, ny) && _kind[ny * _w + nx] == TerrainKind.Land)
                        {
                            var cell = new GridPos(nx, ny);
                            if (!bridgeNeighbors.Contains(cell))
                            {
                                bridgeNeighbors.Add(cell);
                            }
                        }
                    }
                }
            }

            bridgeNeighbors.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            if (bridgeNeighbors.Count > 0)
            {
                AddAnchor(GridGeometry.CellCenter(bridgeNeighbors[0]));
                AddAnchor(GridGeometry.CellCenter(bridgeNeighbors[^1]));
                if (bridgeNeighbors.Count > 3)
                {
                    AddAnchor(GridGeometry.CellCenter(bridgeNeighbors[bridgeNeighbors.Count / 2]));
                }
            }
        }

        if (anchorCells.Count < 2)
        {
            return;
        }

        var total = _w * _h;
        var inTree = new bool[anchorCells.Count];
        var anchorAtCell = new Dictionary<int, List<int>>();
        for (var i = 0; i < anchorCells.Count; i++)
        {
            var index = anchorCells[i].Y * _w + anchorCells[i].X;
            if (!anchorAtCell.TryGetValue(index, out var list))
            {
                list = new List<int>();
                anchorAtCell[index] = list;
            }

            list.Add(i);
        }

        void MarkTreeAt(int cellIndex)
        {
            if (anchorAtCell.TryGetValue(cellIndex, out var list))
            {
                foreach (var idx in list)
                {
                    inTree[idx] = true;
                }
            }
        }

        inTree[0] = true;
        MarkTreeAt(anchorCells[0].Y * _w + anchorCells[0].X);
        var connected = inTree.Count(flag => flag);

        var dist = new int[total];
        var cameFrom = new int[total];
        var heap = new PriorityQueue<int, (int Cost, int Cell)>();
        while (connected < anchorCells.Count)
        {
            Array.Fill(dist, int.MaxValue);
            Array.Fill(cameFrom, -1);
            heap.Clear();
            for (var i = 0; i < anchorCells.Count; i++)
            {
                if (!inTree[i]) continue;
                var idx = anchorCells[i].Y * _w + anchorCells[i].X;
                if (dist[idx] != 0)
                {
                    dist[idx] = 0;
                    heap.Enqueue(idx, (0, idx));
                }
            }

            var foundCell = -1;
            while (heap.Count > 0)
            {
                var current = heap.Dequeue();
                if (!anchorAtCell.TryGetValue(current, out var indexList))
                {
                    indexList = null;
                }

                var currentDist = dist[current];
                // Skip stale priority entries.
                if (indexList is not null && indexList.Any(i => !inTree[i]))
                {
                    foundCell = current;
                    break;
                }

                var cx = current % _w;
                var cy = current / _w;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var nx = cx + dx;
                    var ny = cy + dy;
                    if (!IsWalkable(nx, ny)) continue;
                    var ni = ny * _w + nx;
                    if (!_grid.CanTraverse(new GridPos(cx, cy), new GridPos(nx, ny), MovementClass.Terrestrial)) continue;
                    var nd = currentDist + 1;
                    if (nd >= dist[ni]) continue;
                    dist[ni] = nd;
                    cameFrom[ni] = current;
                    heap.Enqueue(ni, (nd, ni));
                }
            }

            if (foundCell < 0)
            {
                break;
            }

            // Reconstruct path back to the existing tree and stamp road segments.
            var path = new List<Vector2>();
            var cursor = foundCell;
            while (cursor >= 0)
            {
                var cx = cursor % _w;
                var cy = cursor / _w;
                path.Add(new Vector2(cx + 0.5f, cy + 0.5f));
                var parent = cameFrom[cursor];
                if (parent < 0 || dist[cursor] == 0)
                {
                    break;
                }

                cursor = parent;
            }

            path.Reverse();
            for (var i = 0; i + 1 < path.Count; i++)
            {
                if (_roadSegments.Count < 4096)
                {
                    _roadSegments.Add((path[i], path[i + 1]));
                }
            }

            foreach (var idx in anchorAtCell[foundCell])
            {
                if (!inTree[idx])
                {
                    inTree[idx] = true;
                    connected++;
                }
            }

            // If multiple anchors share the reached cell, mark them all.
            MarkTreeAt(foundCell);
        }
    }

    public float VisualHeightAt(float x, float z)
    {
        EvaluateSurface(x, z, out var height, out _, out _);
        return height;
    }

    public float SurfaceHeightAt(float x, float z)
    {
        if (x >= 0f && z >= 0f && x < _w && z < _h)
        {
            var cx = Math.Clamp((int)MathF.Floor(x), 0, _w - 1);
            var cz = Math.Clamp((int)MathF.Floor(z), 0, _h - 1);
            if (_kind[cz * _w + cx] == TerrainKind.Bridge)
            {
                var compId = _bridgeComponent[cz * _w + cx];
                if (compId >= 0 && compId < _bridges.Count)
                {
                    var span = _bridges[compId];
                    var along = span.Horizontal ? x : z;
                    var t = Math.Clamp((along - span.CenterAlong) / span.HalfSpan, -1f, 1f);
                    return 0.10f + 0.10f * (1f - t * t);
                }
            }
        }

        return VisualHeightAt(x, z);
    }

    public float BridgeDeckHeightAt(float x, float z) => SurfaceHeightAt(x, z);

    public bool IsInsidePlayable(float x, float z) => x >= 0f && z >= 0f && x < _w && z < _h;

    public TerrainKind KindAt(float x, float z)
    {
        if (!IsInsidePlayable(x, z))
        {
            return TerrainKind.Land;
        }

        return _kind[Math.Clamp((int)MathF.Floor(z), 0, _h - 1) * _w + Math.Clamp((int)MathF.Floor(x), 0, _w - 1)];
    }

    public bool IsBridgeAt(float x, float z) => KindAt(x, z) == TerrainKind.Bridge;

    public IReadOnlyList<BridgeSpan> BridgeSpans => _bridges;

    public float SampleCliffMask(float x, float z) => SampleBilinear(_cliffCell, x, z, sharp: false);

    public float SampleDamping(float x, float z) => SampleBilinear(_dampCell, x, z, sharp: false);

    public float SampleSignedWater(float x, float z) => SampleBilinear(_signedCell, x, z, sharp: false);

    internal float SampleRoadMask(byte[] maskPixels, int width, int height, float x, float z, float minX, float minZ)
    {
        var px = (int)((x - minX) * PixelsPerTile);
        var py = (int)((z - minZ) * PixelsPerTile);
        if (px < 0 || py < 0 || px >= width || py >= height)
        {
            return 0f;
        }

        return maskPixels[(py * width + px) * 4 + 2] / 255f;
    }

    private void EvaluateSurface(float x, float z, out float height, out float shoreFactor, out float cliffMask)
    {
        var outsideMap = x < 0f || z < 0f || x >= _w || z >= _h;
        if (outsideMap)
        {
            var clampedX = Math.Clamp(x, 0.001f, _w - 0.001f);
            var clampedZ = Math.Clamp(z, 0.001f, _h - 0.001f);
            var edgeCx = Math.Clamp((int)MathF.Floor(clampedX), 0, _w - 1);
            var edgeCz = Math.Clamp((int)MathF.Floor(clampedZ), 0, _h - 1);
            var edgeKind = _kind[edgeCz * _w + edgeCx];
            EvaluateInterior(clampedX, clampedZ, out var baseH, out var shore, out var cliff);
            var distOut = MathF.Max(MathF.Max(-x, x - _w), MathF.Max(-z, z - _h));
            if (edgeKind is TerrainKind.ShallowWater or TerrainKind.DeepWater or TerrainKind.Bridge)
            {
                // Continue river channels and coastlines outward instead of truncating them.
                height = baseH;
                shoreFactor = shore;
                cliffMask = cliff;
                return;
            }

            var rimNoise = Fbm(x * 0.13f + _seed * 7.3f, z * 0.13f - _seed * 3.1f, 3);
            var rim = SmoothStep(0.8f, 15f, distOut) * (1.5f + 1.9f * rimNoise);
            var ridge = SmoothStep(2f, 22f, distOut) * 0.9f * Fbm(x * 0.31f + 11.7f, z * 0.31f + 4.9f, 2);
            height = baseH + rim + ridge;
            shoreFactor = 1f;
            cliffMask = Math.Clamp(cliff + SmoothStep(0.6f, 9f, distOut) * 0.9f, 0f, 1f);
            return;
        }

        EvaluateInterior(x, z, out height, out shoreFactor, out cliffMask);
    }

    private void EvaluateInterior(float x, float z, out float height, out float shoreFactor, out float cliffMask)
    {
        var solid = SampleSolid(x, z);
        var bed = SampleBilinear(_bedCell, x, z, sharp: false);
        var signed = SampleSignedWater(x, z);
        var edgeNoise = (Fbm(x * 0.55f + _seed * 5.1f, z * 0.55f - _seed * 2.3f, 3) - 0.5f) * 1.05f;
        var sd = signed + edgeNoise;
        shoreFactor = SmoothStep(-0.75f, 0.75f, sd);
        var h = bed + (solid - bed) * shoreFactor;
        cliffMask = SampleCliffMask(x, z);
        var micro = (Fbm(x * 0.35f + _seed * 9.1f, z * 0.35f + _seed * 4.7f, 2) - 0.5f) * 0.18f;
        var damp = SampleDamping(x, z);
        h += micro * damp * shoreFactor * (1f - Math.Clamp(cliffMask, 0f, 1f));
        height = h;
    }

    private float SampleSolid(float x, float z)
    {
        var cellX = Math.Clamp((int)MathF.Floor(x), 0, _w - 1);
        var cellY = Math.Clamp((int)MathF.Floor(z), 0, _h - 1);
        var rampNear = false;
        for (var dy = -1; dy <= 1 && !rampNear; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                var nx = cellX + dx;
                var ny = cellY + dy;
                if (nx >= 0 && ny >= 0 && nx < _w && ny < _h && _ramp[ny * _w + nx])
                {
                    rampNear = true;
                    break;
                }
            }
        }

        return SampleBilinear(_solidCell, x, z, sharp: !rampNear);
    }

    private float SampleBilinear(float[] values, float x, float z, bool sharp)
    {
        var u = x - 0.5f;
        var v = z - 0.5f;
        var x0 = (int)MathF.Floor(u);
        var y0 = (int)MathF.Floor(v);
        var fx = u - x0;
        var fy = v - y0;
        if (sharp)
        {
            fx = SmoothStep(0.36f, 0.64f, fx);
            fy = SmoothStep(0.36f, 0.64f, fy);
        }

        int ClampX(int cx) => Math.Clamp(cx, 0, _w - 1);
        int ClampY(int cy) => Math.Clamp(cy, 0, _h - 1);
        var ax = ClampX(x0);
        var bx = ClampX(x0 + 1);
        var ay = ClampY(y0);
        var by = ClampY(y0 + 1);
        var v00 = values[ay * _w + ax];
        var v10 = values[ay * _w + bx];
        var v01 = values[by * _w + ax];
        var v11 = values[by * _w + bx];
        var top = v00 + (v10 - v00) * fx;
        var bottom = v01 + (v11 - v01) * fx;
        return top + (bottom - top) * fy;
    }

    public static float SmoothStep(float edge0, float edge1, float x)
    {
        if (MathF.Abs(edge1 - edge0) < 1e-6f)
        {
            return x < edge0 ? 0f : 1f;
        }

        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public static float Hash2D(int x, int y, float seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263) ^ (uint)(int)(seed * 100057f);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    public static float ValueNoise(float x, float y)
    {
        var xi = (int)MathF.Floor(x);
        var yi = (int)MathF.Floor(y);
        var fx = x - xi;
        var fy = y - yi;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        var a = Hash2D(xi, yi, 0.37f);
        var b = Hash2D(xi + 1, yi, 0.37f);
        var c = Hash2D(xi, yi + 1, 0.37f);
        var d = Hash2D(xi + 1, yi + 1, 0.37f);
        var top = a + (b - a) * fx;
        var bottom = c + (d - c) * fx;
        return top + (bottom - top) * fy;
    }

    public static float Fbm(float x, float y, int octaves = 3)
    {
        var value = 0f;
        var amplitude = 0.5f;
        var total = 0f;
        for (var i = 0; i < octaves; i++)
        {
            value += amplitude * ValueNoise(x, y);
            total += amplitude;
            x = x * 2.07f + 11.7f;
            y = y * 2.03f + 5.3f;
            amplitude *= 0.5f;
        }

        return total > 0f ? value / total : 0f;
    }

    public ArrayMesh BuildTerrainMesh()
    {
        var step = 1f / Subdivision;
        var minX = -SkirtTiles;
        var minZ = -SkirtTiles;
        var tilesX = _w + 2 * SkirtTiles;
        var tilesZ = _h + 2 * SkirtTiles;
        var nx = tilesX * Subdivision + 1;
        var nz = tilesZ * Subdivision + 1;
        var vertices = new Vector3[nx * nz];
        for (var iz = 0; iz < nz; iz++)
        {
            var z = minZ + iz * step;
            for (var ix = 0; ix < nx; ix++)
            {
                var x = minX + ix * step;
                vertices[iz * nx + ix] = new Vector3(x, VisualHeightAt(x, z), z);
            }
        }

        var normals = new Vector3[nx * nz];
        var indices = new int[(nx - 1) * (nz - 1) * 6];
        var indexWrite = 0;
        void AddTriangle(int ia, int ib, int ic)
        {
            indices[indexWrite++] = ia;
            indices[indexWrite++] = ib;
            indices[indexWrite++] = ic;
            var a = vertices[ia];
            var b = vertices[ib];
            var c = vertices[ic];
            var n = (b - a).Cross(c - a);
            if (n.Y < 0f)
            {
                n = -n;
            }

            normals[ia] += n;
            normals[ib] += n;
            normals[ic] += n;
        }

        for (var iz = 0; iz < nz - 1; iz++)
        {
            for (var ix = 0; ix < nx - 1; ix++)
            {
                var a = iz * nx + ix;
                var b = a + 1;
                var c = a + nx;
                var d = c + 1;
                AddTriangle(a, b, c);
                AddTriangle(b, d, c);
            }
        }

        for (var i = 0; i < normals.Length; i++)
        {
            var n = normals[i];
            normals[i] = n.LengthSquared() > 1e-8f ? n.Normalized() : Vector3.Up;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals;
        arrays[(int)Godot.Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    public byte[] BuildMaskPixels()
    {
        var tilesX = _w + 2 * SkirtTiles;
        var tilesZ = _h + 2 * SkirtTiles;
        var pw = tilesX * PixelsPerTile;
        var ph = tilesZ * PixelsPerTile;
        var minX = -SkirtTiles;
        var minZ = -SkirtTiles;
        var road = new float[pw * ph];
        foreach (var (a, b) in _roadSegments)
        {
            var segmentLength = a.DistanceTo(b);
            var steps = Math.Max(1, (int)MathF.Ceiling(segmentLength * 4f));
            for (var s = 0; s <= steps; s++)
            {
                var t = s / (float)steps;
                var px = (a.X + (b.X - a.X) * t - minX) * PixelsPerTile;
                var py = (a.Y + (b.Y - a.Y) * t - minZ) * PixelsPerTile;
                var cx = (int)MathF.Floor(px);
                var cy = (int)MathF.Floor(py);
                for (var dy = -2; dy <= 2; dy++)
                {
                    for (var dx = -2; dx <= 2; dx++)
                    {
                        var qx = cx + dx;
                        var qy = cy + dy;
                        if (qx < 0 || qy < 0 || qx >= pw || qy >= ph) continue;
                        var d = MathF.Sqrt((qx + 0.5f - px) * (qx + 0.5f - px) + (qy + 0.5f - py) * (qy + 0.5f - py));
                        var radius = 0.45f * PixelsPerTile;
                        var w = 1f - SmoothStep(radius * 0.35f, radius, d);
                        if (w > 0f)
                        {
                            var idx = qy * pw + qx;
                            if (w > road[idx]) road[idx] = w;
                        }
                    }
                }
            }
        }

        var pixels = new byte[pw * ph * 4];
        for (var py = 0; py < ph; py++)
        {
            var wz = minZ + (py + 0.5f) / PixelsPerTile;
            for (var px = 0; px < pw; px++)
            {
                var wx = minX + (px + 0.5f) / PixelsPerTile;
                EvaluateSurface(wx, wz, out var height, out var shore, out var cliff);
                var depth = Math.Clamp((WaterLevel - height) / 0.55f, 0f, 1f);
                var i = (py * pw + px) * 4;
                pixels[i] = (byte)Math.Clamp((int)MathF.Round(shore * 255f), 0, 255);
                pixels[i + 1] = (byte)Math.Clamp((int)MathF.Round(cliff * 255f), 0, 255);
                pixels[i + 2] = (byte)Math.Clamp((int)MathF.Round(road[py * pw + px] * 255f), 0, 255);
                pixels[i + 3] = (byte)Math.Clamp((int)MathF.Round(depth * 255f), 0, 255);
            }
        }

        return pixels;
    }

    public float[] BuildHeightPixels(out int width, out int height)
    {
        var tilesX = _w + 2 * SkirtTiles;
        var tilesZ = _h + 2 * SkirtTiles;
        width = tilesX * PixelsPerTile;
        height = tilesZ * PixelsPerTile;
        var values = new float[width * height];
        var minX = -SkirtTiles;
        var minZ = -SkirtTiles;
        for (var py = 0; py < height; py++)
        {
            var wz = minZ + (py + 0.5f) / PixelsPerTile;
            for (var px = 0; px < width; px++)
            {
                var wx = minX + (px + 0.5f) / PixelsPerTile;
                values[py * width + px] = VisualHeightAt(wx, wz);
            }
        }

        return values;
    }

    public static Image CreateMaskImage(byte[] pixels, int width, int height) =>
        Image.CreateFromData(width, height, false, Image.Format.Rgba8, pixels);

    public static Image CreateHeightImage(float[] values, int width, int height)
    {
        var bytes = new byte[values.Length * 4];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        return Image.CreateFromData(width, height, false, Image.Format.Rf, bytes);
    }

    public float SampleRoadWeight(byte[] maskPixels, int maskWidth, int maskHeight, float x, float z) =>
        SampleRoadMask(maskPixels, maskWidth, maskHeight, x, z, -SkirtTiles, -SkirtTiles);

    public byte[] BuildTopographicBasePixels(
        BiomeLook look,
        MatchScenario scenario,
        int scale,
        bool includeMarkers,
        IReadOnlyList<Color>? startColors = null)
    {
        if (_topographicBasePixels is not null &&
            _topographicBaseScale == scale &&
            _topographicBaseScenarioId == scenario.Id &&
            _topographicBaseLook == look)
        {
            return _topographicBasePixels;
        }

        var pw = _w * scale;
        var ph = _h * scale;
        var pixels = new byte[pw * ph * 4];
        var sun = new Vector3(-0.55f, 0.78f, -0.30f).Normalized();
        for (var py = 0; py < ph; py++)
        {
            var wz = (py + 0.5f) / scale;
            for (var px = 0; px < pw; px++)
            {
                var wx = (px + 0.5f) / scale;
                var height = VisualHeightAt(wx, wz);
                var e = 0.35f;
                var hx = VisualHeightAt(wx + e, wz) - VisualHeightAt(wx - e, wz);
                var hz = VisualHeightAt(wx, wz + e) - VisualHeightAt(wx, wz - e);
                var normal = new Vector3(-hx, 2f * e, -hz).Normalized();
                var diffuse = MathF.Max(0f, normal.Dot(sun));
                Color color;
                if (height < WaterLevel)
                {
                    var depth = Math.Clamp((WaterLevel - height) / 0.70f, 0f, 1f);
                    color = look.ShallowWater.Lerp(look.DeepWater, depth);
                    if (depth < 0.10f)
                    {
                        color = color.Lerp(look.Foam, 0.35f);
                    }
                }
                else
                {
                    color = look.Land;
                    var elevationWarm = SmoothStep(0.25f, 2.1f, height);
                    color = color.Lerp(look.Ramp.Lerp(look.Land, 0.35f), elevationWarm * 0.22f);
                    var macro = Fbm(wx * 0.32f + _seed * 2.1f, wz * 0.32f, 2);
                    color = color.Lightened((macro - 0.5f) * 0.18f);
                    var slope = 1f - normal.Y;
                    var rock = SmoothStep(0.10f, 0.34f, slope + SampleCliffMask(wx, wz) * 0.25f);
                    color = color.Lerp(look.Cliff.Lerp(look.Cliff.Lightened(0.18f), macro), rock * 0.85f);
                    var shoreBand = 1f - SmoothStep(0.01f, 0.22f, MathF.Abs(height - WaterLevel));
                    color = color.Lerp(look.ShallowBed.Lerp(look.Land, 0.35f), shoreBand * 0.65f);
                    var cliffCell = _kind[Math.Clamp((int)MathF.Floor(wz), 0, _h - 1) * _w + Math.Clamp((int)MathF.Floor(wx), 0, _w - 1)] == TerrainKind.Cliff;
                    if (cliffCell)
                    {
                        color = color.Lerp(look.Cliff, 0.55f);
                    }
                }

                var shade = 0.68f + 0.48f * diffuse;
                if (height > WaterLevel)
                {
                    var contour = MathF.Abs(((height / TierStep) % 1f) - 0.5f);
                    if (contour > 0.455f)
                    {
                        shade *= 0.90f;
                    }
                }

                var r = Math.Clamp((int)(color.R * shade * 255f), 0, 255);
                var g = Math.Clamp((int)(color.G * shade * 255f), 0, 255);
                var b = Math.Clamp((int)(color.B * shade * 255f), 0, 255);
                var idx = (py * pw + px) * 4;
                pixels[idx] = (byte)r;
                pixels[idx + 1] = (byte)g;
                pixels[idx + 2] = (byte)b;
                pixels[idx + 3] = 255;
            }
        }

        if (includeMarkers)
        {
            void Dot(float wx, float wz, Color color, int radius)
            {
                var cx = (int)(wx * scale);
                var cy = (int)(wz * scale);
                for (var dy = -radius; dy <= radius; dy++)
                {
                    for (var dx = -radius; dx <= radius; dx++)
                    {
                        var px = cx + dx;
                        var py = cy + dy;
                        if (px < 0 || py < 0 || px >= pw || py >= ph) continue;
                        var idx = (py * pw + px) * 4;
                        pixels[idx] = (byte)(color.R * 255f);
                        pixels[idx + 1] = (byte)(color.G * 255f);
                        pixels[idx + 2] = (byte)(color.B * 255f);
                    }
                }
            }

            foreach (var node in scenario.Nodes)
            {
                Dot(node.Position.X, node.Position.Y,
                    node.Kind == ResourceKind.Loam ? new Color("a7e07a") : new Color("ffe28a"), 1);
            }

            foreach (var tower in scenario.Watchtowers)
            {
                Dot(tower.Position.X, tower.Position.Y, new Color("d6dce2"), 2);
            }

            foreach (var destructible in scenario.Destructibles)
            {
                Dot(destructible.Position.X, destructible.Position.Y, new Color("6c6258"), 1);
            }

            foreach (var start in scenario.Starts)
            {
                var palette = startColors is { Count: > 0 }
                    ? startColors[Math.Abs(start.Slot) % startColors.Count]
                    : new Color("55d6ff");
                Dot(start.Center.X, start.Center.Y, palette, 3);
            }
        }

        _topographicBasePixels = pixels;
        _topographicBaseScale = scale;
        _topographicBaseScenarioId = scenario.Id;
        _topographicBaseLook = look;
        return pixels;
    }
}

internal static class TopographicMapRenderer
{
    public static Image RenderImage(
        TerrainField field,
        MatchScenario scenario,
        BiomeLook look,
        int scale,
        Func<Vec2, bool>? visible,
        bool includeMarkers,
        IReadOnlyList<Color>? startColors = null)
    {
        var pixels = field.BuildTopographicBasePixels(look, scenario, scale, includeMarkers, startColors);
        var width = field.Width * scale;
        var height = field.Height * scale;
        if (visible is not null)
        {
            var copy = (byte[])pixels.Clone();
            for (var py = 0; py < height; py++)
            {
                var wz = (py + 0.5f) / scale;
                for (var px = 0; px < width; px++)
                {
                    var wx = (px + 0.5f) / scale;
                    if (visible(new Vec2(wx, wz)))
                    {
                        continue;
                    }

                    var idx = (py * width + px) * 4;
                    copy[idx] = (byte)(copy[idx] * 0.42f);
                    copy[idx + 1] = (byte)(copy[idx + 1] * 0.46f);
                    copy[idx + 2] = (byte)(copy[idx + 2] * 0.52f);
                }
            }

            pixels = copy;
        }

        return Image.CreateFromData(width, height, false, Image.Format.Rgba8, pixels);
    }
}
