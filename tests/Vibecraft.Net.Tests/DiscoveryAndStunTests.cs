using System.Buffers.Binary;
using System.Net;
using Vibecraft.Net.Discovery;
using Vibecraft.Net.Identity;

namespace Vibecraft.Net.Tests;

public class DiscoveryAndStunTests
{
    [Fact]
    public void LanBeacon_RoundTripsAndExpires()
    {
        var identity = DeviceIdentity.CreateEphemeral();
        using (identity)
        {
            var beacon = new LanBeacon
            {
                DeviceId = identity.DeviceId,
                DisplayName = "Host",
                RoomId = "ROOM",
                RoomName = "Room",
                ScenarioId = "hearthline_crossing",
                ModeSummary = "PvpOneVsOne",
                HumanCount = 1,
                MaxHumans = 8,
                TotalSlots = 2,
                ListenPort = 27440,
                TimestampUnixMs = 1_000_000
            };
            var json = LanBeacon.Serialize(beacon);
            Assert.True(LanBeacon.TryParse(json, out var parsed));
            Assert.Equal(identity.DeviceId, parsed!.DeviceId);
            Assert.Equal(27440, parsed.ListenPort);
            Assert.False(parsed.IsExpired(1_000_500));
            Assert.True(parsed.IsExpired(1_020_000));

            Assert.False(LanBeacon.TryParse("not json", out _));
        }
    }

    [Fact]
    public void StunClient_ParsesXorMappedAddress()
    {
        var transactionId = new byte[12];
        for (var i = 0; i < 12; i++)
        {
            transactionId[i] = (byte)(i + 1);
        }

        var response = BuildResponse(transactionId, 0x0020, IPAddress.Parse("203.0.113.5"), 54321, xor: true);
        Assert.True(StunClient.TryParseBindingResponse(response, transactionId, out var mapped));
        Assert.NotNull(mapped);
        Assert.Equal("203.0.113.5", mapped!.Address.ToString());
        Assert.Equal(54321, mapped.Port);
    }

    [Fact]
    public void StunClient_ParsesPlainMappedAddress()
    {
        var transactionId = new byte[12];
        var response = BuildResponse(transactionId, 0x0001, IPAddress.Parse("198.51.100.7"), 1234, xor: false);
        Assert.True(StunClient.TryParseBindingResponse(response, transactionId, out var mapped));
        Assert.Equal("198.51.100.7", mapped!.Address.ToString());
        Assert.Equal(1234, mapped.Port);
    }

    [Fact]
    public void StunClient_RejectsMismatchedTransactionId()
    {
        var transactionId = new byte[12];
        var response = BuildResponse(transactionId, 0x0020, IPAddress.Parse("203.0.113.5"), 54321, xor: true);
        var other = new byte[12];
        other[0] = 99;
        Assert.False(StunClient.TryParseBindingResponse(response, other, out _));
    }

    private static byte[] BuildResponse(byte[] transactionId, ushort attributeType, IPAddress address, int port, bool xor)
    {
        var value = new byte[8];
        value[0] = 0;
        value[1] = 0x01;
        var encodedPort = (ushort)(port ^ (xor ? 0x2112 : 0));
        BinaryPrimitives.WriteUInt16BigEndian(value.AsSpan(2, 2), encodedPort);
        var addressBytes = address.GetAddressBytes();
        if (xor)
        {
            var cookie = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(cookie, 0x2112A442);
            for (var i = 0; i < 4; i++)
            {
                addressBytes[i] ^= cookie[i];
            }
        }

        addressBytes.CopyTo(value, 4);

        var response = new byte[20 + 4 + 8];
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(0, 2), 0x0101);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(2, 2), 12);
        BinaryPrimitives.WriteUInt32BigEndian(response.AsSpan(4, 4), 0x2112A442);
        transactionId.CopyTo(response, 8);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(20, 2), attributeType);
        BinaryPrimitives.WriteUInt16BigEndian(response.AsSpan(22, 2), 8);
        value.CopyTo(response, 24);
        return response;
    }
}
