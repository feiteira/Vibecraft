using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Movement;

/// <summary>Physical channels for unit-to-unit collision. Ground and Air never body-block each other.</summary>
[Flags]
public enum CollisionLayer
{
    None = 0,
    Ground = 1 << 0,
    Air = 1 << 1
}

public static class CollisionLayers
{
    /// <summary>Air movement is on the Air channel; every other movement class is on the Ground channel.</summary>
    public static CollisionLayer ForMovementClass(MovementClass movementClass) =>
        movementClass == MovementClass.Air ? CollisionLayer.Air : CollisionLayer.Ground;

    public static bool Collides(CollisionLayer a, CollisionLayer b) => (a & b) != 0;
}
