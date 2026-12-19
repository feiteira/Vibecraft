using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vibecraft.Net.Identity;

/// <summary>A single trusted peer roster entry persisted in peers.json.</summary>
public sealed class PeerBookEntry
{
    public string DeviceId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public bool IsTrusted { get; set; }

    public bool IsIntroducer { get; set; }

    public string? IntroducedByDeviceId { get; set; }

    public long LastSeenUnixMs { get; set; }

    public List<PeerEndpoint> Endpoints { get; set; } = new();

    public SharedPeerRecord ToSharedRecord() =>
        new(DeviceId, DisplayName, Endpoints.ToArray(), IsTrusted, IsIntroducer);
}

/// <summary>
/// Persistent, thread-safe address book of known peers. Friends discovered
/// through the introducer mesh become one-click reconnectable just like a
/// Syncthing device roster.
/// </summary>
public sealed class PeerAddressBook
{
    private const int MaxEndpointsPerPeer = 8;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly object _gate = new();
    private readonly Dictionary<string, PeerBookEntry> _peers = new(StringComparer.OrdinalIgnoreCase);
    private string? _filePath;

    public PeerAddressBook(string? filePath = null)
    {
        _filePath = filePath;
    }

    public static PeerAddressBook Load(string filePath)
    {
        var book = new PeerAddressBook(filePath);
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return book;
        }

        try
        {
            var json = File.ReadAllText(filePath);
            var entries = JsonSerializer.Deserialize<List<PeerBookEntry>>(json, JsonOptions);
            if (entries is not null)
            {
                foreach (var entry in entries)
                {
                    if (entry is null || !DeviceId.TryNormalize(entry.DeviceId, out var normalized))
                    {
                        continue;
                    }

                    entry.DeviceId = normalized;
                    entry.Endpoints = PeerEndpoint.DeduplicateAndSort(entry.Endpoints)
                        .Take(MaxEndpointsPerPeer)
                        .ToList();
                    book._peers[normalized] = entry;
                }
            }
        }
        catch (Exception)
        {
            // A corrupt address book is treated as empty rather than fatal.
        }

        return book;
    }

    public static PeerAddressBook Load(string directoryPath, string fileName)
        => Load(Path.Combine(directoryPath, fileName));

    public void Save()
    {
        string? path;
        List<PeerBookEntry> snapshot;
        lock (_gate)
        {
            path = _filePath;
            snapshot = _peers.Values.OrderBy(entry => entry.DeviceId, StringComparer.Ordinal).ToList();
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(snapshot, JsonOptions) + Environment.NewLine;
        var temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temporary, json);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public void SetFilePath(string filePath)
    {
        lock (_gate)
        {
            _filePath = filePath;
        }
    }

    public PeerBookEntry UpsertPeer(
        string deviceId,
        string displayName,
        IEnumerable<PeerEndpoint> endpoints,
        bool? isTrusted = null,
        bool? isIntroducer = null,
        string? introducedBy = null)
    {
        if (!DeviceId.TryNormalize(deviceId, out var normalized))
        {
            throw new ArgumentException($"Invalid device id '{deviceId}'.", nameof(deviceId));
        }

        lock (_gate)
        {
            if (!_peers.TryGetValue(normalized, out var entry))
            {
                entry = new PeerBookEntry { DeviceId = normalized, IsTrusted = true };
                _peers[normalized] = entry;
            }

            if (!string.IsNullOrWhiteSpace(displayName))
            {
                entry.DisplayName = displayName;
            }

            if (isTrusted is bool trusted)
            {
                entry.IsTrusted = trusted;
            }

            if (isIntroducer is bool introducer)
            {
                entry.IsIntroducer = introducer;
            }

            if (introducedBy is not null && DeviceId.TryNormalize(introducedBy, out var introducerId))
            {
                entry.IntroducedByDeviceId = introducerId;
            }

            var merged = entry.Endpoints
                .Concat(endpoints ?? Array.Empty<PeerEndpoint>());
            entry.Endpoints = PeerEndpoint.DeduplicateAndSort(merged)
                .Take(MaxEndpointsPerPeer)
                .ToList();
            entry.LastSeenUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return entry;
        }
    }

    public int MergeDirectory(string introducerDeviceId, IEnumerable<SharedPeerRecord> sharedPeers, string localDeviceId)
    {
        ArgumentNullException.ThrowIfNull(sharedPeers);
        var merged = 0;
        foreach (var record in sharedPeers)
        {
            if (record is null || !DeviceId.TryNormalize(record.DeviceId, out var normalized))
            {
                continue;
            }

            if (DeviceId.TryNormalize(localDeviceId, out var local) &&
                string.Equals(normalized, local, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            UpsertPeer(
                normalized,
                record.DisplayName,
                record.Endpoints ?? Array.Empty<PeerEndpoint>(),
                isIntroducer: record.IsIntroducer,
                introducedBy: introducerDeviceId);
            merged++;
        }

        return merged;
    }

    public bool TryGetPeer(string deviceIdOrShortPrefix, out PeerBookEntry entry)
    {
        entry = null!;
        if (string.IsNullOrWhiteSpace(deviceIdOrShortPrefix))
        {
            return false;
        }

        if (DeviceId.TryNormalize(deviceIdOrShortPrefix, out var normalized))
        {
            lock (_gate)
            {
                return _peers.TryGetValue(normalized, out entry!);
            }
        }

        var prefix = DeviceId.ShortId(deviceIdOrShortPrefix);
        lock (_gate)
        {
            var match = _peers.Values.FirstOrDefault(candidate => DeviceId.MatchesPrefix(candidate.DeviceId, prefix));
            if (match is not null)
            {
                entry = match;
                return true;
            }
        }

        return false;
    }

    public IReadOnlyList<PeerBookEntry> GetAll()
    {
        lock (_gate)
        {
            return _peers.Values
                .OrderBy(entry => entry.DeviceId, StringComparer.Ordinal)
                .ToArray();
        }
    }

    public bool RemovePeer(string deviceId)
    {
        if (!DeviceId.TryNormalize(deviceId, out var normalized))
        {
            return false;
        }

        lock (_gate)
        {
            return _peers.Remove(normalized);
        }
    }

    public bool SetTrusted(string deviceId, bool trusted)
    {
        if (!TryGetPeer(deviceId, out var entry))
        {
            return false;
        }

        lock (_gate)
        {
            entry.IsTrusted = trusted;
        }

        return true;
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _peers.Count;
            }
        }
    }
}
