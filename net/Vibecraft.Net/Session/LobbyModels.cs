using Vibecraft.Net.Protocol;
using Vibecraft.Sim.Match;

namespace Vibecraft.Net.Session;

public enum LobbySlotKind
{
    Open,
    Human,
    Ai,
    Closed
}

public enum LobbyPresetKind
{
    PvpOneVsOne,
    PvpTeams,
    PvpFfa,
    PveCoop,
    CustomMix,
    CoopCampaign
}

public sealed class LobbySlotState
{
    public int SlotIndex { get; set; }

    public LobbySlotKind Kind { get; set; } = LobbySlotKind.Open;

    public string? PeerDeviceId { get; set; }

    public string DisplayName { get; set; } = "Open Slot";

    public string RaceId { get; set; } = "random";

    public int TeamId { get; set; }

    public string AiDifficulty { get; set; } = "Normal";

    public bool IsHost { get; set; }

    public bool IsReady { get; set; }

    public int PingMs { get; set; }

    public string TransportLabel { get; set; } = "Local";

    public bool IsConnected { get; set; }

    public bool IsActive => Kind is LobbySlotKind.Human or LobbySlotKind.Ai;

    public LobbySlotState Clone() => new()
    {
        SlotIndex = SlotIndex,
        Kind = Kind,
        PeerDeviceId = PeerDeviceId,
        DisplayName = DisplayName,
        RaceId = RaceId,
        TeamId = TeamId,
        AiDifficulty = AiDifficulty,
        IsHost = IsHost,
        IsReady = IsReady,
        PingMs = PingMs,
        TransportLabel = TransportLabel,
        IsConnected = IsConnected
    };
}

public sealed class RoomSettings
{
    public string RoomId { get; set; } = string.Empty;

    public string RoomSecret { get; set; } = string.Empty;

    public string RoomName { get; set; } = "Hearthline Room";

    public string ScenarioId { get; set; } = "hearthline_crossing";

    public LobbyPresetKind Preset { get; set; } = LobbyPresetKind.PvpOneVsOne;

    public bool SharePeerAddresses { get; set; } = true;

    public bool AiTakeoverOnDisconnect { get; set; } = true;

    public int InputDelayTicks { get; set; } = NetConstants.DefaultInputDelayTicks;

    public bool RandomizeStartSlots { get; set; } = true;

    /// <summary>Selected <em>Two-Voice Register</em> chapter id when running the co-op campaign.</summary>
    public string? CoopMissionId { get; set; }

    public string? CoopDifficultyOverride { get; set; }

    public bool AllowAiPartner { get; set; }

    public static RoomSettings CreateDefault(string roomName = "Hearthline Room")
    {
        var random = Random.Shared;
        return new RoomSettings
        {
            RoomId = RandomCode(random, 8),
            RoomSecret = RandomCode(random, 12),
            RoomName = roomName
        };
    }

    public RoomSettingsSnapshot ToSnapshot() =>
        new(RoomId, RoomSecret, RoomName, ScenarioId, Preset.ToString(), SharePeerAddresses,
            AiTakeoverOnDisconnect, InputDelayTicks, RandomizeStartSlots,
            CoopMissionId, CoopDifficultyOverride, AllowAiPartner);

    public static RoomSettings FromSnapshot(RoomSettingsSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new RoomSettings
        {
            RoomId = snapshot.RoomId,
            RoomSecret = snapshot.RoomSecret,
            RoomName = snapshot.RoomName,
            ScenarioId = snapshot.ScenarioId,
            Preset = Enum.TryParse<LobbyPresetKind>(snapshot.Preset, out var preset) ? preset : LobbyPresetKind.CustomMix,
            SharePeerAddresses = snapshot.SharePeerAddresses,
            AiTakeoverOnDisconnect = snapshot.AiTakeoverOnDisconnect,
            InputDelayTicks = snapshot.InputDelayTicks,
            RandomizeStartSlots = snapshot.RandomizeStartSlots,
            CoopMissionId = snapshot.CoopMissionId,
            CoopDifficultyOverride = snapshot.CoopDifficultyOverride,
            AllowAiPartner = snapshot.AllowAiPartner
        };
    }

