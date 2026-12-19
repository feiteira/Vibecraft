using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Net.Session;
using Vibecraft.Net.Transport;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Net.Tests;

/// <summary>
/// Wires a host and N clients over a deterministic in-memory network hub and
/// drives authoritative ticks. Shared by the lobby and match-sync suites.
/// </summary>
internal sealed class MultiplayerTestHarness : IAsyncDisposable
{
    private MultiplayerTestHarness()
    {
    }

    public InMemoryNetworkHub Hub { get; } = new();

    public MatchLibrary Library { get; private set; } = null!;

    public MovementTable Table { get; private set; } = null!;

    public MovementSettings Settings { get; private set; } = null!;

    public DeviceIdentity HostIdentity { get; private set; } = null!;

    public MultiplayerHostSession Host { get; private set; } = null!;

    public List<MultiplayerClientSession> Clients { get; } = new();

    public List<DeviceIdentity> ClientIdentities { get; } = new();

    public List<PeerAddressBook> ClientAddressBooks { get; } = new();

    public PeerAddressBook HostAddressBook { get; private set; } = null!;

    public RoomSettings RoomSettings { get; private set; } = null!;

    public CoopCampaignCatalog? CoopCatalog { get; private set; }

    public CampaignProgress? CoopProgress { get; private set; }

    public static async Task<MultiplayerTestHarness> CreateAsync(
        LobbyPresetKind preset,
        int clientCount,
        bool startHosting = true,
        bool useTcp = false,
        bool coopCampaign = false,
        CampaignProgress? coopProgress = null)
    {
        var library = NetTestData.LoadLibrary();
        CoopCampaignCatalog? coopCatalog = null;
        if (coopCampaign)
        {
            coopCatalog = CoopCampaignCatalog.LoadFromDataRoot(NetTestData.DataRoot, library.Catalog, library);
        }

        var harness = new MultiplayerTestHarness
        {
            Library = library,
            Table = NetTestData.LoadMovementTable(),
            Settings = NetTestData.LoadMovementSettings(),
            HostIdentity = DeviceIdentity.CreateEphemeral(),
            UseTcp = useTcp,
            CoopCatalog = coopCatalog,
            CoopProgress = coopProgress ?? (coopCampaign ? new CampaignProgress() : null),
            RoomSettings = new RoomSettings
            {
                RoomId = "TESTROOM",
                RoomSecret = "TEST-ROOM-SECRET",
                RoomName = "Test Room",
                Preset = preset
            }
        };

        harness.Host = new MultiplayerHostSession(
            harness.HostIdentity,
            harness.Library,
            harness.Table,
            harness.Settings,
            harness.HostAddressBook = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vcnb-host-{Guid.NewGuid():N}.json")),
            harness.CreateTransport(),
            relayClient: null,
            lanDiscovery: null,
            hostDisplayName: "Host",
            roomSettings: harness.RoomSettings,
            coopCatalog: harness.CoopCatalog,
            coopProgress: harness.CoopProgress);

        if (startHosting)
        {
            await harness.Host.StartHostingAsync(0, enableLanDiscovery: false, enableNatHelpers: false);
        }

        for (var i = 0; i < clientCount; i++)
        {
            await harness.AddClientAsync(startReady: true);
        }

        return harness;
    }

    public bool UseTcp { get; private set; }

    private IPeerTransport CreateTransport() =>
        UseTcp ? new TlsTcpPeerTransport() : new InMemoryPeerTransport(Hub);

    private PeerEndpoint DialEndpoint() =>
        UseTcp
            ? new PeerEndpoint(PeerEndpointKind.Loopback, "127.0.0.1", Host.BoundPort)
            : new PeerEndpoint(PeerEndpointKind.Loopback, "mem", Host.BoundPort);

    public async Task<MultiplayerClientSession> AddClientAsync(bool startReady)
    {
        var identity = DeviceIdentity.CreateEphemeral();
        var book = new PeerAddressBook(Path.Combine(Path.GetTempPath(), $"vcnb-client-{Guid.NewGuid():N}.json"));
        var client = new MultiplayerClientSession(
            identity,
            Library,
            Table,
            Settings,
            book,
            CreateTransport(),
            relayClient: null,
            displayName: $"Client {Clients.Count + 1}",
            coopCatalog: CoopCatalog,
            coopProgress: CoopProgress is null ? null : new CampaignProgress());

        var target = new ParsedJoinTarget(
            HostIdentity.DeviceId,
            RoomSettings.RoomId,
            RoomSettings.RoomSecret,
            new[] { DialEndpoint() },
            false);
        await client.ConnectAsync(target);
        Clients.Add(client);
        ClientIdentities.Add(identity);
        ClientAddressBooks.Add(book);
        if (startReady)
        {
            client.SetReady(true);
        }

        await NetTestData.WaitUntilAsync(() => Host.ConnectedPeerCount >= Clients.Count);
        return client;
    }

    public async Task<MultiplayerClientSession> ReconnectClientAsync(int index)
    {
        var identity = ClientIdentities[index];
        var book = ClientAddressBooks[index];
        var client = new MultiplayerClientSession(
            identity,
            Library,
            Table,
            Settings,
            book,
            CreateTransport(),
            relayClient: null,
            displayName: $"Client {index + 1}",
            coopCatalog: CoopCatalog,
            coopProgress: CoopProgress is null ? null : new CampaignProgress());

        var target = new ParsedJoinTarget(
            HostIdentity.DeviceId,
            RoomSettings.RoomId,
            RoomSettings.RoomSecret,
            new[] { DialEndpoint() },
            false);
        await client.ConnectAsync(target);
        Clients[index] = client;
        await NetTestData.WaitUntilAsync(() => Host.ConnectedPeerCount >= 1);
        return client;
    }

    public async Task<bool> StartMatchAsync(int timeoutMs = 4000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        var error = "timed out";
        while (DateTime.UtcNow < deadline)
        {
            if (Host.TryStartMatch(out error))
            {
                await NetTestData.WaitUntilAsync(() => Clients.All(c => c.IsMatchRunning), timeoutMs);
                return true;
            }

            await Task.Delay(10);
        }

        throw new InvalidOperationException($"TryStartMatch failed: {error}");
    }

    public async Task RunTicksAsync(int ticks, Action<int>? onTick = null)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            onTick?.Invoke(tick);
            Host.StepAuthoritativeTick();
            await Task.Delay(1);
            foreach (var client in Clients)
            {
                client.AdvanceAvailableTicks(64);
            }
        }

        await NetTestData.WaitUntilAsync(() =>
        {
            foreach (var client in Clients)
            {
                client.AdvanceAvailableTicks(64);
            }

            return Clients.All(c => c.Simulation is null || c.Simulation.Tick >= Host.Simulation!.Tick);
        });
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in Clients)
        {
            await client.DisposeAsync();
        }

        await Host.DisposeAsync();
    }
}
