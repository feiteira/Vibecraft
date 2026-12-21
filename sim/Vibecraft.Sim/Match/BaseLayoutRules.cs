using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>One violation of the shared base resource/layout rules.</summary>
public sealed record BaseLayoutViolation(string Code, string Message, Vec2? Focus = null);

/// <summary>
/// Shared base layout and resource-profile rules. Mirrored by
/// <c>tools/base_layout.py</c> so generators, validator, map editor and MCP
/// tooling agree on every map.
/// </summary>
public static class BaseLayoutRules
{
    // Base composition rule: 8-12 Loam beds and 2-3 Hearthwells, proportional 4:1.
    public const int MinLoamNodes = 8;
    public const int MaxLoamNodes = 12;
    public const int MinHearthwellNodes = 2;
    public const int MaxHearthwellNodes = 3;
    public const int LoamPerHearthwell = 4;
    public const int BaseLoamTotal = 3600;
    public const int BaseLumenTotal = 1200;

    // Building/gameplay geometry constants. Keep these in sync with tools/base_layout.py.
    public const float BasePadRadius = 2.7f;
    public const float MainBasePadRadius = 5.4f;
    public const float HqFootprintRadius = 1.35f;
    public const float MinMainToExpansionFreeAreaRatio = 5.0f;
    public const float MaxMainToExpansionFreeAreaRatio = 5.0f;
    public const float LoamFootprintRadius = 0.55f;
    public const float LumenFootprintRadius = 0.60f;
    public const float MinBaseNodeDistance = 3.5f;
    public const float MaxBaseNodeDistance = 5.4f;
    public const float MainMaxBaseNodeDistance = 6.5f;
    public const float MinMainBuildingNodeDistance = 3.5f;
    public const float MaxMainBuildingNodeDistance = 6.3f;
    public const float MainBuildingPadMargin = 0.05f;
    public const float MinNodeSpacing = 1.1f;
    public const float MinLumenSpacing = 1.3f;
    public const float MaxLoamArcSpanDegrees = 140.0f;
    public const float LumenEndMinGapDegrees = 5.0f;
    public const float LumenEndMaxGapDegrees = 50.0f;
    public const float BaseClusterJoinDistance = 3.0f;

    private const float MainLoamRadius = 6.3f;
    private const float MainLumenRadius = 6.2f;
    private const float ExpansionLoamRadius = 4.2f;
    private const float ExpansionLumenRadius = 4.45f;
    private const float LargeExpansionLoamRadius = 5.30f;
    private const float LargeExpansionLumenRadius = 5.30f;

    private readonly record struct ProfileGeometry(
        float LoamRadius,
        float LumenRadius,
        float LoamSpanDegrees,
        float LumenEndOffsetDegrees,
        float LumenSameSideSpacingDegrees);

    /// <summary>Returns a rule violation message for a base's node counts, or null when valid.</summary>
    public static string? ValidateResourceProfile(int loamCount, int lumenCount, bool mainBase = false)
    {
        var profileValid =
            (loamCount == 8 && lumenCount == 2) ||
            (loamCount == 12 && lumenCount == 3);
        if (mainBase && !profileValid)
        {
            return
                $"Main base has {loamCount} Loam and {lumenCount} Hearthwells; main bases must be " +
                "exactly 8 Loam + 2 Hearthwells or 12 Loam + 3 Hearthwells " +
                "(8-12 Loam / 2-3 Hearthwells proportionally at 4:1).";
        }

        if (loamCount < MinLoamNodes || loamCount > MaxLoamNodes ||
            lumenCount < MinHearthwellNodes || lumenCount > MaxHearthwellNodes)
        {
            return
                $"Base has {loamCount} Loam and {lumenCount} Hearthwells; every base must have " +
                "8-12 Loam and 2-3 Hearthwells proportionally (4:1).";
        }

        if (loamCount != lumenCount * LoamPerHearthwell)
        {
            return
                $"Base has {loamCount} Loam and {lumenCount} Hearthwells; Hearthwells must scale " +
                "proportionally at 4 Loam per Hearthwell (8/2 or 12/3).";
        }

        return null;
    }

