namespace Vibecraft.Sim;

/// <summary>Engine-independent 2D vector used by the simulation.</summary>
public readonly record struct Vec2(float X, float Y)
{
    public static Vec2 Zero => new(0f, 0f);

    public float LengthSquared => X * X + Y * Y;

    public float Length => MathF.Sqrt(LengthSquared);

    public Vec2 Normalized()
    {
        var length = Length;
        return length > 1e-6f ? new Vec2(X / length, Y / length) : Zero;
    }

    public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;

    public static float DistanceSquared(Vec2 a, Vec2 b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }

    public static float Distance(Vec2 a, Vec2 b) => MathF.Sqrt(DistanceSquared(a, b));

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);

    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);

    public static Vec2 operator -(Vec2 value) => new(-value.X, -value.Y);

    public static Vec2 operator *(Vec2 value, float scalar) => new(value.X * scalar, value.Y * scalar);

    public static Vec2 operator *(float scalar, Vec2 value) => value * scalar;

    public static Vec2 operator /(Vec2 value, float scalar) => new(value.X / scalar, value.Y / scalar);

    public override string ToString() => $"({X:0.###},{Y:0.###})";
}
