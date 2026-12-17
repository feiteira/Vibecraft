using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

internal static class TestData
{
    public static string DataRoot => Path.Combine(AppContext.BaseDirectory, "data");

    public static string DataPath(params string[] segments)
    {
        var parts = new string[segments.Length + 2];
        parts[0] = AppContext.BaseDirectory;
        parts[1] = "data";
        Array.Copy(segments, 0, parts, 2, segments.Length);
        return Path.Combine(parts);
    }

    public static MatchContent LoadMatchContent() => MatchContent.LoadFromDataRoot(DataRoot);

    public static MovementTable LoadMovementTable() =>
        MovementTable.LoadFromFile(DataPath("terrain", "movement_classes.json"));

    public static HotkeyActionCatalog LoadActionCatalog() =>
        HotkeyActionCatalog.LoadFromFile(DataPath("input", "hotkey_actions.json"));

    public static HotkeyProfile LoadClassicProfile() =>
        HotkeyProfile.LoadFromFile(DataPath("input", "hotkey_profiles", "classic.json"));

    public static TerrainGrid LoadTestWaterMap() =>
        TerrainGrid.LoadAsciiFile(DataPath("maps", "test_water_crossing.txt"));

    public static MovementSettings LoadMovementSettings() =>
        MovementSettings.LoadFromFile(DataPath("movement", "crowd_settings.json"));
}
