using System.Buffers;

namespace Vibecraft.Sim.Terrain;

/// <summary>Weighted grid pathfinding over the terrain movement table.</summary>
public static class GridPathfinder
{
    [ThreadStatic]
    private static TerrainGrid? _terrainCacheGrid;
    [ThreadStatic]
    private static MovementTable? _terrainCacheTable;
    [ThreadStatic]
    private static MovementClass _terrainCacheClass;
    [ThreadStatic]
    private static float _terrainCacheClearance;
    [ThreadStatic]
    private static byte[]? _terrainCache;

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

        // Hot path: A* scratch buffers come from the shared pool so repeated
        // path queries do not allocate several arrays per unit and tick.
        var gScore = ArrayPool<double>.Shared.Rent(size);
        var cameFrom = ArrayPool<int>.Shared.Rent(size);
        var closed = ArrayPool<bool>.Shared.Rent(size);
        // 0 = unknown, 1 = passable, 2 = blocked; cleared by the rent/fill below.
        var passableCache = ArrayPool<byte>.Shared.Rent(size);
        try
        {
            Array.Fill(gScore, double.PositiveInfinity, 0, size);
            Array.Fill(cameFrom, -1, 0, size);
            Array.Clear(closed, 0, size);
            Array.Clear(passableCache, 0, size);

            gScore[startIndex] = 0.0;
            var hasElevationTraversal = grid.HasElevation && movementClass != MovementClass.Air;

            var open = new PriorityQueue<int, double>();
            open.Enqueue(startIndex, Heuristic(start, goal));

            while (open.TryDequeue(out var current, out _))
            {
                if (closed[current])
                {
                    continue;
                }

                closed[current] = true;
                if (current == goalIndex)
                {
                    return Reconstruct(grid, cameFrom, gScore[goalIndex], startIndex, goalIndex);
                }

                var currentX = current % width;
                var currentY = current / width;
                var currentCell = new GridPos(currentX, currentY);

                foreach (var (dx, dy) in Neighbours)
                {
                    var nextX = currentX + dx;
                    var nextY = currentY + dy;
                    if ((uint)nextX >= (uint)width || (uint)nextY >= (uint)height)
                    {
                        continue;
                    }

                    var nextIndex = nextY * width + nextX;
                    if (closed[nextIndex])
                    {
                        continue;
                    }

                    var cached = passableCache[nextIndex];
                    if (cached == 0)
                    {
                        var next = new GridPos(nextX, nextY);
                        var allowed = IsTerrainPassableCached(grid, table, next, movementClass, clearance) &&
                                      (isBlocked is null || next == goal || !isBlocked(next));
                        cached = allowed ? (byte)1 : (byte)2;
                        passableCache[nextIndex] = cached;
                    }

                    if (cached != 1)
                    {
                        continue;
                    }

                    if (hasElevationTraversal)
                    {
                        var next = new GridPos(nextX, nextY);
                        if (!grid.CanTraverse(currentCell, next, movementClass))
                        {
                            continue;
                        }
                    }

                    var entryCost = table.GetEntryCost(movementClass, grid[nextX, nextY]);
                    var tentative = gScore[current] + entryCost;
                    if (tentative + 1e-9 >= gScore[nextIndex])
                    {
                        continue;
                    }

                    gScore[nextIndex] = tentative;
                    cameFrom[nextIndex] = current;
                    open.Enqueue(nextIndex, tentative + Heuristic(new GridPos(nextX, nextY), goal));
                }
            }

            return null;
        }
        finally
        {
            ArrayPool<double>.Shared.Return(gScore);
            ArrayPool<int>.Shared.Return(cameFrom);
            ArrayPool<bool>.Shared.Return(closed);
            ArrayPool<byte>.Shared.Return(passableCache);
        }
    }

    private static bool IsTerrainPassableCached(
        TerrainGrid grid,
        MovementTable table,
        GridPos cell,
        MovementClass movementClass,
        float clearance)
    {
        var size = grid.Width * grid.Height;
        if (!ReferenceEquals(_terrainCacheGrid, grid) ||
            !ReferenceEquals(_terrainCacheTable, table) ||
            _terrainCacheClass != movementClass ||
            _terrainCacheClearance != clearance ||
            _terrainCache is null ||
            _terrainCache.Length != size)
        {
            _terrainCacheGrid = grid;
            _terrainCacheTable = table;
            _terrainCacheClass = movementClass;
            _terrainCacheClearance = clearance;
            _terrainCache = new byte[size];
        }

        var index = grid.Index(cell);
        var cached = _terrainCache[index];
        if (cached == 0)
        {
            var passable = grid.IsPassable(cell, movementClass, table);
            if (passable && clearance > 0f)
            {
                passable = Movement.CrowdMover.CanOccupy(
                    GridGeometry.CellCenter(cell),
                    grid,
                    table,
                    movementClass,
                    clearance);
            }

            cached = passable ? (byte)1 : (byte)2;
            _terrainCache[index] = cached;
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
}
