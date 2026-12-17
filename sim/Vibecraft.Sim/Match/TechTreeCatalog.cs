namespace Vibecraft.Sim.Match;

public enum TechTreeEntryKind
{
    Building,
    Unit,
    Upgrade,
    Addon,
    Ability
}

public enum TechTreeEdgeKind
{
    BuildingPrerequisite,
    Trains,
    Researches,
    AttachesAddon,
    UpgradePrerequisite,
    UpgradeUnlocks,
    AddonPrerequisite,
    GrantsAbility,
    MorphsInto
}

public sealed record TechTreeEdge(string FromId, string ToId, TechTreeEdgeKind Kind, string Label);

public sealed record TechTreeEntry(
    string Id,
    TechTreeEntryKind Kind,
    string RaceId,
    string Name,
    string Role,
    string Lore);

public sealed record TechTreeGuideStep(
    string Id,
    string Stage,
    string Title,
    string Instruction,
    string Why,
    IReadOnlyList<string> EntryIds,
    bool Optional = false);

public sealed record CodexRaceInfo(
    string Id,
    string Name,
    string Register,
    string Epithet,
    string Lore,
    string Motto,
    string Playstyle,
    string Shadow,
    IReadOnlyList<TechTreeGuideStep> Guide);

/// <summary>
/// Presentation-independent codex and tech-tree model derived from a <see cref="MatchCatalog"/>.
/// All mechanical links (prerequisites, producers, add-on gates, abilities and morphs) come from
/// the live catalog; curated text supplies only lore and guided-path explanations.
/// </summary>
public sealed class TechTreeCatalog
{
    private readonly Dictionary<string, TechTreeEntry> _entries;
    private readonly Dictionary<string, List<TechTreeEdge>> _incoming;
    private readonly Dictionary<string, List<TechTreeEdge>> _outgoing;
    private readonly Dictionary<string, CodexRaceInfo> _races;
    private readonly List<string> _raceOrder;
    private readonly List<TechTreeEdge> _edges;

    private TechTreeCatalog(
        Dictionary<string, TechTreeEntry> entries,
        Dictionary<string, List<TechTreeEdge>> incoming,
        Dictionary<string, List<TechTreeEdge>> outgoing,
        Dictionary<string, CodexRaceInfo> races,
        List<string> raceOrder,
        List<TechTreeEdge> edges)
    {
        _entries = entries;
        _incoming = incoming;
        _outgoing = outgoing;
        _races = races;
        _raceOrder = raceOrder;
        _edges = edges;
    }

    public IReadOnlyList<string> RaceOrder => _raceOrder;

    public IReadOnlyDictionary<string, CodexRaceInfo> Races => _races;

    public IReadOnlyDictionary<string, TechTreeEntry> Entries => _entries;

    public IReadOnlyList<TechTreeEdge> Edges => _edges;

    public IReadOnlyList<TechTreeEdge> Incoming(string id) =>
        _incoming.TryGetValue(id, out var edges) ? edges : Array.Empty<TechTreeEdge>();

    public IReadOnlyList<TechTreeEdge> Outgoing(string id) =>
        _outgoing.TryGetValue(id, out var edges) ? edges : Array.Empty<TechTreeEdge>();

    public bool TryGetEntry(string id, out TechTreeEntry entry) => _entries.TryGetValue(id, out entry!);

    public IReadOnlyList<TechTreeEntry> EntriesForRace(string raceId, TechTreeEntryKind? kind = null) =>
        _entries.Values
            .Where(entry => entry.RaceId == raceId && (kind is null || entry.Kind == kind.Value))
            .ToArray();

    public IReadOnlyList<string> BuildingsForRace(string raceId) =>
        EntriesForRace(raceId, TechTreeEntryKind.Building)
            .Where(entry => entry.Kind == TechTreeEntryKind.Building)
            .Select(entry => entry.Id)
            .ToArray();

    public int BuildingDepth(string buildingId)
    {
        var depth = 0;
        var visited = new HashSet<string>(StringComparer.Ordinal) { buildingId };
        var current = buildingId;
        while (_entries.TryGetValue(current, out var entry) &&
               entry.Kind == TechTreeEntryKind.Building &&
               _incoming.TryGetValue(current, out var incoming))
        {
            var prerequisite = incoming.FirstOrDefault(edge => edge.Kind == TechTreeEdgeKind.BuildingPrerequisite);
            if (prerequisite is null || !visited.Add(prerequisite.FromId))
            {
                break;
            }

            depth++;
            current = prerequisite.FromId;
        }

        return depth;
    }

