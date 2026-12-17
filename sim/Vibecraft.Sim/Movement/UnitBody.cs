using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Movement;

/// <summary>
/// A movable unit body in the crowd simulation. This is a simulation-side entity:
/// it has no rendering, animation, or engine types.
/// </summary>
public sealed class UnitBody
{
    private readonly List<Vec2> _waypoints = new();
    private int _waypointIndex;
    private Vec2 _holdPosition;
    private bool _hasHoldPosition;

    internal int SolverIndex = -1;

    public UnitBody(
        int id,
        Vec2 position,
        float radius,
        float mass,
        float maxSpeed,
        MovementClass movementClass,
        bool immovable = false,
        CollisionLayer? collisionLayer = null)
    {
        if (id < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "Unit id must be non-negative.");
        }

        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
        {
            throw new ArgumentException("Position must be finite.", nameof(position));
        }

        if (!float.IsFinite(radius) || radius <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "Radius must be finite and positive.");
        }

        if (!float.IsFinite(mass) || mass < 0f || (!immovable && mass <= 0f))
        {
            throw new ArgumentOutOfRangeException(nameof(mass), "Mass must be finite and positive for movable bodies.");
        }

        if (!float.IsFinite(maxSpeed) || maxSpeed < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSpeed), "Max speed must be finite and non-negative.");
        }

        if (!Enum.IsDefined(movementClass))
        {
            throw new ArgumentOutOfRangeException(nameof(movementClass), movementClass, "Unknown movement class.");
        }

        var layer = collisionLayer ?? CollisionLayers.ForMovementClass(movementClass);
        if (layer == CollisionLayer.None)
        {
            throw new ArgumentException("Collision layer must not be None.", nameof(collisionLayer));
        }

        Id = id;
        Position = position;
        Radius = radius;
        Mass = mass;
        MaxSpeed = maxSpeed;
        MovementClass = movementClass;
        CollisionLayer = layer;
        Immovable = immovable;
    }

    public int Id { get; }

    /// <summary>World position in tile units; cell (0,0) spans [0,1) x [0,1).</summary>
    public Vec2 Position { get; internal set; }

    /// <summary>Actual displacement divided by dt in the most recent simulation step (includes pushes).</summary>
    public Vec2 Velocity { get; internal set; }

    public float Radius { get; }

    public float Mass { get; }

    public float MaxSpeed { get; }

    /// <summary>Temporary speed modifier from status effects (1 = normal, 0 = rooted).</summary>
    public float SpeedMultiplier { get; internal set; } = 1f;

    public MovementClass MovementClass { get; }

    public CollisionLayer CollisionLayer { get; }

    /// <summary>Immovable bodies (rooted units, structures) are never displaced by pushes.</summary>
    public bool Immovable { get; }

    public bool HasWaypoints => _waypointIndex < _waypoints.Count;

    /// <summary>True after the final waypoint is reached; the unit steers back if displaced beyond the arrival radius.</summary>
    public bool HasHoldPosition => _hasHoldPosition && !HasWaypoints;

    public Vec2 HoldPosition =>
        HasHoldPosition
            ? _holdPosition
            : throw new InvalidOperationException("Unit has no hold position.");

    public int RemainingWaypointCount => _waypoints.Count - _waypointIndex;

    public Vec2 CurrentWaypoint =>
        HasWaypoints
            ? _waypoints[_waypointIndex]
            : throw new InvalidOperationException("Unit has no remaining waypoints.");

    public IReadOnlyList<Vec2> RemainingWaypoints => _waypoints.Skip(_waypointIndex).ToArray();

    /// <summary>Replaces the unit's queue with a single destination point.</summary>
    public void SetGoal(Vec2 goal)
    {
        if (!float.IsFinite(goal.X) || !float.IsFinite(goal.Y))
        {
            throw new ArgumentException("Goal must be finite.", nameof(goal));
        }

        _waypoints.Clear();
        _waypoints.Add(goal);
        _waypointIndex = 0;
        _hasHoldPosition = false;
    }

    /// <summary>Replaces the unit's waypoint queue. All points are treated as world positions.</summary>
    public void SetPath(IEnumerable<Vec2> waypoints)
    {
        ArgumentNullException.ThrowIfNull(waypoints);

        var copy = waypoints.ToList();
        foreach (var point in copy)
        {
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
            {
                throw new ArgumentException("Waypoints must be finite.", nameof(waypoints));
            }
        }

        _waypoints.Clear();
        _waypoints.AddRange(copy);
        _waypointIndex = 0;
        _hasHoldPosition = false;
    }

    /// <summary>
    /// Uses the cell centres after the start cell as waypoints. The path's starting
    /// cell is assumed to be the cell the unit is already in.
    /// </summary>
    public void SetGridPath(GridPathfinder.GridPath path)
    {
        ArgumentNullException.ThrowIfNull(path);

        _waypoints.Clear();
        for (var i = 1; i < path.Positions.Count; i++)
        {
            _waypoints.Add(GridGeometry.CellCenter(path.Positions[i]));
        }

        _waypointIndex = 0;
        _hasHoldPosition = false;
    }

    public void Stop()
    {
        _waypoints.Clear();
        _waypointIndex = 0;
        _hasHoldPosition = false;
    }

    internal void AdvanceWaypoint()
    {
        if (_waypointIndex >= _waypoints.Count)
        {
            return;
        }

        if (_waypointIndex == _waypoints.Count - 1)
        {
            _holdPosition = _waypoints[_waypointIndex];
            _hasHoldPosition = true;
        }

        _waypointIndex++;
    }
}