    public static int DefaultLoamAmount(int loamCount) => BaseLoamTotal / loamCount;

    public static int DefaultLumenAmount(int lumenCount) => BaseLumenTotal / lumenCount;

    private static ProfileGeometry ProfileFor(int loamCount, int lumenCount, bool mainBase)
    {
        var violation = ValidateResourceProfile(loamCount, lumenCount, mainBase);
        if (violation is not null)
        {
            throw new ArgumentException(violation);
        }

        if (mainBase)
        {
            return new ProfileGeometry(
                MainLoamRadius,
                MainLumenRadius,
                loamCount == 8 ? 90f : 112f,
                LumenEndOffsetDegrees: 12f,
                LumenSameSideSpacingDegrees: 14f);
        }

        if (loamCount == 8)
        {
            return new ProfileGeometry(
                ExpansionLoamRadius,
                ExpansionLumenRadius,
                LoamSpanDegrees: 108f,
                LumenEndOffsetDegrees: 16f,
                LumenSameSideSpacingDegrees: 16f);
        }

        return new ProfileGeometry(
            LargeExpansionLoamRadius,
            LargeExpansionLumenRadius,
            LoamSpanDegrees: 134f,
            LumenEndOffsetDegrees: 13f,
            LumenSameSideSpacingDegrees: 16f);
    }

    public static IReadOnlyList<ResourceNodeDefinition> BuildBaseNodes(
        Vec2 center,
        float facingDegrees,
        int loamCount = 8,
        int lumenCount = 2,
        bool mainBase = false,
        int lumenSide = 1,
        int? loamAmount = null,
        int? lumenAmount = null)
    {
        var geometry = ProfileFor(loamCount, lumenCount, mainBase);
        var loamPerNode = loamAmount ?? DefaultLoamAmount(loamCount);
        var lumenPerNode = lumenAmount ?? DefaultLumenAmount(lumenCount);
        var outer = geometry.LoamSpanDegrees / 2f;
        var nodes = new List<ResourceNodeDefinition>(loamCount + lumenCount);
        for (var index = 0; index < loamCount; index++)
        {
            var angle = loamCount <= 1
                ? 0f
                : -outer + geometry.LoamSpanDegrees * index / (loamCount - 1);
            nodes.Add(new ResourceNodeDefinition(
                ResourceKind.Loam,
                OrbitPoint(center, facingDegrees, angle, geometry.LoamRadius),
                loamPerNode));
        }

        var endAngle = outer + geometry.LumenEndOffsetDegrees;
        if (lumenCount == 1)
        {
            nodes.Add(new ResourceNodeDefinition(
                ResourceKind.Lumen,
                OrbitPoint(center, facingDegrees, lumenSide * endAngle, geometry.LumenRadius),
                lumenPerNode));
        }
        else
        {
            nodes.Add(new ResourceNodeDefinition(
                ResourceKind.Lumen,
                OrbitPoint(center, facingDegrees, -endAngle, geometry.LumenRadius),
                lumenPerNode));
            nodes.Add(new ResourceNodeDefinition(
                ResourceKind.Lumen,
                OrbitPoint(center, facingDegrees, endAngle, geometry.LumenRadius),
                lumenPerNode));
            if (lumenCount >= 3)
            {
                var sign = lumenSide >= 0 ? 1f : -1f;
                nodes.Add(new ResourceNodeDefinition(
                    ResourceKind.Lumen,
                    OrbitPoint(
                        center,
                        facingDegrees,
                        sign * (endAngle + geometry.LumenSameSideSpacingDegrees),
                        geometry.LumenRadius),
                    lumenPerNode));
            }
        }

        return nodes;
    }

