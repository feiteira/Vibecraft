using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Vibecraft.Net.Protocol;

namespace Vibecraft.Net.Relay;

/// <summary>
/// Syncthing-style TCP relay and rendezvous server. Hosts register a control
/// channel; clients look up peers and open blind byte-spliced tunnels. The relay
/// never sees decrypted gameplay: mutual TLS runs end-to-end inside the tunnel.
/// </summary>
public sealed class RelayServerCore
{
    private readonly TcpListener _listener;
    private readonly ConcurrentDictionary<string, HostRegistration> _hosts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, TunnelRequest> _tunnels = new(StringComparer.Ordinal);
    private CancellationTokenSource? _cts;
    private Task? _acceptLoop;

    public RelayServerCore(int port)
    {
        _listener = new TcpListener(IPAddress.Any, port);
    }

    public int BoundPort { get; private set; }

    public int HostCount => _hosts.Count;

    public void Start()
    {
        _listener.Start();
        BoundPort = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _cts = new CancellationTokenSource();
        _acceptLoop = AcceptLoopAsync(_cts.Token);
    }

    public async Task StopAsync()
    {
        _cts?.Cancel();
        try
        {
            _listener.Stop();
        }
        catch
        {
            // Already stopped.
        }

        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop.ConfigureAwait(false);
            }
            catch
            {
                // Ignore shutdown races.
            }
        }

        foreach (var host in _hosts.Values)
        {
            host.Dispose();
        }

        _hosts.Clear();
    }

    public IReadOnlyList<RelayRoomListing> GetRooms() =>
        _hosts.Values
            .Select(host => new RelayRoomListing(
                host.Record.DeviceId,
                host.Record.RoomId,
                host.Record.RoomName,
                host.Record.ScenarioId,
                host.Record.HumanCount,
                host.Record.MaxHumans))
            .OrderBy(room => room.RoomName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            client.NoDelay = true;
            _ = HandleConnectionAsync(client, ct);
        }
    }

    private async Task HandleConnectionAsync(TcpClient client, CancellationToken ct)
    {
        try
        {
            var stream = client.GetStream();
            var first = await FrameCodec.ReadFrameAsync(stream, ct).ConfigureAwait(false);
            if (first is null)
            {
                client.Dispose();
                return;
            }

            switch (first.Kind)
            {
                case RelayMessageKinds.RegisterHost:
                    await HandleRegisterAsync(client, stream, first.DeserializePayload<RelayRegisterHost>(), ct)
                        .ConfigureAwait(false);
                    break;
                case RelayMessageKinds.Lookup:
                    await HandleLookupAsync(client, stream, first.DeserializePayload<RelayLookup>(), ct)
                        .ConfigureAwait(false);
                    break;
                case RelayMessageKinds.ListRooms:
                    await WriteControlAsync(stream, NetEnvelope.Create(RelayMessageKinds.RoomList,
                        new RelayRoomList(GetRooms().ToArray())), ct).ConfigureAwait(false);
                    client.Dispose();
                    break;
                case RelayMessageKinds.DialTunnel:
                    await HandleDialAsync(client, stream, first.DeserializePayload<RelayDialTunnel>(), ct)
                        .ConfigureAwait(false);
                    break;
                case RelayMessageKinds.AcceptTunnel:
                    await HandleAcceptAsync(stream, first.DeserializePayload<RelayAcceptTunnel>()).ConfigureAwait(false);
                    break;
                default:
                    client.Dispose();
                    break;
            }
        }
        catch (Exception)
        {
            client.Dispose();
        }
    }

    private async Task HandleRegisterAsync(
        TcpClient client,
        Stream stream,
        RelayRegisterHost payload,
        CancellationToken ct)
    {
        if (!Identity.DeviceId.IsValid(payload.DeviceId))
        {
            await WriteControlAsync(stream, NetEnvelope.Create(RelayMessageKinds.Error,
                new RelayErrorMessage("invalid device id")), ct).ConfigureAwait(false);
            client.Dispose();
            return;
        }

        var record = new RelayPeerRecord(
            payload.DeviceId,
            payload.RoomId,
            payload.RoomName,
            payload.DisplayName,
            payload.ScenarioId,
            payload.HumanCount,
            payload.MaxHumans,
            payload.DirectEndpoints ?? Array.Empty<Identity.PeerEndpoint>(),
            RelayAvailable: true);
        var registration = new HostRegistration(record, client, stream);
        if (_hosts.TryGetValue(payload.DeviceId, out var existing))
        {
            existing.Dispose();
        }

        _hosts[payload.DeviceId] = registration;
        await WriteControlAsync(stream, NetEnvelope.Create(RelayMessageKinds.Registered,
            new RelayRegistered(payload.DeviceId)), ct).ConfigureAwait(false);

        try
        {
            while (!ct.IsCancellationRequested)
            {
                var frame = await FrameCodec.ReadFrameAsync(stream, ct).ConfigureAwait(false);
                if (frame is null)
                {
                    break;
                }
            }
        }
        catch
        {
            // Host disconnected.
        }
        finally
        {
            _hosts.TryRemove(payload.DeviceId, out _);
            registration.Dispose();
        }
    }

    private async Task HandleLookupAsync(
        TcpClient client,
        Stream stream,
        RelayLookup payload,
        CancellationToken ct)
    {
        RelayPeerRecord? found = null;
        if (!string.IsNullOrWhiteSpace(payload.DeviceId))
        {
            if (_hosts.TryGetValue(payload.DeviceId, out var host))
            {
                found = host.Record;
            }
            else
            {
                var prefix = Identity.DeviceId.ShortId(payload.DeviceId);
                found = _hosts.Values
                    .Select(host => host.Record)
                    .FirstOrDefault(record => Identity.DeviceId.MatchesPrefix(record.DeviceId, prefix));
            }
        }
        else if (!string.IsNullOrWhiteSpace(payload.RoomId))
        {
            found = _hosts.Values
                .Select(host => host.Record)
                .FirstOrDefault(record => string.Equals(record.RoomId, payload.RoomId, StringComparison.Ordinal));
        }

        await WriteControlAsync(stream, NetEnvelope.Create(RelayMessageKinds.LookupResult,
            new RelayLookupResult(found is not null, found)), ct).ConfigureAwait(false);
        client.Dispose();
    }

    private async Task HandleDialAsync(
        TcpClient client,
        Stream stream,
        RelayDialTunnel payload,
        CancellationToken ct)
    {
        if (!_hosts.TryGetValue(payload.TargetDeviceId, out var host))
        {
            await WriteControlAsync(stream, NetEnvelope.Create(RelayMessageKinds.Error,
                new RelayErrorMessage("target offline")), ct).ConfigureAwait(false);
            client.Dispose();
            return;
        }

        var token = Guid.NewGuid().ToString("N");
        var request = new TunnelRequest();
        _tunnels[token] = request;
        try
        {
            await host.WriteAsync(NetEnvelope.Create(RelayMessageKinds.IncomingTunnel,
                new RelayIncomingTunnel(token, payload.CallerDeviceId, payload.CallerEndpoints ?? Array.Empty<Identity.PeerEndpoint>())),
                ct).ConfigureAwait(false);

            var timeout = Task.Delay(TimeSpan.FromSeconds(10), ct);
            var completed = await Task.WhenAny(request.HostAccepted.Task, timeout).ConfigureAwait(false);
            if (completed != request.HostAccepted.Task || request.HostAcceptStream is null || ct.IsCancellationRequested)
            {
                await WriteControlAsync(stream, NetEnvelope.Create(RelayMessageKinds.Error,
                    new RelayErrorMessage("tunnel timed out")), ct).ConfigureAwait(false);
                client.Dispose();
                return;
            }

            await WriteControlAsync(stream, NetEnvelope.Create(RelayMessageKinds.TunnelReady,
                new RelayTunnelReady(token)), ct).ConfigureAwait(false);
            await WriteControlAsync(request.HostAcceptStream, NetEnvelope.Create(RelayMessageKinds.TunnelReady,
                new RelayTunnelReady(token)), ct).ConfigureAwait(false);

            await SpliceAsync(stream, request.HostAcceptStream, ct).ConfigureAwait(false);
            client.Dispose();
        }
        catch (Exception)
        {
            client.Dispose();
        }
        finally
        {
            _tunnels.TryRemove(token, out _);
        }
    }

    private async Task HandleAcceptAsync(Stream stream, RelayAcceptTunnel payload)
    {
        if (_tunnels.TryGetValue(payload.TunnelToken, out var request))
        {
            request.HostAcceptStream = stream;
            request.HostAccepted.TrySetResult(true);
            await Task.CompletedTask.ConfigureAwait(false);
            return;
        }

        // Unknown token; nothing to pair with.
        try
        {
            await stream.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {
            // Ignore.
        }
    }

    private static async Task SpliceAsync(Stream client, Stream host, CancellationToken ct)
    {
        try
        {
            var clientToHost = client.CopyToAsync(host, ct);
            var hostToClient = host.CopyToAsync(client, ct);
            await Task.WhenAny(clientToHost, hostToClient).ConfigureAwait(false);
        }
        catch
        {
            // Either side closing ends the tunnel.
        }
        finally
        {
            try
            {
                await client.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Ignore.
            }

            try
            {
                await host.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Ignore.
            }
        }
    }

    private static async Task WriteControlAsync(Stream stream, NetEnvelope envelope, CancellationToken ct)
    {
        await FrameCodec.WriteFrameAsync(stream, envelope, ct).ConfigureAwait(false);
    }

    private sealed class HostRegistration : IDisposable
    {
        private readonly SemaphoreSlim _writeLock = new(1, 1);

        public HostRegistration(RelayPeerRecord record, TcpClient client, Stream stream)
        {
            Record = record;
            Client = client;
            Stream = stream;
        }

        public RelayPeerRecord Record { get; }

        public TcpClient Client { get; }

        public Stream Stream { get; }

        public async Task WriteAsync(NetEnvelope envelope, CancellationToken ct)
        {
            await _writeLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await FrameCodec.WriteFrameAsync(Stream, envelope, ct).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
        }

        public void Dispose()
        {
            try
            {
                Client.Dispose();
            }
            catch
            {
                // Ignore.
            }
        }
    }

    private sealed class TunnelRequest
    {
        public TaskCompletionSource<bool> HostAccepted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Stream? HostAcceptStream { get; set; }
    }
}
