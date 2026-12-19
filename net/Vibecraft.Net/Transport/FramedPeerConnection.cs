using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;

namespace Vibecraft.Net.Transport;

/// <summary>
/// Wraps any <see cref="Stream"/> in the length-prefixed frame protocol. Sends
/// are strictly serialized so concurrent pings, ticks and chat cannot interleave
/// on the wire.
/// </summary>
public sealed class FramedPeerConnection : IPeerConnection
{
    private readonly Stream _stream;
    private readonly IDisposable? _owner;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly object _stateGate = new();
    private bool _closed;

    public FramedPeerConnection(
        Stream stream,
        string remoteDeviceId,
        PeerEndpointKind transportKind,
        string remoteEndpointDescription,
        IDisposable? owner = null)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        RemoteDeviceId = remoteDeviceId;
        TransportKind = transportKind;
        RemoteEndpointDescription = remoteEndpointDescription;
        _owner = owner;
    }

    public string RemoteDeviceId { get; }

    public PeerEndpointKind TransportKind { get; }

    public string RemoteEndpointDescription { get; }

    public bool IsConnected
    {
        get
        {
            lock (_stateGate)
            {
                return !_closed;
            }
        }
    }

    public int LastRttMs { get; set; }

    public async Task SendAsync(NetEnvelope envelope, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        await _sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await FrameCodec.WriteFrameAsync(_stream, envelope, ct).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public Task<NetEnvelope?> ReceiveAsync(CancellationToken ct = default) =>
        FrameCodec.ReadFrameAsync(_stream, ct);

    public async Task CloseAsync(CancellationToken ct = default)
    {
        lock (_stateGate)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
        }

        try
        {
            await _stream.FlushAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            // The peer may already be gone.
        }

        try
        {
            await _stream.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {
            // Ignore shutdown races.
        }

        _owner?.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync().ConfigureAwait(false);
        _sendLock.Dispose();
    }
}
