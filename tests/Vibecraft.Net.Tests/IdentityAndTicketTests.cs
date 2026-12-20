using System.Security.Cryptography;
using Vibecraft.Net.Identity;

namespace Vibecraft.Net.Tests;

public class IdentityAndTicketTests
{
    [Fact]
    public void DeviceId_IsDeterministicAndFormatted()
    {
        var der = RandomNumberGenerator.GetBytes(64);
        var first = DeviceId.FromCertificateDer(der);
        var second = DeviceId.FromCertificateDer(der);
        Assert.Equal(first, second);

        var groups = first.Split('-');
        Assert.Equal(8, groups.Length);
        Assert.All(groups, group => Assert.Equal(7, group.Length));
        Assert.True(DeviceId.IsValid(first));
        Assert.Equal(first[..7], DeviceId.ShortId(first));
    }

    [Fact]
    public void DeviceId_RejectsTamperedCharacters()
    {
        var id = DeviceId.FromCertificateDer(RandomNumberGenerator.GetBytes(32));
        var raw = id.Replace("-", string.Empty);

        // Flip a data character inside the first chunk.
        var dataTampered = raw.ToCharArray();
        dataTampered[0] = dataTampered[0] == 'A' ? 'B' : 'A';
        Assert.False(DeviceId.IsValid(new string(dataTampered)));

        // Flip the check character after the first chunk.
        var checkTampered = raw.ToCharArray();
        checkTampered[13] = checkTampered[13] == 'A' ? 'B' : 'A';
        Assert.False(DeviceId.IsValid(new string(checkTampered)));

        // Transposition of two adjacent data characters is rejected by the Luhn salt.
        var transposed = raw.ToCharArray();
        var swapIndex = 0;
        while (swapIndex < transposed.Length - 1 && transposed[swapIndex] == transposed[swapIndex + 1])
        {
            swapIndex++;
        }

        Assert.True(swapIndex < transposed.Length - 1);
        (transposed[swapIndex], transposed[swapIndex + 1]) = (transposed[swapIndex + 1], transposed[swapIndex]);
        Assert.False(DeviceId.IsValid(new string(transposed)));
    }

    [Fact]
    public void DeviceIdentity_LoadOrCreate_PersistsAndReloads()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"vibecraft-identity-{Guid.NewGuid():N}");
        try
        {
            using var created = DeviceIdentity.LoadOrCreate(directory);
            Assert.True(File.Exists(Path.Combine(directory, "device-cert.pem")));
            Assert.True(File.Exists(Path.Combine(directory, "device-key.pem")));
            Assert.True(created.Certificate.HasPrivateKey);
            Assert.False(string.IsNullOrWhiteSpace(created.KeyPem));

            using var reloaded = DeviceIdentity.LoadOrCreate(directory);
            Assert.Equal(created.DeviceId, reloaded.DeviceId);
            Assert.True(reloaded.Certificate.HasPrivateKey);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void InviteTicket_RoundTripsThroughEncoding()
    {
        var identity = DeviceIdentity.CreateEphemeral();
        using (identity)
        {
            var ticket = new InviteTicket(
                identity.DeviceId,
                "TestHost",
                "ROOM1234",
                "SECRETTOKEN",
                "My Room",
                new[]
                {
                    new PeerEndpoint(PeerEndpointKind.LanDirect, "192.168.1.10", 27440),
                    new PeerEndpoint(PeerEndpointKind.Relay, "relay.example", 27442, "relay.example", 27442)
                },
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

            var encoded = ticket.Encode();
            Assert.StartsWith(InviteTicket.Prefix, encoded);
            Assert.True(InviteTicket.TryDecode(encoded, out var decoded, out var error), error);
            Assert.NotNull(decoded);
            Assert.Equal(identity.DeviceId, decoded!.HostDeviceId);
            Assert.Equal("ROOM1234", decoded.RoomId);
            Assert.Equal("SECRETTOKEN", decoded.RoomSecret);
            Assert.Equal(2, decoded.Endpoints.Length);
        }
    }

    [Fact]
    public void JoinTargetParser_HandlesInviteHostPortAndDeviceId()
    {
        var identity = DeviceIdentity.CreateEphemeral();
        using (identity)
        {
            var ticket = new InviteTicket(
                identity.DeviceId, "Host", "ROOM", "SECRET", "Room",
                new[] { new PeerEndpoint(PeerEndpointKind.LanDirect, "10.0.0.5", 27440) },
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            var fromInvite = JoinTargetParser.Parse(ticket.Encode());
            Assert.Equal(identity.DeviceId, fromInvite.ExpectedDeviceId);
            Assert.Equal("ROOM", fromInvite.RoomId);

            var fromHostPort = JoinTargetParser.Parse("192.168.4.4:12345");
            Assert.Null(fromHostPort.ExpectedDeviceId);
            Assert.Single(fromHostPort.DirectEndpoints);
            Assert.Equal(12345, fromHostPort.DirectEndpoints[0].Port);

            var fromDevice = JoinTargetParser.Parse($"{identity.DeviceId}@10.1.1.1:27440");
            Assert.Equal(identity.DeviceId, fromDevice.ExpectedDeviceId);
            Assert.Equal("10.1.1.1", fromDevice.DirectEndpoints[0].Host);

            var book = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vcnb-{Guid.NewGuid():N}.json"));
            book.UpsertPeer(identity.DeviceId, "Friend", new[] { new PeerEndpoint(PeerEndpointKind.LanDirect, "10.9.9.9", 27440) });
            var fromBook = JoinTargetParser.Parse(identity.ShortId, book);
            Assert.Equal(identity.DeviceId, fromBook.ExpectedDeviceId);
            Assert.True(fromBook.LookupByDeviceIdOnly);
            Assert.Contains(fromBook.DirectEndpoints, endpoint => endpoint.Host == "10.9.9.9");
        }
    }
}
