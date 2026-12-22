using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class CampaignLedgerTests
{
    private static readonly string[] BranchDeepeningMissionIds =
    {
        "earthans.05a2", "earthans.05b2", "choir.05a2", "choir.05b2",
        "rorgh.05a2", "rorgh.05b2", "unwritten.05a2", "unwritten.05b2"
    };

    private static (MatchLibrary Library, CampaignCatalog Catalog) Load()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var catalog = CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        return (library, catalog);
    }

    private static (MatchSimulation Match, CampaignMissionState State) CreateMissionMatch(
        MatchLibrary library,
        CampaignCatalog catalog,
        string missionId,
        IReadOnlyDictionary<string, int>? ledgerFlags)
    {
        var mission = catalog.GetMission(missionId);
        var scenario = library.GetScenario(mission.ScenarioId);
        var setups = mission.CreatePlayerSetups(scenario);
        var match = new MatchSimulation(
            library.Catalog,
            scenario,
            setups,
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings(),
            initialLedgerFlags: ledgerFlags);
        var state = new CampaignMissionState(mission, match);
        return (match, state);
    }

    [Fact]
    public void LedgerFlags_TriggerReinforcementAndStartingResourcePayoffDeterministically()
    {
        var (library, catalog) = Load();
        var flags = new Dictionary<string, int> { ["earthans.open_gate_kept"] = 2 };

        var (match, _) = CreateMissionMatch(library, catalog, "earthans.05a2", flags);
        var (twin, _) = CreateMissionMatch(library, catalog, "earthans.05a2", flags);
        var lumenBefore = match.Players[0].Lumen;

        match.Step();
        twin.Step();
        match.Step();
        twin.Step();
        var trigger = Assert.Single(match.TriggerRuntime!.ExecutionLog,
            entry => entry.TriggerId == "ledger_earthans_05a2_open_gate");
        Assert.Contains("SpawnUnits", trigger.TasksExecuted);
        Assert.Contains("GrantResources", trigger.TasksExecuted);
        Assert.Contains(match.Units, unit => unit.IsAlive && unit.OwnerId == 0 && unit.TypeId == "earthans.sky_kite");
        Assert.True(match.Players[0].Lumen >= lumenBefore + 80,
            $"Ledger starting Lumen payoff missing: before={lumenBefore} after={match.Players[0].Lumen}");

        for (var tick = 0; tick < 18; tick++)
        {
            match.Step();
            twin.Step();
        }

        Assert.Equal(match.DeterminismHash(), twin.DeterminismHash());
        Assert.Equal(
            match.TriggerRuntime.ExecutionLog.Select(entry => entry.TriggerId).ToArray(),
            twin.TriggerRuntime!.ExecutionLog.Select(entry => entry.TriggerId).ToArray());
        Assert.Equal(
            match.Units.Count(unit => unit.TypeId == "earthans.sky_kite" && unit.OwnerId == 0),
            twin.Units.Count(unit => unit.TypeId == "earthans.sky_kite" && unit.OwnerId == 0));
    }

    [Fact]
    public void LedgerFlags_TriggerConditionalDialogueBeat()
    {
        var (library, catalog) = Load();
        var flags = new Dictionary<string, int> { ["earthans.open_gate_kept"] = 2 };
        var (match, _) = CreateMissionMatch(library, catalog, "earthans.05a2", flags);

        match.Step();
        match.Step();
        match.StoryDirector.StartSequence("escalation");
        const string expected = "The open gate held clean before this. That is why both envoys believed a table would wait for them.";
        Vibecraft.Sim.Tests.Match.MatchTestSupport.RunUntil(
            match,
            () => match.StoryDirector.DialogueHistory.Any(line => line.Text == expected),
            1800);
        Assert.Contains(match.StoryDirector.DialogueHistory, line => line.Text == expected);

        var (empty, _) = CreateMissionMatch(library, catalog, "earthans.05a2", null);
        empty.Step();
        empty.Step();
        empty.StoryDirector.StartSequence("escalation");
        for (var tick = 0; tick < 1200; tick++)
        {
            empty.Step();
        }

        Assert.DoesNotContain(empty.StoryDirector.DialogueHistory, line => line.Text == expected);
        Assert.DoesNotContain(empty.TriggerRuntime!.ExecutionLog, entry => entry.TriggerId.StartsWith("ledger_", StringComparison.Ordinal));
    }

    [Fact]
    public void EmptyLedger_LeavesAllBranchDeepeningPayoffsDormant()
    {
        var (library, catalog) = Load();
        foreach (var missionId in BranchDeepeningMissionIds)
        {
            var (match, _) = CreateMissionMatch(library, catalog, missionId, null);
            match.Step();
            match.Step();
            Assert.DoesNotContain(
                match.TriggerRuntime!.ExecutionLog,
                entry => entry.TriggerId.StartsWith("ledger_", StringComparison.Ordinal));
            Assert.Empty(match.InitialLedgerFlags);
        }
    }
}
