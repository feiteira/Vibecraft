using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Movement;

/// <summary>
/// Fixed-step crowd movement: waypoint steering, terrain-constrained integration,
/// then iterative, mass-weighted overlap resolution (large bodies shove small ones).
/// Deterministic for a fixed body order, map, and settings.
/// </summary>
public sealed class CrowdMover
{
    private static readonly Comparison<UnitBody> SolverIndexComparison =
        static (a, b) => a.SolverIndex.CompareTo(b.SolverIndex);

    private readonly SpatialHash _hash = new();
    private readonly List<UnitBody> _neighbors = new(32);
    private Vec2[] _startPositions = Array.Empty<Vec2>();

    public CrowdMover(MovementSettings? settings = null)
    {
        Settings = settings ?? new MovementSettings();
        Settings.Validate();
    }

    public MovementSettings Settings { get; }

    /// <summary>
    /// Advances bodies by one tick. The input order defines deterministic tie-breaking;
    /// callers should keep a stable unit order (for example ascending unit id).
    /// </summary>
    public void Step(
        IReadOnlyList<UnitBody> bodies,
        TerrainGrid grid,
        MovementTable table,
        float dt)
    {
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(table);

        if (!float.IsFinite(dt) || dt <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(dt), "dt must be finite and positive.");
        }

        if (bodies.Count == 0)
        {
            return;
        }

        if (_startPositions.Length < bodies.Count)
        {
            Array.Resize(ref _startPositions, bodies.Count);
        }

        for (var i = 0; i < bodies.Count; i++)
        {
            var body = bodies[i];
            body.SolverIndex = i;
            _startPositions[i] = body.Position;
        }

        if (Settings.LocalAvoidance && Settings.AvoidanceLookahead > 0f)
        {
            _hash.Rebuild(bodies, Settings.HashCellSize);
        }

        for (var i = 0; i < bodies.Count; i++)
        {
            Integrate(bodies[i], grid, table, dt);
        }

        for (var iteration = 0; iteration < Settings.CollisionIterations; iteration++)
        {
            _hash.Rebuild(bodies, Settings.HashCellSize);

            for (var i = 0; i < bodies.Count; i++)
            {
                var a = bodies[i];
                _hash.Query(a.Position, a.Radius + _hash.MaxRadius, _neighbors);
                if (_neighbors.Count > 1)
                {
                    _neighbors.Sort(SolverIndexComparison);
                }

                foreach (var b in _neighbors)
                {
                    if (b.SolverIndex <= a.SolverIndex)
                    {
                        continue;
                    }

                    if (!CollisionLayers.Collides(a.CollisionLayer, b.CollisionLayer))
                    {
                        continue;
                    }

                    ResolvePair(a, b, grid, table);
                }
            }
        }