    public static Vec2 MainBuildingPosition(
        Vec2 center,
        float facingDegrees,
        IReadOnlyList<ResourceNodeDefinition> nodes)
    {
        var facing = facingDegrees * MathF.PI / 180f;
        var alongX = MathF.Cos(facing);
        var alongY = MathF.Sin(facing);
        var maxOffset = MainBasePadRadius - HqFootprintRadius - MainBuildingPadMargin;
        var intervals = new List<(double Low, double High)> { (0.0, maxOffset) };
        foreach (var node in nodes)
        {
            var vx = (double)node.Position.X - center.X;
            var vy = (double)node.Position.Y - center.Y;
            var along = vx * alongX + vy * alongY;
            var perpendicularSq = Math.Max(vx * vx + vy * vy - along * along, 0.0);
            var maxReachSq = MaxMainBuildingNodeDistance * (double)MaxMainBuildingNodeDistance - perpendicularSq;
            if (maxReachSq < 0.0)
            {
                throw new InvalidOperationException(
                    $"main base resource {node.Kind} at {node.Position} cannot be within " +
                    $"{MaxMainBuildingNodeDistance:0.0} tiles of any in-pad main building");
            }

            var maxReach = Math.Sqrt(maxReachSq);
            double? minReach = null;
            var minReachSq = MinMainBuildingNodeDistance * (double)MinMainBuildingNodeDistance - perpendicularSq;
            if (minReachSq > 0.0)
            {
                minReach = Math.Sqrt(minReachSq);
            }

            var nextIntervals = new List<(double Low, double High)>();
            foreach (var (low, high) in intervals)
            {
                var clippedLow = Math.Max(low, along - maxReach);
                var clippedHigh = Math.Min(high, along + maxReach);
                if (clippedLow > clippedHigh + 1e-9)
                {
                    continue;
                }

                if (minReach is null)
                {
                    nextIntervals.Add((clippedLow, clippedHigh));
                }
                else
                {
                    if (clippedLow <= along - minReach.Value + 1e-9)
                    {
                        nextIntervals.Add((clippedLow, Math.Min(clippedHigh, along - minReach.Value)));
                    }

                    if (clippedHigh >= along + minReach.Value - 1e-9)
                    {
                        nextIntervals.Add((Math.Max(clippedLow, along + minReach.Value), clippedHigh));
                    }
                }
            }

            intervals = nextIntervals.Where(interval => interval.Low <= interval.High + 1e-9).ToList();
            if (intervals.Count == 0)
            {
                throw new InvalidOperationException(
                    $"main base resource {node.Kind} at {node.Position} leaves no valid main building offset");
            }
        }

        var best = intervals.OrderByDescending(interval => interval.High - interval.Low).First();
        var offset = (best.Low + best.High) / 2.0;
        return new Vec2(
            (float)Math.Round(center.X + offset * alongX, 3),
            (float)Math.Round(center.Y + offset * alongY, 3));
    }

    private static Vec2 OrbitPoint(Vec2 center, float facingDegrees, float relativeDegrees, float radius)
    {
        var facing = facingDegrees * MathF.PI / 180f;
        var angle = relativeDegrees * MathF.PI / 180f;
        var x = radius * MathF.Cos(angle);
        var y = radius * MathF.Sin(angle);
        var worldX = center.X + x * MathF.Cos(facing) - y * MathF.Sin(facing);
        var worldY = center.Y + x * MathF.Sin(facing) + y * MathF.Cos(facing);
        return new Vec2(MathF.Round(worldX, 3), MathF.Round(worldY, 3));
    }

