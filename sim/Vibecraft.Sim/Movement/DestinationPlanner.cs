using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Movement;

/// <summary>
/// Chooses compact, non-overlapping destination slots around a group move target.
///
/// When a group approaches from one side, units closest to the target pick slots
/// first, from the far side of the formation backwards. That lets front units settle
/// without later units having to push through them. Larger units still get priority
/// when several units are equally far forward. Candidates follow a golden-angle
/// spiral and must be passable for each unit's movement class.
/// </summary>
public static class DestinationPlanner
{
    private const float GoldenAngle = 2.39996323f;

    public static IReadOnlyDictionary<int, Vec2> PlanSlots(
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

        if (!float.IsFinite(target.X) || !float.IsFinite(target.Y))
        {
            throw new ArgumentException("Target must be finite.", nameof(target));
        }

        settings ??= new MovementSettings();
        settings.Validate();

        var movable = units.Where(unit => !unit.Immovable).ToArray();
        var result = new Dictionary<int, Vec2>(movable.Length);
        if (movable.Length == 0)
        {
            return result;
        }

        var centroid = new Vec2(movable.Average(unit => unit.Position.X), movable.Average(unit => unit.Position.Y));
        var approach = target - centroid;
        var approachDirection = approach.Normalized();
        var preferFarSide = movable.Length > 1 && approach.LengthSquared > 1e-6f;

        UnitBody[] ordered;
        if (preferFarSide)
        {
            ordered = movable
                .OrderByDescending(unit => Vec2.Dot(unit.Position - centroid, approachDirection))
                .ThenByDescending(unit => unit.Radius)
                .ThenBy(unit => unit.Id)
                .ToArray();
        }
        else
        {
            ordered = movable
                .OrderByDescending(unit => unit.Radius)
                .ThenBy(unit => unit.Id)
                .ToArray();
        }

        var averageRadius = movable.Average(unit => unit.Radius);
        var spacing = 2f * averageRadius + settings.SlotGap;
        var searchRadius = MathF.Min(
            settings.SlotSearchMaxRadius,
            MathF.Max(0.5f, spacing * (MathF.Sqrt(movable.Length) + 0.75f)));
        var step = settings.SlotSearchStep;
        var placed = new List<(Vec2 Position, float Radius)>(movable.Length);

        // The golden-angle candidate positions depend only on the shared target
        // and search radius, so compute them once for the whole group instead of
        // recalculating sin/cos for every unit.
        var candidateRadii = new List<float>();
        var candidateOffsets = new List<Vec2>();
        var occupancyCaches = new Dictionary<(MovementClass Class, float Radius), byte[]>();
        void EnsureCandidates(float radiusLimit)
        {
            var maxK = (int)MathF.Ceiling((radiusLimit / step) * (radiusLimit / step));
            for (var k = candidateRadii.Count; k <= maxK; k++)
            {
                var radius = step * MathF.Sqrt(k);
                if (radius > radiusLimit)
                {
                    break;
                }

                var angle = k * GoldenAngle;
                candidateRadii.Add(radius);
                candidateOffsets.Add(new Vec2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius));
            }
        }

        byte[] GetOccupancyCache(UnitBody unit)
        {
            var key = (unit.MovementClass, unit.Radius);
            if (!occupancyCaches.TryGetValue(key, out var cache))
            {
                var maxCandidates = (int)MathF.Ceiling(
                    (settings.SlotSearchMaxRadius / step) * (settings.SlotSearchMaxRadius / step)) + 1;
                cache = new byte[maxCandidates];
                occupancyCaches[key] = cache;
            }

            return cache;
        }

        foreach (var unit in ordered)
        {
            var occupancyCache = GetOccupancyCache(unit);
            var attemptSearchRadius = searchRadius;
            while (true)
            {
                EnsureCandidates(attemptSearchRadius);
                var chosen = false;
                var bestCandidate = Vec2.Zero;
                var bestProjection = float.NegativeInfinity;
                var bestDistanceSquared = float.PositiveInfinity;

                for (var k = 0; k < candidateRadii.Count; k++)
                {
                    if (candidateRadii[k] > attemptSearchRadius)
                    {
                        break;
                    }

                    var candidate = target + candidateOffsets[k];
                    var occupancy = occupancyCache[k];
                    if (occupancy == 0)
                    {
                        occupancy = CrowdMover.CanOccupy(
                            candidate,
                            grid,
                            table,
                            unit.MovementClass,
                            unit.Radius)
                            ? (byte)1
                            : (byte)2;
                        occupancyCache[k] = occupancy;
                    }

                    if (occupancy != 1)
                    {
                        continue;
                    }

                    if (isBlocked is not null && isBlocked(GridGeometry.CellOf(candidate), unit.MovementClass))
                    {
                        continue;
                    }

                    var overlaps = false;
                    foreach (var other in placed)
                    {
                        var minDistance = unit.Radius + other.Radius + settings.SlotGap;
                        if (Vec2.DistanceSquared(candidate, other.Position) < minDistance * minDistance)
                        {
                            overlaps = true;
                            break;
                        }
                    }

                    if (overlaps)
                    {
                        continue;
                    }

                    if (!preferFarSide)
                    {
                        bestCandidate = candidate;
                        chosen = true;
                        break;
                    }

                    var projection = Vec2.Dot(candidate - target, approachDirection);
                    var distanceSquared = Vec2.DistanceSquared(candidate, target);
                    if (projection > bestProjection + 1e-5f ||
                        (MathF.Abs(projection - bestProjection) <= 1e-5f && distanceSquared < bestDistanceSquared))
                    {
                        bestProjection = projection;
                        bestDistanceSquared = distanceSquared;
                        bestCandidate = candidate;
                        chosen = true;
                    }
                }

                if (chosen)
                {
                    placed.Add((bestCandidate, unit.Radius));
                    result.Add(unit.Id, bestCandidate);
                    break;
                }

                if (isBlocked is null || attemptSearchRadius >= settings.SlotSearchMaxRadius - 1e-4f)
                {
                    throw new InvalidOperationException(
                        $"Could not place unit {unit.Id} near {target} within {attemptSearchRadius} tiles.");
                }

                attemptSearchRadius = MathF.Min(
                    settings.SlotSearchMaxRadius,
                    attemptSearchRadius + 1.5f);
            }
        }

        return result;
    }
}
