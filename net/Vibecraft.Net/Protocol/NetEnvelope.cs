using System.Text.Json;

namespace Vibecraft.Net.Protocol;

/// <summary>
/// The wire envelope for every message: a protocol version, a message kind
/// string and a JSON payload.
/// </summary>
public sealed record NetEnvelope(int Version, string Kind, JsonElement Payload)
{
    public static NetEnvelope Create<T>(string kind, T payload, int version = NetConstants.ProtocolVersion)
    {
        var element = JsonSerializer.SerializeToElement(payload, FrameCodec.JsonOptions);
        return new NetEnvelope(version, kind, element);
    }

    public T DeserializePayload<T>()
    {
        if (Payload.ValueKind == JsonValueKind.Undefined)
        {
            throw new InvalidDataException($"Envelope '{Kind}' has no payload.");
        }

        var value = Payload.Deserialize<T>(FrameCodec.JsonOptions);
        return value ?? throw new InvalidDataException($"Envelope '{Kind}' payload deserialized to null.");
    }
}
