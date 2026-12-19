using Vibecraft.Net.Session;
using Vibecraft.Sim.Match;

namespace Vibecraft.Net.Tests;

public class MultiplayerLobbyTests
{
    private static MatchLibrary Library => NetTestData.LoadLibrary();

    private static RoomLobbyState BuildPreset(LobbyPresetKind preset)
    {
        var lobby = RoomLobbyState.CreateEmpty();
        lobby.Settings = new RoomSettings
        {
            RoomId = "ROOM",
            RoomSecret = "SECRET",
            Preset = preset,
            ScenarioId = "hearthline_crossing"
        };
        var host = lobby.Slots[0];
        host.Kind = LobbySlotKind.Human;
        host.IsHost = true;
        host.IsConnected = true;
        host.PeerDeviceId = "HOST";
        LobbyPresets.ApplyPreset(lobby, preset, Library);
        return lobby;
    }

    [Fact]
    public void PvpOneVsOne_ConfiguresTwoTeams()
    {
        var lobby = BuildPreset(LobbyPresetKind.PvpOneVsOne);
        Assert.Equal(2, lobby.Slots.Count(slot => slot.Kind != LobbySlotKind.Closed));
        Assert.Equal(RoomPolicy.TwoPlayerMap, lobby.Settings.ScenarioId);
        Assert.Equal(0, lobby.Slots[0].TeamId);
        Assert.Equal(1, lobby.Slots[1].TeamId);
    }

    [Fact]
    public void PvpTeams_ConfiguresTwoVersusTwo()
    {
        var lobby = BuildPreset(LobbyPresetKind.PvpTeams);
        Assert.Equal(4, lobby.Slots.Count(slot => slot.Kind != LobbySlotKind.Closed));
        Assert.Equal(RoomPolicy.MediumMap, lobby.Settings.ScenarioId);
        Assert.Equal(new[] { 0, 0, 1, 1 }, lobby.Slots.Take(4).Select(s => s.TeamId).ToArray());
    }

    [Fact]
    public void PvpFfa_ConfiguresEightPlayersOnNinefoldBasin()
    {
        var lobby = BuildPreset(LobbyPresetKind.PvpFfa);
        Assert.Equal(8, lobby.Slots.Count(slot => slot.Kind != LobbySlotKind.Closed));
        Assert.Equal(RoomPolicy.LargeMap, lobby.Settings.ScenarioId);
        Assert.Equal(Enumerable.Range(0, 8), lobby.Slots.Take(8).Select(s => s.TeamId));
    }

    [Fact]
    public void PveCoop_ConfiguresHumansVersusAi()
    {
        var lobby = BuildPreset(LobbyPresetKind.PveCoop);
        Assert.Equal(4, lobby.Slots.Count(slot => slot.Kind != LobbySlotKind.Closed));
        Assert.Equal(LobbySlotKind.Human, lobby.Slots[0].Kind);
        Assert.Equal(LobbySlotKind.Open, lobby.Slots[1].Kind);
        Assert.Equal(2, lobby.Slots.Count(slot => slot.Kind == LobbySlotKind.Ai));
        Assert.Equal(0, lobby.Slots[0].TeamId);
        Assert.Equal(0, lobby.Slots[1].TeamId);
        Assert.All(lobby.Slots.Where(s => s.Kind == LobbySlotKind.Ai), s => Assert.Equal(1, s.TeamId));
    }

    [Fact]
    public void CustomMix_OpensEightEditableSlots()
    {
        var lobby = BuildPreset(LobbyPresetKind.CustomMix);
        Assert.Equal(8, lobby.Slots.Count(slot => slot.Kind != LobbySlotKind.Closed));
    }

    [Fact]
    public void Validation_RejectsTooFewPlayers()
    {
        var lobby = BuildPreset(LobbyPresetKind.PvpOneVsOne);
        lobby.Slots[1].Kind = LobbySlotKind.Closed;
        Assert.False(LobbyValidator.ValidateForStart(lobby, Library, out var error));
        Assert.Contains("2 active", error);
    }

    [Fact]
    public void Validation_RejectsSingleTeam()
    {
        var lobby = BuildPreset(LobbyPresetKind.PvpOneVsOne);
        var client = lobby.Slots[1];
        client.Kind = LobbySlotKind.Human;
        client.PeerDeviceId = "PEER";
        client.IsConnected = true;
        client.IsReady = true;
        client.TeamId = 0;
        Assert.False(LobbyValidator.ValidateForStart(lobby, Library, out var error));
        Assert.Contains("teams", error);
    }

    [Fact]
    public void Validation_RejectsUnreadyClient()
    {
        var lobby = BuildPreset(LobbyPresetKind.PvpOneVsOne);
        var client = lobby.Slots[1];
        client.Kind = LobbySlotKind.Human;
        client.PeerDeviceId = "PEER";
        client.IsConnected = true;
        client.IsReady = false;
        Assert.False(LobbyValidator.ValidateForStart(lobby, Library, out var error));
        Assert.Contains("not ready", error);
        client.IsReady = true;
        Assert.True(LobbyValidator.ValidateForStart(lobby, Library, out _));
    }

    [Fact]
    public void Validation_RejectsIncompatibleMap()
    {
        var lobby = BuildPreset(LobbyPresetKind.PvpTeams);
        for (var i = 1; i < 4; i++)
        {
            lobby.Slots[i].Kind = LobbySlotKind.Human;
            lobby.Slots[i].PeerDeviceId = $"PEER{i}";
            lobby.Slots[i].IsConnected = true;
            lobby.Slots[i].IsReady = true;
        }

        lobby.Settings.ScenarioId = RoomPolicy.TwoPlayerMap;
        Assert.False(LobbyValidator.ValidateForStart(lobby, Library, out var error));
        Assert.Contains("at most", error);
    }

    [Fact]
    public async Task Host_RejectsNinthClientWithRoomFull()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpFfa, clientCount: 7);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => harness.AddClientAsync(startReady: false));
        Assert.Contains("Room is full", exception.Message);
    }

    [Fact]
    public async Task Client_CanOnlyChangeItsOwnSlot()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpFfa, clientCount: 2);
        var first = harness.Clients[0];
        var secondSlotIndex = harness.Clients[1].LocalSlotIndex;

        first.SetMyRace("choir");
        await NetTestData.WaitUntilAsync(() =>
            harness.Host.Lobby.Slots[first.LocalSlotIndex].RaceId == "choir");

        Assert.Equal("choir", harness.Host.Lobby.Slots[first.LocalSlotIndex].RaceId);
        Assert.NotEqual("choir", harness.Host.Lobby.Slots[secondSlotIndex].RaceId);
    }
}
