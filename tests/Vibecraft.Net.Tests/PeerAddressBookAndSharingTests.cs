using Vibecraft.Net.Identity;
using Vibecraft.Net.Session;

namespace Vibecraft.Net.Tests;

public class PeerAddressBookAndSharingTests
{
    [Fact]
    public void PeerAddressBook_SavesAndReloads()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft-peers-{Guid.NewGuid():N}.json");
        try
        {
            var a = DeviceIdentity.CreateEphemeral();
            var b = DeviceIdentity.CreateEphemeral();
            using (a)
            using (b)
            {
                var book = new PeerAddressBook(path);
                book.UpsertPeer(a.DeviceId, "Alice", new[] { new PeerEndpoint(PeerEndpointKind.LanDirect, "10.0.0.1", 27440) });
                book.UpsertPeer(b.DeviceId, "Bob", new[] { new PeerEndpoint(PeerEndpointKind.WanDirect, "1.2.3.4", 27440) });
                book.Save();

                var reloaded = PeerAddressBook.Load(path);
                Assert.Equal(2, reloaded.Count);
                Assert.True(reloaded.TryGetPeer(a.DeviceId, out var entry));
                Assert.Equal("Alice", entry.DisplayName);
                Assert.True(reloaded.TryGetPeer(DeviceId.ShortId(b.DeviceId), out var byPrefix));
                Assert.Equal(b.DeviceId, byPrefix.DeviceId);
            }
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void PeerAddressBook_DeduplicatesAndSortsEndpoints()
    {
        var identity = DeviceIdentity.CreateEphemeral();
        using (identity)
        {
            var book = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vcnb-{Guid.NewGuid():N}.json"));
            book.UpsertPeer(identity.DeviceId, "Peer", new[]
            {
                new PeerEndpoint(PeerEndpointKind.Relay, "relay", 27442, "relay", 27442),
                new PeerEndpoint(PeerEndpointKind.WanDirect, "1.1.1.1", 27440),
                new PeerEndpoint(PeerEndpointKind.LanDirect, "10.0.0.1", 27440),
                new PeerEndpoint(PeerEndpointKind.LanDirect, "10.0.0.1", 27440)
            });

            Assert.True(book.TryGetPeer(identity.DeviceId, out var entry));
            Assert.Equal(3, entry.Endpoints.Count);
            Assert.Equal(PeerEndpointKind.LanDirect, entry.Endpoints[0].Kind);
            Assert.Equal(PeerEndpointKind.WanDirect, entry.Endpoints[1].Kind);
            Assert.Equal(PeerEndpointKind.Relay, entry.Endpoints[2].Kind);
        }
    }

    [Fact]
    public void PeerDirectory_MergeSharesIntroducedPeers()
    {
        var host = DeviceIdentity.CreateEphemeral();
        var peerB = DeviceIdentity.CreateEphemeral();
        var peerC = DeviceIdentity.CreateEphemeral();
        var local = DeviceIdentity.CreateEphemeral();
        using (host)
        using (peerB)
        using (peerC)
        using (local)
        {
            var book = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vcnb-{Guid.NewGuid():N}.json"));
            var merged = book.MergeDirectory(host.DeviceId, new[]
            {
                new SharedPeerRecord(peerB.DeviceId, "B", new[] { new PeerEndpoint(PeerEndpointKind.LanDirect, "10.0.0.2", 27440) }),
                new SharedPeerRecord(peerC.DeviceId, "C", new[] { new PeerEndpoint(PeerEndpointKind.LanDirect, "10.0.0.3", 27440) }),
                new SharedPeerRecord(local.DeviceId, "Self", Array.Empty<PeerEndpoint>())
            }, local.DeviceId);

            Assert.Equal(2, merged);
            Assert.True(book.TryGetPeer(peerB.DeviceId, out var entry));
            Assert.Equal(host.DeviceId, entry.IntroducedByDeviceId);
            Assert.False(book.TryGetPeer(local.DeviceId, out _));
        }
    }

    [Fact]
    public async Task IntroducerSharing_PropagatesPeersBetweenClients()
    {
        await using var harness = await MultiplayerTestHarness.CreateAsync(LobbyPresetKind.PvpFfa, clientCount: 2);
        var firstDevice = harness.ClientIdentities[0].DeviceId;
        var secondDevice = harness.ClientIdentities[1].DeviceId;

        // The host shares its verified roster: each client learns about the other and persists it.
        await NetTestData.WaitUntilAsync(
            () => harness.ClientAddressBooks[0].TryGetPeer(secondDevice, out _) &&
                  harness.ClientAddressBooks[1].TryGetPeer(firstDevice, out _),
            timeoutMs: 4000);
    }
}
