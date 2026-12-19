using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vibecraft.Net.Discovery;

namespace Vibecraft.Net.Identity;

/// <summary>
/// A single copy-pasteable join ticket (<c>vcraft1:&lt;base64url&gt;</c>) that
/// carries everything a peer needs to reach a room: host device id, room
/// credentials and every candidate endpoint (LAN, WAN, relay).
/// </summary>
public sealed record InviteTicket(
    string HostDeviceId,
    string HostName,
    string RoomId,
    string RoomSecret,
    string RoomName,
    PeerEndpoint[] Endpoints,
    long CreatedAtUnixMs)
{
    public const string Prefix = "vcraft1:";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public string Encode()
    {
        var json = JsonSerializer.Serialize(this, Options);
        return Prefix + Base64UrlEncode(Encoding.UTF8.GetBytes(json));
    }

    public static bool TryDecode(string raw, out InviteTicket? ticket, out string error)
    {
        ticket = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(raw) || !raw.StartsWith(Prefix, StringComparison.Ordinal))
        {
            error = "Missing 'vcraft1:' invite prefix.";
            return false;
        }

        byte[] jsonBytes;
        try
        {
            jsonBytes = Base64UrlDecode(raw[Prefix.Length..].Trim());
        }
        catch (FormatException)
        {
            error = "Invite code is not valid base64url.";
            return false;
        }

        InviteTicket? decoded;
        try
        {
            decoded = JsonSerializer.Deserialize<InviteTicket>(Encoding.UTF8.GetString(jsonBytes), Options);
        }
        catch (JsonException exception)
        {
            error = "Invite code is not valid JSON: " + exception.Message;
            return false;
        }

        if (decoded is null)
        {
            error = "Invite code is empty.";
            return false;
        }

        if (!DeviceId.TryNormalize(decoded.HostDeviceId, out var normalizedHost))
        {
            error = "Invite code has an invalid host device id.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(decoded.RoomId))
        {
            error = "Invite code is missing a room id.";
            return false;
        }

        var endpoints = decoded.Endpoints ?? Array.Empty<PeerEndpoint>();
        foreach (var endpoint in endpoints)
        {
            if (endpoint.Port is <= 0 or > 65535)
            {
                error = $"Invite code has an invalid endpoint port {endpoint.Port}.";
                return false;
            }
        }

        ticket = decoded with
        {
            HostDeviceId = normalizedHost,
            Endpoints = PeerEndpoint.DeduplicateAndSort(endpoints).ToArray()
        };
        return true;
    }

    internal static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static byte[] Base64UrlDecode(string text)
    {
        var padded = text.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2:
                padded += "==";
                break;
            case 3:
                padded += "=";
                break;
        }

        return Convert.FromBase64String(padded);
    }
}

/// <summary>The normalized result of parsing any join string.</summary>
public sealed record ParsedJoinTarget(
    string? ExpectedDeviceId,
    string? RoomId,
    string? RoomSecret,
    PeerEndpoint[] DirectEndpoints,
    bool LookupByDeviceIdOnly);

/// <summary>
/// Parses invite codes, <c>deviceId@host:port</c>, bare <c>host:port</c> and
/// bare device ids (or short prefixes) into a normalized dial target.
/// </summary>
public static class JoinTargetParser
{
    public static ParsedJoinTarget Parse(
        string input,
        PeerAddressBook? addressBook = null,
        IReadOnlyList<LanBeacon>? lanBeacons = null,
        string? configuredRelay = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input);
        var trimmed = input.Trim();

        if (trimmed.StartsWith(InviteTicket.Prefix, StringComparison.Ordinal))
        {
            if (!InviteTicket.TryDecode(trimmed, out var ticket, out var error))
            {
                throw new FormatException(error);
            }

            var endpoints = (ticket!.Endpoints ?? Array.Empty<PeerEndpoint>()).ToList();
            AppendRelay(endpoints, configuredRelay);
            return new ParsedJoinTarget(
                ticket.HostDeviceId,
                ticket.RoomId,
                ticket.RoomSecret,
                PeerEndpoint.DeduplicateAndSort(endpoints).ToArray(),
                LookupByDeviceIdOnly: false);
        }

        var atIndex = trimmed.IndexOf('@');
        if (atIndex > 0)
        {
            var devicePart = trimmed[..atIndex].Trim();
            var hostPart = trimmed[(atIndex + 1)..].Trim();
            if (DeviceId.TryNormalize(devicePart, out var normalized))
            {
                var endpoint = ParseHostPort(hostPart);
                var endpoints = new List<PeerEndpoint> { endpoint };
                AppendRelay(endpoints, configuredRelay);
                return new ParsedJoinTarget(
                    normalized,
                    null,
                    null,
                    PeerEndpoint.DeduplicateAndSort(endpoints).ToArray(),
                    LookupByDeviceIdOnly: false);
            }
        }

        var isFullId = DeviceId.TryNormalize(trimmed, out var canonicalId);
        if (isFullId || (trimmed.Length == 7 && IsBase32(trimmed)))
        {
            var endpoints = CollectKnownEndpoints(trimmed, addressBook, lanBeacons);
            AppendRelay(endpoints, configuredRelay);
            if (addressBook is not null && addressBook.TryGetPeer(trimmed, out var entry))
            {
                return new ParsedJoinTarget(
                    entry.DeviceId,
                    null,
                    null,
                    PeerEndpoint.DeduplicateAndSort(endpoints).ToArray(),
                    LookupByDeviceIdOnly: true);
            }

            if (isFullId)
            {
                return new ParsedJoinTarget(
                    canonicalId,
                    null,
                    null,
                    PeerEndpoint.DeduplicateAndSort(endpoints).ToArray(),
                    LookupByDeviceIdOnly: true);
            }
        }

