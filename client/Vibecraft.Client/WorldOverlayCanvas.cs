using Godot;

namespace Vibecraft.Client;

/// <summary>
/// Draws battlefield overlays (unit health bars, selection rings, placement ghosts,
/// attack pings, ...) so its clipped parent keeps them inside the playfield and below
/// the battle HUD instead of bleeding over the top bar and bottom command console.
/// </summary>
public partial class WorldOverlayCanvas : Control
{
    public Action? DrawOverlays { get; set; }

    public override void _Draw()
    {
        DrawOverlays?.Invoke();
    }
}
