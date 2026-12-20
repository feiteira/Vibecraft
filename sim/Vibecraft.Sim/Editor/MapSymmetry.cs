using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Editor;

/// <summary>Symmetry modes offered by the map editor and mirror tools.</summary>
public enum MapSymmetryMode
{
    None,
    Rotational180,
    Rotational90,
    MirrorX,
    MirrorY
}

/// <summary>
/// Deterministic mirror/rotation helpers shared by the in-game editor, the
/// headless MCP server and validation. Cell coordinates use integer grid
/// coordinates; point coordinates use continuous map space ([0,width] x [0,height]).
/// </summary>
public static class MapSymmetry
{
    public const string NonSquareRotational90Warning =
        "Rotational 90 symmetry is intended for square maps; out-of-bounds mirrors are skipped.";

    public static IReadOnlyList<GridPos> ExpandCell(GridPos cell, int width, int height, MapSymmetryMode mode)
    {
        if (width <= 0 || height <= 0)
        {
            return Array.Empty<GridPos>();
        }

        var candidates = new List<GridPos>(4) { cell };
        switch (mode)
        {
            case MapSymmetryMode.Rotational180:
                candidates.Add(new GridPos(width - 1 - cell.X, height - 1 - cell.Y));
                break;
            case MapSymmetryMode.Rotational90:
                // Clockwise 90-degree rotation. For non-square maps the transformed
                // coordinates are filtered by bounds below.
                candidates.Add(new GridPos(height - 1 - cell.Y, cell.X));
                candidates.Add(new GridPos(width - 1 - cell.X, height - 1 - cell.Y));
                candidates.Add(new GridPos(cell.Y, width - 1 - cell.X));
                break;
            case MapSymmetryMode.MirrorX:
                candidates.Add(new GridPos(width - 1 - cell.X, cell.Y));
                break;
            case MapSymmetryMode.MirrorY:
                candidates.Add(new GridPos(cell.X, height - 1 - cell.Y));
                break;
        }

        var result = new List<GridPos>(candidates.Count);
        foreach (var candidate in candidates)
        {
            if (candidate.X < 0 || candidate.Y < 0 || candidate.X >= width || candidate.Y >= height)
            {
                continue;
            }

            if (!result.Contains(candidate))
            {
                result.Add(candidate);
            }
        }

        return result;
    }

    public static IReadOnlyList<Vec2> ExpandPoint(Vec2 point, int width, int height, MapSymmetryMode mode)
    {
        if (width <= 0 || height <= 0)
        {
            return Array.Empty<Vec2>();
        }

        var candidates = new List<Vec2>(4) { point };
        switch (mode)
        {
            case MapSymmetryMode.Rotational180:
                candidates.Add(new Vec2(width - point.X, height - point.Y));
                break;
            case MapSymmetryMode.Rotational90:
                candidates.Add(new Vec2(height - point.Y, point.X));
                candidates.Add(new Vec2(width - point.X, height - point.Y));
                candidates.Add(new Vec2(point.Y, width - point.X));
                break;
            case MapSymmetryMode.MirrorX:
                candidates.Add(new Vec2(width - point.X, point.Y));
                break;
            case MapSymmetryMode.MirrorY:
                candidates.Add(new Vec2(point.X, height - point.Y));
                break;
        }

        var result = new List<Vec2>(candidates.Count);
        foreach (var candidate in candidates)
        {
            if (!float.IsFinite(candidate.X) || !float.IsFinite(candidate.Y) ||
                candidate.X < -1e-4f || candidate.Y < -1e-4f ||
                candidate.X > width + 1e-4f || candidate.Y > height + 1e-4f)
            {
                continue;
            }

            var normalized = new Vec2(
                Math.Clamp(candidate.X, 0f, width),
                Math.Clamp(candidate.Y, 0f, height));
            if (!result.Any(existing => PointsEqual(existing, normalized)))
            {
                result.Add(normalized);
            }
        }

        return result;
    }

    public static bool IsSquare(int width, int height) => width > 0 && width == height;

    /// <summary>Returns a human-readable warning when the mode is inappropriate for the map shape.</summary>
    public static string? GetWarning(int width, int height, MapSymmetryMode mode) =>
        mode == MapSymmetryMode.Rotational90 && !IsSquare(width, height)
            ? NonSquareRotational90Warning
            : null;

    /// <summary>Parses metadata symmetry tokens such as "rotational_180" or "mirror_x".</summary>
    public static MapSymmetryMode ParseMode(string? token) => token?.Trim().ToLowerInvariant() switch
    {
        "rotational_180" or "rotational180" or "180" => MapSymmetryMode.Rotational180,
        "rotational_90" or "rotational90" or "90" => MapSymmetryMode.Rotational90,
        "mirror_x" or "mirrorx" or "mirror-x" => MapSymmetryMode.MirrorX,
        "mirror_y" or "mirrory" or "mirror-y" => MapSymmetryMode.MirrorY,
        _ => MapSymmetryMode.None
    };

    /// <summary>Serializes a symmetry mode to its unified v2 metadata token.</summary>
    public static string ToToken(MapSymmetryMode mode) => mode switch
    {
        MapSymmetryMode.Rotational180 => "rotational_180",
        MapSymmetryMode.Rotational90 => "rotational_90",
        MapSymmetryMode.MirrorX => "mirror_x",
        MapSymmetryMode.MirrorY => "mirror_y",
        _ => "none"
    };

    private static bool PointsEqual(Vec2 a, Vec2 b) =>
        MathF.Abs(a.X - b.X) <= 1e-4f && MathF.Abs(a.Y - b.Y) <= 1e-4f;
}
