namespace Vibecraft.Sim.Terrain;

/// <summary>Terrain layers understood by the movement rules.</summary>
public enum TerrainKind
{
    Land,
    Bridge,
    ShallowWater,
    DeepWater,
    Cliff
}

/// <summary>How a unit moves through the world.</summary>
public enum MovementClass
{
    Terrestrial,
    Wading,
    Aquatic,
    Hover,
    Air
}
