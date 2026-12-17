using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

internal static class AiTestData
{
    private static string DataPath(params string[] segments)
    {
        var parts = new string[segments.Length + 2];
        parts[0] = AppContext.BaseDirectory;
        parts[1] = "data";
        Array.Copy(segments, 0, parts, 2, segments.Length);
        return Path.Combine(parts);
    }

    public static string DataRoot => DataPath();

    public static MatchContent LoadMatchContent() => MatchContent.LoadFromDataRoot(DataRoot);

    public static MovementTable LoadMovementTable() =>
        MovementTable.LoadFromFile(DataPath("terrain", "movement_classes.json"));

    public static MovementSettings LoadMovementSettings() =>
        MovementSettings.LoadFromFile(DataPath("movement", "crowd_settings.json"));
}
