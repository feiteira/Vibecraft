using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Movement;

/// <summary>
/// Issues a group move: plans destination slots, computes a terrain-aware path for
/// each unit's movement class, and sets waypoints ending at the unit's exact slot.
/// </summary>
public static class GroupMoveIssuer
{
    public static IReadOnlyDictionary<int, Vec2> IssueMove(
        IReadOnlyList<UnitBody> units,
        Vec2 target,
        TerrainGrid grid,
        MovementTable table,
        MovementSettings? settings = null,
        Func<GridPos, MovementClass, bool>? isBlocked = null)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(table);

        settings ??= new MovementSettings();
        settings.Validate();

        var slots = DestinationPlanner.PlanSlots(units, target, grid, table, settings, isBlocked);

        foreach (var unit in units)
        {
            if (unit.Immovable || !slots.TryGetValue(unit.Id, out var slot))
            {
                continue;
            }

            var startCell = GridGeometry.CellOf(unit.Position);
            var goalCell = GridGeometry.CellOf(slot);
            var path = GridPathfinder.FindPath(
                grid,
                table,
                startCell,
                goalCell,
                unit.MovementClass,
                isBlocked is null ? null : cell => isBlocked(cell, unit.MovementClass),
                unit.Radius);
            if (path is null)
            {
                unit.Stop();
                continue;
            }

            var waypoints = new List<Vec2>(path.Positions.Count);
            for (var i = 1; i < path.Positions.Count; i++)
            {
                waypoints.Add(GridGeometry.CellCenter(path.Positions[i]));
            }

            if (waypoints.Count == 0 || Vec2.DistanceSquared(waypoints[^1], slot) > 1e-8f)
            {
                waypoints.Add(slot);
            }

            unit.SetPath(waypoints);
        }

        return slots;
    }
}
