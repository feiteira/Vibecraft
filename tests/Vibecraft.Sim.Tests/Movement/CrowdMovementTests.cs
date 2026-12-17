using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class CrowdMovementTests
{
    private const float Dt = 1f / 30f;

    private readonly MovementTable _table = TestData.LoadMovementTable();

    [Fact]
    public void MovementSettings_LoadFromFile_MatchDocumentedDefaults()
    {
        var settings = TestData.LoadMovementSettings();

        Assert.Equal(2.0f, settings.HashCellSize);
        Assert.Equal(4, settings.CollisionIterations);
        Assert.Equal(0.9f, settings.PushStiffness);
        Assert.Equal(0.001f, settings.CollisionSlop);
        Assert.Equal(0.4f, settings.WaypointArrivalRadius);
        Assert.Equal(0.08f, settings.HoldArrivalRadius);
        Assert.Equal(0.05f, settings.SlotGap);
        Assert.Equal(0.25f, settings.SlotSearchStep);
        Assert.Equal(12.0f, settings.SlotSearchMaxRadius);
        Assert.True(settings.LocalAvoidance);
        Assert.Equal(0.85f, settings.AvoidanceStrength);
        Assert.Equal(0.6f, settings.AvoidanceLookahead);
    }

    [Fact]
    public void HeavyBody_IsPushedLessThanLightBody()
    {
        var grid = OpenGrid(10, 5);
        var settings = new MovementSettings
        {
            CollisionIterations = 1,
            PushStiffness = 1f,
            CollisionSlop = 0f
        };

        var heavy = new UnitBody(0, new Vec2(2.0f, 2.5f), 0.5f, 10f, 3f, MovementClass.Terrestrial);
        var light = new UnitBody(1, new Vec2(2.5f, 2.5f), 0.2f, 1f, 3f, MovementClass.Terrestrial);
        var mover = new CrowdMover(settings);

        mover.Step(new[] { heavy, light }, grid, _table, Dt);

        var heavyMoved = MathF.Abs(heavy.Position.X - 2.0f);
        var lightMoved = MathF.Abs(light.Position.X - 2.5f);

        Assert.Equal(1.9818f, heavy.Position.X, 4);
        Assert.Equal(2.6818f, light.Position.X, 4);
        Assert.True(lightMoved > heavyMoved * 5f, $"Expected light body to move far more: heavy={heavyMoved}, light={lightMoved}.");
        Assert.Equal(0.7f, Vec2.Distance(heavy.Position, light.Position), 4);
        Assert.Equal(2.5f, heavy.Position.Y, 5);
        Assert.Equal(2.5f, light.Position.Y, 5);
    }

    [Fact]
    public void ImmovableBody_DoesNotMove_AndAbsorbsNoPush()
    {
        var grid = OpenGrid(10, 5);
        var settings = new MovementSettings
        {
            CollisionIterations = 1,
            PushStiffness = 1f,
            CollisionSlop = 0f
        };

        var pillar = new UnitBody(0, new Vec2(4.0f, 2.5f), 0.6f, 0f, 0f, MovementClass.Terrestrial, immovable: true);
        var light = new UnitBody(1, new Vec2(4.4f, 2.5f), 0.2f, 1f, 3f, MovementClass.Terrestrial);
        var mover = new CrowdMover(settings);

        mover.Step(new[] { pillar, light }, grid, _table, Dt);

        Assert.Equal(new Vec2(4.0f, 2.5f), pillar.Position);
        Assert.Equal(Vec2.Zero, pillar.Velocity);
        Assert.Equal(4.8f, light.Position.X, 4);
        Assert.Equal(0.8f, Vec2.Distance(pillar.Position, light.Position), 4);
    }

    [Fact]
    public void MovingHeavyBody_ShovesLightBodyAhead()
    {
        var grid = OpenGrid(12, 5);
        var heavy = new UnitBody(0, new Vec2(2.0f, 2.5f), 0.5f, 10f, 3f, MovementClass.Terrestrial);
        var light = new UnitBody(1, new Vec2(2.9f, 2.5f), 0.2f, 1f, 0f, MovementClass.Terrestrial);
        heavy.SetGoal(new Vec2(6.0f, 2.5f));

        var mover = new CrowdMover(TestData.LoadMovementSettings());
        for (var tick = 0; tick < 120; tick++)
        {
            mover.Step(new[] { heavy, light }, grid, _table, Dt);
        }

        Assert.True(heavy.Position.X > 5.5f, $"Expected heavy body to reach its goal area; was at {heavy.Position}.");
        Assert.True(light.Position.X > 5.8f, $"Expected light body to be shoved ahead; was at {light.Position}.");
        Assert.True(light.Position.X > heavy.Position.X + 0.5f, "Light body should end up in front of the heavy body.");
    }

    [Fact]
    public void PushIntoShallowWater_IsBlockedForTerrestrial_ButAllowedForWading()
    {
        var grid = TerrainGrid.ParseAscii("...s");
        var settings = TestData.LoadMovementSettings();

        var terrestrial = ScenarioWithShovedBody(grid, MovementClass.Terrestrial, settings, out var terrestrialShover);
        Assert.True(
            GridGeometry.CellOf(terrestrial.Position).X <= 2,
            $"Terrestrial body was pushed into water at {terrestrial.Position}.");
        Assert.True(terrestrial.Position.X > 2.4f, "Terrestrial body should still be pushed toward the shoreline.");
        Assert.True(
            GridGeometry.CellOf(terrestrialShover.Position).X <= 2,
            $"Terrestrial shover entered water at {terrestrialShover.Position}.");

        var wading = ScenarioWithShovedBody(grid, MovementClass.Wading, settings, out _);
        Assert.Equal(3, GridGeometry.CellOf(wading.Position).X);
        Assert.Equal(TerrainKind.ShallowWater, grid[GridGeometry.CellOf(wading.Position)]);
    }

    [Fact]
    public void AirAndGroundBodies_DoNotBlockEachOther()
    {
        var grid = OpenGrid(8, 5);
        var ground = new UnitBody(0, new Vec2(2.0f, 2.0f), 0.5f, 5f, 0f, MovementClass.Terrestrial);
        var air1 = new UnitBody(1, new Vec2(2.1f, 2.0f), 0.2f, 1f, 0f, MovementClass.Air);
        var air2 = new UnitBody(2, new Vec2(2.3f, 2.0f), 0.2f, 1f, 0f, MovementClass.Air);

        var mover = new CrowdMover(TestData.LoadMovementSettings());
        mover.Step(new[] { ground, air1, air2 }, grid, _table, Dt);

        Assert.Equal(new Vec2(2.0f, 2.0f), ground.Position);
        Assert.Equal(CollisionLayer.Ground, ground.CollisionLayer);
        Assert.Equal(CollisionLayer.Air, air1.CollisionLayer);
        var airSeparation = Vec2.Distance(air1.Position, air2.Position);
        Assert.InRange(airSeparation, 0.39f, 0.41f);
    }

    [Fact]
    public void WadingBody_IsSlowedInShallowWater()
    {
        var grid = TerrainGrid.ParseAscii("sssss");
        var unit = new UnitBody(0, new Vec2(0.5f, 0.5f), 0.2f, 1f, 1f, MovementClass.Wading);
        unit.SetGoal(new Vec2(4.5f, 0.5f));

        var mover = new CrowdMover(TestData.LoadMovementSettings());
        for (var tick = 0; tick < 10; tick++)
        {
            mover.Step(new[] { unit }, grid, _table, 0.1f);
        }

        // 1 tile/s * 0.85 shallow multiplier * 1.0 s.
        Assert.Equal(1.35f, unit.Position.X, 3);
    }

    [Fact]
    public void GroupWithSharedGoal_ClumpsWithoutStacking()
    {
        var grid = OpenGrid(12, 8);
        var target = new Vec2(6.5f, 4.0f);
        var units = new List<UnitBody>();
        for (var i = 0; i < 6; i++)
        {
            var unit = new UnitBody(
                i,
                new Vec2(1.5f + (i % 3) * 0.6f, 3.2f + (i / 3) * 0.6f),
                0.25f,
                1f,
                3f,
                MovementClass.Terrestrial);
            unit.SetGoal(target);
            units.Add(unit);
        }

        var mover = new CrowdMover(TestData.LoadMovementSettings());
        for (var tick = 0; tick < 300; tick++)
        {
            mover.Step(units, grid, _table, Dt);
        }

        AssertNoOverlaps(units, tolerance: 0.05f);

        var centroid = new Vec2(units.Average(unit => unit.Position.X), units.Average(unit => unit.Position.Y));
        Assert.True(Vec2.Distance(centroid, target) < 0.75f, $"Clump centroid {centroid} drifted from target {target}.");
        Assert.All(units, unit =>
            Assert.True(Vec2.Distance(unit.Position, target) < 1.75f, $"Unit {unit.Id} ended too far from the clump: {unit.Position}."));
    }

    [Fact]
    public void GroundUnit_IsNotMovedByAirOverlap_WhenOrderedToStay()
    {
        var grid = OpenGrid(6, 4);
        var ground = new UnitBody(0, new Vec2(3.0f, 2.0f), 0.3f, 2f, 0f, MovementClass.Terrestrial);
        var air = new UnitBody(1, new Vec2(3.0f, 2.0f), 0.2f, 1f, 0f, MovementClass.Air);

        var mover = new CrowdMover(TestData.LoadMovementSettings());
        mover.Step(new[] { ground, air }, grid, _table, Dt);

        Assert.Equal(new Vec2(3.0f, 2.0f), ground.Position);
        Assert.Equal(new Vec2(3.0f, 2.0f), air.Position);
    }

    internal static TerrainGrid OpenGrid(int width, int height) =>
        new(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());

    internal static void AssertNoOverlaps(IReadOnlyList<UnitBody> units, float tolerance)
    {
        for (var i = 0; i < units.Count; i++)
        {
            for (var j = i + 1; j < units.Count; j++)
            {
                var minDistance = units[i].Radius + units[j].Radius;
                var actual = Vec2.Distance(units[i].Position, units[j].Position);
                Assert.True(
                    actual >= minDistance - tolerance,
                    $"Units {units[i].Id} and {units[j].Id} overlap: {actual:0.###} < {minDistance:0.###} - {tolerance}.");
            }
        }
    }

    private UnitBody ScenarioWithShovedBody(
        TerrainGrid grid,
        MovementClass pushedMovementClass,
        MovementSettings settings,
        out UnitBody shover)
    {
        // Map "...s": land at x in [0,3), shallow water at x in [3,4).
        shover = new UnitBody(0, new Vec2(1.8f, 0.5f), 0.5f, 10f, 3f, MovementClass.Terrestrial);
        shover.SetGoal(new Vec2(2.45f, 0.5f));

        var pushed = new UnitBody(1, new Vec2(2.4f, 0.5f), 0.2f, 1f, 0f, pushedMovementClass);
        var mover = new CrowdMover(settings);

        for (var tick = 0; tick < 180; tick++)
        {
            mover.Step(new[] { shover, pushed }, grid, _table, Dt);
            Assert.True(
                CrowdMover.CanOccupy(shover.Position, grid, _table, shover.MovementClass),
                $"Shover entered impassable terrain at {shover.Position}.");
            Assert.True(
                CrowdMover.CanOccupy(pushed.Position, grid, _table, pushed.MovementClass),
                $"Pushed body entered impassable terrain at {pushed.Position}.");
        }

        return pushed;
    }
}
