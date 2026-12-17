using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class WaterPathfindingTests
{
    private readonly MovementTable _table = TestData.LoadMovementTable();

    [Fact]
    public void Terrestrial_MustUseBridgesForShallowAndDeepWater()
    {
        var grid = TestData.LoadTestWaterMap();

        var path = GridPathfinder.FindPath(
            grid,
            _table,
            new GridPos(0, 4),
            new GridPos(15, 4),
            MovementClass.Terrestrial);

        Assert.NotNull(path);
        Assert.All(path!.Positions, position =>
            Assert.True(grid[position] is TerrainKind.Land or TerrainKind.Bridge,
                $"Terrestrial path entered {grid[position]} at {position}."));

        Assert.Contains(path.Positions, position =>
            grid[position] == TerrainKind.Bridge &&
            position.Y is 2 or 6 &&
            position.X is 3 or 4);
        Assert.Contains(path.Positions, position =>
            position is { X: 8 or 9, Y: 4 } && grid[position] == TerrainKind.Bridge);

        Assert.Equal(path.Positions.Count - 1, path.Cost, 6);
    }

    [Fact]
    public void Wading_CrossesShallowWater_AndUsesTheDeepBridge()
    {
        var grid = TestData.LoadTestWaterMap();

        var path = GridPathfinder.FindPath(
            grid,
            _table,
            new GridPos(0, 0),
            new GridPos(15, 0),
            MovementClass.Wading);

        Assert.NotNull(path);
        Assert.All(path!.Positions, position =>
            Assert.True(grid[position] is TerrainKind.Land or TerrainKind.Bridge or TerrainKind.ShallowWater,
                $"Wading path entered {grid[position]} at {position}."));

        Assert.Contains(path.Positions, position =>
            position is { X: 8 or 9, Y: 4 } && grid[position] == TerrainKind.Bridge);
    }

    [Fact]
    public void DeepWater_BlocksWadingAndTerrestrial_ButNotHoverOrAir()
    {
        var grid = TerrainGrid.ParseAscii("..ssdd..");

        var start = new GridPos(0, 0);
        var goal = new GridPos(7, 0);

        Assert.Null(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Terrestrial));
        Assert.Null(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Wading));

        var hoverPath = GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Hover);
        Assert.NotNull(hoverPath);
        Assert.Contains(hoverPath!.Positions, position => grid[position] == TerrainKind.DeepWater);

        var airPath = GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Air);
        Assert.NotNull(airPath);
        Assert.Contains(airPath!.Positions, position => grid[position] == TerrainKind.DeepWater);
    }

    [Fact]
    public void Aquatic_StaysInWater_AndCannotReachLand()
    {
        var grid = TerrainGrid.ParseAscii(
            "..ssss\n" +
            "..sddd\n" +
            "..sddd\n");

        var path = GridPathfinder.FindPath(
            grid,
            _table,
            new GridPos(2, 0),
            new GridPos(5, 2),
            MovementClass.Aquatic);

        Assert.NotNull(path);
        Assert.All(path!.Positions, position =>
            Assert.True(grid[position] is TerrainKind.ShallowWater or TerrainKind.DeepWater,
                $"Aquatic path entered {grid[position]} at {position}."));

        Assert.Null(GridPathfinder.FindPath(
            grid, _table, new GridPos(2, 0), new GridPos(0, 0), MovementClass.Aquatic));
        Assert.Null(GridPathfinder.FindPath(
            grid, _table, new GridPos(0, 0), new GridPos(5, 2), MovementClass.Aquatic));
    }

    [Fact]
    public void Air_CrossesCliffs_WhileHoverAndGroundCannot()
    {
        var grid = TerrainGrid.ParseAscii(
            ".#.\n" +
            ".#.\n" +
            ".#.\n");

        var start = new GridPos(0, 1);
        var goal = new GridPos(2, 1);

        var airPath = GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Air);
        Assert.NotNull(airPath);
        Assert.Contains(airPath!.Positions, position => grid[position] == TerrainKind.Cliff);
        Assert.Equal(2.0, airPath.Cost, 6);

        Assert.Null(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Hover));
        Assert.Null(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Terrestrial));
        Assert.Null(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Wading));
        Assert.Null(GridPathfinder.FindPath(grid, _table, start, goal, MovementClass.Aquatic));
    }

    [Fact]
    public void Wading_PrefersBridgeOverLongSlowShallowWater()
    {
        const int width = 19;
        const int shallowCount = 13;
        var top = new string('.', 3) + new string('s', shallowCount) + new string('.', 3);
        var bottom = new string('b', width);
        Assert.Equal(width, top.Length);

        var grid = TerrainGrid.ParseAscii(top + "\n" + bottom + "\n");
        var path = GridPathfinder.FindPath(
            grid,
            _table,
            new GridPos(0, 0),
            new GridPos(width - 1, 0),
            MovementClass.Wading);

        Assert.NotNull(path);
        Assert.Equal(20.0, path!.Cost, 6);
        Assert.All(path.Positions, position =>
            Assert.True(grid[position] is TerrainKind.Land or TerrainKind.Bridge,
                $"Expected the bridge route but path entered {grid[position]} at {position}."));
    }

    [Fact]
    public void FindPath_ReturnsNull_WhenStartOrGoalIsImpassable()
    {
        var grid = TestData.LoadTestWaterMap();

        Assert.Null(GridPathfinder.FindPath(
            grid, _table, new GridPos(3, 0), new GridPos(15, 0), MovementClass.Terrestrial));
        Assert.Null(GridPathfinder.FindPath(
            grid, _table, new GridPos(0, 0), new GridPos(8, 0), MovementClass.Wading));
        Assert.Null(GridPathfinder.FindPath(
            grid, _table, new GridPos(0, 0), new GridPos(0, 0), MovementClass.Aquatic));
    }

    [Fact]
    public void FindPath_StartEqualsGoal_ReturnsSinglePosition()
    {
        var grid = TestData.LoadTestWaterMap();
        var position = new GridPos(0, 0);

        var path = GridPathfinder.FindPath(grid, _table, position, position, MovementClass.Terrestrial);

        Assert.NotNull(path);
        Assert.Single(path!.Positions);
        Assert.Equal(position, path.Start);
        Assert.Equal(0.0, path.Cost);
    }
}