    internal static string RandomCode(Random random, int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = alphabet[random.Next(alphabet.Length)];
        }

        return new string(chars);
    }
}

public sealed class RoomLobbyState
{
    public RoomSettings Settings { get; set; } = new();

    public string HostDeviceId { get; set; } = string.Empty;

    public string HostName { get; set; } = "Host";

    public List<LobbySlotState> Slots { get; } = new();

    public static RoomLobbyState CreateEmpty(int slotCount = NetConstants.MaxRoomSlots)
    {
        var state = new RoomLobbyState();
        for (var i = 0; i < slotCount; i++)
        {
            state.Slots.Add(new LobbySlotState
            {
                SlotIndex = i,
                Kind = LobbySlotKind.Closed,
                DisplayName = "Closed",
                TeamId = i
            });
        }

        return state;
    }

    public int ActiveSlotCount => Slots.Count(slot => slot.IsActive);

    public int ConnectedHumanCount => Slots.Count(slot => slot.Kind == LobbySlotKind.Human && slot.IsConnected);

    public int TotalHumanCount => Slots.Count(slot => slot.Kind == LobbySlotKind.Human);

    public IEnumerable<LobbySlotState> ActiveSlots => Slots.Where(slot => slot.IsActive).OrderBy(slot => slot.SlotIndex);

    public LobbyStateSnapshot ToSnapshot(string? inviteCode)
    {
        var slots = Slots.Select(slot => new LobbySlotSnapshot(
                slot.SlotIndex,
                slot.Kind.ToString(),
                slot.PeerDeviceId,
                slot.DisplayName,
                slot.RaceId,
                slot.TeamId,
                slot.AiDifficulty,
                slot.IsHost,
                slot.IsReady,
                slot.PingMs,
                slot.TransportLabel,
                slot.IsConnected))
            .ToArray();
        return new LobbyStateSnapshot(
            Settings.ToSnapshot(),
            slots,
            ConnectedHumanCount,
            NetConstants.MaxOnlinePlayers,
            HostDeviceId,
            HostName,
            inviteCode);
    }

    public static RoomLobbyState FromSnapshot(LobbyStateSnapshot snapshot, int slotCount = NetConstants.MaxRoomSlots)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var state = new RoomLobbyState
        {
            Settings = RoomSettings.FromSnapshot(snapshot.Settings),
            HostDeviceId = snapshot.HostDeviceId,
            HostName = snapshot.HostName
        };
        foreach (var slot in snapshot.Slots.OrderBy(slot => slot.SlotIndex))
        {
            state.Slots.Add(new LobbySlotState
            {
                SlotIndex = slot.SlotIndex,
                Kind = Enum.TryParse<LobbySlotKind>(slot.Kind, out var kind) ? kind : LobbySlotKind.Closed,
                PeerDeviceId = slot.PeerDeviceId,
                DisplayName = slot.DisplayName,
                RaceId = slot.RaceId,
                TeamId = slot.TeamId,
                AiDifficulty = slot.AiDifficulty,
                IsHost = slot.IsHost,
                IsReady = slot.IsReady,
                PingMs = slot.PingMs,
                TransportLabel = slot.TransportLabel,
                IsConnected = slot.IsConnected
            });
        }

        while (state.Slots.Count < slotCount)
        {
            state.Slots.Add(new LobbySlotState
            {
                SlotIndex = state.Slots.Count,
                Kind = LobbySlotKind.Closed,
                DisplayName = "Closed",
                TeamId = state.Slots.Count
            });
        }

        return state;
    }
}

public static class RoomPolicy
{
    public static readonly string[] RaceOrder = { "earthans", "choir", "rorgh", "unwritten" };

    public const string TwoPlayerMap = "hearthline_crossing";
    public const string MediumMap = "fourfold_verge";
    public const string LargeMap = "ninefold_basin";

