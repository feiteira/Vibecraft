using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Net.Tests;

internal static class NetTestData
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

    public static MatchLibrary LoadLibrary() => MatchLibrary.LoadFromDataRoot(DataRoot);

    public static MovementTable LoadMovementTable() =>
        MovementTable.LoadFromFile(DataPath("terrain", "movement_classes.json"));

    public static MovementSettings LoadMovementSettings() =>
        MovementSettings.LoadFromFile(DataPath("movement", "crowd_settings.json"));

    public static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 4000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(5);
        }

        throw new TimeoutException("Condition was not satisfied before the timeout.");
    }
}
