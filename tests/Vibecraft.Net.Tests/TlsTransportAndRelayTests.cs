using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Net.Relay;
using Vibecraft.Net.Transport;

namespace Vibecraft.Net.Tests;

public class TlsTransportAndRelayTests
{
    [Fact]
    public async Task TlsTransport_MutualTlsSucceedsAndPinsDeviceId()
    {
        using var serverId = DeviceIdentity.CreateEphemeral();
        using var clientId = DeviceIdentity.CreateEphemeral();
        var transport = new TlsTcpPeerTransport();
        await using var listener = await transport.ListenAsync(serverId, 0);

        var acceptTask = listener.AcceptAsync();
        await using var clientConnection = await transport.ConnectAsync(
            clientId,
            new PeerEndpoint(PeerEndpointKind.Loopback, "127.0.0.1", listener.BoundPort),
            serverId.DeviceId);
        await using var serverConnection = await acceptTask;

        Assert.Equal(serverId.DeviceId, clientConnection.RemoteDeviceId);
        Assert.Equal(clientId.DeviceId, serverConnection.RemoteDeviceId);

        await clientConnection.SendAsync(NetEnvelope.Create(NetMessageKinds.Ping, new PingMessage(123)));
        var received = await serverConnection.ReceiveAsync();
        Assert.NotNull(received);
        Assert.Equal(NetMessageKinds.Ping, received!.Kind);
        Assert.Equal(123, received.DeserializePayload<PingMessage>().SentUnixMs);
    }

    [Fact]
    public async Task TlsTransport_RejectsMismatchedExpectedDeviceId()
    {
        using var serverId = DeviceIdentity.CreateEphemeral();
        using var clientId = DeviceIdentity.CreateEphemeral();
        using var attacker = DeviceIdentity.CreateEphemeral();
        var transport = new TlsTcpPeerTransport();
        await using var listener = await transport.ListenAsync(serverId, 0);

        _ = listener.AcceptAsync().ContinueWith(_ => { }, TaskScheduler.Default);

        await Assert.ThrowsAnyAsync<Exception>(async () =>
            await transport.ConnectAsync(
                clientId,
                new PeerEndpoint(PeerEndpointKind.Loopback, "127.0.0.1", listener.BoundPort),
                attacker.DeviceId));
    }

    [Fact]
    public async Task Relay_EndToEndTunnelCarriesMutualTls()
    {
        var server = new RelayServerCore(0);
        server.Start();
        try
        {
            await using var host = new RelayEchoHost();
            await host.StartAsync(server);

            using var clientId = DeviceIdentity.CreateEphemeral();
            await using var relay = new RelayClient("127.0.0.1", server.BoundPort);
            await using var connection = await relay.ConnectThroughRelayAsync(
                clientId,
                host.Identity.DeviceId,
                clientId.DeviceId,
                host.Identity.DeviceId);

            Assert.Equal(host.Identity.DeviceId, connection.RemoteDeviceId);
            Assert.Equal(PeerEndpointKind.Relay, connection.TransportKind);

            await connection.SendAsync(NetEnvelope.Create(NetMessageKinds.Ping, new PingMessage(77)));
            var response = await connection.ReceiveAsync();
            Assert.NotNull(response);
            Assert.Equal(NetMessageKinds.Pong, response!.Kind);
            Assert.Equal(77, response.DeserializePayload<PongMessage>().EchoUnixMs);
        }
        finally
        {
            await server.StopAsync();
        }
    }

    [Fact]
    public async Task MultiPathDialer_FallsBackToRelayWhenDirectFails()
    {
        var server = new RelayServerCore(0);
        server.Start();
        try
        {
            await using var host = new RelayEchoHost();
            await host.StartAsync(server);

            using var clientId = DeviceIdentity.CreateEphemeral();
            await using var relay = new RelayClient("127.0.0.1", server.BoundPort);
            var endpoints = new[]
            {
                new PeerEndpoint(PeerEndpointKind.LanDirect, "127.0.0.1", 1),
                new PeerEndpoint(PeerEndpointKind.Relay, "127.0.0.1", server.BoundPort, "127.0.0.1", server.BoundPort)
            };

            await using var connection = await MultiPathDialer.DialAsync(
                clientId,
                new TlsTcpPeerTransport(),
                relay,
                host.Identity.DeviceId,
                endpoints);

            Assert.Equal(PeerEndpointKind.Relay, connection.TransportKind);
            await connection.SendAsync(NetEnvelope.Create(NetMessageKinds.Ping, new PingMessage(9)));
            var response = await connection.ReceiveAsync();
            Assert.Equal(NetMessageKinds.Pong, response!.Kind);
        }
        finally
        {
            await server.StopAsync();
        }
    }

    private sealed class RelayEchoHost : IAsyncDisposable
    {
        private RelayClient? _relay;

        public DeviceIdentity Identity { get; } = DeviceIdentity.CreateEphemeral();

        public async Task StartAsync(RelayServerCore server)
        {
            _relay = new RelayClient("127.0.0.1", server.BoundPort);
            _relay.OnIncomingTunnel = async (tunnel, ct) =>
            {
                try
                {
                    var connection = await _relay!.AcceptTunnelAsync(Identity, tunnel.TunnelToken, ct);
                    _ = EchoLoopAsync(connection);
                }
                catch
                {
                    // Tunnel failed; ignore.
                }
            };
            await _relay.RegisterHostAsync(Identity, new RelayRegisterHost(
                Identity.DeviceId, "room", "Room", "Host", "scenario", 0, 8, Array.Empty<PeerEndpoint>()));
        }

        private static async Task EchoLoopAsync(IPeerConnection connection)
        {
            try
            {
                while (true)
                {
                    var envelope = await connection.ReceiveAsync();
                    if (envelope is null)
                    {
                        break;
                    }

                    if (envelope.Kind == NetMessageKinds.Ping)
                    {
                        await connection.SendAsync(NetEnvelope.Create(NetMessageKinds.Pong,
                            new PongMessage(envelope.DeserializePayload<PingMessage>().SentUnixMs)));
                    }
                }
            }
            catch
            {
                // Peer closed.
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_relay is not null)
            {
                await _relay.DisposeAsync();
            }

            Identity.Dispose();
        }
    }
}