    public static IReadOnlyList<BaseLayoutViolation> Validate(
        IReadOnlyList<StartLocation> starts,
        IReadOnlyList<Vec2> baseSites,
        IReadOnlyList<ResourceNodeDefinition> nodes,
        TerrainGrid grid)
    {
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(baseSites);
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(grid);

        var violations = new List<BaseLayoutViolation>();
        if (baseSites.Count == 0)
        {
            violations.Add(new BaseLayoutViolation(
                "base-sites-missing",
                "Scenario is missing baseSites metadata."));
            return violations;
        }

        for (var index = 0; index < baseSites.Count; index++)
        {
            if (!float.IsFinite(baseSites[index].X) || !float.IsFinite(baseSites[index].Y))
            {
                violations.Add(new BaseLayoutViolation(
                    "base-site-invalid",
                    "Base site centers must be finite.",
                    baseSites[index]));
                continue;
            }

            for (var earlier = 0; earlier < index; earlier++)
            {
                if (Vec2.Distance(baseSites[earlier], baseSites[index]) <= 0.05f)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-site-duplicate",
                        $"Duplicate base site center at {baseSites[index]}.",
                        baseSites[index]));
                    break;
                }
            }
        }

        // Map each start/main building to the base site whose main pad contains it.
        var mainBuildingBySite = new Dictionary<int, Vec2>();
        foreach (var start in starts)
        {
            var nearestIndex = -1;
            var nearestDistance = float.MaxValue;
            for (var index = 0; index < baseSites.Count; index++)
            {
                var distance = Vec2.Distance(baseSites[index], start.Center);
                if (distance < nearestDistance - 1e-4f)
                {
                    nearestDistance = distance;
                    nearestIndex = index;
                }
            }

            if (nearestIndex < 0 || nearestDistance + HqFootprintRadius > MainBasePadRadius + 1e-3f)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-start",
                    $"Start slot {start.Slot} main building at {start.Center} is not inside a " +
                    $"{MainBasePadRadius:0.0}-tile main base build pad.",
                    start.Center));
                continue;
            }

            if (mainBuildingBySite.ContainsKey(nearestIndex))
            {
                violations.Add(new BaseLayoutViolation(
                    "base-start-duplicate",
                    $"Base site {baseSites[nearestIndex]} has more than one start/main building.",
                    baseSites[nearestIndex]));
                continue;
            }

            mainBuildingBySite[nearestIndex] = start.Center;
        }

        // Single-linkage clustering matches the map tooling's resource-cluster join distance.
        var visited = new bool[nodes.Count];
        var clusters = new List<List<ResourceNodeDefinition>>();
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
                var current = queue.Dequeue();
                cluster.Add(nodes[current]);
                for (var next = 0; next < nodes.Count; next++)
                {
                    if (visited[next])
                    {
                        continue;
                    }

                    if (Vec2.Distance(nodes[current].Position, nodes[next].Position) <=
                        BaseClusterJoinDistance + 1e-4f)
                    {
                        visited[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            clusters.Add(cluster);
        }

        var unassigned = Enumerable.Range(0, baseSites.Count).ToList();
        var mainCount = 0;
        var expansionCount = 0;
        foreach (var cluster in clusters)
        {
            var centroid = new Vec2(
                cluster.Average(node => node.Position.X),
                cluster.Average(node => node.Position.Y));
            if (unassigned.Count == 0)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-cluster-orphan",
                    $"Resource cluster near ({centroid.X:0.0},{centroid.Y:0.0}) has no base site.",
                    centroid));
                continue;
            }

            var selectedIndex = unassigned
                .OrderBy(index => cluster.Sum(node => Vec2.Distance(baseSites[index], node.Position)))
                .ThenBy(index => index)
                .First();
            var baseCenter = baseSites[selectedIndex];
            unassigned.Remove(selectedIndex);
            var mainBase = mainBuildingBySite.ContainsKey(selectedIndex);
            var maxNodeDistance = mainBase ? MainMaxBaseNodeDistance : MaxBaseNodeDistance;
            if (Vec2.Distance(centroid, baseCenter) > maxNodeDistance + 1.0f)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-cluster-distance",
                    $"Resource cluster near ({centroid.X:0.0},{centroid.Y:0.0}) is too far from base site {baseCenter}.",
                    centroid));
            }

            if (mainBase)
            {
                mainCount++;
            }
            else
            {
                expansionCount++;
            }

            ValidateBaseGeometry(
                baseCenter,
                cluster,
                mainBase,
                grid,
                mainBase ? mainBuildingBySite[selectedIndex] : null,
                violations);
        }

        foreach (var index in unassigned)
        {
            violations.Add(new BaseLayoutViolation(
                "base-cluster-missing",
                $"Base site {baseSites[index]} has no nearby resource cluster.",
                baseSites[index]));
        }

        if (mainCount > 0 && expansionCount > 0)
        {
            static double FreeArea(float padRadius) =>
                Math.PI * Math.Max(padRadius * padRadius - HqFootprintRadius * HqFootprintRadius, 0.0);
            var ratio = FreeArea(MainBasePadRadius) / FreeArea(BasePadRadius);
            if (ratio < MinMainToExpansionFreeAreaRatio - 1e-4 ||
                ratio > MaxMainToExpansionFreeAreaRatio + 1e-4)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-pad-ratio",
                    $"Main base free build space is {ratio:0.00}x an expansion pad " +
                    $"(expected {MinMainToExpansionFreeAreaRatio:0.0}x-{MaxMainToExpansionFreeAreaRatio:0.0}x)."));
            }
        }

        return violations;
    }

    private static void ValidateBaseGeometry(
        Vec2 center,
        IReadOnlyList<ResourceNodeDefinition> cluster,
        bool mainBase,
        TerrainGrid grid,
        Vec2? mainBuilding,
        List<BaseLayoutViolation> violations)
    {
        var padRadius = mainBase ? MainBasePadRadius : BasePadRadius;
        var centerCell = GridGeometry.CellOf(center);
        if (!grid.InBounds(centerCell) || grid[centerCell] != TerrainKind.Land || grid.IsRamp(centerCell))
        {
            violations.Add(new BaseLayoutViolation(
                "base-pad",
                $"Base at {center} lacks a flat same-elevation {padRadius:0.0}-tile buildable pad.",
                center));
            return;
        }

        var baseLevel = grid.GetElevation(centerCell);
        if (!IsLandFootprint(grid, center, padRadius, baseLevel))
        {
            violations.Add(new BaseLayoutViolation(
                "base-pad",
                $"Base at {center} lacks a flat same-elevation {padRadius:0.0}-tile buildable pad.",
                center));
            return;
        }

        if (mainBase)
        {
            if (mainBuilding is not Vec2 buildingCenter)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-main-building",
                    $"Main base at {center} is missing its main building position.",
                    center));
            }
            else
            {
                if (Vec2.Distance(center, buildingCenter) + HqFootprintRadius > padRadius + 1e-3f)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-main-building",
                        $"Main building at {buildingCenter} must sit inside the {padRadius:0.0}-tile main base pad at {center}.",
                        buildingCenter));
                }

                if (!IsLandFootprint(grid, buildingCenter, HqFootprintRadius, baseLevel))
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-main-building",
                        $"Main building at {buildingCenter} must sit on flat same-elevation buildable land at base {center}.",
                        buildingCenter));
                }
            }
        }

        var loamPositions = new List<Vec2>();
        var lumenPositions = new List<Vec2>();
        foreach (var node in cluster)
        {
            float footprintRadius;
            if (node.Kind == ResourceKind.Loam)
            {
                footprintRadius = LoamFootprintRadius;
                loamPositions.Add(node.Position);
            }
            else if (node.Kind == ResourceKind.Lumen)
            {
                footprintRadius = LumenFootprintRadius;
                lumenPositions.Add(node.Position);
            }
            else
            {
                violations.Add(new BaseLayoutViolation(
                    "base-node-kind",
                    $"Unknown resource node kind '{node.Kind}' in base cluster at {center}.",
                    node.Position));
                continue;
            }

            if (!IsLandFootprint(grid, node.Position, footprintRadius, baseLevel))
            {
                violations.Add(new BaseLayoutViolation(
                    "base-node-footprint",
                    $"{node.Kind} node at {node.Position} must sit on flat same-elevation buildable land near base {center}.",
                    node.Position));
            }

            var distance = Vec2.Distance(center, node.Position);
            var maxNodeDistance = mainBase ? MainMaxBaseNodeDistance : MaxBaseNodeDistance;
            if (distance < MinBaseNodeDistance - 1e-3f || distance > maxNodeDistance + 1e-3f)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-node-distance",
                    $"{node.Kind} node at {node.Position} is {distance:0.00} tiles from base {center} " +
                    $"(expected {MinBaseNodeDistance:0.0}-{maxNodeDistance:0.0}).",
                    node.Position));
            }

            if (mainBase && mainBuilding is Vec2 buildingForDistance)
            {
                var buildingDistance = Vec2.Distance(buildingForDistance, node.Position);
                if (buildingDistance < MinMainBuildingNodeDistance - 1e-3f ||
                    buildingDistance > MaxMainBuildingNodeDistance + 1e-3f)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-building-node-distance",
                        $"{node.Kind} node at {node.Position} is {buildingDistance:0.00} tiles from " +
                        $"main building {buildingForDistance} (expected " +
                        $"{MinMainBuildingNodeDistance:0.0}-{MaxMainBuildingNodeDistance:0.0}).",
                        node.Position));
                }
            }
        }

        var profileIssue = ValidateResourceProfile(loamPositions.Count, lumenPositions.Count, mainBase);
        if (profileIssue is not null)
        {
            violations.Add(new BaseLayoutViolation("base-profile", profileIssue, center));
        }

        if (loamPositions.Count > 0)
        {
            var normalizedLoamAngles = loamPositions
                .Select(position => NormalizePositiveRadians(
                    Math.Atan2(position.Y - center.Y, position.X - center.X)))
                .OrderBy(angle => angle)
                .ToArray();
            double span;
            double arcCenter;
            if (normalizedLoamAngles.Length == 1)
            {
                span = 0.0;
                arcCenter = normalizedLoamAngles[0];
            }
            else
            {
                var largestGap = 0.0;
                var gapIndex = 0;
                for (var index = 0; index < normalizedLoamAngles.Length; index++)
                {
                    var next = index == normalizedLoamAngles.Length - 1
                        ? normalizedLoamAngles[0] + 2.0 * Math.PI
                        : normalizedLoamAngles[index + 1];
                    var gap = next - normalizedLoamAngles[index];
                    if (gap > largestGap)
                    {
                        largestGap = gap;
                        gapIndex = index;
                    }
                }

                span = 2.0 * Math.PI - largestGap;
                var arcStart = normalizedLoamAngles[(gapIndex + 1) % normalizedLoamAngles.Length];
                arcCenter = NormalizePositiveRadians(arcStart + span / 2.0);
            }

            var spanDegrees = span * 180.0 / Math.PI;
            if (spanDegrees > MaxLoamArcSpanDegrees + 1e-3)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-loam-arc",
                    $"Loam beds around base {center} span {spanDegrees:0.0} degrees instead of a compact arc " +
                    $"(max {MaxLoamArcSpanDegrees:0} degrees).",
                    center));
            }

            var halfSpan = span / 2.0;
            var lumenSides = new List<int>();
            foreach (var position in lumenPositions)
            {
                var angle = Math.Atan2(position.Y - center.Y, position.X - center.X);
                var signedDelta = NormalizeSignedRadians(angle - arcCenter);
                var delta = Math.Abs(signedDelta);
                if (delta <= halfSpan + LumenEndMinGapDegrees * Math.PI / 180.0 + 1e-4)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-lumen-position",
                        $"Lumen node at {position} sits inside/too close to the Loam arc around base {center} " +
                        "(Hearthwell must sit beyond an end of the Loam line, never between base and Loam).",
                        position));
                }
                else if (delta > halfSpan + LumenEndMaxGapDegrees * Math.PI / 180.0 + 1e-4)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-lumen-position",
                        $"Lumen node at {position} is detached from the ends of the Loam line around base {center}.",
                        position));
                }

                lumenSides.Add(signedDelta >= 0 ? 1 : -1);
            }

            if (lumenPositions.Count >= 2)
            {
                var positive = lumenSides.Count(side => side == 1);
                var negative = lumenSides.Count(side => side == -1);
                if (positive == 0 || negative == 0)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-lumen-ends",
                        lumenPositions.Count == 2
                            ? $"Two-Hearthwell base at {center} must place one Hearthwell at each end of the Loam line."
                            : $"Multi-Hearthwell base at {center} must place Hearthwells at each end of the Loam line.",
                        center));
                }
                else if (lumenPositions.Count > 2 && Math.Max(positive, negative) > 2)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-lumen-ends",
                        $"Base at {center} may place at most two Hearthwells beyond either end of the Loam line.",
                        center));
                }
            }
        }

        var allPositions = loamPositions.Concat(lumenPositions).ToArray();
        var lumenStartIndex = loamPositions.Count;
        for (var i = 0; i < allPositions.Length; i++)
        {
            for (var j = i + 1; j < allPositions.Length; j++)
            {
                var spacing = Vec2.Distance(allPositions[i], allPositions[j]);
                if (spacing < MinNodeSpacing - 1e-3f)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-node-spacing",
                        $"Resource nodes at {allPositions[i]} and {allPositions[j]} overlap near base {center} (spacing {spacing:0.00}).",
                        allPositions[i]));
                }
                else if (i >= lumenStartIndex && j >= lumenStartIndex &&
                         spacing < MinLumenSpacing - 1e-3f)
                {
                    violations.Add(new BaseLayoutViolation(
                        "base-lumen-spacing",
                        $"Hearthwells at {allPositions[i]} and {allPositions[j]} must be at least " +
                        $"{MinLumenSpacing:0.0} tiles apart so a Hearthtap fits on each " +
                        $"(spacing {spacing:0.00}).",
                        allPositions[i]));
                }
            }
        }

        foreach (var node in cluster)
        {
            var footprintRadius = node.Kind == ResourceKind.Lumen ? LumenFootprintRadius : LoamFootprintRadius;
            var distance = Vec2.Distance(center, node.Position);
            if (distance < padRadius + footprintRadius + 0.1f - 1e-3f)
            {
                violations.Add(new BaseLayoutViolation(
                    "base-node-pad-overlap",
                    $"{node.Kind} node at {node.Position} intrudes on the {padRadius:0.0}-tile buildable pad at {center}.",
                    node.Position));
            }
        }
    }

    private static double NormalizePositiveRadians(double radians)
    {
        var value = radians % (2.0 * Math.PI);
        return value < 0 ? value + 2.0 * Math.PI : value;
    }

    private static double NormalizeSignedRadians(double radians)
    {
        var value = (radians + Math.PI) % (2.0 * Math.PI);
        if (value < 0)
        {
            value += 2.0 * Math.PI;
        }

        return value - Math.PI;
    }

    private static bool IsLandFootprint(TerrainGrid grid, Vec2 center, float radius, int expectedLevel)
    {
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y))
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
                // Ignore sub-millimetre float-parse grazes of a cell boundary
                // (nodes generated at exact radius tangents must stay valid).
                if (dx * dx + dy * dy >= radiusSquared - 1e-4f)
                {
                    continue;
                }

                var cell = new GridPos(x, y);
                if (grid[cell] != TerrainKind.Land || grid.IsRamp(cell) ||
                    grid.GetElevation(cell) != expectedLevel)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
