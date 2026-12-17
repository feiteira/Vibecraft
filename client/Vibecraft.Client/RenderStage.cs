using Godot;

namespace Vibecraft.Client;

/// <summary>
/// Shared setup for the 3D SubViewport render stages (battlefield and Codex preview).
/// Under the project's canvas_items stretch mode, 2D UI rasterizes at the physical
/// window/HiDPI resolution while a stretching SubViewportContainer keeps its
/// SubViewport at the logical control size. These helpers render the 3D target at
/// display pixel resolution instead, keep a logical 2D/camera coordinate override so
/// projection and hit-testing remain unchanged, and enable 4x MSAA.
/// </summary>
internal static class RenderStage
{
    public const Viewport.Msaa Msaa3D = Viewport.Msaa.Msaa4X;

    /// <summary>
    /// Physical pixels per logical UI unit, derived from the root viewport's
    /// stretch transform (render-target size / content-scale size). Never
    /// undersamples below the logical canvas size, so small windows continue
    /// rendering at least 1:1.
    /// </summary>
    public static Vector2 RenderPixelScale(Node node)
    {
        if (!node.IsInsideTree())
        {
            return Vector2.One;
        }

        var viewport = node.GetViewport();
        if (viewport is null)
        {
            return Vector2.One;
        }

        // Root windows and stretch-enabled SubViewports expose their physical-to-
        // logical ratio through the stretch transform.
        return ClampScale(viewport.GetStretchTransform().Scale);
    }

    private static Vector2 ClampScale(Vector2 scale)
    {
        if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y))
        {
            return Vector2.One;
        }

        return new Vector2(Mathf.Max(1f, scale.X), Mathf.Max(1f, scale.Y));
    }

    public static Vector2I PixelSize(Vector2 logicalSize, Vector2 renderScale)
    {
        return new Vector2I(
            Mathf.Max(2, Mathf.RoundToInt(logicalSize.X * renderScale.X)),
            Mathf.Max(2, Mathf.RoundToInt(logicalSize.Y * renderScale.Y)));
    }

    public static Vector2I ExpectedPixelSize(Node context, Vector2 logicalSize)
    {
        return PixelSize(logicalSize, RenderPixelScale(context));
    }

    /// <summary>
    /// Sizes the SubViewport render target to physical pixels while preserving the
    /// logical 2D/camera coordinates, then scales the non-stretch container so the
    /// crisp render target fills exactly the original logical rectangle.
    /// </summary>
    public static void ApplyResolution(
        SubViewport viewport,
        SubViewportContainer container,
        Vector2 logicalSize,
        Vector2 renderScale)
    {
        if (logicalSize.X < 1f || logicalSize.Y < 1f)
        {
            logicalSize = new Vector2(2f, 2f);
        }

        var pixelSize = PixelSize(logicalSize, renderScale);
        var logicalOverride = new Vector2I(
            Mathf.Max(2, Mathf.RoundToInt(logicalSize.X)),
            Mathf.Max(2, Mathf.RoundToInt(logicalSize.Y)));
        viewport.Size = pixelSize;
        viewport.Size2DOverride = logicalOverride;
        viewport.Size2DOverrideStretch = true;
        container.Size = new Vector2(pixelSize.X, pixelSize.Y);
        container.Scale = new Vector2(
            logicalSize.X / pixelSize.X,
            logicalSize.Y / pixelSize.Y);
    }
}
