using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace Vibecraft.Net.Protocol;

/// <summary>
/// Length-prefixed frame codec with an optional GZip compression flag.
/// Header layout: [4-byte big-endian payload length][1-byte flags].
/// </summary>
public static class FrameCodec
{
    public const byte FlagRaw = 0x00;
    public const byte FlagGzip = 0x01;
    public const int HeaderSize = 5;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public static async Task WriteFrameAsync(Stream stream, NetEnvelope envelope, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(envelope);
        var json = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
        byte[] payload;
        byte flags;
        if (json.Length > NetConstants.CompressionThresholdBytes)
        {
            payload = Compress(json);
            flags = FlagGzip;
        }
        else
        {
            payload = json;
            flags = FlagRaw;
        }

        if (payload.Length > NetConstants.MaxFrameBytes)
        {
            throw new InvalidDataException(
                $"Frame payload of {payload.Length} bytes exceeds the {NetConstants.MaxFrameBytes} byte limit.");
        }

        var header = new byte[HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), payload.Length);
        header[4] = flags;
        await stream.WriteAsync(header, ct).ConfigureAwait(false);
        await stream.WriteAsync(payload, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    public static async Task<NetEnvelope?> ReadFrameAsync(Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var header = new byte[HeaderSize];
        var read = await ReadExactlyOrEofAsync(stream, header, ct).ConfigureAwait(false);
        if (!read)
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(0, 4));
        var flags = header[4];
        if (length <= 0 || length > NetConstants.MaxFrameBytes)
        {
            throw new InvalidDataException($"Invalid frame length {length}.");
        }

        byte[] payload = new byte[length];
        if (!await ReadExactlyAsync(stream, payload, ct).ConfigureAwait(false))
        {
            throw new InvalidDataException("Connection closed mid-frame.");
        }

        byte[] json;
        switch (flags)
        {
            case FlagRaw:
                json = payload;
                break;
            case FlagGzip:
                json = Decompress(payload);
                if (json.Length > NetConstants.MaxFrameBytes * 4)
                {
                    throw new InvalidDataException("Decompressed frame exceeds the safety limit.");
                }

                break;
            default:
                throw new InvalidDataException($"Unknown frame flags 0x{flags:x2}.");
        }

        try
        {
            return JsonSerializer.Deserialize<NetEnvelope>(Encoding.UTF8.GetString(json), JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Frame payload is not valid JSON: " + exception.Message, exception);
        }
    }

    private static byte[] Compress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(data, 0, data.Length);
        }

        return output.ToArray();
    }

    private static byte[] Decompress(byte[] data)
    {
        using var input = new MemoryStream(data);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }

    private static async Task<bool> ReadExactlyOrEofAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), ct).ConfigureAwait(false);
            if (read == 0)
            {
                return offset != 0
                    ? throw new InvalidDataException("Connection closed mid-header.")
                    : false;
            }

            offset += read;
        }

        return true;
    }

    private static async Task<bool> ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), ct).ConfigureAwait(false);
            if (read == 0)
            {
                return false;
            }

            offset += read;
        }

        return true;
    }
}
