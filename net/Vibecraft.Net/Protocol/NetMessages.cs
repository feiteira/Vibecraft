using Vibecraft.Net.Identity;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Net.Protocol;

/// <summary>Canonical message kind strings used on the wire.</summary>
public static class NetMessageKinds
{
    public const string Hello = "hello";
    public const string HelloAck = "hello_ack";
    public const string Ping = "ping";
    public const string Pong = "pong";
    public const string PeerEndpoints = "peer_endpoints";
    public const string PeerDirectory = "peer_directory";
    public const string LobbyState = "lobby_state";
    public const string LobbyUpdate = "lobby_update";
    public const string Chat = "chat";
    public const string Kick = "kick";
    public const string MatchStart = "match_start";
    public const string ClientCommand = "client_cmd";
    public const string TickFrame = "tick_frame";
    public const string PauseToggle = "pause_toggle";
    public const string Resign = "resign";
    public const string CatchUp = "catch_up";
    public const string DesyncReport = "desync_report";
    public const string PeerStatus = "peer_status";
    public const string CoopProgressSync = "coop_progress";
    public const string CoopMissionResult = "coop_result";
    public const string TacticalPing = "tactical_ping";
}

public sealed record HelloMessage(
    int ProtocolVersion,
    string GameVersion,
    string DisplayName,
    string RoomId,
    string RoomSecret,
    PeerEndpoint[] SelfEndpoints);

public sealed record HelloAckMessage(
    bool Accepted,
    string? Error,
    string HostDeviceId,
    string RoomId,
    string RoomName,
    int AssignedSlotIndex,
    bool IsReconnect,
    LobbyStateSnapshot Lobby);

public sealed record PingMessage(long SentUnixMs);

public sealed record PongMessage(long EchoUnixMs);

public sealed record PeerEndpointsAnnounceMessage(PeerEndpoint[] Endpoints);

public sealed record PeerDirectoryMessage(string IntroducerDeviceId, SharedPeerRecord[] Peers);

public sealed record LobbyStateMessage(LobbyStateSnapshot Lobby);

public sealed record LobbyUpdateRequestMessage(
    string Action,
    int? SlotIndex,
    string? RaceId,
    int? TeamId,
    bool? IsReady);

public sealed record ChatMessage(
    string SenderDeviceId,
    string SenderName,
    int SenderPlayerId,
    string Scope,
    string Text,
    long SentUnixMs);

public sealed record KickPeerMessage(string Reason);

public sealed record MatchParticipantDto(
    int PlayerId,
    string RaceId,
    int StartSlot,
    int TeamId,
    string DisplayName,
    bool IsAi,
    bool IsHost,
    string[]? StartingUnits = null,
    int? StartingLoam = null,
    int? StartingLumen = null);

public sealed record MatchStartMessage(
    string MatchId,
    string ScenarioId,
    int TickRate,
    int MatchSeed,
    int InputDelayTicks,
    int HashIntervalTicks,
    bool AiTakeoverOnDisconnect,
    MatchParticipantDto[] Participants,
    string? CoopMissionId = null);

/// <summary>
/// A synchronized snapshot of the shared 2-player co-op campaign progress, sent
/// by the host whenever the lobby is (re)configured so both peers see the same
/// chapter tree, branches and unlocks.
/// </summary>
public sealed record CoopProgressSyncMessage(
    string SelectedMissionId,
    string[] CompletedMissionIds,
    Dictionary<string, string> MissionOutcomes,
    string? DifficultyOverride,
    bool AllowAiPartner);

/// <summary>The authoritative result of a co-op chapter, including its branch outcome.</summary>
public sealed record CoopMissionResultMessage(
    string MissionId,
    bool IsVictory,
    string? OutcomeId,
    string? OutcomeName,
    string? OutcomeDescription,
    string? NextMissionId);

/// <summary>A tactical ping dropped on the battlefield by either co-op commander.</summary>
public sealed record TacticalPingMessage(
    int SenderPlayerId,
    string SenderName,
    float X,
    float Y,
    string Kind);

public sealed record ClientCommandMessage(long ClientSeq, int TargetTickHint, ReplayCommandDto Command);

public sealed record TickFrameMessage(
    int Tick,
    ReplayCommandDto[] Commands,
    string? StateHash,
    bool Paused,
    string? PauseReason);

public sealed record PauseToggleMessage(bool RequestPause);

public sealed record ResignMessage();

public sealed record SealedTickDto(int Tick, ReplayCommandDto[] Commands);

public sealed record CatchUpSnapshotMessage(
    MatchStartMessage MatchStart,
    int CurrentTick,
    string CurrentHash,
    SealedTickDto[] History);

public sealed record DesyncReportMessage(int Tick, string LocalHash, string HostHash);

public sealed record PeerStatusMessage(
    string DeviceId,
    string DisplayName,
    int PlayerId,
    string Status,
    int? GraceSecondsRemaining);

public sealed record LobbySlotSnapshot(
    int SlotIndex,
    string Kind,
    string? PeerDeviceId,
    string DisplayName,
    string RaceId,
    int TeamId,
    string AiDifficulty,
    bool IsHost,
    bool IsReady,
    int PingMs,
    string TransportLabel,
    bool IsConnected);

public sealed record RoomSettingsSnapshot(
    string RoomId,
    string RoomSecret,
    string RoomName,
    string ScenarioId,
    string Preset,
    bool SharePeerAddresses,
    bool AiTakeoverOnDisconnect,
    int InputDelayTicks,
    bool RandomizeStartSlots,
    string? CoopMissionId = null,
    string? CoopDifficultyOverride = null,
    bool AllowAiPartner = false);

public sealed record LobbyStateSnapshot(
    RoomSettingsSnapshot Settings,
    LobbySlotSnapshot[] Slots,
    int HumanCount,
    int MaxHumans,
    string HostDeviceId,
    string HostName,
    string? InviteCode);
