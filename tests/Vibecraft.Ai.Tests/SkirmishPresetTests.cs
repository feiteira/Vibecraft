using Vibecraft.Ai.Bot;
using Vibecraft.Ai.Matches;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Tests;

public class SkirmishPresetTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void SkirmishPresets_OneVsManyBuildsTeamWiringForEveryCount(int alliedAiCount)
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var participants = SkirmishPresets.OneVsMany(
            scenario,
            alliedAiCount,
            "earthans",
            "choir",
            slot => races[(slot - 1) % races.Length]);

        Assert.Equal(alliedAiCount + 1, participants.Length);
        var human = participants[0];
        Assert.Equal(0, human.PlayerId);
        Assert.Equal("earthans", human.RaceId);
        Assert.Equal(0, human.TeamId);
        Assert.True(human.IsHuman);
        Assert.Equal(scenario.Starts.OrderBy(start => start.Slot).First().Slot, human.StartSlot);

        var starts = scenario.Starts.OrderBy(start => start.Slot).ToArray();
        for (var slot = 1; slot <= alliedAiCount; slot++)
        {
            var ai = participants[slot];
            Assert.Equal(slot, ai.PlayerId);
            Assert.Equal(1, ai.TeamId);
            Assert.False(ai.IsHuman);
            Assert.Equal(starts[slot].Slot, ai.StartSlot);
            Assert.Equal(races[(slot - 1) % races.Length], ai.RaceId);
        }

        Assert.Equal(participants.Length, participants.Select(participant => participant.PlayerId).Distinct().Count());
        Assert.Equal(participants.Length, participants.Select(participant => participant.StartSlot).Distinct().Count());
        Assert.Single(participants, participant => participant.TeamId == 0);
        Assert.Equal(alliedAiCount, participants.Count(participant => participant.TeamId == 1));
    }

    [Fact]
    public void SkirmishPresets_OneVsManyValidatesCountAndScenarioCapacity()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var ninefold = library.GetScenario("ninefold_basin");
        var crossing = library.GetScenario("hearthline_crossing");

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SkirmishPresets.OneVsMany(ninefold, 0, "earthans", "choir"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SkirmishPresets.OneVsMany(ninefold, 9, "earthans", "choir"));
        Assert.Throws<ArgumentException>(() =>
            SkirmishPresets.OneVsMany(crossing, 2, "earthans", "choir"));
        Assert.Throws<ArgumentException>(() =>
            SkirmishPresets.OneVsMany(ninefold, 2, "earthans", "choir", _ => " "));

        var crossingOneVsOne = SkirmishPresets.OneVsMany(crossing, 1, "earthans", "choir");
        Assert.Equal(2, crossingOneVsOne.Length);
        Assert.All(crossingOneVsOne, participant => Assert.True(participant.StartSlot < crossing.MaxPlayers));

        var aiOnly = SkirmishPresets.OneVsMany(ninefold, 2, "earthans", "choir", humanIsAi: true);
        Assert.All(aiOnly, participant => Assert.False(participant.IsHuman));
        Assert.Equal(new[] { 0, 1, 1 }, aiOnly.Select(participant => participant.TeamId).ToArray());

        var aiVsAi = SkirmishPresets.AiVsAi(crossing, "earthans", "choir");
        Assert.Equal(2, aiVsAi.Length);
        Assert.All(aiVsAi, participant => Assert.False(participant.IsHuman));
        Assert.Equal(new[] { 0, 1 }, aiVsAi.Select(participant => participant.PlayerId).ToArray());
        Assert.Equal(new[] { 0, 1 }, aiVsAi.Select(participant => participant.TeamId).ToArray());
        Assert.Equal(new[] { "earthans", "choir" }, aiVsAi.Select(participant => participant.RaceId).ToArray());
        Assert.Equal(
            crossing.Starts.OrderBy(start => start.Slot).Take(2).Select(start => start.Slot).ToArray(),
            aiVsAi.Select(participant => participant.StartSlot).ToArray());
        Assert.Throws<ArgumentException>(() => SkirmishPresets.AiVsAi(crossing, "earthans", " "));
    }

    [Fact]
    public void SkirmishPresets_AiVsAiSupportsMultipleIndependentAisAndPerAiDifficulty()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var ninefold = library.GetScenario("ninefold_basin");
        var crossing = library.GetScenario("hearthline_crossing");
        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var starts = ninefold.Starts.OrderBy(start => start.Slot).ToArray();
        var expectedDifficulties = new[]
        {
            BotDifficulty.Easy,
            BotDifficulty.Hard,
            BotDifficulty.Normal,
            BotDifficulty.Hard,
            BotDifficulty.Easy,
            BotDifficulty.Normal
        };

        var participants = SkirmishPresets.AiVsAi(
            ninefold,
            expectedDifficulties.Length,
            index => races[index % races.Length],
            index => expectedDifficulties[index]);

        Assert.Equal(expectedDifficulties.Length, participants.Length);
        Assert.All(participants, participant => Assert.False(participant.IsHuman));
        Assert.Equal(Enumerable.Range(0, expectedDifficulties.Length), participants.Select(participant => participant.PlayerId));
        Assert.Equal(Enumerable.Range(0, expectedDifficulties.Length), participants.Select(participant => participant.TeamId));
        Assert.Equal(expectedDifficulties, participants.Select(participant => participant.Difficulty.GetValueOrDefault()));
        Assert.Equal(
            starts.Take(expectedDifficulties.Length).Select(start => start.Slot),
            participants.Select(participant => participant.StartSlot));
        Assert.Equal(
            Enumerable.Range(0, expectedDifficulties.Length).Select(index => races[index % races.Length]),
            participants.Select(participant => participant.RaceId));

        Assert.All(
            SkirmishPresets.AiVsAi(ninefold, 2, _ => "earthans"),
            participant => Assert.Equal(BotDifficulty.Normal, participant.Difficulty.GetValueOrDefault()));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SkirmishPresets.AiVsAi(ninefold, SkirmishPresets.MinAiVsAiCount - 1, _ => "earthans"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SkirmishPresets.AiVsAi(ninefold, SkirmishPresets.MaxAiVsAiCount + 1, _ => "earthans"));
        Assert.Throws<ArgumentException>(() =>
            SkirmishPresets.AiVsAi(crossing, 3, _ => "earthans"));
        Assert.Throws<ArgumentException>(() =>
            SkirmishPresets.AiVsAi(ninefold, 2, index => index == 0 ? "earthans" : " "));
        Assert.Throws<ArgumentException>(() =>
            SkirmishPresets.AiVsAi(ninefold, 2, _ => "earthans", _ => (BotDifficulty)99));
    }

    [Fact]
    public void SkirmishPresets_RandomizesStartSlotPlacement()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var ninefold = library.GetScenario("ninefold_basin");
        var crossing = library.GetScenario("hearthline_crossing");
        var allSlots = ninefold.Starts
            .OrderBy(start => start.Slot)
            .Select(start => start.Slot)
            .ToArray();
        var ordered = SkirmishPresets.PickStartSlots(ninefold, 4);
        Assert.Equal(allSlots.Take(4), ordered);

        var seededFirst = SkirmishPresets.PickStartSlots(ninefold, 4, new Random(12345));
        var seededSecond = SkirmishPresets.PickStartSlots(ninefold, 4, new Random(12345));
        Assert.Equal(seededFirst, seededSecond);
        Assert.Equal(4, seededFirst.Length);
        Assert.Equal(4, seededFirst.Distinct().Count());
        Assert.All(seededFirst, slot => Assert.Contains(slot, allSlots));

        var anyShuffled = Enumerable.Range(1, 20)
            .Select(seed => SkirmishPresets.PickStartSlots(ninefold, 4, new Random(seed)))
            .Any(slots => !slots.SequenceEqual(ordered));
        Assert.True(anyShuffled);

        var allSlotsRandomized = SkirmishPresets.PickStartSlots(ninefold, allSlots.Length, new Random(7));
        Assert.Equal(allSlots.OrderBy(slot => slot), allSlotsRandomized.OrderBy(slot => slot));

        var aiParticipants = SkirmishPresets.AiVsAi(
            ninefold,
            4,
            _ => "earthans",
            random: new Random(99));
        Assert.Equal(4, aiParticipants.Select(participant => participant.StartSlot).Distinct().Count());
        Assert.All(aiParticipants, participant => Assert.Contains(participant.StartSlot, allSlots));

        var teamParticipants = SkirmishPresets.OneVsMany(
            ninefold,
            3,
            "earthans",
            "choir",
            random: new Random(99));
        Assert.Equal(4, teamParticipants.Select(participant => participant.StartSlot).Distinct().Count());
        Assert.All(teamParticipants, participant => Assert.Contains(participant.StartSlot, allSlots));

        Assert.Throws<ArgumentOutOfRangeException>(() => SkirmishPresets.PickStartSlots(ninefold, -1));
        Assert.Throws<ArgumentException>(() => SkirmishPresets.PickStartSlots(crossing, 3));
    }

    [Fact]
    public void SkirmishRunner_AiVsAiMixedDifficultyPresetRunsWithZeroInvalidCommands()
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var participants = SkirmishPresets.AiVsAi(
            scenario,
            4,
            index => races[index % races.Length],
            index => (BotDifficulty)(index % 3));

        var result = SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            participants,
            800,
            aiFocusHuman: false);

        Assert.Equal(4, result.Players.Count);
        Assert.Equal(0, result.InvalidCommands);
        Assert.True(result.AcceptedCommands > 0);
        Assert.InRange(result.Ticks, 1, 800);
        Assert.All(result.Players, player => Assert.True(player.Buildings >= 1));
        Assert.Equal(4, result.Players.Select(player => player.TeamId).Distinct().Count());
    }

    [Theory]
    [InlineData(3, 1600)]
    [InlineData(8, 1200)]
    public void SkirmishRunner_OneVsManyTeamPresetsRunWithZeroInvalidCommands(
        int alliedAiCount,
        int maxTicks)
    {
        var library = MatchLibrary.LoadFromDataRoot(AiTestData.DataRoot);
        var scenario = library.GetScenario("ninefold_basin");
        var races = library.Catalog.Races.Keys.OrderBy(id => id).ToArray();
        var participants = SkirmishPresets.OneVsMany(
            scenario,
            alliedAiCount,
            "earthans",
            "choir",
            slot => races[slot % races.Length]);

        var result = SkirmishRunner.RunAiOnly(
            library.Catalog,
            scenario,
            AiTestData.LoadMovementTable(),
            AiTestData.LoadMovementSettings(),
            participants,
            maxTicks);

        Assert.Equal(alliedAiCount + 1, result.Players.Count);
        Assert.Equal(0, result.InvalidCommands);
        Assert.True(result.AcceptedCommands > 0);
        Assert.InRange(result.Ticks, 1, maxTicks);
        Assert.All(result.Players, player => Assert.True(player.Buildings >= 1));
        Assert.Equal(1, result.Players.Count(player => player.TeamId == 0));
        Assert.Equal(alliedAiCount, result.Players.Count(player => player.TeamId == 1));
        Assert.Contains(result.Players, player => player.UnitsTrained > 0);
    }
}
