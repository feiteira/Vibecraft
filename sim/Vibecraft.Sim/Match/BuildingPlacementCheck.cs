using Vibecraft.Sim;

namespace Vibecraft.Sim.Match;

/// <summary>
/// Result of validating a building placement for the client placement preview.
/// <see cref="Target"/> is the effective snapped position (e.g. Hearthtap on a free Hearthwell).
/// </summary>
public sealed record BuildingPlacementCheck(bool Valid, string? Reason, Vec2 Target);
