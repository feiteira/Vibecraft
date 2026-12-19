using Vibecraft.Net.Protocol;
using Vibecraft.Sim.Match;

namespace Vibecraft.Net.Session;

/// <summary>Base type for every event a session surfaces to the UI thread.</summary>
public abstract record SessionEvent;

public sealed record LobbyUpdatedEvent(RoomLobbyState Lobby) : SessionEvent;

public sealed record ChatReceivedEvent(ChatMessage Message) : SessionEvent;

public sealed record MatchStartedEvent(MatchStartMessage MatchStart, int LocalPlayerId, bool IsReconnect) : SessionEvent;

public sealed record MatchEndedEvent(MatchOutcome Outcome, int? WinnerPlayerId) : SessionEvent;

public sealed record PeerDirectoryUpdatedEvent(int PeerCount) : SessionEvent;

public sealed record PeerStatusEvent(PeerStatusMessage Status) : SessionEvent;

public sealed record DesyncDetectedEvent(int Tick, string LocalHash, string HostHash) : SessionEvent;

public sealed record PeerJoinedEvent(string DeviceId, string DisplayName, int PlayerId) : SessionEvent;

public sealed record PeerLeftEvent(string DeviceId, int PlayerId) : SessionEvent;

public sealed record ErrorEvent(string Message) : SessionEvent;

public sealed record KickedEvent(string Reason) : SessionEvent;

public sealed record HostStoppedEvent : SessionEvent;

public sealed record CoopProgressSyncedEvent(CoopProgressSyncMessage Progress) : SessionEvent;

public sealed record CoopMissionCompletedEvent(CoopMissionResultMessage Result) : SessionEvent;

public sealed record TacticalPingReceivedEvent(TacticalPingMessage Ping) : SessionEvent;
