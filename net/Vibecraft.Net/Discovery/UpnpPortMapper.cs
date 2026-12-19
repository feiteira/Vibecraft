using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml.Linq;
using Vibecraft.Net.Protocol;

namespace Vibecraft.Net.Discovery;

public sealed record UpnpMappingResult(
    string ExternalIp,
    int ExternalPort,
    string ControlUrl,
    string ServiceType);

/// <summary>
/// Best-effort pure-.NET UPnP IGD port mapping. Every failure (no gateway, locked
/// down network) is non-fatal and simply returns null.
/// </summary>
public static class UpnpPortMapper
{
    private const string SsdpAddress = "239.255.255.250";
    private const int SsdpPort = 1900;

    public static async Task<UpnpMappingResult?> TryMapPortAsync(
        int internalPort,
        int externalPort,
        string description,
        int timeoutMs = 2000,
        CancellationToken ct = default)
    {
        try
        {
            var location = await DiscoverIgdAsync(timeoutMs, ct).ConfigureAwait(false);
            if (location is null)
            {
                return null;
            }

            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(Math.Max(timeoutMs, 2000)) };
            var xml = await http.GetStringAsync(location, ct).ConfigureAwait(false);
            var document = XDocument.Parse(xml);
            var baseUri = new Uri(location);
            var service = document.Descendants()
                .FirstOrDefault(element =>
                {
                    if (element.Name.LocalName != "service")
                    {
                        return false;
                    }

                    var serviceType = (string?)element.Element(element.Name.Namespace + "serviceType") ?? string.Empty;
                    return serviceType.Contains("WANIPConnection", StringComparison.OrdinalIgnoreCase) ||
                           serviceType.Contains("WANPPPConnection", StringComparison.OrdinalIgnoreCase);
                });
            if (service is null)
            {
                return null;
            }

            var serviceType = (string?)service.Element(service.Name.Namespace + "serviceType") ?? string.Empty;
            var controlPath = (string?)service.Element(service.Name.Namespace + "controlURL") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(controlPath))
            {
                return null;
            }

            var controlUri = new Uri(baseUri, controlPath);
            var localAddress = GetLocalAddressFor(controlUri);
            var externalIp = await GetExternalIpAsync(http, controlUri, serviceType, localAddress, ct).ConfigureAwait(false);
            var mapped = await AddPortMappingAsync(
                http,
                controlUri,
                serviceType,
                localAddress,
                externalPort,
                internalPort,
                description,
                ct).ConfigureAwait(false);
            if (!mapped)
            {
                return null;
            }

            return new UpnpMappingResult(externalIp ?? string.Empty, externalPort, controlUri.AbsoluteUri, serviceType);
        }
        catch
        {
            return null;
        }
    }

    public static async Task TryUnmapPortAsync(UpnpMappingResult mapping, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMilliseconds(2000) };
            var body =
                "<?xml version=\"1.0\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
                "<u:DeletePortMapping xmlns:u=\"" + mapping.ServiceType + "\">" +
                "<NewRemoteHost></NewRemoteHost>" +
                $"<NewExternalPort>{mapping.ExternalPort}</NewExternalPort>" +
                "<NewProtocol>TCP</NewProtocol>" +
                "</u:DeletePortMapping></s:Body></s:Envelope>";
            using var content = new StringContent(body, Encoding.UTF8, "text/xml");
            content.Headers.Add("SOAPAction", $"\"{mapping.ServiceType}#DeletePortMapping\"");
            await http.PostAsync(mapping.ControlUrl, content, ct).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private static async Task<string?> DiscoverIgdAsync(int timeoutMs, CancellationToken ct)
    {
        using var udp = new UdpClient();
        var request =
            "M-SEARCH * HTTP/1.1\r\n" +
            $"HOST: {SsdpAddress}:{SsdpPort}\r\n" +
            "MAN: \"ssdp:discover\"\r\n" +
            "MX: 1\r\n" +
            "ST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n";
        var bytes = Encoding.ASCII.GetBytes(request);
        await udp.SendAsync(bytes, bytes.Length, new IPEndPoint(IPAddress.Parse(SsdpAddress), SsdpPort)).ConfigureAwait(false);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(timeoutMs);
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var result = await udp.ReceiveAsync(timeout.Token).ConfigureAwait(false);
                var text = Encoding.ASCII.GetString(result.Buffer);
                foreach (var line in text.Split('\n'))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase))
                    {
                        return trimmed["LOCATION:".Length..].Trim();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (SocketException)
            {
                return null;
            }
        }

        return null;
    }

    private static async Task<string?> GetExternalIpAsync(
        HttpClient http,
        Uri controlUri,
        string serviceType,
        string localAddress,
        CancellationToken ct)
    {
        try
        {
            var body =
                "<?xml version=\"1.0\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
                "<u:GetExternalIPAddress xmlns:u=\"" + serviceType + "\"></u:GetExternalIPAddress>" +
                "</s:Body></s:Envelope>";
            using var content = new StringContent(body, Encoding.UTF8, "text/xml");
            content.Headers.Add("SOAPAction", $"\"{serviceType}#GetExternalIPAddress\"");
            using var response = await http.PostAsync(controlUri, content, ct).ConfigureAwait(false);
            var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var document = XDocument.Parse(text);
            var element = document.Descendants().FirstOrDefault(node => node.Name.LocalName == "NewExternalIPAddress");
            return element?.Value;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<bool> AddPortMappingAsync(
        HttpClient http,
        Uri controlUri,
        string serviceType,
        string localAddress,
        int externalPort,
        int internalPort,
        string description,
        CancellationToken ct)
    {
        try
        {
            var body =
                "<?xml version=\"1.0\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
                "<u:AddPortMapping xmlns:u=\"" + serviceType + "\">" +
                "<NewRemoteHost></NewRemoteHost>" +
                $"<NewExternalPort>{externalPort}</NewExternalPort>" +
                "<NewProtocol>TCP</NewProtocol>" +
                $"<NewInternalPort>{internalPort}</NewInternalPort>" +
                $"<NewInternalClient>{localAddress}</NewInternalClient>" +
                "<NewEnabled>1</NewEnabled>" +
                $"<NewPortMappingDescription>{description}</NewPortMappingDescription>" +
                "<NewLeaseDuration>3600</NewLeaseDuration>" +
                "</u:AddPortMapping></s:Body></s:Envelope>";
            using var content = new StringContent(body, Encoding.UTF8, "text/xml");
            content.Headers.Add("SOAPAction", $"\"{serviceType}#AddPortMapping\"");
            using var response = await http.PostAsync(controlUri, content, ct).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static string GetLocalAddressFor(Uri controlUri)
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Connect(controlUri.Host, controlUri.Port);
            return (socket.LocalEndPoint as IPEndPoint)?.Address.ToString() ?? "127.0.0.1";
        }
        catch
        {
            return "127.0.0.1";
        }
    }
}
