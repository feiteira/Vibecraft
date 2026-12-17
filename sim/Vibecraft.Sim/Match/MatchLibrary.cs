using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed record MatchLibrary(MatchCatalog Catalog, IReadOnlyList<MatchScenario> Scenarios)
{
    public MatchScenario DefaultScenario =>
        Scenarios.FirstOrDefault(scenario => scenario.Id == "hearthline_crossing") ?? Scenarios[0];

    public MatchScenario GetScenario(string id) =>
        Scenarios.FirstOrDefault(scenario => scenario.Id == id) ??
        throw new KeyNotFoundException($"Unknown match scenario '{id}'.");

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
