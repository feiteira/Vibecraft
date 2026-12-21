namespace Vibecraft.Sim.Terrain;

/// <summary>Weighted grid pathfinding over the terrain movement table.</summary>
public static class GridPathfinder
{
    [ThreadStatic]
    private static TerrainGrid? _terrainCacheGrid;
    [ThreadStatic]
    private static MovementTable? _terrainCacheTable;
    [ThreadStatic]
    private static Dictionary<(MovementClass Class, float Clearance), byte[]>? _terrainCaches;

    [ThreadStatic]
    private static int _searchGeneration;
    [ThreadStatic]
    private static double[]? _gScore;
    [ThreadStatic]
    private static int[]? _gScoreStamp;
    [ThreadStatic]
    private static int[]? _cameFrom;
    [ThreadStatic]
    private static int[]? _closedStamp;
    [ThreadStatic]
    private static byte[]? _passableScratch;
    [ThreadStatic]
    private static int[]? _passableStamp;
    [ThreadStatic]
    private static PriorityQueue<int, double>? _openQueue;

    private static readonly (int Dx, int Dy)[] Neighbours =
    {
        (1, 0),
        (-1, 0),
        (0, 1),
        (0, -1)
    };

    public sealed record GridPath(IReadOnlyList<GridPos> Positions, double Cost)
    {
        public GridPos Start => Positions[0];

        public GridPos Goal => Positions[^1];
    }

