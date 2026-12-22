namespace Vibecraft.Sim;

/// <summary>Engine-independent 3D vector used by camera shot/keyframe data only.</summary>
public readonly record struct Vec3(float X, float Y, float Z)
{
    public static Vec3 Zero => new(0f, 0f, 0f);

    public float LengthSquared => X * X + Y * Y + Z * Z;

    public float Length => MathF.Sqrt(LengthSquared);

    public override string ToString() => $"({X:0.###},{Y:0.###},{Z:0.###})";
}
