using Vibecraft.Net.Identity;
using Vibecraft.Net.Relay;

namespace Vibecraft.Net.Transport;

/// <summary>
/// Happy-eyeballs dialer. It races every direct endpoint (loopback, LAN, WAN,
/// observed) and falls back to an end-to-end encrypted relay tunnel when direct
/// connectivity is impossible.
/// </summary>
public static class MultiPathDialer
{
    public static async Task<IPeerConnection> DialAsync(
        DeviceIdentity localIdentity,
        IPeerTransport directTransport,
        RelayClient? relayClient,
        string? expectedDeviceId,
        IReadOnlyList<PeerEndpoint> endpoints,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(localIdentity);
        ArgumentNullException.ThrowIfNull(directTransport);
        var ordered = PeerEndpoint.DeduplicateAndSort(endpoints);
        var attempts = new List<string>();

        var direct = ordered.Where(endpoint => !endpoint.IsRelay).ToArray();
        if (direct.Length > 0)
        {
            var tasks = direct
                .Select(endpoint => DialDirectAsync(directTransport, localIdentity, endpoint, expectedDeviceId, attempts, ct))
                .ToList();
            var winnerTask = await RaceAsync(tasks, TimeSpan.FromMilliseconds(2500), ct).ConfigureAwait(false);
            if (winnerTask is not null && winnerTask.Result is { } winner)
            {
                foreach (var task in tasks)
                {
                    if (ReferenceEquals(task, winnerTask))
                    {
                        continue;
                    }

                    _ = task.ContinueWith(
                        completed =>
                        {
                            if (completed.Status == TaskStatus.RanToCompletion && completed.Result is { } loser)
                            {
                                _ = loser.DisposeAsync();
                            }
                        },
                        TaskScheduler.Default);
                }

                return winner;
            }
        }

        var relay = ordered.FirstOrDefault(endpoint => endpoint.IsRelay);
        if (relay is not null && relayClient is not null && !string.IsNullOrWhiteSpace(expectedDeviceId))
        {
            try
            {
                return await relayClient
                    .ConnectThroughRelayAsync(localIdentity, expectedDeviceId!, localIdentity.DeviceId, expectedDeviceId, ct)
                    .ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                attempts.Add($"relay://{relay.RelayHost ?? relay.Host}:{relay.RelayPort ?? relay.Port}: {exception.Message}");
            }
        }
        else if (relay is not null)
        {
            attempts.Add("relay endpoint present but no relay client/device id configured");
        }

        throw new MultiplayerConnectionException(
            "Unable to reach the peer on any path.",
            attempts);
    }

    private static async Task<IPeerConnection?> DialDirectAsync(
        IPeerTransport transport,
        DeviceIdentity identity,
        PeerEndpoint endpoint,
        string? expectedDeviceId,
        List<string> attempts,
        CancellationToken ct)
    {
        try
        {
            return await transport.ConnectAsync(identity, endpoint, expectedDeviceId, ct).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            lock (attempts)
            {
                attempts.Add($"{endpoint.ToDisplayString()}: {exception.Message}");
            }

            return null;
        }
    }

    private static async Task<Task<IPeerConnection?>?> RaceAsync(
        IReadOnlyList<Task<IPeerConnection?>> tasks,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var deadline = Task.Delay(timeout, ct);
        var pending = new List<Task<IPeerConnection?>>(tasks);
        while (pending.Count > 0)
        {
            var finished = await Task.WhenAny(pending.Cast<Task>().Append(deadline)).ConfigureAwait(false);
            if (ReferenceEquals(finished, deadline))
            {
                return null;
            }

            var task = (Task<IPeerConnection?>)finished;
            pending.Remove(task);
            if (task.Status == TaskStatus.RanToCompletion && task.Result is not null)
            {
                return task;
            }
        }

        return null;
    }
}
