using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class TechTreeCatalogTests
{
    [Fact]
    public void Build_IncludesEveryCatalogEntryAndBidirectionalEdges()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        var codex = TechTreeCatalog.Build(catalog);

        Assert.Equal(new[] { "earthans", "choir", "rorgh", "unwritten" }, codex.RaceOrder);
        Assert.Equal(150, codex.Entries.Count);
        Assert.Equal(32, codex.Entries.Values.Count(entry => entry.Kind == TechTreeEntryKind.Building));
        Assert.Equal(46, codex.Entries.Values.Count(entry => entry.Kind == TechTreeEntryKind.Unit));
        Assert.Equal(35, codex.Entries.Values.Count(entry => entry.Kind == TechTreeEntryKind.Upgrade));
        Assert.Equal(32, codex.Entries.Values.Count(entry => entry.Kind == TechTreeEntryKind.Ability));
        Assert.Equal(5, codex.Entries.Values.Count(entry => entry.Kind == TechTreeEntryKind.Addon));

        foreach (var race in catalog.Races.Values)
        {
            Assert.Equal(race.BuildingIds.OrderBy(id => id), codex.EntriesForRace(race.Id, TechTreeEntryKind.Building).Select(entry => entry.Id).OrderBy(id => id));
            Assert.Equal(race.UnitIds.OrderBy(id => id), codex.EntriesForRace(race.Id, TechTreeEntryKind.Unit).Select(entry => entry.Id).OrderBy(id => id));
        }

        foreach (var edge in codex.Edges)
        {
            Assert.True(codex.TryGetEntry(edge.FromId, out _), $"Missing edge source {edge.FromId}");
            Assert.True(codex.TryGetEntry(edge.ToId, out _), $"Missing edge target {edge.ToId}");
            Assert.Contains(edge, codex.Outgoing(edge.FromId));
            Assert.Contains(edge, codex.Incoming(edge.ToId));
        }

        // Multiple producers for the same unit are preserved.
        var skyLanternProducers = codex.Incoming("earthans.sky_lantern")
            .Where(edge => edge.Kind == TechTreeEdgeKind.Trains)
            .Select(edge => edge.FromId)
            .ToHashSet();
        Assert.Equal(new HashSet<string> { "earthans.drill_hall", "earthans.sky_dock" }, skyLanternProducers);

        // Upgrade prerequisites, add-on gates, abilities and morphs become typed edges.
        Assert.Contains(codex.Incoming("earthans.dragon_cannon"),
            edge => edge.Kind == TechTreeEdgeKind.UpgradeUnlocks && edge.FromId == "earthans.attack_1");
        Assert.Contains(codex.Incoming("earthans.attack_2"),
            edge => edge.Kind == TechTreeEdgeKind.AddonPrerequisite && edge.FromId == "earthans.drill_yard");
        Assert.Contains(codex.Incoming("earthans.lantern_mend"),
            edge => edge.Kind == TechTreeEdgeKind.GrantsAbility && edge.FromId == "earthans.sky_lantern");
        Assert.Contains(codex.Incoming("choir.scythe_mantis"),
            edge => edge.Kind == TechTreeEdgeKind.MorphsInto && edge.FromId == "choir.wolfpack");
    }

    [Fact]
    public void BuildingDepth_AndClosures_DescribePrerequisiteChains()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        var codex = TechTreeCatalog.Build(catalog);

        Assert.Equal(0, codex.BuildingDepth("choir.brood_grove"));
        Assert.Equal(1, codex.BuildingDepth("choir.hearttree"));
        Assert.Equal(2, codex.BuildingDepth("choir.cloud_roost"));
        Assert.Equal(3, codex.BuildingDepth("choir.elder_glade"));
        Assert.Equal(1, codex.BuildingDepth("earthans.sky_dock"));
        Assert.Equal(2, codex.BuildingDepth("earthans.signal_bastion"));

        var dragonCannonPrerequisites = codex.PrerequisiteClosure("earthans.dragon_cannon");
        Assert.Contains("earthans.drill_hall", dragonCannonPrerequisites);
        Assert.Contains("earthans.attack_1", dragonCannonPrerequisites);

        var attackOneUnlocks = codex.UnlockClosure("earthans.attack_1");
        Assert.Contains("earthans.armor_1", attackOneUnlocks);
        Assert.Contains("earthans.dragon_cannon", attackOneUnlocks);
        Assert.Contains("earthans.attack_2", attackOneUnlocks);

        Assert.Empty(codex.PrerequisiteClosure("does.not.exist"));
    }

    [Fact]
    public void GuidedPaths_AreCompleteAndOrderedByPrerequisites()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        var codex = TechTreeCatalog.Build(catalog);
        var stepIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raceId in codex.RaceOrder)
        {
            var race = codex.Races[raceId];
            Assert.False(string.IsNullOrWhiteSpace(race.Lore));
            Assert.False(string.IsNullOrWhiteSpace(race.Register));
            Assert.NotEmpty(race.Guide);

            var positions = new Dictionary<string, (int Step, int Index)>(StringComparer.Ordinal);
            for (var stepIndex = 0; stepIndex < race.Guide.Count; stepIndex++)
            {
                var step = race.Guide[stepIndex];
                Assert.True(stepIds.Add(step.Id), $"Duplicate guide step id {step.Id}");
                Assert.False(string.IsNullOrWhiteSpace(step.Title));
                Assert.False(string.IsNullOrWhiteSpace(step.Instruction));
                Assert.NotEmpty(step.EntryIds);
                for (var entryIndex = 0; entryIndex < step.EntryIds.Count; entryIndex++)
                {
                    var entryId = step.EntryIds[entryIndex];
                    Assert.True(codex.TryGetEntry(entryId, out var entry), $"Unknown guide entry {entryId}");
                    Assert.Equal(raceId, entry.RaceId);
                    Assert.True(positions.TryAdd(entryId, (stepIndex, entryIndex)), $"Guide repeats entry {entryId}");
                }
            }

            var requiredKinds = new[]
            {
                TechTreeEntryKind.Building,
                TechTreeEntryKind.Unit,
                TechTreeEntryKind.Upgrade,
                TechTreeEntryKind.Addon
            };
            foreach (var entry in codex.EntriesForRace(raceId).Where(entry => requiredKinds.Contains(entry.Kind)))
            {
                Assert.True(positions.ContainsKey(entry.Id), $"Guide for {raceId} does not cover {entry.Id}");
            }

            foreach (var (entryId, position) in positions)
            {
                foreach (var incoming in codex.Incoming(entryId))
                {
                    // Every producer or prerequisite must be introduced earlier or earlier in the same step.
                    Assert.True(
                        positions.TryGetValue(incoming.FromId, out var prerequisitePosition),
                        $"Guide for {raceId} uses {entryId} before introducing prerequisite {incoming.FromId}");
                    var prerequisiteComesFirst =
                        prerequisitePosition.Step < position.Step ||
                        (prerequisitePosition.Step == position.Step && prerequisitePosition.Index < position.Index);
                    Assert.True(
                        prerequisiteComesFirst,
                        $"Guide for {raceId} introduces {incoming.FromId} after dependent {entryId} ({incoming.Kind})");
                }
            }
        }
    }

    [Fact]
    public void Lore_CoversRacesUnitsBuildingsAndAddons()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        var codex = TechTreeCatalog.Build(catalog);

        foreach (var race in codex.Races.Values)
        {
            Assert.False(string.IsNullOrWhiteSpace(race.Epithet));
            Assert.False(string.IsNullOrWhiteSpace(race.Motto));
            Assert.False(string.IsNullOrWhiteSpace(race.Playstyle));
            Assert.False(string.IsNullOrWhiteSpace(race.Shadow));
            Assert.True(race.Lore.Length > 80);
        }

        foreach (var entry in codex.Entries.Values)
        {
            if (entry.Kind is TechTreeEntryKind.Unit or TechTreeEntryKind.Building or TechTreeEntryKind.Addon)
            {
                Assert.False(string.IsNullOrWhiteSpace(entry.Lore), $"Missing lore for {entry.Id}");
                Assert.True(entry.Lore.Length >= 40, $"Lore for {entry.Id} is too short");
            }
        }
    }
}
