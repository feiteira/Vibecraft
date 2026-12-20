using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Editor;

/// <summary>High-level map category shown in the Open Map dialog and MCP list_maps.</summary>
public enum MapCategory
{
    Skirmish,
    Campaign,
    Coop,
    Custom
}

/// <summary>Metadata for a discoverable map on disk without opening an editor session.</summary>
public sealed record MapCatalogEntry(
    string Id,
    string Name,
    MapCategory Category,
    string FilePath,
    int Width,
    int Height,
    string? Biome,
    int MaxPlayers,
    int TriggerCount,
    bool IsReadOnly)
{
    public string CategoryToken => Category switch
    {
        MapCategory.Skirmish => "skirmish",
        MapCategory.Campaign => "campaign",
        MapCategory.Coop => "coop",
        _ => "custom"
    };
}

/// <summary>
/// Discovers built-in skirmish, solo campaign, co-op campaign and custom user
/// maps in deterministic order. Shared by the in-game editor and the MCP server.
/// </summary>
public static class MapCatalogDiscovery
{
    public static IReadOnlyList<MapCatalogEntry> Discover(string dataRoot, string? customMapsDir = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);

        var entries = new List<MapCatalogEntry>();
        var seenPaths = new HashSet<string>(StringComparer.Ordinal);

        DiscoverDirectory(
            entries,
            seenPaths,
            Path.Combine(dataRoot, "match", "scenarios"),
            MapCategory.Skirmish,
            isReadOnly: true,
            dataRoot,
            classifyCampaign: true);

        DiscoverDirectory(
            entries,
            seenPaths,
            Path.Combine(dataRoot, "campaign", "coop_scenarios"),
            MapCategory.Coop,
            isReadOnly: true,
            dataRoot,
            classifyCampaign: false);

        if (!string.IsNullOrWhiteSpace(customMapsDir))
        {
            DiscoverDirectory(
                entries,
                seenPaths,
                customMapsDir,
                MapCategory.Custom,
                isReadOnly: false,
                dataRoot,
                classifyCampaign: false);
        }

        return entries;
    }

    private static void DiscoverDirectory(
        List<MapCatalogEntry> entries,
        HashSet<string> seenPaths,
        string directory,
        MapCategory category,
        bool isReadOnly,
        string dataRoot,
        bool classifyCampaign)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        var files = Directory.GetFiles(directory, "*.json")
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToArray();
        foreach (var file in files)
        {
            var fullPath = Path.GetFullPath(file);
            if (!seenPaths.Add(fullPath))
            {
                continue;
            }

            MatchScenario scenario;
            try
            {
                scenario = MatchScenario.LoadFromFile(fullPath, dataRoot);
            }
            catch
            {
                // Malformed custom or work-in-progress files should not hide the rest
                // of the catalog; validation surfaces file errors separately.
                continue;
            }

            var actualCategory = classifyCampaign &&
                                 Path.GetFileNameWithoutExtension(fullPath)
                                     .StartsWith("campaign_", StringComparison.OrdinalIgnoreCase)
                ? MapCategory.Campaign
                : category;
            var maxPlayers = scenario.Starts.Count > 0
                ? scenario.Starts.Count
                : scenario.PlayerSlots.Select(slot => slot.Slot + 1).DefaultIfEmpty(0).Max();
            entries.Add(new MapCatalogEntry(
                scenario.Id,
                scenario.Name,
                actualCategory,
                fullPath,
                scenario.Grid.Width,
                scenario.Grid.Height,
                scenario.Biome,
                maxPlayers,
                scenario.Triggers.Count,
                isReadOnly));
        }
    }

    public static IReadOnlyList<MapCatalogEntry> FilterByCategory(
        IEnumerable<MapCatalogEntry> entries,
        string? category)
    {
        if (string.IsNullOrWhiteSpace(category) ||
            string.Equals(category, "all", StringComparison.OrdinalIgnoreCase))
        {
            return entries.ToArray();
        }

        var parsed = ParseCategory(category);
        return entries.Where(entry => entry.Category == parsed).ToArray();
    }

    public static MapCategory ParseCategory(string? token) => token?.Trim().ToLowerInvariant() switch
    {
        "skirmish" => MapCategory.Skirmish,
        "campaign" => MapCategory.Campaign,
        "coop" or "co-op" => MapCategory.Coop,
        "custom" => MapCategory.Custom,
        _ => throw new FormatException($"Unknown map category '{token}'.")
    };
}
