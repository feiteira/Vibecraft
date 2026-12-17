namespace Vibecraft.Sim.Terrain;

/// <summary>Conversions between continuous world positions and integer terrain cells.</summary>
public static class GridGeometry
{
    /// <summary>Returns the cell containing a world position. Cell (0,0) spans [0,1) x [0,1).</summary>
    public static GridPos CellOf(Vec2 position) =>
        new((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y));

    public static Vec2 CellCenter(GridPos cell) => new(cell.X + 0.5f, cell.Y + 0.5f);
}