    /// <summary>All entries that must exist upstream of <paramref name="id"/> (its producers and prerequisites).</summary>
    public IReadOnlySet<string> PrerequisiteClosure(string id) => Closure(id, incoming: true);

    /// <summary>All entries downstream of <paramref name="id"/> (unlocks, trained units, grants and upgrades).</summary>
    public IReadOnlySet<string> UnlockClosure(string id) => Closure(id, incoming: false);

    private IReadOnlySet<string> Closure(string id, bool incoming)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (!_entries.ContainsKey(id))
        {
            return result;
        }

        var queue = new Queue<string>();
        queue.Enqueue(id);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var edges = incoming ? Incoming(current) : Outgoing(current);
            foreach (var edge in edges)
            {
                var next = incoming ? edge.FromId : edge.ToId;
                if (result.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return result;
    }

    public static TechTreeCatalog Build(MatchCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        var entries = new Dictionary<string, TechTreeEntry>(StringComparer.Ordinal);
        var incoming = new Dictionary<string, List<TechTreeEdge>>(StringComparer.Ordinal);
        var outgoing = new Dictionary<string, List<TechTreeEdge>>(StringComparer.Ordinal);
        var edges = new List<TechTreeEdge>();
        var races = new Dictionary<string, CodexRaceInfo>(StringComparer.Ordinal);
        var raceOrder = new List<string>();

        foreach (var race in catalog.Races.Values)
        {
            if (!CodexLore.Races.TryGetValue(race.Id, out var lore))
            {
                lore = new CodexRaceInfo(
                    race.Id,
                    race.Name,
                    "Unwritten Register",
                    race.Name,
                    $"{race.Name} answer the Curator's Summons.",
                    "One may pass. The rest will be remembered.",
                    "A distinct Hearthline civilization.",
                    "Every people carries a shadow into the Garden.",
                    Array.Empty<TechTreeGuideStep>());
            }

            races[race.Id] = lore;
            raceOrder.Add(race.Id);

            foreach (var buildingId in race.BuildingIds)
            {
                var building = catalog.GetBuilding(buildingId);
                AddEntry(entries, new TechTreeEntry(
                    building.Id,
                    TechTreeEntryKind.Building,
                    building.RaceId,
                    building.Name,
                    FormatBuildingRole(building.Role),
                    CodexLore.Entry(building.Id)));
            }

            foreach (var unitId in race.UnitIds)
            {
                var unit = catalog.GetUnit(unitId);
                AddEntry(entries, new TechTreeEntry(
                    unit.Id,
                    TechTreeEntryKind.Unit,
                    unit.RaceId,
                    unit.Name,
                    unit.Role,
                    CodexLore.Entry(unit.Id)));
            }

            foreach (var upgrade in catalog.Upgrades.Values.Where(upgrade => upgrade.RaceId == race.Id))
            {
                AddEntry(entries, new TechTreeEntry(
                    upgrade.Id,
                    TechTreeEntryKind.Upgrade,
                    upgrade.RaceId,
                    upgrade.Name,
                    "Upgrade",
                    CodexLore.Entry(upgrade.Id)));
            }

            foreach (var ability in catalog.Abilities.Values.Where(ability => ability.RaceId == race.Id))
            {
                AddEntry(entries, new TechTreeEntry(
                    ability.Id,
                    TechTreeEntryKind.Ability,
                    ability.RaceId,
                    ability.Name,
                    "Ability",
                    CodexLore.Entry(ability.Id)));
            }

            foreach (var addon in catalog.Addons.Values.Where(addon => addon.RaceId == race.Id))
            {
                AddEntry(entries, new TechTreeEntry(
                    addon.Id,
                    TechTreeEntryKind.Addon,
                    addon.RaceId,
                    addon.Name,
                    addon.ProductionSpeedBonusPercent > 0
                        ? $"Production add-on · +{addon.ProductionSpeedBonusPercent}% train speed"
                        : "Tech add-on",
                    CodexLore.Entry(addon.Id)));
            }
        }

        foreach (var building in catalog.Buildings.Values)
        {
            if (building.RequiresBuildingId is string prerequisite &&
                entries.ContainsKey(building.Id) &&
                entries.ContainsKey(prerequisite))
            {
                var label = $"Requires {catalog.GetBuilding(prerequisite).Name}";
                AddEdge(edges, incoming, outgoing, prerequisite, building.Id, TechTreeEdgeKind.BuildingPrerequisite, label);
            }

            foreach (var unitId in building.Trains)
            {
                if (entries.ContainsKey(building.Id) && entries.ContainsKey(unitId))
                {
                    AddEdge(edges, incoming, outgoing, building.Id, unitId, TechTreeEdgeKind.Trains, "Trains");
                }
            }

            foreach (var upgradeId in building.Researches)
            {
                if (entries.ContainsKey(building.Id) && entries.ContainsKey(upgradeId))
                {
                    AddEdge(edges, incoming, outgoing, building.Id, upgradeId, TechTreeEdgeKind.Researches, "Researches");
                }
            }

            foreach (var addonId in building.Addons)
            {
                if (entries.ContainsKey(building.Id) && entries.ContainsKey(addonId))
                {
                    AddEdge(edges, incoming, outgoing, building.Id, addonId, TechTreeEdgeKind.AttachesAddon, "Add-on");
                }
            }
        }

        foreach (var upgrade in catalog.Upgrades.Values)
        {
            if (!entries.ContainsKey(upgrade.Id))
            {
                continue;
            }

            if (upgrade.RequiresUpgradeId is string prerequisite &&
                entries.ContainsKey(prerequisite))
            {
                AddEdge(edges, incoming, outgoing, prerequisite, upgrade.Id, TechTreeEdgeKind.UpgradePrerequisite, "Requires upgrade");
            }

            if (upgrade.RequiredAddonId is string addon &&
                entries.ContainsKey(addon))
            {
                AddEdge(edges, incoming, outgoing, addon, upgrade.Id, TechTreeEdgeKind.AddonPrerequisite, "Requires add-on");
            }
        }

        foreach (var unit in catalog.Units.Values)
        {
            if (unit.RequiresUpgradeId is string upgradeId &&
                entries.ContainsKey(unit.Id) &&
                entries.ContainsKey(upgradeId))
            {
                AddEdge(edges, incoming, outgoing, upgradeId, unit.Id, TechTreeEdgeKind.UpgradeUnlocks, "Unlocks unit");
            }
        }

        foreach (var ability in catalog.Abilities.Values)
        {
            if (entries.ContainsKey(ability.UnitId) && entries.ContainsKey(ability.Id))
            {
                AddEdge(edges, incoming, outgoing, ability.UnitId, ability.Id, TechTreeEdgeKind.GrantsAbility, "Grants ability");
            }
        }

        foreach (var morph in catalog.Morphs.Values)
        {
            if (entries.ContainsKey(morph.FromUnitId) && entries.ContainsKey(morph.ToUnitId))
            {
                AddEdge(edges, incoming, outgoing, morph.FromUnitId, morph.ToUnitId, TechTreeEdgeKind.MorphsInto, morph.Name);
            }
        }

        return new TechTreeCatalog(entries, incoming, outgoing, races, raceOrder, edges);
    }

    private static void AddEntry(Dictionary<string, TechTreeEntry> entries, TechTreeEntry entry)
    {
        if (!entries.TryAdd(entry.Id, entry))
        {
            throw new FormatException($"Duplicate codex entry id '{entry.Id}'.");
        }
    }

    private static void AddEdge(
        List<TechTreeEdge> edges,
        Dictionary<string, List<TechTreeEdge>> incoming,
        Dictionary<string, List<TechTreeEdge>> outgoing,
        string fromId,
        string toId,
        TechTreeEdgeKind kind,
        string label)
    {
        var edge = new TechTreeEdge(fromId, toId, kind, label);
        edges.Add(edge);
        if (!outgoing.TryGetValue(fromId, out var outList))
        {
            outList = new List<TechTreeEdge>();
            outgoing[fromId] = outList;
        }

        outList.Add(edge);
        if (!incoming.TryGetValue(toId, out var inList))
        {
            inList = new List<TechTreeEdge>();
            incoming[toId] = inList;
        }

        inList.Add(edge);
    }

    public static string FormatBuildingRole(BuildingRole role) => role switch
    {
        BuildingRole.Headquarters => "Headquarters",
        BuildingRole.Production => "Production",
        BuildingRole.Supply => "Supply",
        BuildingRole.Hearthtap => "Lumen extractor",
        BuildingRole.Tech => "Tech",
        _ => role.ToString()
    };
}
