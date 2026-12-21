using Vibecraft.Ai.Matches;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Ai.Tests;

public class BotMatchTests
{
    [Theory]
    [InlineData("earthans")]
    [InlineData("choir")]
    [InlineData("rorgh")]
    [InlineData("unwritten")]
    public void EconomyBot_CompletesMirrorMatchForEveryRace(string race)
    {
        var content = AiTestData.LoadMatchContent();
        var result = BotMatchRunner.Run(
            content.Catalog,
            content.Scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            race,
            race,
            maxTicks: 36000);

        Assert.Equal("winner", result.Outcome);
        Assert.Contains(result.WinnerSide, new int?[] { 0, 1 });
        Assert.Equal(race, result.WinnerRace);
        Assert.InRange(result.Ticks, 1, 36000);
        Assert.Equal(0, result.InvalidCommands);
        Assert.True(result.AcceptedCommands > 0);
        Assert.True(result.Player0.BuildingsCompleted > 0);
        Assert.True(result.Player1.BuildingsCompleted > 0);
        Assert.True(result.Player0.UnitsTrained > 0);
        Assert.True(result.Player1.UnitsTrained > 0);
    }

    [Fact]
    public void BotMatch_UnwrittenVsEarthansFinishesWhenEarthansRelocates()
    {
        var content = AiTestData.LoadMatchContent();
        var result = BotMatchRunner.Run(
            content.Catalog,
            content.Scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            "unwritten",
            "earthans",
            maxTicks: 40000);

        Assert.Equal("winner", result.Outcome);
        Assert.Equal(0, result.WinnerSide);
        Assert.Equal("unwritten", result.WinnerRace);
        Assert.InRange(result.Ticks, 1, 40000);
        Assert.Equal(0, result.InvalidCommands);
    }

    [Fact]
    public void BotMatch_IsDeterministicWithNoInvalidCommands()
    {
        var content = AiTestData.LoadMatchContent();
        var table = AiTestData.LoadMovementTable();
        var settings = AiTestData.LoadMovementSettings();

        var first = BotMatchRunner.Run(
            content.Catalog,
            content.Scenario,
            table,
            settings,
            "earthans",
            "choir",
            maxTicks: 36000);
        var replay = BotMatchRunner.Run(
            content.Catalog,
            content.Scenario,
            table,
            settings,
            "earthans",
            "choir",
            maxTicks: 36000);

        Assert.Equal("winner", first.Outcome);
        Assert.Equal(0, first.InvalidCommands);
        Assert.Equal(replay.Hash, first.Hash);
        Assert.Equal(replay.Outcome, first.Outcome);
        Assert.Equal(replay.WinnerSide, first.WinnerSide);
        Assert.Equal(replay.Ticks, first.Ticks);
        Assert.Equal(replay.Player0 with { }, first.Player0);
        Assert.Equal(replay.Player1, first.Player1);
    }

    [Fact]
    public void SkirmishRunner_NineSlotFfaSmokeHasNoInvalidCommands()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var participants = Enumerable.Range(0, 9)
            .Select(slot => new SkirmishParticipant(
                slot,
                races[slot % races.Length],
                scenario.Starts[slot].Slot,
                slot))
            .ToArray();

