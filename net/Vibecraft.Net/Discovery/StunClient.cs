using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Vibecraft.Net.Discovery;

/// <summary>
/// Minimal pure-.NET RFC 5389 STUN binding client used to discover the external
/// NAT-mapped address of a host. Every failure mode is non-fatal.
/// </summary>
public static class StunClient
{
    private const uint MagicCookie = 0x2112A442;
    private const ushort BindingRequest = 0x0001;
    private const ushort BindingResponse = 0x0101;
    private const ushort AttributeMappedAddress = 0x0001;
    private const ushort AttributeXorMappedAddress = 0x0020;

    public static async Task<IPEndPoint?> DiscoverPublicEndpointAsync(
        string stunHost = "stun.l.google.com",
        int stunPort = 19302,
        int timeoutMs = 1500,
        CancellationToken ct = default)
    {
        try
        {
            var transactionId = new byte[12];
            RandomNumberGenerator.Fill(transactionId);
            using var udp = new UdpClient();
            udp.Client.ReceiveTimeout = timeoutMs;
            var request = BuildBindingRequest(transactionId);
            await udp.SendAsync(request, request.Length, stunHost, stunPort).ConfigureAwait(false);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(timeoutMs);
            var result = await udp.ReceiveAsync(timeout.Token).ConfigureAwait(false);
            return TryParseBindingResponse(result.Buffer, transactionId, out var mapped) ? mapped : null;
        }
        catch
        {
            return null;
        }
    }

    public static byte[] BuildBindingRequest(ReadOnlySpan<byte> transactionId)
    {
        var request = new byte[20];
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(0, 2), BindingRequest);
        BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt32BigEndian(request.AsSpan(4, 4), MagicCookie);
        transactionId[..12].CopyTo(request.AsSpan(8, 12));
        return request;
    }

    public static bool TryParseBindingResponse(
        ReadOnlySpan<byte> response,
        ReadOnlySpan<byte> transactionId,
        out IPEndPoint? mapped)
    {
        mapped = null;
        if (response.Length < 20)
        {
            return false;
        }

        var type = BinaryPrimitives.ReadUInt16BigEndian(response[..2]);
        if (type != BindingResponse)
        {
            return false;
        }

        var length = BinaryPrimitives.ReadUInt16BigEndian(response.Slice(2, 2));
        if (BinaryPrimitives.ReadUInt32BigEndian(response.Slice(4, 4)) != MagicCookie)
        {
            return false;
        }

        if (!response.Slice(8, 12).SequenceEqual(transactionId[..12]))
        {
            return false;
        }

        var end = Math.Min(response.Length, 20 + length);
        var offset = 20;
        IPEndPoint? xorMapped = null;
        IPEndPoint? plainMapped = null;
        while (offset + 4 <= end)
        {
            var attributeType = BinaryPrimitives.ReadUInt16BigEndian(response.Slice(offset, 2));
            var attributeLength = BinaryPrimitives.ReadUInt16BigEndian(response.Slice(offset + 2, 2));
            var valueOffset = offset + 4;
            if (valueOffset + attributeLength > response.Length)
            {
                break;
            }

            var value = response.Slice(valueOffset, attributeLength);
            if (attributeType == AttributeXorMappedAddress)
            {
                xorMapped ??= ParseAddress(value, xor: true);
            }
            else if (attributeType == AttributeMappedAddress)
            {
                plainMapped ??= ParseAddress(value, xor: false);
            }

            offset = valueOffset + ((attributeLength + 3) & ~3);
        }

        mapped = xorMapped ?? plainMapped;
        return mapped is not null;
    }

    private static IPEndPoint? ParseAddress(ReadOnlySpan<byte> value, bool xor)
    {
        if (value.Length < 8)
        {
            return null;
        }

        var family = value[1];
        if (family != 0x01)
        {
            // Only IPv4 is handled by this minimal client.
            return null;
        }

        var port = (ushort)(BinaryPrimitives.ReadUInt16BigEndian(value.Slice(2, 2)) ^ (xor ? 0x2112 : 0));
        var addressBytes = value.Slice(4, 4).ToArray();
        if (xor)
        {
            var cookie = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(cookie, MagicCookie);
            for (var i = 0; i < 4; i++)
            {
                addressBytes[i] ^= cookie[i];
            }
        }

        return new IPEndPoint(new IPAddress(addressBytes), port);
    }
}
