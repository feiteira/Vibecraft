using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class TerrainTests
{
    public static IEnumerable<object[]> SpeedMatrixCases()
    {
        // Terrestrial: land only.
        yield return new object[] { MovementClass.Terrestrial, TerrainKind.Land, 1.0 };
        yield return new object[] { MovementClass.Terrestrial, TerrainKind.Bridge, 1.0 };
        yield return new object[] { MovementClass.Terrestrial, TerrainKind.ShallowWater, 0.0 };
        yield return new object[] { MovementClass.Terrestrial, TerrainKind.DeepWater, 0.0 };
        yield return new object[] { MovementClass.Terrestrial, TerrainKind.Cliff, 0.0 };

        // Wading: land + shallow, slowed in shallow, blocked by deep.
        yield return new object[] { MovementClass.Wading, TerrainKind.Land, 1.0 };
        yield return new object[] { MovementClass.Wading, TerrainKind.Bridge, 1.0 };
        yield return new object[] { MovementClass.Wading, TerrainKind.ShallowWater, 0.85 };
        yield return new object[] { MovementClass.Wading, TerrainKind.DeepWater, 0.0 };
        yield return new object[] { MovementClass.Wading, TerrainKind.Cliff, 0.0 };

        // Aquatic: shallow + deep only. No land, no bridges.
        yield return new object[] { MovementClass.Aquatic, TerrainKind.Land, 0.0 };
        yield return new object[] { MovementClass.Aquatic, TerrainKind.Bridge, 0.0 };
        yield return new object[] { MovementClass.Aquatic, TerrainKind.ShallowWater, 1.0 };
        yield return new object[] { MovementClass.Aquatic, TerrainKind.DeepWater, 1.0 };
        yield return new object[] { MovementClass.Aquatic, TerrainKind.Cliff, 0.0 };

        // Hover: land + all water, blocked by cliffs.
        yield return new object[] { MovementClass.Hover, TerrainKind.Land, 1.0 };
        yield return new object[] { MovementClass.Hover, TerrainKind.Bridge, 1.0 };
        yield return new object[] { MovementClass.Hover, TerrainKind.ShallowWater, 1.0 };
        yield return new object[] { MovementClass.Hover, TerrainKind.DeepWater, 1.0 };
        yield return new object[] { MovementClass.Hover, TerrainKind.Cliff, 0.0 };

        // Air: everything.
        yield return new object[] { MovementClass.Air, TerrainKind.Land, 1.0 };
        yield return new object[] { MovementClass.Air, TerrainKind.Bridge, 1.0 };
        yield return new object[] { MovementClass.Air, TerrainKind.ShallowWater, 1.0 };
        yield return new object[] { MovementClass.Air, TerrainKind.DeepWater, 1.0 };
        yield return new object[] { MovementClass.Air, TerrainKind.Cliff, 1.0 };
    }

    [Theory]
    [MemberData(nameof(SpeedMatrixCases))]
    public void MovementTable_MatchesDesignMatrix(
        MovementClass movementClass,
        TerrainKind terrainKind,
        double expectedSpeed)
    {
        var table = TestData.LoadMovementTable();

        Assert.Equal(expectedSpeed, table.GetSpeedMultiplier(movementClass, terrainKind), 6);
        Assert.Equal(expectedSpeed > 0.0, table.CanEnter(movementClass, terrainKind));

        if (expectedSpeed > 0.0)
        {
            Assert.Equal(1.0 / expectedSpeed, table.GetEntryCost(movementClass, terrainKind), 6);
            Assert.True(table.TryGetSpeedMultiplier(movementClass, terrainKind, out var multiplier));
            Assert.Equal(expectedSpeed, multiplier, 6);
        }
        else
        {
            Assert.True(double.IsPositiveInfinity(table.GetEntryCost(movementClass, terrainKind)));
        }
    }

    [Fact]
    public void MovementTable_HasAllFiveClasses()
    {
        var table = TestData.LoadMovementTable();

        Assert.Equal(5, table.Classes.Count);
        Assert.Equal("Terrestrial", table.GetDisplayName(MovementClass.Terrestrial));
        Assert.Equal("Wading", table.GetDisplayName(MovementClass.Wading));
        Assert.Equal("Aquatic", table.GetDisplayName(MovementClass.Aquatic));
        Assert.Equal("Hover", table.GetDisplayName(MovementClass.Hover));
        Assert.Equal("Air", table.GetDisplayName(MovementClass.Air));
    }

    [Fact]
    public void TerrainGrid_ParseAscii_ParsesGlyphsAndIgnoresCommentsAndBlankLines()
    {
        var grid = TerrainGrid.ParseAscii("; test map\n\n.#b\ns.d\n\n");

        Assert.Equal(3, grid.Width);
        Assert.Equal(2, grid.Height);
        Assert.Equal(TerrainKind.Land, grid[new GridPos(0, 0)]);
        Assert.Equal(TerrainKind.Cliff, grid[new GridPos(1, 0)]);
        Assert.Equal(TerrainKind.Bridge, grid[new GridPos(2, 0)]);
        Assert.Equal(TerrainKind.ShallowWater, grid[new GridPos(0, 1)]);
        Assert.Equal(TerrainKind.Land, grid[new GridPos(1, 1)]);
        Assert.Equal(TerrainKind.DeepWater, grid[new GridPos(2, 1)]);
    }

    [Fact]
    public void TerrainGrid_ParseAscii_RejectsUnknownGlyphs()
    {
        var exception = Assert.Throws<FormatException>(() => TerrainGrid.ParseAscii("..x\n..."));
        Assert.Contains("Unknown terrain glyph", exception.Message);
    }

    [Fact]
    public void TerrainGrid_ParseAscii_RejectsNonRectangularMaps()
    {
        Assert.Throws<FormatException>(() => TerrainGrid.ParseAscii("....\n..."));
    }

    [Fact]
    public void TerrainGrid_LoadsTestWaterMap()
    {
        var grid = TestData.LoadTestWaterMap();

        Assert.Equal(16, grid.Width);
        Assert.Equal(9, grid.Height);
        Assert.Equal(TerrainKind.Land, grid[0, 0]);
        Assert.Equal(TerrainKind.ShallowWater, grid[3, 0]);
        Assert.Equal(TerrainKind.Bridge, grid[3, 2]);
        Assert.Equal(TerrainKind.DeepWater, grid[8, 0]);
        Assert.Equal(TerrainKind.Bridge, grid[8, 4]);
        Assert.Equal(TerrainKind.Land, grid[15, 8]);
    }
}
