using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class GroupMovementTests
{
    private const float Dt = 1f / 30f;

    private readonly MovementTable _table = TestData.LoadMovementTable();

    [Fact]
    public void DestinationPlanner_PlacesLargestUnitAtTarget_AndKeepsSlotsSeparatedAndPassable()
    {
        var grid = TestData.LoadTestWaterMap();
        var settings = TestData.LoadMovementSettings();
        var target = new Vec2(10.5f, 4.5f);

        var units = new[]
        {
            new UnitBody(0, new Vec2(1.5f, 4.0f), 0.2f, 1.0f, 3f, MovementClass.Terrestrial),
            new UnitBody(1, new Vec2(1.5f, 4.6f), 0.3f, 2.0f, 3f, MovementClass.Wading),
            new UnitBody(2, new Vec2(1.5f, 5.2f), 0.3f, 2.0f, 3f, MovementClass.Hover),
            new UnitBody(3, new Vec2(1.5f, 5.8f), 0.25f, 1.5f, 3f, MovementClass.Air),
            new UnitBody(4, new Vec2(1.5f, 6.4f), 0.5f, 8.0f, 3f, MovementClass.Terrestrial)
        };

        var slots = DestinationPlanner.PlanSlots(units, target, grid, _table, settings);

        Assert.Equal(units.Length, slots.Count);
        foreach (var unit in units)
        {
            var slot = slots[unit.Id];
            var cell = GridGeometry.CellOf(slot);
            Assert.True(grid.InBounds(cell), $"Slot for unit {unit.Id} is outside the map.");
            Assert.True(
                _table.CanEnter(unit.MovementClass, grid[cell]),
                $"Slot for unit {unit.Id} at {slot} is impassable for {unit.MovementClass}.");
        }

        for (var i = 0; i < units.Length; i++)
        {
            for (var j = i + 1; j < units.Length; j++)
            {
                var minDistance = units[i].Radius + units[j].Radius + settings.SlotGap;
                var actual = Vec2.Distance(slots[units[i].Id], slots[units[j].Id]);
                Assert.True(
                    actual >= minDistance - 1e-3f,
                    $"Slots for units {units[i].Id} and {units[j].Id} overlap: {actual:0.###} < {minDistance:0.###}.");
            }
        }

        var secondPlan = DestinationPlanner.PlanSlots(units, target, grid, _table, settings);
        foreach (var unit in units)
        {
            Assert.Equal(slots[unit.Id], secondPlan[unit.Id]);
        }
    }

    [Fact]
    public void DestinationPlanner_GivesForwardSlotsToFrontUnits()
    {
        var grid = CrowdMovementTests.OpenGrid(14, 6);
        var settings = TestData.LoadMovementSettings();
        var target = new Vec2(10.0f, 3.0f);

        var rear = new UnitBody(0, new Vec2(1.0f, 3.0f), 0.25f, 1f, 3f, MovementClass.Terrestrial);
        var middle = new UnitBody(1, new Vec2(2.0f, 3.0f), 0.25f, 1f, 3f, MovementClass.Terrestrial);
        var front = new UnitBody(2, new Vec2(3.0f, 3.0f), 0.25f, 1f, 3f, MovementClass.Terrestrial);

        // Deliberately pass bodies in non-front-to-back order.
        var slots = DestinationPlanner.PlanSlots(new[] { rear, front, middle }, target, grid, _table, settings);

        Assert.True(slots[front.Id].X >= slots[middle.Id].X - 1e-4f,
            $"Front unit slot {slots[front.Id]} should not be behind middle unit slot {slots[middle.Id]}.");
        Assert.True(slots[middle.Id].X >= slots[rear.Id].X - 1e-4f,
            $"Middle unit slot {slots[middle.Id]} should not be behind rear unit slot {slots[rear.Id]}.");
        foreach (var unit in new[] { rear, middle, front })
        {
            var cell = GridGeometry.CellOf(slots[unit.Id]);
            Assert.True(_table.CanEnter(unit.MovementClass, grid[cell]));
        }
    }

    [Fact]
    public void GroupMoveIssuer_OnOpenMap_AllUnitsArriveAtSlotsWithoutOverlap()
    {
        var grid = CrowdMovementTests.OpenGrid(12, 8);
        var settings = TestData.LoadMovementSettings();
        var target = new Vec2(8.5f, 4.0f);

        var units = new List<UnitBody>
        {
            new(0, new Vec2(1.5f, 3.5f), 0.25f, 1f, 3f, MovementClass.Terrestrial),
            new(1, new Vec2(2.1f, 3.5f), 0.25f, 1f, 3f, MovementClass.Terrestrial),
            new(2, new Vec2(2.7f, 3.5f), 0.25f, 1f, 3f, MovementClass.Terrestrial),
            new(3, new Vec2(1.5f, 4.1f), 0.25f, 1f, 3f, MovementClass.Terrestrial),
            new(4, new Vec2(2.1f, 4.1f), 0.25f, 1f, 3f, MovementClass.Terrestrial)
        };

        var slots = GroupMoveIssuer.IssueMove(units, target, grid, _table, settings);
        Assert.Equal(units.Count, slots.Count);

        var mover = new CrowdMover(settings);
        for (var tick = 0; tick < 480; tick++)
        {
            mover.Step(units, grid, _table, Dt);
        }

        foreach (var unit in units)
        {
            Assert.True(
                Vec2.Distance(unit.Position, slots[unit.Id]) <= 0.15f,
                $"Unit {unit.Id} did not reach slot {slots[unit.Id]}: at {unit.Position}.");
        }

        CrowdMovementTests.AssertNoOverlaps(units, tolerance: 0.04f);
    }

    [Fact]
    public void GroupMoveIssuer_OnWaterMap_UsesClassSpecificRoutes()
    {
        var grid = TestData.LoadTestWaterMap();
        var settings = TestData.LoadMovementSettings();
        var target = new Vec2(12.5f, 4.0f);

        var terrestrial = new UnitBody(0, new Vec2(1.5f, 4.0f), 0.2f, 1f, 3f, MovementClass.Terrestrial);
        var wading = new UnitBody(1, new Vec2(1.5f, 5.0f), 0.25f, 1.5f, 3f, MovementClass.Wading);
        var units = new[] { terrestrial, wading };

        var slots = GroupMoveIssuer.IssueMove(units, target, grid, _table, settings);
        Assert.Equal(2, slots.Count);

        var sawTerrestrialOnBridge = false;
        var sawWadingInShallowWater = false;
        var mover = new CrowdMover(settings);

        for (var tick = 0; tick < 900; tick++)
        {
            mover.Step(units, grid, _table, Dt);

            foreach (var unit in units)
            {
                var cell = GridGeometry.CellOf(unit.Position);
                Assert.True(grid.InBounds(cell), $"Unit {unit.Id} left the map at {unit.Position}.");
                Assert.True(
                    _table.CanEnter(unit.MovementClass, grid[cell]),
                    $"Unit {unit.Id} ({unit.MovementClass}) entered {grid[cell]} at {unit.Position}.");

                if (unit == terrestrial && grid[cell] == TerrainKind.Bridge)
                {
                    sawTerrestrialOnBridge = true;
                }

                if (unit == wading && grid[cell] == TerrainKind.ShallowWater)
                {
                    sawWadingInShallowWater = true;
                }
            }
        }

        Assert.True(sawTerrestrialOnBridge, "The Terrestrial unit should have crossed a bridge.");
        Assert.True(sawWadingInShallowWater, "The Wading unit should have used shallow water.");
        foreach (var unit in units)
        {
            Assert.True(
                Vec2.Distance(unit.Position, slots[unit.Id]) <= 0.2f,
                $"Unit {unit.Id} did not reach slot {slots[unit.Id]}: at {unit.Position}.");
        }

        CrowdMovementTests.AssertNoOverlaps(units, tolerance: 0.04f);
    }

    [Fact]
    public void DestinationPlanner_ExcludesImmovableBodies()
    {
        var grid = CrowdMovementTests.OpenGrid(8, 6);
        var settings = TestData.LoadMovementSettings();
        var fixedUnit = new UnitBody(0, new Vec2(2f, 2f), 0.3f, 0f, 0f, MovementClass.Terrestrial, immovable: true);
        var moveable = new UnitBody(1, new Vec2(2.5f, 2f), 0.25f, 1f, 3f, MovementClass.Terrestrial);

        var slots = DestinationPlanner.PlanSlots(
            new[] { fixedUnit, moveable },
            new Vec2(5.5f, 3.5f),
            grid,
            _table,
            settings);

        Assert.False(slots.ContainsKey(fixedUnit.Id));
        Assert.True(slots.ContainsKey(moveable.Id));
    }

    [Fact]
    public void LocalAvoidance_HeadOnGroupsPassWithoutDeadlock()
    {
        var grid = CrowdMovementTests.OpenGrid(16, 8);
        var settings = TestData.LoadMovementSettings();
        var leftUnits = new List<UnitBody>();
        var rightUnits = new List<UnitBody>();
        for (var i = 0; i < 6; i++)
        {
            var y = 3.1f + (i % 3) * 0.55f;
            var xOffset = (i / 3) * 0.55f;
            leftUnits.Add(new UnitBody(i, new Vec2(1.5f + xOffset, y), 0.25f, 1f, 3f, MovementClass.Terrestrial));
            rightUnits.Add(new UnitBody(10 + i, new Vec2(14.5f - xOffset, 4.9f - (i % 3) * 0.55f), 0.25f, 1f, 3f, MovementClass.Terrestrial));
        }

        var leftSlots = GroupMoveIssuer.IssueMove(leftUnits, new Vec2(13.5f, 4.0f), grid, _table, settings);
        var rightSlots = GroupMoveIssuer.IssueMove(rightUnits, new Vec2(2.5f, 4.0f), grid, _table, settings);
        var allUnits = leftUnits.Concat(rightUnits).ToArray();
        var mover = new CrowdMover(settings);
        for (var tick = 0; tick < 900; tick++)
        {
            mover.Step(allUnits, grid, _table, Dt);
        }

        foreach (var unit in leftUnits)
        {
            Assert.True(
                Vec2.Distance(unit.Position, leftSlots[unit.Id]) <= 0.25f,
                $"Left unit {unit.Id} did not reach {leftSlots[unit.Id]}: at {unit.Position}");
        }

        foreach (var unit in rightUnits)
        {
            Assert.True(
                Vec2.Distance(unit.Position, rightSlots[unit.Id]) <= 0.25f,
                $"Right unit {unit.Id} did not reach {rightSlots[unit.Id]}: at {unit.Position}");
        }
    }

    [Fact]
    public void ClearanceAwarePathing_BlocksLargeBodiesFromNarrowOneTileCorridor()
    {
        var grid = TerrainGrid.ParseAscii("sssss\ns...s\nsssss");
        var start = new GridPos(1, 1);
        var goal = new GridPos(3, 1);
        Assert.NotNull(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Terrestrial, clearance: 0.2f));
        Assert.NotNull(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Terrestrial, clearance: 0.45f));
        Assert.Null(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Terrestrial, clearance: 0.55f));
        var center = new Vec2(2.5f, 1.5f);
        Assert.True(CrowdMover.CanOccupy(center, grid, _table, MovementClass.Hover, 0.2f));
        Assert.False(CrowdMover.CanOccupy(center, grid, _table, MovementClass.Terrestrial, 0.55f));
    }
}