    public static string PickScenarioForActiveCount(MatchLibrary library, int activeCount)
    {
        ArgumentNullException.ThrowIfNull(library);
        var preferred = activeCount switch
        {
            <= 2 => TwoPlayerMap,
            <= 4 => MediumMap,
            _ => LargeMap
        };
        if (library.Scenarios.Any(scenario => scenario.Id == preferred))
        {
            return preferred;
        }

        return library.Scenarios
            .OrderBy(scenario => scenario.MaxPlayers < activeCount ? 1 : 0)
            .ThenBy(scenario => Math.Abs(scenario.MaxPlayers - activeCount))
            .Select(scenario => scenario.Id)
            .FirstOrDefault() ?? library.DefaultScenario.Id;
    }
}

public static class LobbyValidator
{
    public static bool ValidateForStart(
        RoomLobbyState lobby,
        MatchLibrary library,
        out string error,
        CampaignMissionDefinition? coopMission = null,
        MatchScenario? coopScenario = null)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        ArgumentNullException.ThrowIfNull(library);
        error = string.Empty;

        var scenario = coopScenario ??
                       library.Scenarios.FirstOrDefault(candidate => candidate.Id == lobby.Settings.ScenarioId);
        if (scenario is null)
        {
            error = $"Unknown map '{lobby.Settings.ScenarioId}'.";
            return false;
        }

        var active = lobby.ActiveSlots.ToList();
        var maxSlots = Math.Min(scenario.MaxPlayers, NetConstants.MaxRoomSlots);
        if (active.Count < 2)
        {
            error = "A match needs at least 2 active players.";
            return false;
        }

        if (active.Count > maxSlots)
        {
            error = $"Map '{scenario.Name}' supports at most {maxSlots} players.";
            return false;
        }

        var connectedHumans = active.Count(slot => slot.Kind == LobbySlotKind.Human && slot.IsConnected);
        if (connectedHumans < 1 || connectedHumans > NetConstants.MaxOnlinePlayers)
        {
            error = "A match needs between 1 and 8 connected human players.";
            return false;
        }

        if (active.Select(slot => slot.TeamId).Distinct().Count() < 2)
        {
            error = "A match needs at least 2 distinct teams.";
            return false;
        }

        foreach (var slot in active.Where(slot => slot.Kind == LobbySlotKind.Human && slot.IsConnected && !slot.IsHost))
        {
            if (!slot.IsReady)
            {
                error = $"Player in slot {slot.SlotIndex + 1} is not ready.";
                return false;
            }
        }

        foreach (var slot in active)
        {
            if (!string.Equals(slot.RaceId, "random", StringComparison.OrdinalIgnoreCase) &&
                !library.Catalog.Races.ContainsKey(slot.RaceId))
            {
                error = $"Slot {slot.SlotIndex + 1} has unknown race '{slot.RaceId}'.";
                return false;
            }
        }

        if (lobby.Settings.Preset == LobbyPresetKind.CoopCampaign &&
            !ValidateCoopCampaign(lobby, library, coopMission, out error))
        {
            return false;
        }

