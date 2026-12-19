namespace Vibecraft.Net.Identity;

/// <summary>
/// A peer record shared by a room host as part of Syncthing-style connection
/// sharing. Endpoints are the verified, host-observed reachable addresses.
/// </summary>
public sealed record SharedPeerRecord(
    string DeviceId,
    string DisplayName,
    PeerEndpoint[] Endpoints,
    bool IsTrusted = false,
    bool IsIntroducer = false);