        // host:port or bare host.
        var direct = ParseHostPort(trimmed);
        string? expected = null;
        if (lanBeacons is not null)
        {
            var match = lanBeacons.FirstOrDefault(beacon =>
                string.Equals(beacon.SourceAddress, direct.Host, StringComparison.OrdinalIgnoreCase) &&
                beacon.ListenPort == direct.Port);
            expected = match?.DeviceId;
        }

        var directEndpoints = new List<PeerEndpoint> { direct };
        AppendRelay(directEndpoints, configuredRelay);
        if (expected is null && lanBeacons is not null && !direct.Host.Contains(':'))
        {
            var hostMatch = lanBeacons.FirstOrDefault(beacon =>
                string.Equals(beacon.SourceAddress, direct.Host, StringComparison.OrdinalIgnoreCase));
            expected = hostMatch?.DeviceId;
            if (hostMatch is not null)
            {
                directEndpoints.Clear();
                directEndpoints.Add(new PeerEndpoint(PeerEndpointKind.LanDirect, hostMatch.SourceAddress ?? direct.Host, hostMatch.ListenPort));
                AppendRelay(directEndpoints, configuredRelay);
            }
        }

        return new ParsedJoinTarget(
            expected,
            null,
            null,
            PeerEndpoint.DeduplicateAndSort(directEndpoints).ToArray(),
            LookupByDeviceIdOnly: false);
    }

    private static List<PeerEndpoint> CollectKnownEndpoints(
        string deviceIdOrPrefix,
        PeerAddressBook? addressBook,
        IReadOnlyList<LanBeacon>? lanBeacons)
    {
        var endpoints = new List<PeerEndpoint>();
        if (addressBook is not null && addressBook.TryGetPeer(deviceIdOrPrefix, out var entry))
        {
            endpoints.AddRange(entry.Endpoints);
        }

        if (lanBeacons is not null)
        {
            foreach (var beacon in lanBeacons)
            {
                if (DeviceId.MatchesPrefix(beacon.DeviceId, deviceIdOrPrefix))
                {
                    endpoints.Add(beacon.ToLanEndpoint());
                }
            }
        }

        return endpoints;
    }

    private static void AppendRelay(List<PeerEndpoint> endpoints, string? configuredRelay)
    {
        if (string.IsNullOrWhiteSpace(configuredRelay))
        {
            return;
        }

        if (!TryParseRelay(configuredRelay, out var host, out var port))
        {
            return;
        }

        endpoints.Add(new PeerEndpoint(PeerEndpointKind.Relay, host, port, host, port));
    }

    private static PeerEndpoint ParseHostPort(string hostPort)
    {
        var value = hostPort.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException("Join target is missing a host.");
        }

        var host = value;
        var port = Protocol.NetConstants.DefaultListenPort;
        if (value.StartsWith('['))
        {
            var close = value.IndexOf(']');
            if (close < 0)
            {
                throw new FormatException("Join target has an unterminated IPv6 address.");
            }

            host = value[1..close];
            var rest = value[(close + 1)..];
            if (rest.StartsWith(':'))
            {
                port = ParsePort(rest[1..]);
            }
        }
        else
        {
            var colon = value.LastIndexOf(':');
            if (colon > 0 && value.IndexOf(':') == colon)
            {
                host = value[..colon];
                port = ParsePort(value[(colon + 1)..]);
            }
        }

        var kind = IsLoopback(host) ? PeerEndpointKind.Loopback : PeerEndpointKind.WanDirect;
        return new PeerEndpoint(kind, host, port);
    }

    private static int ParsePort(string text)
    {
        if (!int.TryParse(text, out var port) || port is <= 0 or > 65535)
        {
            throw new FormatException($"Invalid port '{text}'.");
        }

        return port;
    }

    private static bool TryParseRelay(string relay, out string host, out int port)
    {
        host = string.Empty;
        port = Protocol.NetConstants.DefaultRelayPort;
        var value = relay.Trim();
        if (value.StartsWith("relay://", StringComparison.OrdinalIgnoreCase))
        {
            value = value["relay://".Length..];
        }

        var slash = value.IndexOf('/');
        if (slash >= 0)
        {
            value = value[..slash];
        }

        var colon = value.LastIndexOf(':');
        if (colon > 0)
        {
            host = value[..colon];
            if (!int.TryParse(value[(colon + 1)..], out port) || port is <= 0 or > 65535)
            {
                return false;
            }
        }
        else
        {
            host = value;
        }

        return !string.IsNullOrWhiteSpace(host);
    }

    private static bool IsLoopback(string host) =>
        host is "127.0.0.1" or "localhost" or "::1";

    private static bool IsBase32(string value)
    {
        foreach (var ch in value.ToUpperInvariant())
        {
            if (DeviceId.Alphabet.IndexOf(ch) < 0)
            {
                return false;
            }
        }

        return true;
    }
}
