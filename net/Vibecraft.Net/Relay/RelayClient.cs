using System.Net.Sockets;
using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Net.Transport;

namespace Vibecraft.Net.Relay;

/// <summary>
/// Client half of the relay protocol. It can register a host control channel,
/// look up peers and open end-to-end mutual-TLS tunnels through the relay.
/// </summary>
public sealed class RelayClient : IAsyncDisposable
{
    private readonly string _relayHost;
    private readonly int _relayPort;
    private TcpClient? _controlClient;
    private Stream? _controlStream;
    private CancellationTokenSource? _cts;
    private Task? _controlLoop;

    public RelayClient(string relayHost, int relayPort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relayHost);
        _relayHost = relayHost;
        _relayPort = relayPort;
    }

    public string RelayHost => _relayHost;

    public int RelayPort => _relayPort;

    public bool IsRegistered { get; private set; }

    /// <summary>Invoked for every relay tunnel the server asks this host to accept.</summary>
    public Func<RelayIncomingTunnel, CancellationToken, Task>? OnIncomingTunnel { get; set; }

    public async Task RegisterHostAsync(DeviceIdentity identity, RelayRegisterHost record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        await StopAsync().ConfigureAwait(false);
        var client = await ConnectAsync(ct).ConfigureAwait(false);
        _controlClient = client;
        _controlStream = client.GetStream();
        await FrameCodec.WriteFrameAsync(_controlStream, NetEnvelope.Create(RelayMessageKinds.RegisterHost, record), ct)
            .ConfigureAwait(false);
        var response = await FrameCodec.ReadFrameAsync(_controlStream, ct).ConfigureAwait(false);
        if (response is null || response.Kind != RelayMessageKinds.Registered)
        {
            client.Dispose();
            _controlClient = null;
            _controlStream = null;
            throw new IOException("Relay server did not acknowledge host registration.");
        }

        IsRegistered = true;
        _cts = new CancellationTokenSource();
        _controlLoop = ControlLoopAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        _cts?.Cancel();
        if (_controlLoop is not null)
        {
            try
            {
                await _controlLoop.ConfigureAwait(false);
            }
            catch
            {
                // Ignore.
            }
        }

        _controlClient?.Dispose();
        _controlClient = null;
        _controlStream = null;
        IsRegistered = false;
    }

    public async Task<RelayLookupResult> LookupAsync(string? deviceId, string? roomId, CancellationToken ct = default)
    {
        using var client = await ConnectAsync(ct).ConfigureAwait(false);
        var stream = client.GetStream();
        await FrameCodec.WriteFrameAsync(stream, NetEnvelope.Create(RelayMessageKinds.Lookup, new RelayLookup(deviceId, roomId)), ct)
            .ConfigureAwait(false);
        var response = await FrameCodec.ReadFrameAsync(stream, ct).ConfigureAwait(false)
            ?? throw new IOException("Relay server closed during lookup.");
        return response.Kind == RelayMessageKinds.LookupResult
            ? response.DeserializePayload<RelayLookupResult>()
            : throw new IOException($"Unexpected relay response '{response.Kind}'.");
    }

    public async Task<RelayRoomList> ListRoomsAsync(CancellationToken ct = default)
    {
        using var client = await ConnectAsync(ct).ConfigureAwait(false);
        var stream = client.GetStream();
        await FrameCodec.WriteFrameAsync(stream, NetEnvelope.Create(RelayMessageKinds.ListRooms, new RelayListRooms()), ct)
            .ConfigureAwait(false);
        var response = await FrameCodec.ReadFrameAsync(stream, ct).ConfigureAwait(false)
            ?? throw new IOException("Relay server closed during room list.");
        return response.Kind == RelayMessageKinds.RoomList
            ? response.DeserializePayload<RelayRoomList>()
            : throw new IOException($"Unexpected relay response '{response.Kind}'.");
    }

    public async Task<IPeerConnection> ConnectThroughRelayAsync(
        DeviceIdentity identity,
        string targetDeviceId,
        string callerDeviceId,
        string? expectedDeviceId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var client = await ConnectAsync(ct).ConfigureAwait(false);
        try
        {
            var stream = client.GetStream();
            await FrameCodec.WriteFrameAsync(
                stream,
                NetEnvelope.Create(RelayMessageKinds.DialTunnel,
                    new RelayDialTunnel(targetDeviceId, callerDeviceId, Array.Empty<PeerEndpoint>())),
                ct).ConfigureAwait(false);
            var response = await FrameCodec.ReadFrameAsync(stream, ct).ConfigureAwait(false)
                ?? throw new IOException("Relay server closed during dial.");
            if (response.Kind == RelayMessageKinds.Error)
            {
                throw new IOException(response.DeserializePayload<RelayErrorMessage>().Message);
            }

            if (response.Kind != RelayMessageKinds.TunnelReady)
            {
                throw new IOException($"Unexpected relay response '{response.Kind}'.");
            }

            var ssl = await TlsTcpPeerTransport.AuthenticateClientStreamAsync(stream, identity, expectedDeviceId, ct)
                .ConfigureAwait(false);
            var remoteId = TlsTcpPeerTransport.RemoteDeviceIdOf(ssl);
            return new FramedPeerConnection(ssl, remoteId, PeerEndpointKind.Relay, $"relay://{_relayHost}:{_relayPort}", client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async Task<IPeerConnection> AcceptTunnelAsync(
        DeviceIdentity identity,
        string token,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var client = await ConnectAsync(ct).ConfigureAwait(false);
        try
        {
            var stream = client.GetStream();
            await FrameCodec.WriteFrameAsync(stream, NetEnvelope.Create(RelayMessageKinds.AcceptTunnel, new RelayAcceptTunnel(token)), ct)
                .ConfigureAwait(false);
            var response = await FrameCodec.ReadFrameAsync(stream, ct).ConfigureAwait(false)
                ?? throw new IOException("Relay server closed during tunnel accept.");
            if (response.Kind != RelayMessageKinds.TunnelReady)
            {
                throw new IOException($"Unexpected relay response '{response.Kind}'.");
            }

            var ssl = await TlsTcpPeerTransport.AuthenticateServerStreamAsync(stream, identity, ct).ConfigureAwait(false);
            var remoteId = TlsTcpPeerTransport.RemoteDeviceIdOf(ssl);
            return new FramedPeerConnection(ssl, remoteId, PeerEndpointKind.Relay, $"relay://{_relayHost}:{_relayPort}", client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private async Task ControlLoopAsync(CancellationToken ct)
    {
        var stream = _controlStream;
        if (stream is null)
        {
            return;
        }

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var frame = await FrameCodec.ReadFrameAsync(stream, ct).ConfigureAwait(false);
                if (frame is null)
                {
                    break;
                }

                if (frame.Kind == RelayMessageKinds.IncomingTunnel && OnIncomingTunnel is not null)
                {
                    var payload = frame.DeserializePayload<RelayIncomingTunnel>();
                    _ = OnIncomingTunnel(payload, ct);
                }
            }
        }
        catch
        {
            // Control channel closed.
        }
        finally
        {
            IsRegistered = false;
        }
    }

    private static async Task<TcpClient> ConnectAsync(string host, int port, CancellationToken ct)
    {
        var client = new TcpClient { NoDelay = true };
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromMilliseconds(5000));
        await client.ConnectAsync(host, port, linked.Token).ConfigureAwait(false);
        return client;
    }

    private Task<TcpClient> ConnectAsync(CancellationToken ct) => ConnectAsync(_relayHost, _relayPort, ct);

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);
}
