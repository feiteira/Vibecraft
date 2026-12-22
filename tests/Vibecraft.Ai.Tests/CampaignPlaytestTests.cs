using Vibecraft.Ai.Matches;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Tests;

public class CampaignPlaytestTests
{
    private static (MatchLibrary Library, CampaignCatalog Campaign, MovementTable Table, MovementSettings Settings) Load()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var campaign = CampaignCatalog.LoadFromDataRoot(AiTestData.DataRoot, library.Catalog, library);
        return (library, campaign, AiTestData.LoadMovementTable(), AiTestData.LoadMovementSettings());
    }

    [Fact]
    public void CampaignPlaytestRunner_SingleMissionIsDeterministicAndObjectiveAware()
    {
        var (library, campaign, table, settings) = Load();
        var mission = campaign.Missions.Single(candidate => candidate.Id == "earthans.05b");

        var first = CampaignPlaytestRunner.RunMission(library, mission, table, settings, 16_000);
        var second = CampaignPlaytestRunner.RunMission(library, mission, table, settings, 16_000);

        Assert.Equal("victory", first.Outcome);
        Assert.True(first.Victory);
        Assert.False(first.Defeat);
        Assert.NotNull(first.ResolvedOutcomeId);
        Assert.Equal(0, first.InvalidCommands);
        Assert.InRange(first.Ticks, 1, 16_000);
        Assert.Equal(first.Hash, second.Hash);
        Assert.Equal(first.Ticks, second.Ticks);
        Assert.Equal(first.ResolvedOutcomeId, second.ResolvedOutcomeId);
        Assert.Equal(first.Objectives.Count(objective => objective.Primary && objective.Completed), first.Objectives.Count(objective => objective.Primary));
        Assert.Contains(first.Objectives, objective =>
            objective.Kind == nameof(CampaignObjectiveKind.Capture) && objective.Completed);
        Assert.Contains(first.Objectives, objective =>
            objective.Kind == nameof(CampaignObjectiveKind.DestroyAllEnemyBuildings) && objective.Completed);
    }

    [Fact]
    public void CampaignPlaytestRunner_TraceIsOptionalAndReportsPeriodicState()
    {
        var (library, campaign, table, settings) = Load();
        var missions = campaign.Missions.Where(mission => mission.Id == "finale.02").ToArray();
        Assert.Single(missions);

        var traceLines = new List<string>();
        var summary = CampaignPlaytestRunner.RunAll(
            library,
            campaign,
            table,
            settings,
            maxTicks: 16_000,
            missionId: "finale.02",
            trace: traceLines.Add);

        Assert.Equal(1, summary.Missions);
        Assert.Equal(1, summary.Victories);
        Assert.True(summary.AllCompleted);
        Assert.NotEmpty(traceLines);
        Assert.All(traceLines, line =>
        {
            Assert.StartsWith("campaign-trace id=finale.02 tick=", line);
            Assert.Contains("objectives=[", line);
        });
        Assert.DoesNotContain(traceLines, line => line.Contains("workerInfo", StringComparison.Ordinal));
    }

    [Fact]
    public void CampaignPlaytestRunner_AllMissionsCompleteWithZeroInvalidCommands()
    {
        var (library, campaign, table, settings) = Load();
        var summary = CampaignPlaytestRunner.RunAll(
            library,
            campaign,
            table,
            settings,
            maxTicks: 16_000);

        Assert.Equal(44, summary.Missions);
        Assert.Equal(44, summary.Victories);
        Assert.Equal(0, summary.Defeats);
        Assert.Equal(0, summary.MatchEnded);
        Assert.Equal(0, summary.Timeouts);
        Assert.Equal(0, summary.InvalidCommands);
        Assert.True(summary.AllCompleted);
        Assert.InRange(summary.MinimumTicks, 1, 16_000);
        Assert.InRange(summary.MaximumTicks, 1, 16_000);
        Assert.Equal(16, summary.AggregateHash.Length);
        Assert.Equal(44, summary.Results.Select(result => result.MissionId).Distinct().Count());
        Assert.All(summary.Results, result =>
        {
            Assert.Equal("victory", result.Outcome);
            Assert.Equal(0, result.InvalidCommands);
            Assert.Equal(16, result.Hash.Length);
            Assert.NotNull(result.Objectives);
            Assert.NotEmpty(result.Objectives);
            Assert.Null(result.RejectedCommandTypes);
        });
        var grouped = summary.Results.GroupBy(result => result.RaceId).ToDictionary(group => group.Key, group => group.Count());
        // 10 race-arc missions plus one Finale perspective each (finale.00 Rorgh, 01 Earthans, 02 Choir, 03 Unwritten).
        Assert.Equal(11, grouped["earthans"]);
        Assert.Equal(11, grouped["choir"]);
        Assert.Equal(11, grouped["rorgh"]);
        Assert.Equal(11, grouped["unwritten"]);
    }

    [Fact]
    public void CampaignPlaytestRunner_BranchDeepeningMissionsWinWithEmptyLedger()
    {
        var (library, campaign, table, settings) = Load();
        var ids = new[]
        {
            "earthans.05a2", "earthans.05b2", "choir.05a2", "choir.05b2",
            "rorgh.05a2", "rorgh.05b2", "unwritten.05a2", "unwritten.05b2"
        };
        foreach (var id in ids)
        {
            var mission = campaign.GetMission(id);
            var result = CampaignPlaytestRunner.RunMission(library, mission, table, settings, 16_000);
            Assert.True(result.Victory, $"{id}: outcome={result.Outcome} ticks={result.Ticks} objectives={string.Join(",", result.Objectives.Select(o => $"{o.Id}:{o.Completed}:{o.Status}"))}");
            Assert.Equal("victory", result.Outcome);
            Assert.Equal(0, result.InvalidCommands);
            Assert.InRange(result.Ticks, 1, 16_000);
            Assert.NotNull(result.ResolvedOutcomeId);
            Assert.Contains(result.Objectives, objective => objective.Primary && objective.Completed);
        }
    }

    [Fact]
    public void CampaignPlaytestRunner_RejectsUnknownMissionAndInvalidArguments()
    {
        var (library, campaign, table, settings) = Load();

        Assert.Throws<ArgumentException>(() =>
            CampaignPlaytestRunner.RunAll(library, campaign, table, settings, 100, missionId: "missing.mission"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CampaignPlaytestRunner.RunAll(library, campaign, table, settings, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            CampaignPlaytestRunner.RunMission(library, campaign.Missions[0], table, settings, 0));
    }
}