        return true;
    }

    private static bool ValidateCoopCampaign(
        RoomLobbyState lobby,
        MatchLibrary library,
        CampaignMissionDefinition? mission,
        out string error)
    {
        error = string.Empty;
        var slots = lobby.Slots.OrderBy(slot => slot.SlotIndex).ToArray();
        if (slots.Length < 4 ||
            slots[0].TeamId != 0 || slots[1].TeamId != 0 || slots[2].TeamId != 1 || slots[3].TeamId != 1)
        {
            error = "The co-op campaign always runs as two allied commanders versus two enemy AI.";
            return false;
        }

        if (slots[0].Kind != LobbySlotKind.Human || !slots[0].IsHost)
        {
            error = "The host must command slot 1 of the co-op campaign.";
            return false;
        }

        var partnerConnectedHuman = slots[1].Kind == LobbySlotKind.Human && slots[1].IsConnected;
        if (!partnerConnectedHuman && !(slots[1].Kind == LobbySlotKind.Ai && lobby.Settings.AllowAiPartner))
        {
            error = lobby.Settings.AllowAiPartner
                ? "Waiting for a partner, or toggle Allow AI Partner to play with an AI co-commander."
                : "The co-op campaign needs a connected partner in slot 2 (or enable Allow AI Partner).";
            return false;
        }

        if (partnerConnectedHuman && !slots[1].IsReady)
        {
            error = "The partner is not ready.";
            return false;
        }

        if (slots[2].Kind != LobbySlotKind.Ai || slots[3].Kind != LobbySlotKind.Ai)
        {
            error = "The two enemy commanders of the co-op campaign must be AI.";
            return false;
        }

        if (mission is not null && !mission.AllowRaceChoice)
        {
            var expected = new[]
            {
                mission.RaceId,
                mission.AllyRaceId!,
                mission.EnemyRace,
                mission.EnemyRace2 ?? mission.EnemyRace
            };
            for (var i = 0; i < 4; i++)
            {
                if (!string.Equals(slots[i].RaceId, expected[i], StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Slot {i + 1} must play '{expected[i]}' in this chapter.";
                    return false;
                }
            }
        }

        return true;
    }
}

public static class LobbyPresets
{
    public static void ApplyPreset(RoomLobbyState lobby, LobbyPresetKind preset, MatchLibrary library)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        ArgumentNullException.ThrowIfNull(library);

        var connectedHumans = lobby.Slots
            .Where(slot => slot.Kind == LobbySlotKind.Human && slot.PeerDeviceId is not null)
            .OrderByDescending(slot => slot.IsHost)
            .ThenBy(slot => slot.SlotIndex)
            .Select(slot => slot.Clone())
            .ToList();

        lobby.Settings.Preset = preset;
        if (preset == LobbyPresetKind.CoopCampaign)
        {
            ApplyCoopCampaignSkeleton(lobby, connectedHumans);
            return;
        }

        var hostSlot = connectedHumans.FirstOrDefault(slot => slot.IsHost);
        var otherHumans = connectedHumans.Where(slot => !slot.IsHost).ToList();

        var (activeCount, teamForIndex, aiFromIndex, defaultScenario, defaultRace) = preset switch
        {
            LobbyPresetKind.PvpOneVsOne => (2, (Func<int, int>)(index => index == 0 ? 0 : 1), 2, RoomPolicy.TwoPlayerMap, "earthans"),
            LobbyPresetKind.PvpTeams => (4, (Func<int, int>)(index => index < 2 ? 0 : 1), 4, RoomPolicy.MediumMap, "earthans"),
            LobbyPresetKind.PvpFfa => (8, (Func<int, int>)(index => index), 8, RoomPolicy.LargeMap, "earthans"),
            LobbyPresetKind.PveCoop => (4, (Func<int, int>)(index => index < 2 ? 0 : 1), 2, RoomPolicy.MediumMap, "earthans"),
            _ => (NetConstants.MaxRoomSlots, (Func<int, int>)(index => index < 4 ? 0 : 1), 8, RoomPolicy.MediumMap, "random")
        };

        var scenario = library.Scenarios.FirstOrDefault(candidate => candidate.Id == defaultScenario);
        if (scenario is not null && scenario.MaxPlayers < activeCount)
        {
            defaultScenario = RoomPolicy.PickScenarioForActiveCount(library, activeCount);
        }

