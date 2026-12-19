using Vibecraft.Net.Identity;

namespace Vibecraft.Net.Relay;

/// <summary>Wire kinds for the relay/rendezvous control protocol.</summary>
public static class RelayMessageKinds
{
    public const string RegisterHost = "relay_register_host";
    public const string Registered = "relay_registered";
    public const string Lookup = "relay_lookup";
    public const string LookupResult = "relay_lookup_result";
    public const string ListRooms = "relay_list_rooms";
    public const string RoomList = "relay_room_list";
    public const string DialTunnel = "relay_dial_tunnel";
    public const string IncomingTunnel = "relay_incoming_tunnel";
    public const string AcceptTunnel = "relay_accept_tunnel";
    public const string TunnelReady = "relay_tunnel_ready";
    public const string Error = "relay_error";
}

public sealed record RelayRegisterHost(
    string DeviceId,
    string RoomId,
    string RoomName,
    string DisplayName,
    string ScenarioId,
    int HumanCount,
    int MaxHumans,
    PeerEndpoint[] DirectEndpoints);

public sealed record RelayRegistered(string DeviceId);

public sealed record RelayLookup(string? DeviceId, string? RoomId);

public sealed record RelayPeerRecord(
    string DeviceId,
    string RoomId,
    string RoomName,
    string DisplayName,
    string ScenarioId,
    int HumanCount,
    int MaxHumans,
    PeerEndpoint[] DirectEndpoints,
    bool RelayAvailable);

public sealed record RelayLookupResult(bool Found, RelayPeerRecord? Peer);

public sealed record RelayListRooms();

public sealed record RelayRoomListing(
    string DeviceId,
    string RoomId,
    string RoomName,
    string ScenarioId,
    int HumanCount,
    int MaxHumans);

public sealed record RelayRoomList(RelayRoomListing[] Rooms);

public sealed record RelayDialTunnel(string TargetDeviceId, string CallerDeviceId, PeerEndpoint[] CallerEndpoints);

public sealed record RelayIncomingTunnel(string TunnelToken, string CallerDeviceId, PeerEndpoint[] CallerEndpoints);

public sealed record RelayAcceptTunnel(string TunnelToken);

public sealed record RelayTunnelReady(string TunnelToken);

public sealed record RelayErrorMessage(string Message);

/// <summary>Connection attempt failed across every candidate path.</summary>
public sealed class MultiplayerConnectionException : Exception
{
    public MultiplayerConnectionException(string message, IReadOnlyList<string> attempts)
        : base(message)
    {
        Attempts = attempts;
    }

    public MultiplayerConnectionException(string message, IReadOnlyList<string> attempts, Exception inner)
        : base(message, inner)
    {
        Attempts = attempts;
    }

    public IReadOnlyList<string> Attempts { get; }
}
