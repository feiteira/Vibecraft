using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Vibecraft.Net.Identity;

public enum PeerEndpointKind
{
    Loopback = 0,
    LanDirect = 1,
    WanDirect = 2,
    Observed = 3,
    Relay = 4
}

/// <summary>
/// A single reachable candidate for a peer. Direct kinds describe a host/port a
/// peer can be dialed at; the Relay kind carries the relay host/port the actual
/// TCP tunnel is opened against.
/// </summary>
public sealed record PeerEndpoint(
    PeerEndpointKind Kind,
    string Host,
    int Port,
    string? RelayHost = null,
    int? RelayPort = null,
    long ObservedAtUnixMs = 0)
{
    public bool IsRelay => Kind == PeerEndpointKind.Relay;

    public string ToDisplayString() => Kind switch
    {
        PeerEndpointKind.Loopback => $"{Host}:{Port} (local)",
        PeerEndpointKind.LanDirect => $"{Host}:{Port} (LAN)",
        PeerEndpointKind.WanDirect => $"{Host}:{Port} (WAN)",
        PeerEndpointKind.Observed => $"{Host}:{Port} (observed)",
        PeerEndpointKind.Relay => $"relay://{RelayHost ?? Host}:{RelayPort ?? Port}",
        _ => $"{Host}:{Port}"
    };

    public static IReadOnlyList<PeerEndpoint> DeduplicateAndSort(IEnumerable<PeerEndpoint>? endpoints)
    {
        if (endpoints is null)
        {
            return Array.Empty<PeerEndpoint>();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<PeerEndpoint>();
        foreach (var endpoint in endpoints
                     .Where(endpoint => endpoint is not null && endpoint.Port is > 0 and <= 65535)
                     .OrderBy(endpoint => (int)endpoint.Kind)
                     .ThenBy(endpoint => endpoint.Host, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(endpoint => endpoint.Port)
                     .ThenBy(endpoint => endpoint.RelayHost ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(endpoint => endpoint.RelayPort ?? 0))
        {
            var key = $"{endpoint.Kind}|{endpoint.Host.ToLowerInvariant()}|{endpoint.Port}|" +
                      $"{endpoint.RelayHost?.ToLowerInvariant() ?? string.Empty}|{endpoint.RelayPort ?? 0}";
            if (seen.Add(key))
            {
                result.Add(endpoint);
            }
        }

        return result;
    }

    /// <summary>Best-effort enumeration of active, non-loopback IPv4 local addresses.</summary>
    public static IReadOnlyList<string> DiscoverLocalLanAddresses()
    {
        var result = new List<string>();
        var fallback = new List<string>();
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                IPInterfaceProperties properties;
                try
                {
                    properties = nic.GetIPProperties();
                }
                catch
                {
                    continue;
                }

                foreach (var address in properties.UnicastAddresses)
                {
                    if (address.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    var text = address.Address.ToString();
                    if (IPAddress.IsLoopback(address.Address))
                    {
                        continue;
                    }

                    if (text.StartsWith("169.254.", StringComparison.Ordinal))
                    {
                        if (!fallback.Contains(text))
                        {
                            fallback.Add(text);
                        }

                        continue;
                    }

                    if (!result.Contains(text))
                    {
                        result.Add(text);
                    }
                }
            }
        }
        catch
        {
            // Enumeration is best-effort; restricted environments return nothing.
        }

        if (result.Count == 0)
        {
            result.AddRange(fallback);
        }

        return result;
    }
}