        lobby.Settings.ScenarioId = defaultScenario;
        lobby.Slots.Clear();
        for (var i = 0; i < NetConstants.MaxRoomSlots; i++)
        {
            var team = teamForIndex(i);
            if (i < activeCount)
            {
                if (i == 0 && hostSlot is not null)
                {
                    hostSlot.SlotIndex = 0;
                    hostSlot.Kind = LobbySlotKind.Human;
                    hostSlot.IsHost = true;
                    hostSlot.IsConnected = true;
                    hostSlot.TeamId = teamForIndex(0);
                    if (string.IsNullOrWhiteSpace(hostSlot.RaceId) || hostSlot.RaceId == "random")
                    {
                        hostSlot.RaceId = defaultRace;
                    }

                    lobby.Slots.Add(hostSlot);
                    continue;
                }

                var isAiSlot = preset switch
                {
                    LobbyPresetKind.PveCoop => i >= aiFromIndex,
                    LobbyPresetKind.CustomMix => false,
                    LobbyPresetKind.PvpFfa => false,
                    _ => false
                };

                // Fill remaining connected humans into the earliest human-capable slots.
                var human = otherHumans.FirstOrDefault();
                if (!isAiSlot && human is not null)
                {
                    otherHumans.Remove(human);
                    human.SlotIndex = i;
                    human.Kind = LobbySlotKind.Human;
                    human.IsHost = false;
                    human.IsConnected = true;
                    human.TeamId = team;
                    lobby.Slots.Add(human);
                    continue;
                }

                if (isAiSlot)
                {
                    lobby.Slots.Add(new LobbySlotState
                    {
                        SlotIndex = i,
                        Kind = LobbySlotKind.Ai,
                        DisplayName = "AI (Normal)",
                        TeamId = team,
                        RaceId = "random",
                        IsConnected = true,
                        TransportLabel = "AI"
                    });
                }
                else
                {
                    lobby.Slots.Add(new LobbySlotState
                    {
                        SlotIndex = i,
                        Kind = LobbySlotKind.Open,
                        DisplayName = "Open Slot",
                        TeamId = team,
                        RaceId = "random"
                    });
                }
            }
            else
            {
                lobby.Slots.Add(new LobbySlotState
                {
                    SlotIndex = i,
                    Kind = LobbySlotKind.Closed,
                    DisplayName = "Closed",
                    TeamId = i
                });
            }
        }

