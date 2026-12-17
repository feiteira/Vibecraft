namespace Vibecraft.Sim.Match;

public sealed record MatchContent(MatchCatalog Catalog, MatchScenario Scenario)
{
    public static MatchContent LoadFromDataRoot(string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        var library = MatchLibrary.LoadFromDataRoot(dataRoot);
        return new MatchContent(library.Catalog, library.DefaultScenario);
    }
}