        for (var i = 0; i < bodies.Count; i++)
        {
            bodies[i].Velocity = (bodies[i].Position - _startPositions[i]) / dt;
        }
    }

    private void Integrate(UnitBody body, TerrainGrid grid, MovementTable table, float dt)
    {
        if (body.Immovable)
        {
            return;
        }

        while (body.HasWaypoints &&
               Vec2.Distance(body.Position, body.CurrentWaypoint) <= Settings.WaypointArrivalRadius)
        {
            body.AdvanceWaypoint();
        }

        Vec2 target;
        if (body.HasWaypoints)
        {
            target = body.CurrentWaypoint;
        }
        else if (body.HasHoldPosition)
        {
            if (Vec2.Distance(body.Position, body.HoldPosition) <= Settings.HoldArrivalRadius)
            {
                return;
            }

            target = body.HoldPosition;
        }
        else
        {
            return;
        }

        var toTarget = target - body.Position;
        var distance = toTarget.Length;
        if (distance <= 1e-6f)
        {
            return;
        }

        var terrainMultiplier = SpeedMultiplierAt(body.Position, grid, table, body.MovementClass);
        if (terrainMultiplier <= 0f)
        {
            return;
        }

        var desiredSpeed = MathF.Min(body.MaxSpeed * body.SpeedMultiplier * terrainMultiplier, distance / dt);
        var direction = toTarget / distance;
        var step = direction * (desiredSpeed * dt);
        var moved = MoveWithTerrain(body.Position, step, grid, table, body.MovementClass, body.Radius);
        if (distance > 0.25f &&
            Settings.LocalAvoidance &&
            Settings.AvoidanceStrength > 0f &&
            Settings.AvoidanceLookahead > 0f)
        {
            var avoidance = ComputeAvoidance(body, direction);
            if (avoidance.LengthSquared > 1e-8f)
            {
                var steered = (direction + avoidance * Settings.AvoidanceStrength).Normalized();
                var steeredPosition = MoveWithTerrain(
                    body.Position,
                    steered * (desiredSpeed * dt),
                    grid,
                    table,
                    body.MovementClass,
                    body.Radius);
                if (Vec2.DistanceSquared(steeredPosition, body.Position) > 1e-10f)
                {
                    moved = steeredPosition;
                }
            }
        }

        body.Position = moved;
    }

    private Vec2 ComputeAvoidance(UnitBody body, Vec2 direction)
    {
        _hash.Query(
            body.Position,
            body.Radius + _hash.MaxRadius + Settings.AvoidanceLookahead,
            _neighbors);
        if (_neighbors.Count <= 1)
        {
            return Vec2.Zero;
        }

        var lateral = new Vec2(-direction.Y, direction.X);
        var avoidance = Vec2.Zero;
        foreach (var neighbor in _neighbors)
        {
            if (neighbor.SolverIndex == body.SolverIndex ||
                neighbor.Immovable ||
                !neighbor.HasWaypoints ||
                !CollisionLayers.Collides(body.CollisionLayer, neighbor.CollisionLayer))
            {
                continue;
            }

            var toNeighbor = neighbor.Position - body.Position;
            var distanceSquared = toNeighbor.LengthSquared;
            var minDistance = body.Radius + neighbor.Radius;
            var range = minDistance + Settings.AvoidanceLookahead;
            if (distanceSquared >= range * range || distanceSquared < 1e-8f)
            {
                continue;
            }

            var ahead = Vec2.Dot(toNeighbor, direction);
            if (ahead <= 0.05f)
            {
                continue;
            }

            var lateralOffset = Vec2.Dot(toNeighbor, lateral);
            if (MathF.Abs(lateralOffset) >= minDistance * 0.95f)
            {
                continue;
            }

            var side = MathF.Abs(lateralOffset) < minDistance * 0.08f
                ? 1f
                : lateralOffset > 0f ? -1f : 1f;
            var distance = MathF.Sqrt(distanceSquared);
            var proximity = Math.Clamp(
                1f - (distance - minDistance) / MathF.Max(0.01f, Settings.AvoidanceLookahead),
                0f,
                1f);
            avoidance += lateral * (side * proximity);
        }

        return avoidance;
    }

    private void ResolvePair(UnitBody a, UnitBody b, TerrainGrid grid, MovementTable table)
    {
        var delta = b.Position - a.Position;
        var distanceSquared = delta.LengthSquared;
        var minDistance = a.Radius + b.Radius;
        if (distanceSquared >= minDistance * minDistance)
        {
            return;
        }

        var distance = MathF.Sqrt(distanceSquared);
        var overlap = minDistance - distance;
        if (overlap <= Settings.CollisionSlop)
        {
            return;
        }

        var inverseMassA = a.Immovable ? 0f : 1f / a.Mass;
        var inverseMassB = b.Immovable ? 0f : 1f / b.Mass;
        var totalInverseMass = inverseMassA + inverseMassB;
        if (totalInverseMass <= 0f)
        {
            return;
        }

        var normal = distance > 1e-6f
            ? delta / distance
            : ((a.Id + b.Id) & 1) == 0
                ? new Vec2(1f, 0f)
                : new Vec2(0f, 1f);

        var correction = (overlap - Settings.CollisionSlop) * Settings.PushStiffness;
        var moveA = correction * inverseMassA / totalInverseMass;
        var moveB = correction * inverseMassB / totalInverseMass;

        var newA = a.Position;
        var fulfilledA = 0f;
        if (!a.Immovable)
        {
            var movedA = MoveWithTerrain(a.Position, normal * -moveA, grid, table, a.MovementClass, a.Radius);
            var actualA = movedA - a.Position;
            fulfilledA = MathF.Max(0f, -Vec2.Dot(actualA, normal));
            newA = movedA;
        }

        // If A was blocked or immovable, B must make up the remaining separation.
        var desiredB = moveB + MathF.Max(0f, moveA - fulfilledA);
        var newB = b.Position;
        var fulfilledB = 0f;
        if (!b.Immovable)
        {
            var movedB = MoveWithTerrain(b.Position, normal * desiredB, grid, table, b.MovementClass, b.Radius);
            var actualB = movedB - b.Position;
            fulfilledB = MathF.Max(0f, Vec2.Dot(actualB, normal));
            newB = movedB;
        }

        // If B was blocked or immovable, A takes whatever separation is still missing.
        var residualForA = MathF.Max(0f, desiredB - fulfilledB);
        if (!a.Immovable && residualForA > 1e-6f)
        {
            newA = MoveWithTerrain(newA, normal * -residualForA, grid, table, a.MovementClass, a.Radius);
        }

        a.Position = newA;
        b.Position = newB;
    }

    private static float SpeedMultiplierAt(
        Vec2 position,
        TerrainGrid grid,
        MovementTable table,
        MovementClass movementClass)
    {
        var cell = GridGeometry.CellOf(position);
        if (!grid.InBounds(cell))
        {
            return 0f;
        }

        return (float)table.GetSpeedMultiplier(movementClass, grid.GetCellUnchecked(cell));
    }

    /// <summary>
    /// Applies a displacement only where the destination cell is traversable for the
    /// body's movement class. If the full move is blocked, tries axis-only sliding.
    /// </summary>
    internal static Vec2 MoveWithTerrain(
        Vec2 position,
        Vec2 delta,
        TerrainGrid grid,
        MovementTable table,
        MovementClass movementClass,
        float clearance = 0f)
    {
        if (MathF.Abs(delta.X) <= 1e-9f && MathF.Abs(delta.Y) <= 1e-9f)
        {
            return position;
        }

        var full = position + delta;
        if (CanMoveTo(position, full, grid, table, movementClass, clearance))
        {
            return full;
        }

        var xFirst = MathF.Abs(delta.X) >= MathF.Abs(delta.Y);
        var first = xFirst ? new Vec2(delta.X, 0f) : new Vec2(0f, delta.Y);
        var second = xFirst ? new Vec2(0f, delta.Y) : new Vec2(delta.X, 0f);

        if (CanMoveTo(position, position + first, grid, table, movementClass, clearance))
        {
            return position + first;
        }

        if (CanMoveTo(position, position + second, grid, table, movementClass, clearance))
        {
            return position + second;
        }

        return position;
    }

    private static bool CanMoveTo(
        Vec2 from,
        Vec2 to,
        TerrainGrid grid,
        MovementTable table,
        MovementClass movementClass,
        float clearance)
    {
        if (!CanOccupy(to, grid, table, movementClass, clearance))
        {
            return false;
        }

        if (!grid.HasElevation || movementClass == MovementClass.Air)
        {
            return true;
        }

        var fromCell = GridGeometry.CellOf(from);
        var toCell = GridGeometry.CellOf(to);
        if (fromCell == toCell)
        {
            return true;
        }

        if (!grid.CanTraverse(fromCell, toCell, movementClass))
        {
            return false;
        }

        if (fromCell.X != toCell.X && fromCell.Y != toCell.Y)
        {
            var xCell = new GridPos(toCell.X, fromCell.Y);
            var yCell = new GridPos(fromCell.X, toCell.Y);
            if (!grid.CanTraverse(fromCell, xCell, movementClass) ||
                !grid.CanTraverse(fromCell, yCell, movementClass))
            {
                return false;
            }
        }

        return true;
    }

    public static bool CanOccupy(
        Vec2 position,
        TerrainGrid grid,
        MovementTable table,
        MovementClass movementClass,
        float clearance = 0f)
    {
        var cell = GridGeometry.CellOf(position);
        if (!grid.InBounds(cell) || !table.CanEnter(movementClass, grid.GetCellUnchecked(cell)))
        {
            return false;
        }

        if (!float.IsFinite(clearance) || clearance <= 0f)
        {
            return true;
        }

        if (clearance > 0.02f)
        {
            var marginX = MathF.Min(position.X - cell.X, cell.X + 1f - position.X);
            var marginY = MathF.Min(position.Y - cell.Y, cell.Y + 1f - position.Y);
            if (clearance <= MathF.Min(marginX, marginY) - 0.001f && !grid.HasElevation)
            {
                return true;
            }

            var sampleRadius = clearance - 0.001f;
            var diagonal = sampleRadius * 0.70710678f;
            if (!IsPassableAt(position.X + sampleRadius, position.Y, grid, table, movementClass) ||
                !IsPassableAt(position.X - sampleRadius, position.Y, grid, table, movementClass) ||
                !IsPassableAt(position.X, position.Y + sampleRadius, grid, table, movementClass) ||
                !IsPassableAt(position.X, position.Y - sampleRadius, grid, table, movementClass) ||
                !IsPassableAt(position.X + diagonal, position.Y + diagonal, grid, table, movementClass) ||
                !IsPassableAt(position.X + diagonal, position.Y - diagonal, grid, table, movementClass) ||
                !IsPassableAt(position.X - diagonal, position.Y + diagonal, grid, table, movementClass) ||
                !IsPassableAt(position.X - diagonal, position.Y - diagonal, grid, table, movementClass))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsPassableAt(
        float x,
        float y,
        TerrainGrid grid,
        MovementTable table,
        MovementClass movementClass)
    {
        var cellX = (int)MathF.Floor(x);
        var cellY = (int)MathF.Floor(y);
        if ((uint)cellX >= (uint)grid.Width || (uint)cellY >= (uint)grid.Height)
        {
            return false;
        }

        return table.CanEnter(movementClass, grid.GetCellByIndex(cellY * grid.Width + cellX));
    }
}