        NormalizeTeamLabels(lobby);
    }

    /// <summary>Builds the fixed 2-ally / 2-enemy-AI skeleton used by the co-op campaign.</summary>
    private static void ApplyCoopCampaignSkeleton(RoomLobbyState lobby, IReadOnlyList<LobbySlotState> connectedHumans)
    {
        var hostSlot = connectedHumans.FirstOrDefault(slot => slot.IsHost);
        var partnerSlot = connectedHumans.FirstOrDefault(slot => !slot.IsHost);
        lobby.Slots.Clear();

        if (hostSlot is not null)
        {
            hostSlot.SlotIndex = 0;
            hostSlot.Kind = LobbySlotKind.Human;
            hostSlot.IsHost = true;
            hostSlot.IsConnected = true;
            hostSlot.TeamId = 0;
            hostSlot.RaceId = string.IsNullOrWhiteSpace(hostSlot.RaceId) ? "random" : hostSlot.RaceId;
            lobby.Slots.Add(hostSlot);
        }
        else
        {
            lobby.Slots.Add(new LobbySlotState
            {
                SlotIndex = 0,
                Kind = LobbySlotKind.Human,
                IsHost = true,
                IsConnected = true,
                TeamId = 0,
                DisplayName = "Host",
                TransportLabel = "Local"
            });
        }

        if (partnerSlot is not null)
        {
            partnerSlot.SlotIndex = 1;
            partnerSlot.Kind = LobbySlotKind.Human;
            partnerSlot.IsHost = false;
            partnerSlot.IsConnected = true;
            partnerSlot.TeamId = 0;
            partnerSlot.RaceId = string.IsNullOrWhiteSpace(partnerSlot.RaceId) ? "random" : partnerSlot.RaceId;
            lobby.Slots.Add(partnerSlot);
        }
        else
        {
            lobby.Slots.Add(new LobbySlotState
            {
                SlotIndex = 1,
                Kind = LobbySlotKind.Open,
                TeamId = 0,
                DisplayName = "Waiting for Partner",
                RaceId = "random"
            });
        }

        for (var slot = 2; slot < 4; slot++)
        {
            lobby.Slots.Add(new LobbySlotState
            {
                SlotIndex = slot,
                Kind = LobbySlotKind.Ai,
                DisplayName = "AI (Normal)",
                TeamId = 1,
                RaceId = "random",
                IsConnected = true,
                TransportLabel = "AI"
            });
        }

        for (var slot = 4; slot < NetConstants.MaxRoomSlots; slot++)
        {
            lobby.Slots.Add(new LobbySlotState
            {
                SlotIndex = slot,
                Kind = LobbySlotKind.Closed,
                DisplayName = "Closed",
                TeamId = slot
            });
        }

        NormalizeTeamLabels(lobby);
    }

    /// <summary>
    /// Applies a full co-op campaign chapter to the lobby: locks the two enemy AI
    /// commanders to the chapter's races and, unless the finale allows free choice,
    /// locks the two allied commander races too.
    /// </summary>
    public static void ApplyCoopCampaign(RoomLobbyState lobby, CampaignMissionDefinition mission)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        ArgumentNullException.ThrowIfNull(mission);

        var connectedHumans = lobby.Slots
            .Where(slot => slot.Kind == LobbySlotKind.Human && slot.PeerDeviceId is not null)
            .OrderByDescending(slot => slot.IsHost)
            .ThenBy(slot => slot.SlotIndex)
            .Select(slot => slot.Clone())
            .ToList();

        lobby.Settings.Preset = LobbyPresetKind.CoopCampaign;
        lobby.Settings.CoopMissionId = mission.Id;
        lobby.Settings.ScenarioId = mission.ScenarioId;
        ApplyCoopCampaignSkeleton(lobby, connectedHumans);

        var difficulty = string.IsNullOrWhiteSpace(lobby.Settings.CoopDifficultyOverride)
            ? TitleCase(mission.AiDifficulty)
            : lobby.Settings.CoopDifficultyOverride!;

        var host = lobby.Slots[0];
        if (!mission.AllowRaceChoice)
        {
            host.RaceId = mission.RaceId;
        }

        var partner = lobby.Slots[1];
        if (!mission.AllowRaceChoice)
        {
            partner.RaceId = mission.AllyRaceId!;
        }

        if (partner.Kind != LobbySlotKind.Human && lobby.Settings.AllowAiPartner)
        {
            partner.Kind = LobbySlotKind.Ai;
            partner.IsConnected = true;
            partner.TransportLabel = "AI";
            partner.PeerDeviceId = null;
        }

        partner.DisplayName = partner.Kind switch
        {
            LobbySlotKind.Human => partner.DisplayName,
            LobbySlotKind.Ai => "AI Co-Commander",
            _ => "Open Slot"
        };

        lobby.Slots[2].RaceId = mission.EnemyRace;
        lobby.Slots[2].AiDifficulty = difficulty;
        lobby.Slots[3].RaceId = mission.EnemyRace2 ?? mission.EnemyRace;
        lobby.Slots[3].AiDifficulty = difficulty;

        NormalizeTeamLabels(lobby);
        if (!mission.AllowRaceChoice)
        {
            lobby.Slots[0].RaceId = mission.RaceId;
            lobby.Slots[1].RaceId = mission.AllyRaceId!;
        }
    }

    private static string TitleCase(string value) =>
        string.IsNullOrEmpty(value) ? value : char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();

    public static void NormalizeTeamLabels(RoomLobbyState lobby)
    {
        foreach (var slot in lobby.Slots)
        {
            if (slot.Kind == LobbySlotKind.Ai)
            {
                slot.DisplayName = $"AI ({slot.AiDifficulty})";
                slot.TransportLabel = "AI";
            }
            else if (slot.Kind == LobbySlotKind.Open)
            {
                slot.DisplayName = "Open Slot";
                slot.PeerDeviceId = null;
                slot.IsReady = false;
                slot.IsConnected = false;
                slot.PingMs = 0;
                slot.TransportLabel = "—";
            }
            else if (slot.Kind == LobbySlotKind.Closed)
            {
                slot.DisplayName = "Closed";
                slot.PeerDeviceId = null;
                slot.IsReady = false;
                slot.IsConnected = false;
                slot.PingMs = 0;
                slot.TransportLabel = "—";
            }
        }
    }
}
