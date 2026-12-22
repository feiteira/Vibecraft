using System.Text.Json;
using System.Text.Json.Serialization;
using Vibecraft.Net.Identity;

namespace Vibecraft.Net.Discovery;

/// <summary>
/// UDP payload broadcast by a hosting peer so nearby clients can discover open
/// rooms without any central server.
/// </summary>
public sealed record LanBeacon
{
    public int ProtocolVersion { get; init; } = Protocol.NetConstants.ProtocolVersion;

    public string GameVersion { get; init; } = "0.2.1";

    public string DeviceId { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string RoomId { get; init; } = string.Empty;

    public string RoomName { get; init; } = string.Empty;

    public string ScenarioId { get; init; } = string.Empty;

    public string ModeSummary { get; init; } = string.Empty;

    public int HumanCount { get; init; }

    public int MaxHumans { get; init; }

    public int TotalSlots { get; init; }

    public int ListenPort { get; init; }

    public long TimestampUnixMs { get; init; }

    /// <summary>The observed source address the beacon arrived from, attached by the listener.</summary>
    [JsonIgnore]
    public string? SourceAddress { get; init; }

    public PeerEndpoint ToLanEndpoint() =>
        new(PeerEndpointKind.LanDirect, string.IsNullOrWhiteSpace(SourceAddress) ? "127.0.0.1" : SourceAddress!, ListenPort);

    public static string Serialize(LanBeacon beacon)
    {
        ArgumentNullException.ThrowIfNull(beacon);
        return JsonSerializer.Serialize(beacon, Options);
    }

    public static bool TryParse(string json, out LanBeacon? beacon)
    {
        beacon = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            beacon = JsonSerializer.Deserialize<LanBeacon>(json, Options);
        }
        catch (JsonException)
        {
            return false;
        }

        return beacon is not null &&
               beacon.ListenPort is > 0 and <= 65535 &&
               Identity.DeviceId.IsValid(beacon.DeviceId);
    }

    public bool IsExpired(long nowUnixMs, long ttlMs = 8000) =>
        nowUnixMs - TimestampUnixMs > ttlMs;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}
