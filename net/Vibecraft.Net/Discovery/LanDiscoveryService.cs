using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Vibecraft.Net.Protocol;

namespace Vibecraft.Net.Discovery;

/// <summary>
/// UDP multicast + broadcast LAN discovery. Hosts announce open rooms every two
/// seconds; clients discover rooms on the LAN or a VPN mesh automatically.
/// </summary>
public sealed class LanDiscoveryService : IDisposable
{
    private readonly int _port;
    private readonly int _announceIntervalMs;
    private readonly ConcurrentDictionary<string, LanBeacon> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _cts;
    private UdpClient? _listener;
    private UdpClient? _announcer;
    private Task? _listenLoop;
    private Task? _announceLoop;
    private string _localDeviceId = string.Empty;

    public LanDiscoveryService(int port = NetConstants.DefaultDiscoveryPort, int announceIntervalMs = 2000)
    {
        _port = port;
        _announceIntervalMs = announceIntervalMs;
    }

    public int Port => _port;

    public bool IsListening { get; private set; }

    public bool IsAnnouncing { get; private set; }

    public event Action? RoomsChanged;

    public void Start(string localDeviceId, Func<LanBeacon> beaconFactory)
    {
        StartListener(localDeviceId);
        StartAnnouncer(beaconFactory);
    }

    public void StartListener(string localDeviceId)
    {
        _localDeviceId = localDeviceId;
        _cts ??= new CancellationTokenSource();
        if (IsListening)
        {
            return;
        }

        try
        {
            var listener = new UdpClient();
            listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Client.Bind(new IPEndPoint(IPAddress.Any, _port));
            try
            {
                listener.JoinMulticastGroup(IPAddress.Parse(NetConstants.MulticastGroup));
            }
            catch
            {
                // Some restricted networks forbid multicast; broadcast still works.
            }

            _listener = listener;
            IsListening = true;
            _listenLoop = ListenLoopAsync(listener, _cts.Token);
        }
        catch
        {
            _listener = null;
            IsListening = false;
        }
    }

    public void StartAnnouncer(Func<LanBeacon> beaconFactory)
    {
        ArgumentNullException.ThrowIfNull(beaconFactory);
        _cts ??= new CancellationTokenSource();
        if (IsAnnouncing)
        {
            return;
        }

        try
        {
            var announcer = new UdpClient { EnableBroadcast = true };
            announcer.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            try
            {
                announcer.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 4);
            }
            catch
            {
                // Optional.
            }

            announcer.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
            _announcer = announcer;
            IsAnnouncing = true;
            _announceLoop = AnnounceLoopAsync(announcer, beaconFactory, _cts.Token);
        }
        catch
        {
            _announcer = null;
            IsAnnouncing = false;
        }
    }

    public IReadOnlyList<LanBeacon> GetDiscoveredRooms()
    {
        PruneExpired();
        return _rooms.Values
            .OrderBy(beacon => beacon.RoomName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(beacon => beacon.DeviceId, StringComparer.Ordinal)
            .ToArray();
    }

    public void Stop()
    {
        _cts?.Cancel();
        try
        {
            _listener?.Dispose();
        }
        catch
        {
            // Ignore.
        }

        try
        {
            _announcer?.Dispose();
        }
        catch
        {
            // Ignore.
        }

        _listener = null;
        _announcer = null;
        IsListening = false;
        IsAnnouncing = false;
    }

    private void PruneExpired()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var pair in _rooms.ToArray())
        {
            if (pair.Value.IsExpired(now))
            {
                _rooms.TryRemove(pair.Key, out _);
            }
        }
    }

    private async Task ListenLoopAsync(UdpClient listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var result = await listener.ReceiveAsync(ct).ConfigureAwait(false);
                var text = Encoding.UTF8.GetString(result.Buffer);
                if (!LanBeacon.TryParse(text, out var beacon) || beacon is null)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(_localDeviceId) &&
                    string.Equals(beacon.DeviceId, _localDeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var observed = beacon with { SourceAddress = result.RemoteEndPoint.Address.ToString() };
                _rooms[beacon.DeviceId] = observed;
                RoomsChanged?.Invoke();
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                // Transient receive error; keep listening.
            }
        }
    }

    private async Task AnnounceLoopAsync(UdpClient announcer, Func<LanBeacon> beaconFactory, CancellationToken ct)
    {
        var groupEndpoint = new IPEndPoint(IPAddress.Parse(NetConstants.MulticastGroup), _port);
        var broadcastEndpoint = new IPEndPoint(IPAddress.Broadcast, _port);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var bytes = Encoding.UTF8.GetBytes(LanBeacon.Serialize(beaconFactory()));
                try
                {
                    await announcer.SendAsync(bytes, bytes.Length, groupEndpoint).ConfigureAwait(false);
                }
                catch
                {
                    // Multicast may be unavailable.
                }

                try
                {
                    await announcer.SendAsync(bytes, bytes.Length, broadcastEndpoint).ConfigureAwait(false);
                }
                catch
                {
                    // Broadcast may be unavailable.
                }

                await Task.Delay(_announceIntervalMs, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Keep announcing; transient errors are non-fatal.
                try
                {
                    await Task.Delay(_announceIntervalMs, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    public void Dispose() => Stop();
}
