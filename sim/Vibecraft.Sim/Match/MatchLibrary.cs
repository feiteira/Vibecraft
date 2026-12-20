using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed record MatchLibrary(MatchCatalog Catalog, IReadOnlyList<MatchScenario> Scenarios)
{
    public MatchScenario DefaultScenario =>
        Scenarios.FirstOrDefault(scenario => scenario.Id == "hearthline_crossing") ?? Scenarios[0];

    public MatchScenario GetScenario(string id) =>
        Scenarios.FirstOrDefault(scenario => scenario.Id == id) ??
        throw new KeyNotFoundException($"Unknown match scenario '{id}'.");

    /// <summary>
    /// Returns a new library that also exposes the supplied scenarios. Ids that
    /// already exist are ignored so built-in maps keep precedence.
    /// </summary>
    public MatchLibrary WithAdditionalScenarios(IEnumerable<MatchScenario> scenarios)
    {
        ArgumentNullException.ThrowIfNull(scenarios);
        var merged = new List<MatchScenario>(Scenarios);
        var ids = Scenarios.Select(scenario => scenario.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var scenario in scenarios)
        {
            if (ids.Add(scenario.Id))
            {
                merged.Add(scenario);
            }
        }

        return new MatchLibrary(Catalog, merged.ToArray());
    }

    /// <summary>
    /// Loads every <c>*.json</c> map from a custom maps directory (v2 or legacy v1)
    /// and merges them into this library.
    /// </summary>
    public MatchLibrary LoadCustomMapsFromDirectory(string directory, MovementTable table)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(table);
        return WithAdditionalScenarios(LoadScenariosFromDirectory(directory, table));
    }

    /// <summary>Loads custom v2/v1 maps from a directory without merging them.</summary>
    public static IReadOnlyList<MatchScenario> LoadScenariosFromDirectory(string directory, MovementTable table)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentNullException.ThrowIfNull(table);
        if (!Directory.Exists(directory))
        {
            return Array.Empty<MatchScenario>();
        }

        var files = Directory.GetFiles(directory, "*.json")
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToArray();
        var scenarios = new List<MatchScenario>(files.Length);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var scenario = MatchScenario.LoadFromFile(file, directory);
            if (!ids.Add(scenario.Id))
            {
                continue;
            }

            scenario.ValidateTerrestrialConnectivity(table);
            scenarios.Add(scenario);
        }

        return scenarios;
    }

    public static MatchLibrary LoadFromDataRoot(string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        var catalog = MatchCatalog.LoadFromDataRoot(dataRoot);
        var table = MovementTable.LoadFromFile(Path.Combine(dataRoot, "terrain", "movement_classes.json"));
        var scenarioDirectory = Path.Combine(dataRoot, "match", "scenarios");
        if (!Directory.Exists(scenarioDirectory))
        {
            throw new DirectoryNotFoundException($"Scenario directory '{scenarioDirectory}' was not found.");
        }

        var files = Directory.GetFiles(scenarioDirectory, "*.json")
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToArray();
        if (files.Length == 0)
        {
            throw new FormatException("No match scenarios were found.");
        }

        var scenarios = new List<MatchScenario>(files.Length);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var scenario = MatchScenario.LoadFromFile(file, dataRoot);
            if (!ids.Add(scenario.Id))
            {
                throw new FormatException($"Duplicate scenario id '{scenario.Id}'.");
            }

            scenario.ValidateTerrestrialConnectivity(table);
            scenarios.Add(scenario);
        }

        return new MatchLibrary(catalog, scenarios.ToArray());
    }
}
