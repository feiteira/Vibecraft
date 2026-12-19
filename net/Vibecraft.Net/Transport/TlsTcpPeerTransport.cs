using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Vibecraft.Net.Identity;

namespace Vibecraft.Net.Transport;

/// <summary>
/// Real TCP transport secured with mutual TLS 1.2/1.3. Both sides authenticate
/// by computing the remote peer's <see cref="DeviceId"/> from the presented
/// certificate and pinning it against the expected id, so no CA is trusted.
/// </summary>
public sealed class TlsTcpPeerTransport : IPeerTransport
{
    private static readonly SslProtocols Protocols = SslProtocols.Tls12 | SslProtocols.Tls13;

    public Task<IPeerListener> ListenAsync(DeviceIdentity identity, int port, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var listener = new TcpListener(IPAddress.Any, port);
        listener.Start();
        return Task.FromResult<IPeerListener>(new TlsTcpPeerListener(listener, identity));
    }

    public async Task<IPeerConnection> ConnectAsync(
        DeviceIdentity identity,
        PeerEndpoint endpoint,
        string? expectedDeviceId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(endpoint);
        var client = new TcpClient { NoDelay = true };
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
            linked.CancelAfter(TimeSpan.FromMilliseconds(5000));
            await client.ConnectAsync(endpoint.Host, endpoint.Port, linked.Token).ConfigureAwait(false);
            var stream = client.GetStream();
            var ssl = await AuthenticateClientStreamAsync(stream, identity, expectedDeviceId, ct).ConfigureAwait(false);
            var remoteId = RemoteDeviceIdOf(ssl);
            return new FramedPeerConnection(ssl, remoteId, endpoint.Kind, endpoint.ToDisplayString(), client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public static async Task<SslStream> AuthenticateClientStreamAsync(
        Stream inner,
        DeviceIdentity identity,
        string? expectedDeviceId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(identity);
        string? expected = null;
        if (!string.IsNullOrWhiteSpace(expectedDeviceId) &&
            DeviceId.TryNormalize(expectedDeviceId, out var normalized))
        {
            expected = normalized;
        }

        var ssl = new SslStream(inner, leaveInnerStreamOpen: false, (_, certificate, _, _) =>
        {
            if (certificate is null)
            {
                return false;
            }

            try
            {
                var deviceId = DeviceIdentity.ComputeDeviceId(ToCertificate2(certificate));
                if (!DeviceId.IsValid(deviceId))
                {
                    return false;
                }

                return expected is null || string.Equals(deviceId, expected, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        });

        var options = new SslClientAuthenticationOptions
        {
            TargetHost = expected ?? "vibecraft-peer",
            ClientCertificates = new X509CertificateCollection { identity.Certificate },
            EnabledSslProtocols = Protocols,
            CertificateRevocationCheckMode = X509RevocationMode.NoCheck
        };
        await ssl.AuthenticateAsClientAsync(options, ct).ConfigureAwait(false);
        return ssl;
    }

    public static async Task<SslStream> AuthenticateServerStreamAsync(
        Stream inner,
        DeviceIdentity identity,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(identity);
        var ssl = new SslStream(inner, leaveInnerStreamOpen: false, (_, certificate, _, _) =>
        {
            if (certificate is null)
            {
                return false;
            }

            try
            {
                return DeviceId.IsValid(DeviceIdentity.ComputeDeviceId(ToCertificate2(certificate)));
            }
            catch
            {
                return false;
            }
        });

        var options = new SslServerAuthenticationOptions
        {
            ServerCertificate = identity.Certificate,
            ClientCertificateRequired = true,
            EnabledSslProtocols = Protocols,
            CertificateRevocationCheckMode = X509RevocationMode.NoCheck
        };
        await ssl.AuthenticateAsServerAsync(options, ct).ConfigureAwait(false);
        return ssl;
    }

    internal static string RemoteDeviceIdOf(SslStream ssl)
    {
        var certificate = ssl.RemoteCertificate
            ?? throw new AuthenticationException("Peer did not present a certificate.");
        return DeviceIdentity.ComputeDeviceId(ToCertificate2(certificate));
    }

    private static X509Certificate2 ToCertificate2(X509Certificate certificate) =>
        certificate as X509Certificate2 ?? new X509Certificate2(certificate);

    private sealed class TlsTcpPeerListener : IPeerListener
    {
        private readonly TcpListener _listener;
        private readonly DeviceIdentity _identity;

        public TlsTcpPeerListener(TcpListener listener, DeviceIdentity identity)
        {
            _listener = listener;
            _identity = identity;
            BoundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public int BoundPort { get; }

        public PeerEndpoint LocalEndpoint =>
            new(PeerEndpointKind.WanDirect, "0.0.0.0", BoundPort);

        public async Task<IPeerConnection> AcceptAsync(CancellationToken ct = default)
        {
            var client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            client.NoDelay = true;
            try
            {
                var stream = client.GetStream();
                var ssl = await AuthenticateServerStreamAsync(stream, _identity, ct).ConfigureAwait(false);
                var remoteId = RemoteDeviceIdOf(ssl);
                var description = client.Client.RemoteEndPoint?.ToString() ?? "tcp";
                return new FramedPeerConnection(ssl, remoteId, PeerEndpointKind.LanDirect, description, client);
            }
            catch
            {
                client.Dispose();
                throw;
            }
        }

        public ValueTask DisposeAsync()
        {
            try
            {
                _listener.Stop();
            }
            catch
            {
                // Already stopped.
            }

            return ValueTask.CompletedTask;
        }
    }
}