    /// <summary>
    /// Finds the lowest-cost 4-neighbour path for a movement class.
    /// Returns null when the start or goal is impassable or no route exists.
    /// </summary>
    public static GridPath? FindPath(
        TerrainGrid grid,
        MovementTable table,
        GridPos start,
        GridPos goal,
        MovementClass movementClass,
        Func<GridPos, bool>? isBlocked = null,
        float clearance = 0f)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(table);
        if (!float.IsFinite(clearance) || clearance < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(clearance), "Clearance must be finite and non-negative.");
        }

        if (!grid.IsPassable(start, movementClass, table) ||
            !grid.IsPassable(goal, movementClass, table))
        {
            return null;
        }

        if (start == goal)
        {
            return new GridPath(new[] { start }, 0.0);
        }

        var width = grid.Width;
        var height = grid.Height;
        var size = width * height;
        var startIndex = grid.Index(start);
        var goalIndex = grid.Index(goal);

        // Hot path: reuse per-thread scratch buffers and mark entries with a
        // generation stamp so repeated queries do not clear the whole grid.
        EnsureScratch(size);
        var generation = NextGeneration();
        var gScore = _gScore!;
        var gScoreStamp = _gScoreStamp!;
        var cameFrom = _cameFrom!;
        var closedStamp = _closedStamp!;
        var passableCache = _passableScratch!;
        var passableStamp = _passableStamp!;
        var terrainPassableCache = GetTerrainCache(grid, table, movementClass, clearance);

        gScore[startIndex] = 0.0;
        gScoreStamp[startIndex] = generation;
        var hasElevationTraversal = grid.HasElevation && movementClass != MovementClass.Air;
        Span<double> entryCosts = stackalloc double[5];
        entryCosts[(int)TerrainKind.Land] = table.GetEntryCost(movementClass, TerrainKind.Land);
        entryCosts[(int)TerrainKind.Bridge] = table.GetEntryCost(movementClass, TerrainKind.Bridge);
        entryCosts[(int)TerrainKind.ShallowWater] = table.GetEntryCost(movementClass, TerrainKind.ShallowWater);
        entryCosts[(int)TerrainKind.DeepWater] = table.GetEntryCost(movementClass, TerrainKind.DeepWater);
        entryCosts[(int)TerrainKind.Cliff] = table.GetEntryCost(movementClass, TerrainKind.Cliff);

        var open = _openQueue!;
        open.Clear();
        open.Enqueue(startIndex, Heuristic(start, goal));

        while (open.TryDequeue(out var current, out _))
        {
            if (closedStamp[current] == generation)
            {
                continue;
            }

            closedStamp[current] = generation;
            if (current == goalIndex)
            {
                return Reconstruct(grid, cameFrom, gScore[goalIndex], startIndex, goalIndex);
            }

            var currentX = current % width;
            var currentY = current / width;
            var currentGScore = gScore[current];

            foreach (var (dx, dy) in Neighbours)
            {
                var nextX = currentX + dx;
                var nextY = currentY + dy;
                if ((uint)nextX >= (uint)width || (uint)nextY >= (uint)height)
                {
                    continue;
                }

                var nextIndex = nextY * width + nextX;
                if (closedStamp[nextIndex] == generation)
                {
                    continue;
                }

                if (passableStamp[nextIndex] != generation)
                {
                    var allowed = IsTerrainPassableCached(
                                      grid,
                                      table,
                                      terrainPassableCache,
                                      nextIndex,
                                      nextX,
                                      nextY,
                                      movementClass,
                                      clearance) &&
                                  (isBlocked is null ||
                                   nextIndex == goalIndex ||
                                   !isBlocked(new GridPos(nextX, nextY)));
                    passableCache[nextIndex] = allowed ? (byte)1 : (byte)2;
                    passableStamp[nextIndex] = generation;
                }

                if (passableCache[nextIndex] != 1)
                {
                    continue;
                }

                if (hasElevationTraversal &&
                    !grid.CanTraverseIndexes(current, nextIndex, movementClass))
                {
                    continue;
                }

                var entryCost = entryCosts[(int)grid.GetCellByIndex(nextIndex)];
                var tentative = currentGScore + entryCost;
                var nextGScore = gScoreStamp[nextIndex] == generation
                    ? gScore[nextIndex]
                    : double.PositiveInfinity;
                if (tentative + 1e-9 >= nextGScore)
                {
                    continue;
                }

                gScore[nextIndex] = tentative;
                gScoreStamp[nextIndex] = generation;
                cameFrom[nextIndex] = current;
                open.Enqueue(nextIndex, tentative + Heuristic(nextX, nextY, goal));
            }
        }

        return null;
    }

    private static void EnsureScratch(int size)
    {
        if (_gScore is null || _gScore.Length < size)
        {
            _gScore = new double[size];
            _gScoreStamp = new int[size];
            _cameFrom = new int[size];
            _closedStamp = new int[size];
            _passableScratch = new byte[size];
            _passableStamp = new int[size];
        }

        _openQueue ??= new PriorityQueue<int, double>();
    }

    private static int NextGeneration()
    {
        var generation = _searchGeneration + 1;
        if (generation <= 0)
        {
            Array.Clear(_gScoreStamp!);
            Array.Clear(_closedStamp!);
            Array.Clear(_passableStamp!);
            generation = 1;
        }

        _searchGeneration = generation;
        return generation;
    }

    private static byte[] GetTerrainCache(
        TerrainGrid grid,
        MovementTable table,
        MovementClass movementClass,
        float clearance)
    {
        if (!ReferenceEquals(_terrainCacheGrid, grid) ||
            !ReferenceEquals(_terrainCacheTable, table) ||
            _terrainCaches is null)
        {
            _terrainCacheGrid = grid;
            _terrainCacheTable = table;
            _terrainCaches = new Dictionary<(MovementClass Class, float Clearance), byte[]>();
        }

        var key = (movementClass, clearance);
        if (!_terrainCaches.TryGetValue(key, out var cache))
        {
            if (_terrainCaches.Count >= 128)
            {
                _terrainCaches.Clear();
            }

            cache = new byte[grid.Width * grid.Height];
            _terrainCaches[key] = cache;
        }

        return cache;
    }

    private static bool IsTerrainPassableCached(
        TerrainGrid grid,
        MovementTable table,
        byte[] cache,
        int index,
        int x,
        int y,
        MovementClass movementClass,
        float clearance)
    {
        var cached = cache[index];
        if (cached == 0)
        {
            var passable = table.CanEnter(movementClass, grid.GetCellByIndex(index));
            if (passable && clearance > 0f)
            {
                passable = Movement.CrowdMover.CanOccupy(
                    new Vec2(x + 0.5f, y + 0.5f),
                    grid,
                    table,
                    movementClass,
                    clearance);
            }

            cached = passable ? (byte)1 : (byte)2;
            cache[index] = cached;
        }

        return cached == 1;
    }

    private static GridPath Reconstruct(
        TerrainGrid grid,
        int[] cameFrom,
        double cost,
        int startIndex,
        int goalIndex)
    {
        var reversed = new List<GridPos>();
        var current = goalIndex;
        while (current != -1)
        {
            reversed.Add(new GridPos(current % grid.Width, current / grid.Width));
            if (current == startIndex)
            {
                break;
            }

            current = cameFrom[current];
        }

        reversed.Reverse();
        return new GridPath(reversed, cost);
    }

    private static double Heuristic(GridPos from, GridPos to) =>
        Math.Abs(from.X - to.X) + Math.Abs(from.Y - to.Y);

    private static double Heuristic(int fromX, int fromY, GridPos to) =>
        Math.Abs(fromX - to.X) + Math.Abs(fromY - to.Y);
}
