using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MapLayerTests
{
    [Fact]
    public void ElevationRamps_ControlPathfindingAndCrowdTraversal()
    {
        var cells = Enumerable.Repeat(TerrainKind.Land, 5 * 3).ToArray();
        var elevation = new byte[]
        {
            0, 0, 1, 1, 1,
            0, 0, 0, 1, 1,
            0, 0, 1, 1, 1
        };
        var ramps = new bool[]
        {
            false, false, false, false, false,
            false, false, true, false, false,
            false, false, false, false, false
        };
        var grid = new TerrainGrid(5, 3, cells, elevation, ramps);
        var table = TestData.LoadMovementTable();

        Assert.True(grid.HasElevation);
        Assert.Equal((byte)0, grid.GetElevation(0, 1));
        Assert.Equal((byte)1, grid.GetElevation(4, 1));
        Assert.True(grid.IsRamp(2, 1));
        Assert.False(grid.CanTraverse(new GridPos(1, 0), new GridPos(2, 0), MovementClass.Terrestrial));
        Assert.True(grid.CanTraverse(new GridPos(1, 1), new GridPos(2, 1), MovementClass.Terrestrial));
        Assert.True(grid.CanTraverse(new GridPos(2, 1), new GridPos(3, 1), MovementClass.Terrestrial));
        Assert.True(grid.CanTraverse(new GridPos(1, 0), new GridPos(2, 0), MovementClass.Air));

        var path = GridPathfinder.FindPath(
            grid,
            table,
            new GridPos(0, 1),
            new GridPos(4, 1),
            MovementClass.Terrestrial);
        Assert.NotNull(path);
        Assert.Contains(new GridPos(2, 1), path!.Positions);

        var noRampGrid = new TerrainGrid(5, 3, cells, elevation, new bool[15]);
        Assert.Null(GridPathfinder.FindPath(
            noRampGrid,
            table,
            new GridPos(0, 1),
            new GridPos(4, 1),
            MovementClass.Terrestrial));

        var settings = new MovementSettings { LocalAvoidance = false };
        var mover = new CrowdMover(settings);
        var blocked = new UnitBody(0, new Vec2(1.5f, 0.5f), 0.2f, 1f, 4f, MovementClass.Terrestrial);
        blocked.SetGoal(new Vec2(4.5f, 0.5f));
        for (var tick = 0; tick < 60; tick++)
        {
            mover.Step(new[] { blocked }, grid, table, 1f / 20f);
        }

        Assert.True(GridGeometry.CellOf(blocked.Position).X <= 1,
            $"Unit crossed a high-ground edge without a ramp: {blocked.Position}");

        var ramped = new UnitBody(1, new Vec2(1.5f, 1.5f), 0.2f, 1f, 4f, MovementClass.Terrestrial);
        ramped.SetPath(new[] { new Vec2(2.5f, 1.5f), new Vec2(3.5f, 1.5f), new Vec2(4.5f, 1.5f) });
        var mover2 = new CrowdMover(settings);
        for (var tick = 0; tick < 80; tick++)
        {
            mover2.Step(new[] { ramped }, grid, table, 1f / 20f);
        }

        Assert.Equal(4, GridGeometry.CellOf(ramped.Position).X);
        Assert.Equal(1, grid.GetElevation(GridGeometry.CellOf(ramped.Position)));
    }

    [Fact]
    public void MultiTierElevation_ParsesTierGlyphsAndInfersRampBaseLevels()
    {
        var grid = TerrainGrid.ParseAscii("........\n");
        grid = TerrainGrid.ApplyElevationAscii(grid, "..r^r2r3\n");
        Assert.True(grid.HasElevation);
        Assert.Equal((byte)0, grid.GetElevation(2, 0));
        Assert.Equal((byte)1, grid.GetElevation(3, 0));
        Assert.Equal((byte)1, grid.GetElevation(4, 0));
        Assert.Equal((byte)2, grid.GetElevation(5, 0));
        Assert.Equal((byte)2, grid.GetElevation(6, 0));
        Assert.Equal((byte)3, grid.GetElevation(7, 0));
        Assert.True(grid.IsRamp(2, 0));
        Assert.True(grid.IsRamp(4, 0));
        Assert.True(grid.IsRamp(6, 0));
        Assert.True(grid.CanTraverse(new GridPos(1, 0), new GridPos(2, 0), MovementClass.Terrestrial));
        Assert.True(grid.CanTraverse(new GridPos(2, 0), new GridPos(3, 0), MovementClass.Terrestrial));
        Assert.True(grid.CanTraverse(new GridPos(4, 0), new GridPos(5, 0), MovementClass.Terrestrial));
        Assert.True(grid.CanTraverse(new GridPos(6, 0), new GridPos(7, 0), MovementClass.Terrestrial));
        var table = TestData.LoadMovementTable();
        var path = GridPathfinder.FindPath(grid, table, new GridPos(0, 0), new GridPos(7, 0), MovementClass.Terrestrial);
        Assert.NotNull(path);
        Assert.Equal(8, path!.Positions.Count);
    }

    [Fact]
    public void HighGroundSightline_BlocksLowObserversUnlessAirWatchtowerOrRamp()
    {
        const int width = 12;
        const int height = 7;
        var cells = Enumerable.Repeat(TerrainKind.Land, width * height).ToArray();
        var elevation = new byte[width * height];
        var ramps = new bool[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 6; x < width; x++)
            {
                elevation[y * width + x] = 1;
            }
        }

        ramps[3 * width + 5] = true; // ramp at the lowland edge x=5
        var grid = new TerrainGrid(width, height, cells, elevation, ramps);
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 3.5f)),
                new StartLocation(1, new Vec2(8.5f, 3.5f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 5.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(10.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(9.5f, 5.5f), 1200)
            });
        var catalog = TestData.LoadMatchContent().Catalog;
        var groundMatch = MatchTestSupport.CreateMatch(catalog, scenario, "earthans", "earthans");
        Assert.False(groundMatch.IsPositionVisibleTo(0, new Vec2(8.5f, 3.5f)),
            "Lowland observer should not see the elevated enemy start within normal vision range.");
        Assert.True(groundMatch.IsPositionVisibleTo(1, new Vec2(2.5f, 3.5f)),
            "High-ground observer should see down into the lowland.");

        var lowlander = groundMatch.Units.Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker).OrderBy(unit => unit.Id).First();
        groundMatch.Submit(new MoveUnitsCommand(0, new[] { lowlander.Id }, GridGeometry.CellCenter(new GridPos(5, 3))));
        MatchTestSupport.RunUntil(
            groundMatch,
            () => GridGeometry.CellOf(lowlander.Body.Position) == new GridPos(5, 3),
            900);
        Assert.Equal(new GridPos(5, 3), GridGeometry.CellOf(lowlander.Body.Position));
        Assert.True(groundMatch.IsPositionVisibleTo(0, new Vec2(6.5f, 3.5f)),
            "Unit standing on a connecting ramp gains the adjacent higher tier sightline.");

        var airSetup = new[]
        {
            new PlayerSetup(0, "earthans", 0, 0, StartingUnits: new[] { "earthans.sky_lantern" }),
            new PlayerSetup(1, "earthans", 1, 1)
        };
        var airMatch = new MatchSimulation(
            catalog,
            scenario,
            airSetup,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        Assert.True(airMatch.IsPositionVisibleTo(0, new Vec2(8.5f, 3.5f)),
            "Air units ignore the high-ground sightline restriction.");
    }

    [Fact]
    public void Watchtowers_GrantVisionToControllingTeamAndContestOnOpposingUnits()
    {
        const int width = 28;
        const int height = 28;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 4f)),
                new StartLocation(1, new Vec2(25.5f, 24f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(3.5f, 7.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(26.5f, 26.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(24.5f, 20.5f), 1200)
            },
            "watchtest",
            "Watchtest",
            watchtowers: new[] { new WatchtowerDefinition("watch_center", new Vec2(14f, 12f), 11.0, 2.0f) });
        var match = MatchTestSupport.CreateMatch(
            TestData.LoadMatchContent().Catalog,
            scenario,
            "earthans",
            "earthans");
        var tower = Assert.Single(match.Watchtowers);
        var probe = new Vec2(10.5f, 21.5f);
        Assert.Null(tower.ControllingTeamId);
        Assert.False(match.IsPositionVisibleTo(0, probe));
        Assert.False(match.IsPositionVisibleTo(1, probe));

        var p0Worker = match.Units
            .Where(unit => unit.OwnerId == 0 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        var p1Worker = match.Units
            .Where(unit => unit.OwnerId == 1 && unit.Definition.IsWorker)
            .OrderBy(unit => unit.Id)
            .First();
        match.Submit(new MoveUnitsCommand(0, new[] { p0Worker.Id }, new Vec2(13.5f, 12.5f)));
        match.Step();
        MatchTestSupport.RunUntil(match, () => tower.ControllingTeamId == 0, 1600);
        Assert.Equal(0, tower.ControllingTeamId);
        Assert.False(tower.IsContested);
        Assert.True(match.IsPositionVisibleTo(0, probe));
        Assert.False(match.IsPositionVisibleTo(1, probe));

        match.Submit(new MoveUnitsCommand(1, new[] { p1Worker.Id }, new Vec2(15.5f, 12.5f)));
        match.Step();
        MatchTestSupport.RunUntil(match, () => tower.IsContested, 2200);
        Assert.True(tower.IsContested);
        Assert.Null(tower.ControllingTeamId);
        Assert.False(match.IsPositionVisibleTo(0, probe));

        match.Submit(new MoveUnitsCommand(0, new[] { p0Worker.Id }, new Vec2(4f, 4f)));
        match.Step();
        MatchTestSupport.RunUntil(match, () => tower.ControllingTeamId == 1, 1600);
        Assert.Equal(1, tower.ControllingTeamId);
        Assert.True(match.IsPositionVisibleTo(1, probe));
        Assert.False(match.IsPositionVisibleTo(0, probe));
    }

    [Fact]
    public void Destructibles_BlockMovementCanBeAttackedAndCleared()
    {
        const int width = 12;
        const int height = 6;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var scenario = new MatchScenario(
            grid,
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 3f)),
                new StartLocation(1, new Vec2(10.5f, 3f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 0.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 5.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(11.5f, 0.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(9.5f, 5.5f), 1200)
            },
            "rocktest",
            "Rocktest",
            destructibles: new[] { new DestructibleDefinition("rock_gate", new Vec2(6f, 3f), 0.6f, 70) });
        var catalog = TestData.LoadMatchContent().Catalog;
        var match = MatchTestSupport.CreateMatch(
            catalog,
            scenario,
            "earthans",
            "earthans",
            new[]
            {
                new PlayerSetup(0, "earthans", 0, 0, StartingUnits: new[] { "earthans.banner_guard" }),
                new PlayerSetup(1, "earthans", 1, 1)
            });
        var rock = Assert.Single(match.Destructibles);
        Assert.True(rock.IsAlive);
        Assert.True(match.TryGetEntityInfo(rock.Id, out var info));
        Assert.Equal(EntityKind.Destructible, info.Kind);
        Assert.Equal(-1, info.OwnerId);

        var guard = match.Units.Single(unit => unit.OwnerId == 0 && unit.TypeId == "earthans.banner_guard");
        // The destructible blocks its footprint cell for pathing.
        match.Submit(new MoveUnitsCommand(0, new[] { guard.Id }, new Vec2(6f, 3f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);

        match.Submit(new AttackCommand(0, new[] { guard.Id }, rock.Id));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(match, () => !rock.IsAlive, 500);
        Assert.False(rock.IsAlive);
        Assert.False(match.TryGetEntityInfo(rock.Id, out _));

        match.Submit(new MoveUnitsCommand(0, new[] { guard.Id }, new Vec2(6f, 3f)));
        match.Step();
        Assert.Equal(0, match.RejectedCommands);
        MatchTestSupport.RunUntil(
            match,
            () => Vec2.Distance(guard.Body.Position, new Vec2(6f, 3f)) <= 1.0f,
            800);
        Assert.True(Vec2.Distance(guard.Body.Position, new Vec2(6f, 3f)) <= 1.0f,
            $"Guard could not move through the cleared rock cell: {guard.Body.Position}");
    }

    [Fact]
    public void HighlandCanal_IncludesSymmetricElevationWatchtowersAndDestructibles()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var scenario = library.GetScenario("highland_canal");
        Assert.True(scenario.Grid.HasElevation);
        Assert.Equal(2, scenario.Watchtowers.Count);
        Assert.Equal(2, scenario.Destructibles.Count);
        var highTiles = 0;
        var rampTiles = 0;
        for (var y = 0; y < scenario.Grid.Height; y++)
        {
            for (var x = 0; x < scenario.Grid.Width; x++)
            {
                if (scenario.Grid.GetElevation(x, y) > 0)
                {
                    highTiles++;
                }

                if (scenario.Grid.IsRamp(x, y))
                {
                    rampTiles++;
                }
            }
        }

        Assert.True(highTiles >= 150, $"Expected multi-tier Highland Canal high ground, got {highTiles}");
        Assert.True(rampTiles >= 4, $"Expected ramps on Highland Canal, got {rampTiles}");
        var highestLevelSeen = 0;
        for (var y = 0; y < scenario.Grid.Height; y++)
        {
            for (var x = 0; x < scenario.Grid.Width; x++)
            {
                highestLevelSeen = Math.Max(highestLevelSeen, scenario.Grid.GetElevation(x, y));
            }
        }

        Assert.True(highestLevelSeen >= 2, "Highland Canal should expose multi-tier elevation beyond a binary high layer.");
        var match = MatchTestSupport.CreateMatch(
            library.Catalog,
            scenario,
            "earthans",
            "choir");
        Assert.Equal(2, match.Watchtowers.Count);
        Assert.Equal(2, match.Destructibles.Count);
        var hash = match.DeterminismHash();
        for (var tick = 0; tick < 5; tick++)
        {
            match.Step();
        }

        Assert.Equal(0, match.RejectedCommands);
        Assert.NotEqual(hash, match.DeterminismHash());
    }
}