        var result = SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            participants,
            maxTicks: 300);

        Assert.Equal("ninefold_basin", result.ScenarioId);
        Assert.Equal("timeout", result.Outcome);
        Assert.Equal(300, result.Ticks);
        Assert.Equal(0, result.InvalidCommands);
        Assert.True(result.AcceptedCommands > 0);
        Assert.Equal(9, result.Players.Count);
        Assert.All(result.Players, player => Assert.True(player.Buildings >= 1));
    }

    [Fact]
    public void SkirmishRunner_OneVsTwoAlliedAiMatchCompletes()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        var participants = new[]
        {
            new SkirmishParticipant(0, "earthans", scenario.Starts[0].Slot, 0, IsHuman: true),
            new SkirmishParticipant(1, "choir", scenario.Starts[1].Slot, 1),
            new SkirmishParticipant(2, "rorgh", scenario.Starts[2].Slot, 1)
        };

        var result = SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            participants,
            maxTicks: 14000);

        Assert.Equal("winner", result.Outcome);
        Assert.NotNull(result.WinnerTeamId);
        Assert.InRange(result.Ticks, 1, 14000);
        Assert.Equal(0, result.InvalidCommands);
        Assert.Equal(3, result.Players.Count);
        Assert.True(result.Players.Sum(player => player.BuildingsCompleted) > 0);

    }

    [Fact]
    public void SkirmishRunner_NineSlotFfaLongSoakHasNoInvalidCommands()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var participants = Enumerable.Range(0, 9)
            .Select(slot => new SkirmishParticipant(
                slot,
                races[slot % races.Length],
                scenario.Starts[slot].Slot,
                slot))
            .ToArray();

        var result = SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            participants,
            maxTicks: 4000);

        Assert.Equal(9, result.Players.Count);
        Assert.InRange(result.Ticks, 1, 4000);
        Assert.Equal(0, result.InvalidCommands);
        Assert.True(result.AcceptedCommands > 0);
        Assert.True(result.Players.Sum(player => player.Buildings) >= 9);
        Assert.Contains(result.Players, player => player.UnitsTrained > 0);
    }

    [Fact]
    public void SkirmishRunner_OneVsEightAlliedAiSoakHasNoInvalidCommands()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var participants = new List<SkirmishParticipant>
        {
            new(0, "earthans", scenario.Starts[0].Slot, 0, IsHuman: true)
        };
        for (var slot = 1; slot <= 8; slot++)
        {
            participants.Add(new SkirmishParticipant(slot, races[slot % races.Length], scenario.Starts[slot].Slot, 1));
        }

        var result = SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            participants.ToArray(),
            maxTicks: 3000);

        Assert.Equal(9, result.Players.Count);
        Assert.InRange(result.Ticks, 1, 3000);
        Assert.Equal(0, result.InvalidCommands);
        Assert.True(result.AcceptedCommands > 0);
        Assert.True(result.Players.Sum(player => player.BuildingsCompleted) > 0);

    }

    [Fact]
    public void BotMatchRunner_RecordedReplay_SavesLoadsAndVerifies()
    {
        var content = AiTestData.LoadMatchContent();
        var table = AiTestData.LoadMovementTable();
        var settings = AiTestData.LoadMovementSettings();
        var result = BotMatchRunner.RunWithReplay(
            content.Catalog,
            content.Scenario,
            table,
            settings,
            "earthans",
            "choir",
            maxTicks: 1600,
            out var replay);

        Assert.Equal(0, result.InvalidCommands);
        Assert.True(result.AcceptedCommands > 0);
        Assert.Equal(result.Ticks, replay.Metadata.FinalTick);
        Assert.Equal(result.Hash, replay.Metadata.FinalHash);
        Assert.Equal(result.AcceptedCommands, replay.Metadata.AcceptedCommands);
        Assert.Equal(result.InvalidCommands, replay.Metadata.RejectedCommands);
        Assert.NotEmpty(replay.Commands);
        Assert.NotEmpty(replay.Observations);
        Assert.Contains(replay.Checkpoints, checkpoint => checkpoint.Tick == replay.Metadata.FinalTick);

        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_ai_replay_{Guid.NewGuid():N}{ReplayFormat.FileExtension}");
        try
        {
            ReplayFile.Save(path, replay);
            var loaded = ReplayFile.Load(path);
            var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
            var verification = ReplayVerifier.Verify(loaded, library, table, settings);
            Assert.True(verification.Ok, verification.Message);
            Assert.Equal(result.Hash, verification.ActualHash);
            Assert.Equal(0, verification.CheckpointMismatches);
            Assert.Equal(0, verification.ObservationMismatches);
            var events = ReplayAnalyzer.BuildEvents(loaded, library);
            Assert.Equal("match_start", events[0].Kind);
            Assert.Equal("match_end", events[^1].Kind);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
