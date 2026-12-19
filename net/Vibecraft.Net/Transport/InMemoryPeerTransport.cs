using System.Collections.Concurrent;
using System.Threading.Channels;
using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;

namespace Vibecraft.Net.Transport;

/// <summary>
/// Deterministic in-memory transport used by fast unit and integration tests. It
/// preserves real <see cref="DeviceIdentity"/> verification (an expected device
/// id must match the listener's identity) and supports simulated drops.
/// </summary>
public sealed class InMemoryNetworkHub
{
    private readonly ConcurrentDictionary<int, InMemoryPeerTransport.InMemoryPeerListener> _listeners = new();
    private int _nextPort = 41000;

    public int AllocatePort()
    {
        var port = Interlocked.Increment(ref _nextPort);
        return port;
    }

    internal void Register(InMemoryPeerTransport.InMemoryPeerListener listener) =>
        _listeners[listener.BoundPort] = listener;

    internal void Unregister(int port) => _listeners.TryRemove(port, out _);

    internal bool TryGet(int port, out InMemoryPeerTransport.InMemoryPeerListener listener) =>
        _listeners.TryGetValue(port, out listener!);
}

public sealed class InMemoryPeerTransport : IPeerTransport
{
    private readonly InMemoryNetworkHub _hub;

    public InMemoryPeerTransport(InMemoryNetworkHub hub)
    {
        _hub = hub ?? throw new ArgumentNullException(nameof(hub));
    }

    public Task<IPeerListener> ListenAsync(DeviceIdentity identity, int port, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var boundPort = port == 0 ? _hub.AllocatePort() : port;
        var listener = new InMemoryPeerListener(_hub, identity, boundPort);
        _hub.Register(listener);
        return Task.FromResult<IPeerListener>(listener);
    }

    public Task<IPeerConnection> ConnectAsync(
        DeviceIdentity identity,
        PeerEndpoint endpoint,
        string? expectedDeviceId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!_hub.TryGet(endpoint.Port, out var listener) || !listener.IsOpen)
        {
            throw new IOException($"No in-memory listener on port {endpoint.Port}.");
        }

        if (!string.IsNullOrWhiteSpace(expectedDeviceId) &&
            DeviceId.TryNormalize(expectedDeviceId, out var expected) &&
            !string.Equals(expected, listener.Identity.DeviceId, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException(
                $"In-memory peer device id mismatch: expected {expected}, found {listener.Identity.DeviceId}.");
        }

        var dialerToListener = Channel.CreateUnbounded<NetEnvelope>();
        var listenerToDialer = Channel.CreateUnbounded<NetEnvelope>();
        var dialerConnection = new InMemoryPeerConnection(
            identity.DeviceId,
            listener.Identity.DeviceId,
            dialerToListener.Writer,
            listenerToDialer.Reader);
        var acceptConnection = new InMemoryPeerConnection(
            listener.Identity.DeviceId,
            identity.DeviceId,
            listenerToDialer.Writer,
            dialerToListener.Reader);
        listener.Enqueue(acceptConnection);
        return Task.FromResult<IPeerConnection>(dialerConnection);
    }

    internal sealed class InMemoryPeerListener : IPeerListener
    {
        private readonly InMemoryNetworkHub _hub;
        private readonly Channel<IPeerConnection> _pending = Channel.CreateUnbounded<IPeerConnection>();

        public InMemoryPeerListener(InMemoryNetworkHub hub, DeviceIdentity identity, int boundPort)
        {
            _hub = hub;
            Identity = identity;
            BoundPort = boundPort;
        }

        public DeviceIdentity Identity { get; }

        public int BoundPort { get; }

        public bool IsOpen { get; private set; } = true;

        public PeerEndpoint LocalEndpoint => new(PeerEndpointKind.Loopback, "mem", BoundPort);

        public void Enqueue(IPeerConnection connection) => _pending.Writer.TryWrite(connection);

        public async Task<IPeerConnection> AcceptAsync(CancellationToken ct = default)
        {
            try
            {
                return await _pending.Reader.ReadAsync(ct).ConfigureAwait(false);
            }
            catch (ChannelClosedException)
            {
                throw new IOException("In-memory listener was closed.");
            }
        }

        public ValueTask DisposeAsync()
        {
            IsOpen = false;
            _pending.Writer.TryComplete();
            _hub.Unregister(BoundPort);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class InMemoryPeerConnection : IPeerConnection
    {
        private readonly ChannelWriter<NetEnvelope> _outgoing;
        private readonly ChannelReader<NetEnvelope> _incoming;
        private volatile bool _dropped;

        public InMemoryPeerConnection(
            string localDeviceId,
            string remoteDeviceId,
            ChannelWriter<NetEnvelope> outgoing,
            ChannelReader<NetEnvelope> incoming)
        {
            LocalDeviceId = localDeviceId;
            RemoteDeviceId = remoteDeviceId;
            _outgoing = outgoing;
            _incoming = incoming;
        }

        public string LocalDeviceId { get; }

        public string RemoteDeviceId { get; }

        public PeerEndpointKind TransportKind => PeerEndpointKind.Loopback;

        public string RemoteEndpointDescription => "mem";

        public bool IsConnected => !_dropped;

        public int LastRttMs { get; set; }

        public async Task SendAsync(NetEnvelope envelope, CancellationToken ct = default)
        {
            if (_dropped)
            {
                throw new IOException("Connection was dropped.");
            }

            await _outgoing.WriteAsync(envelope, ct).ConfigureAwait(false);
        }

        public async Task<NetEnvelope?> ReceiveAsync(CancellationToken ct = default)
        {
            if (_dropped)
            {
                return null;
            }

            try
            {
                return await _incoming.ReadAsync(ct).ConfigureAwait(false);
            }
            catch (ChannelClosedException)
            {
                return null;
            }
        }

        /// <summary>Simulates a hard disconnect so the remote side observes EOF.</summary>
        public void SimulateDrop()
        {
            _dropped = true;
            _outgoing.TryComplete();
        }

        public Task CloseAsync(CancellationToken ct = default)
        {
            _dropped = true;
            _outgoing.TryComplete();
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            CloseAsync().GetAwaiter().GetResult();
            return ValueTask.CompletedTask;
        }
    }
}
