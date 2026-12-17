namespace Vibecraft.Sim.Terrain;

/// <summary>Integer grid coordinate. X grows right, Y grows down.</summary>
public readonly record struct GridPos(int X, int Y)
{
    public override string ToString() => $"({X},{Y})";
}
