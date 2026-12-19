using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;

namespace Vibecraft.Net.Transport;

/// <summary>A live, authenticated, framing-capable connection to a single peer.</summary>
public interface IPeerConnection : IAsyncDisposable
{
    string RemoteDeviceId { get; }

    PeerEndpointKind TransportKind { get; }

    string RemoteEndpointDescription { get; }

    bool IsConnected { get; }

    int LastRttMs { get; set; }

    Task SendAsync(NetEnvelope envelope, CancellationToken ct = default);

    Task<NetEnvelope?> ReceiveAsync(CancellationToken ct = default);

    Task CloseAsync(CancellationToken ct = default);
}

/// <summary>A bound listener that produces incoming authenticated connections.</summary>
public interface IPeerListener : IAsyncDisposable
{
    int BoundPort { get; }

    PeerEndpoint LocalEndpoint { get; }

    Task<IPeerConnection> AcceptAsync(CancellationToken ct = default);
}

/// <summary>A pluggable transport (real TLS/TCP or a deterministic in-memory hub).</summary>
public interface IPeerTransport
{
    Task<IPeerListener> ListenAsync(DeviceIdentity identity, int port, CancellationToken ct = default);

    Task<IPeerConnection> ConnectAsync(
        DeviceIdentity identity,
        PeerEndpoint endpoint,
        string? expectedDeviceId,
        CancellationToken ct = default);
}
