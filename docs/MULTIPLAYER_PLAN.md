# Vibecraft Online Multiplayer Plan (PvP & PvE AI, Up to 8 Online Players, Syncthing-Style Peer Connection Sharing)

> **Target:** Add full online **PvP** and **PvE (Co-op / Mixed Human + AI)** multiplayer for **up to 8 online players** using a **Syncthing-inspired decentralized peer-to-peer connection-sharing architecture** (cryptographic Device IDs, mutual TLS certificate pinning, local LAN discovery, STUN/UPnP NAT traversal, introducer-based peer address sharing, persistent trusted peer address book, and an opaque end-to-end-encrypted relay/rendezvous fallback).
>
> **Core Engineering Constraints:**
> - **Pure .NET 8 BCL** — **zero new external NuGet packages** (use `System.Net.Sockets`, `System.Net.Security`, `System.Security.Cryptography`, `System.Text.Json`, `System.IO.Compression`, `System.Threading.Channels`).
> - **Engine-independent networking library** — `net/Vibecraft.Net` and `server/Vibecraft.Relay` have **zero Godot dependencies**.
> - **Zero regressions** — all existing single-player features (31 campaign missions, local skirmish 1v1/1vN/FFA/AIvAI/Experiment, saves, replays, Codex, settings, and all `./test.sh` & `./smoke.sh` checks) must continue passing identically.

---

## 1. Architecture Overview

### 1.1 Syncthing-Style Connectivity ("Share the Connections")

Instead of requiring user accounts, logins, or a centralized matchmaking backend, every Vibecraft installation behaves like a Syncthing node:

1. **Cryptographic Device Identity (`DeviceIdentity` + `DeviceId`)**
   - Stored persistently in `user://net/device-cert.pem` and `user://net/device-key.pem` (and configurable directory for tests/headless runs).
   - Generated locally with ECDSA P-256 (`ECCurve.NamedCurves.nistP256`) self-signed X.509 certificate (20-year validity).
   - **Device ID** = SHA-256 of the certificate's DER `RawData` -> RFC 4648 Base32 (52 chars) -> split into 4 chunks of 13 chars -> append 1 Luhn-mod-32 check char per chunk (56 chars total) -> formatted as 8 hyphenated groups of 7 chars (`XXXXXXX-XXXXXXX-XXXXXXX-XXXXXXX-XXXXXXX-XXXXXXX-XXXXXXX-XXXXXXX`).
   - Short human-friendly prefix = first 7 chars (e.g., `K3M9Q2P`).
   - **Mutual TLS (`SslStream`)**: Every peer connection authenticates *both* sides by computing the remote peer's `DeviceId` from its presented X.509 certificate and pinning against the expected `DeviceId` (zero CA trust required).

2. **Multi-Layer Peer Discovery, Connection Sharing & NAT Traversal**
   - **Shareable Invite Ticket (`InviteTicket`, `vcraft1:<base64url>`)**: Encodes Host `DeviceId`, `HostName`, `RoomId`, `RoomSecret`, `RoomName`, and all candidate `PeerEndpoint[]` (LAN IPs, STUN/UPnP external IP, Relay URL). Players copy-paste this single string to join from anywhere.
   - **Introducer / Peer Address Sharing (`PeerDirectoryMessage`)**: When `SharePeerAddresses` is enabled (default: **ON**), whenever any peer connects or updates its endpoints, the Host merges that peer's observed remote endpoint + self-reported endpoints and broadcasts the updated verified `PeerDirectoryMessage` to every other peer in the room. Each peer merges those verified Device IDs and endpoints into its persistent local **`PeerAddressBook`** (`user://net/peers.json`). Friends become 1-click reconnectable trusted peers just like Syncthing's device roster.
   - **LAN Discovery (`LanDiscoveryService`)**: UDP multicast (`239.255.77.77:27441`) + IPv4 broadcast fallback announces open hosted rooms every 2 seconds and discovers rooms on LAN or VPN meshes (Tailscale / ZeroTier / WireGuard) automatically.
   - **STUN Public Endpoint Discovery (`StunClient`)**: Best-effort pure-.NET RFC 5389 UDP Binding Request to discover external NAT-mapped `ip:port` (1.5s timeout, completely non-fatal if offline/firewalled).
   - **UPnP IGD Port Mapping (`UpnpPortMapper`)**: Best-effort pure-.NET SSDP `M-SEARCH` + SOAP `AddPortMapping` / `GetExternalIPAddress` / `DeletePortMapping` (2s timeout, non-fatal fallback).
   - **Opaque Relay & Rendezvous Server (`server/Vibecraft.Relay` + `RelayServerCore` + `RelayClient`)**:
     - Syncthing `strelaysrv` + `stdiscosrv` equivalent in pure .NET 8 (~400 lines).
     - Peers optionally register their `DeviceId`, candidate endpoints, and optional room listing with a relay server (default port `27442`).
     - When direct TCP fails due to symmetric NAT/firewalls, `MultiPathDialer` falls back seamlessly to the Relay, which pairs the Client socket with an incoming Host tunnel socket and blindly splices raw bytes.
     - **End-to-end Mutual TLS runs inside the spliced relay tunnel**, so the relay server never decrypts gameplay traffic or commands.
   - **Multi-Path Happy-Eyeballs Dialer (`MultiPathDialer`)**: Given a `DeviceId` + candidate `PeerEndpoint[]`, races direct endpoints (`Loopback` -> `LanDirect` -> `WanDirect` -> `Observed`, 2.5s timeout) and falls back automatically to `Relay` endpoints.

### 1.2 RTS Simulation Synchronization (Host-Authoritative Command Stream + Deterministic Verification)

`Vibecraft.Sim` (`MatchSimulation`) is already fixed-tick (20 Hz), deterministic, supports up to 9 players and shared team vision, has lossless serialization for all 35 `PlayerCommand`s in `ReplayCommandCodec`, and computes a full state hash via `DeterminismHash()`.

- **Topology:** Logical star to the Match Host (up to **8 online human players**, plus optional AI slots up to `Math.Min(scenario.MaxPlayers, 8)`), backed by the Syncthing-style peer directory mesh.
- **Host responsibilities (`MultiplayerHostSession`):**
  1. Runs the authoritative `MatchSimulation` at `catalog.TickRate` (20 Hz).
  2. Runs ALL AI bots (`EconomyBot` + `BeliefState` + per-team `TeamCoordinator`) deterministically on the Host so clients never diverge on AI logic.
  3. Validates every incoming `ClientCommandMessage`:
     - Enforces `command.PlayerId == senderPeer.AssignedPlayerId` (prevents command spoofing across players or AI).
     - Rejects `SandboxGrantCommand` in non-sandbox matches.
     - Validates decode through `ReplayCommandCodec.Decode`.
  4. Seals each tick `T` with canonical command ordering (local host commands + validated remote peer commands ordered by `(PlayerId, ClientSeq)` + AI bot commands ordered by `PlayerId`), applies them to `_simulation`, steps `_simulation.Step()`, appends the sealed tick bundle to the match command log, and broadcasts `TickFrameMessage(Tick, Commands[], StateHash?, HostTick, Paused, PauseReason?)` to all connected clients.
  5. Includes `StateHash = _simulation.DeterminismHash()` every `HashCheckpointIntervalTicks` (20 ticks = 1 second).
- **Client responsibilities (`MultiplayerClientSession`):**
  1. Instantiates an identical local `MatchSimulation` + `ReplayRecorder` upon receiving `MatchStartMessage`.
  2. Sends local player inputs immediately as `ClientCommandMessage(ClientSeq, TargetTickHint, ReplayCommandDto)` to the Host (never directly mutates `_simulation` out-of-band).
  3. Buffers incoming `TickFrameMessage`s in tick order (`0, 1, 2, ...`) and steps local `MatchSimulation` smoothly on the Godot main thread (up to `MaxCatchupTicksPerFrame = 4` ticks per frame when catching up).
  4. Compares local `DeterminismHash()` whenever `TickFrameMessage.StateHash` is present; emits `DesyncDetected` event on mismatch.
- **Disconnect, Reconnect Catch-Up & AI Takeover:**
  - If a peer drops mid-match, the Host does NOT hang the game. It broadcasts a peer-disconnected notification and starts a grace timer (`DisconnectGraceTicks = 300`, 15 seconds).
  - If `AiTakeoverOnDisconnect` is enabled and the grace period expires, the Host attaches an `EconomyBot` to that player's slot so teammates (PvE) or opponents (PvP) aren't left with an idle army.
  - If the disconnected player reconnects at any time using the **same cryptographic Device ID** (verified via mTLS!), the Host pauses/detaches any takeover bot, sends a GZip-compressed `CatchUpSnapshotMessage` containing `MatchStartMessage` + sealed command history `0..CurrentTick` + `CurrentHash`, and streams live ticks from `CurrentTick + 1`. The reconnecting client fast-forwards from tick 0 to `CurrentTick`, verifies `CurrentHash`, and seamlessly resumes control!
- **Automatic Replays:** Both Host and Clients attach `ReplayRecorder` to their `MatchSimulation`, so every online PvP and PvE match automatically saves a verified `.vcreplay` file!

---

## 2. Solution & Project Structure

Add three new projects to `Vibecraft.sln` and reference `Vibecraft.Net` from `Vibecraft.Client`:

```text
net/
  Vibecraft.Net/
    Vibecraft.Net.csproj                  (net8.0; refs Vibecraft.Sim, Vibecraft.Ai; zero NuGet deps)
    Identity/
      DeviceId.cs                         (Syncthing-style Base32 + Luhn-mod-32 ID codec & validator)
      DeviceIdentity.cs                   (ECDSA P-256 cert gen, PEM load/save, SslStream-safe X509Certificate2)
      PeerEndpoint.cs                     (PeerEndpointKind, PeerEndpoint record, priority sort/dedup)
      PeerAddressBook.cs                  (Persistent peers.json store, trusted/introducer flags, atomic save)
      InviteTicket.cs                     (vcraft1:<base64url> encode/decode + JoinTargetParser)
    Protocol/
      NetConstants.cs                     (Ports, limits, intervals, protocol version)
      FrameCodec.cs                       (Length-prefixed + optional GZip async framing over Stream)
      NetMessages.cs                      (NetEnvelope + all typed lobby/sync/peer-sharing/chat DTOs)
    Transport/
      IPeerConnection.cs                  (IPeerConnection, IPeerListener, IPeerTransport interfaces)
      FramedPeerConnection.cs             (Thread-safe send-locked Framed stream wrapper + RTT tracking)
      TlsTcpPeerTransport.cs              (TCP + Mutual TLS 1.2/1.3 SslStream with DeviceId cert pinning)
      InMemoryPeerTransport.cs            (Deterministic in-memory hub & transport for fast unit/integration tests)
      MultiPathDialer.cs                  (Happy-Eyeballs direct LAN/WAN racing + Relay fallback)
    Discovery/
      LanBeacon.cs                        (LanBeacon DTO + serialize/parse)
      LanDiscoveryService.cs              (UDP multicast 239.255.77.77:27441 + broadcast announcer/listener)
      StunClient.cs                       (Minimal RFC 5389 UDP STUN binding client)
      UpnpPortMapper.cs                   (Best-effort SSDP + IGD SOAP port mapping)
    Relay/
      RelayProtocol.cs                    (Control frames for peer registration, lookup, session splice)
      RelayServerCore.cs                  (Reusable async TCP relay + rendezvous discovery server)
      RelayClient.cs                      (Peer registration, lookup, incoming tunnel accept, outgoing mTLS-over-relay dial)
    Session/
      LobbyModels.cs                      (LobbySlotKind, LobbyPresetKind, LobbySlotState, RoomSettings, RoomLobbyState, presets, validation)
      SessionEvents.cs                    (Thread-safe event types polled by client main thread)
      MultiplayerHostSession.cs           (Authoritative host: lobby, introducer peer sharing, AI bots, tick broadcaster, catch-up, takeover)
      MultiplayerClientSession.cs         (Client: join/dial, peer address sync, lobby actions, command sender, tick buffer, catch-up, hash check)

server/
  Vibecraft.Relay/
    Vibecraft.Relay.csproj                (net8.0 exe; refs Vibecraft.Net)
    Program.cs                            (CLI runner for RelayServerCore)

scripts/
  run_relay.sh                            (Convenience launcher matching run.sh / test.sh conventions)

tests/
  Vibecraft.Net.Tests/
    Vibecraft.Net.Tests.csproj            (net8.0 xUnit; same package versions as Vibecraft.Sim.Tests; copies data/**)
    IdentityAndTicketTests.cs
    PeerAddressBookAndSharingTests.cs
    FrameCodecAndProtocolTests.cs
    DiscoveryAndStunTests.cs
    TlsTransportAndRelayTests.cs
    MultiplayerLobbyTests.cs
    MultiplayerMatchSyncTests.cs          (2p PvP, 4p 2v2 PvE Co-op, 8p FFA/Mixed PvP+AI, spoof rejection, reconnect catch-up, AI takeover, desync detection)

client/Vibecraft.Client/
  Vibecraft.Client.csproj                 (Add ProjectReference to ..\..\net\Vibecraft.Net\Vibecraft.Net.csproj)
  Main.cs                                 (Replace hardcoded player 0 -> _localPlayerId & SubmitLocalCommand; hook ScreenMode.Multiplayer & CLI flags)
  Main.Multiplayer.cs                     (New partial class Main: session lifecycle, polling, lobby wiring, chat, HUD overlays, --verify-multiplayer)
  WorldView3D.cs                          (Add _localPlayerId, fix allied visibility in HideEnemy & fog viewerId)
  UI/MainMenuView.cs                      (Add MULTIPLAYER nav button; compact spacing to fit cleanly above y=632; update footer text)
  UI/MultiplayerLobbyView.cs              (Full Hearthline-styled multiplayer browser, identity/peer-sharing panel, 8-slot PvP/PvE room, chat)
  UI/MultiplayerLobbyView.tscn            (Minimal Control scene matching SaveBrowserView.tscn)
```

---

## 3. Detailed Module Specifications

### 3.1 `Vibecraft.Net/Identity`

#### `DeviceId.cs`
- Namespace: `Vibecraft.Net.Identity`
- RFC 4648 Base32 alphabet: `"ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"`.
- `public static string FromCertificateDer(ReadOnlySpan<byte> derBytes)`:
  1. Hash `derBytes` with `SHA256.HashData`.
  2. Base32-encode the 32 bytes (256 bits -> 52 Base32 chars, last 4 bits zero-padded, no `=`).
  3. Split into 4 chunks of 13 chars; for each chunk compute 1 Luhn-mod-32 check character using the Base32 alphabet (`factor` alternates `1, 2`, sum `(addend / 32) + (addend % 32)`, check digit = `(32 - (sum % 32)) % 32`).
  4. Concatenate the 4×14 = 56 characters and insert `-` every 7 characters (8 groups of 7).
- `public static bool TryNormalize(string? raw, out string normalized)`:
  - Strips whitespace and hyphens, uppercases, checks length == 56, verifies all chars in Base32 alphabet and all 4 Luhn-mod-32 check chars, returns formatted 8×7 hyphenated string.
- `public static bool IsValid(string? raw)`
- `public static string ShortId(string deviceId)`: returns first 7 characters (e.g., `K3M9Q2P`).

#### `DeviceIdentity.cs`
- Namespace: `Vibecraft.Net.Identity`
- Properties: `string DeviceId`, `X509Certificate2 Certificate` (with private key ready for `SslStream`), `string CertPem`, `string KeyPem`.
- `public static DeviceIdentity CreateEphemeral()` — generates a fresh ECDSA P-256 self-signed cert in memory (ideal for tests).
- `public static DeviceIdentity LoadOrCreate(string directoryPath)`:
  - Reads `device-cert.pem` and `device-key.pem` if both exist and are valid; otherwise generates a new identity and saves both files atomically (chmod `0600` on Unix for `device-key.pem` best-effort).
- **Important .NET 8 cross-platform `SslStream` helper:**
  - When creating the `X509Certificate2` from PEM or `CertificateRequest.CreateSelfSigned`, round-trip via `Export(X509ContentType.Pfx)` + `new X509Certificate2(pfxBytes, (string?)null, X509KeyStorageFlags.Exportable)` so `SslStream` works identically on Linux, macOS, and Windows without `NCrypt` / `EphemeralKeySet` errors!
- `public static string ComputeDeviceId(X509Certificate2 certificate)` -> `DeviceId.FromCertificateDer(certificate.RawData)`.
- Implements `IDisposable` (disposes `Certificate`).

#### `PeerEndpoint.cs`
- Namespace: `Vibecraft.Net.Identity`
- `public enum PeerEndpointKind { Loopback = 0, LanDirect = 1, WanDirect = 2, Observed = 3, Relay = 4 }`
- `public sealed record PeerEndpoint(PeerEndpointKind Kind, string Host, int Port, string? RelayHost = null, int? RelayPort = null, long ObservedAtUnixMs = 0)`
- Helpers:
  - `ToDisplayString()` (e.g., `192.168.1.42:27440 (LAN)`, `203.0.113.5:27440 (WAN)`, `relay://relay.example.com:27442`)
  - `DeduplicateAndSort(IEnumerable<PeerEndpoint> endpoints)`: orders by `Kind` ascending (direct LAN before WAN before Relay), deduplicates by `(Kind, Host.ToLowerInvariant(), Port, RelayHost, RelayPort)`.
  - `DiscoverLocalLanAddresses()`: enumerates active, non-loopback IPv4 `UnicastIPAddressInformation` across `NetworkInterface.GetAllNetworkInterfaces()` (preferring RFC1918/Tailscale addresses, filtering out link-local `169.254.x.x` unless nothing else exists).

#### `PeerAddressBook.cs`
- Namespace: `Vibecraft.Net.Identity`
- `public sealed class PeerBookEntry`:
  - `public string DeviceId { get; set; } = string.Empty;`
  - `public string DisplayName { get; set; } = string.Empty;`
  - `public bool IsTrusted { get; set; }`
  - `public bool IsIntroducer { get; set; }`
  - `public string? IntroducedByDeviceId { get; set; }`
  - `public long LastSeenUnixMs { get; set; }`
  - `public List<PeerEndpoint> Endpoints { get; set; } = new();`
- Thread-safe lock inside `PeerAddressBook`:
  - `Load(string filePath)` / `Save()` (atomic temp-file + `File.Move(..., overwrite: true)`).
  - `UpsertPeer(string deviceId, string displayName, IEnumerable<PeerEndpoint> endpoints, bool? isTrusted = null, bool? isIntroducer = null, string? introducedBy = null)` — normalizes `DeviceId`, merges and deduplicates endpoints (keeping most recent 8 endpoints per peer), updates `LastSeenUnixMs`.
  - `MergeDirectory(string introducerDeviceId, IEnumerable<SharedPeerRecord> sharedPeers, string localDeviceId)` — ignores self, validates each `DeviceId`, merges endpoints (marking `IntroducedByDeviceId = introducerDeviceId`).
  - `TryGetPeer(string deviceIdOrShortPrefix, out PeerBookEntry entry)` — supports full normalized DeviceId OR unique short prefix match!
  - `GetAll()` / `RemovePeer(string deviceId)` / `SetTrusted(string deviceId, bool trusted)`.

#### `InviteTicket.cs`
- Namespace: `Vibecraft.Net.Identity`
- Prefix constant: `public const string Prefix = "vcraft1:";`
- `public sealed record InviteTicket(string HostDeviceId, string HostName, string RoomId, string RoomSecret, string RoomName, PeerEndpoint[] Endpoints, long CreatedAtUnixMs)`:
  - `Encode()` -> `"vcraft1:" + Base64UrlEncode(UTF8(JsonSerializer.Serialize(this)))`
  - `TryDecode(string raw, out InviteTicket? ticket, out string error)` -> validates prefix, JSON, normalized `HostDeviceId`, non-empty `RoomId`, and endpoint ports (`1..65535`).
- `public sealed record ParsedJoinTarget(string? ExpectedDeviceId, string? RoomId, string? RoomSecret, PeerEndpoint[] DirectEndpoints, bool LookupByDeviceIdOnly)`:
  - `JoinTargetParser.Parse(string input, PeerAddressBook? addressBook, IReadOnlyList<LanBeacon>? lanBeacons, string? configuredRelay)`:
    1. If starts with `vcraft1:` -> decode `InviteTicket`.
    2. If `deviceId@host:port` -> validate DeviceId + parse `host:port`.
    3. If valid `DeviceId` (or 7-char short prefix found in `addressBook` or `lanBeacons`) -> populate endpoints from addressBook + LAN beacons + configured Relay!
    4. If `host:port` (or bare IP/hostname using `DefaultListenPort`) -> direct endpoint with `ExpectedDeviceId = null` (or matched from LAN beacons if host:port matches a discovered beacon!).

---

### 3.2 `Vibecraft.Net/Protocol`

#### `NetConstants.cs`
- `ProtocolVersion = 1`
- `MaxOnlinePlayers = 8`
- `MaxRoomSlots = 8`
- `DefaultListenPort = 27440`
- `DefaultDiscoveryPort = 27441`
- `DefaultRelayPort = 27442`
- `MulticastGroup = "239.255.77.77"`
- `MaxFrameBytes = 4 * 1024 * 1024`
- `CompressionThresholdBytes = 2048`
- `HashCheckpointIntervalTicks = 20`
- `DefaultInputDelayTicks = 2`
- `MaxCatchupTicksPerFrame = 4`
- `HeartbeatIntervalMs = 2000`
- `PeerTimeoutMs = 12000`
- `DisconnectGraceTicks = 300`

#### `FrameCodec.cs`
- Header: 5 bytes = `[4-byte big-endian int32 payloadLength][1-byte flags]` (`0x00` raw UTF-8 JSON, `0x01` GZip UTF-8 JSON).
- `WriteFrameAsync(Stream stream, NetEnvelope envelope, CancellationToken ct)`:
  - Serializes `envelope` to UTF-8 JSON bytes (`JsonOptions` with camelCase, `DefaultIgnoreCondition = WhenWritingNull`).
  - Compresses with `GZipStream` (`CompressionLevel.Fastest`) if length > `CompressionThresholdBytes`.
  - Rejects if encoded length > `MaxFrameBytes`.
  - Writes header + payload and flushes.
- `ReadFrameAsync(Stream stream, CancellationToken ct)` -> returns `NetEnvelope?` (returns `null` on clean EOF; throws `InvalidDataException` if length <= 0 or > `MaxFrameBytes` or unknown flag or decompressed size > `MaxFrameBytes * 4`).
- Uses `ReadExactlyAsync` helper loop to handle partial TCP reads cleanly.

#### `NetMessages.cs`
All messages wrap cleanly inside `NetEnvelope(int Version, string Kind, JsonElement Payload)` with `NetEnvelope.Create<T>(string kind, T payload)` and `envelope.DeserializePayload<T>()`:

| Kind | Payload Record | Direction | Purpose |
|---|---|---|---|
| `hello` | `HelloMessage(int ProtocolVersion, string GameVersion, string DisplayName, string RoomId, string RoomSecret, PeerEndpoint[] SelfEndpoints)` | Client -> Host | Initial room handshake after mTLS |
| `hello_ack` | `HelloAckMessage(bool Accepted, string? Error, string HostDeviceId, string RoomId, string RoomName, int AssignedSlotIndex, bool IsReconnect, LobbyStateSnapshot Lobby)` | Host -> Client | Accepts/rejects peer, returns assigned slot & lobby snapshot |
| `ping` | `PingMessage(long SentUnixMs)` | Bidirectional | Keepalive & RTT probe |
| `pong` | `PongMessage(long EchoUnixMs)` | Bidirectional | Keepalive & RTT response |
| `peer_endpoints` | `PeerEndpointsAnnounceMessage(PeerEndpoint[] Endpoints)` | Client -> Host | Peer shares newly discovered STUN/UPnP/Relay endpoints |
| `peer_directory` | `PeerDirectoryMessage(string IntroducerDeviceId, SharedPeerRecord[] Peers)` | Host -> All | Syncthing-style connection sharing of all room peers' DeviceIds + endpoints |
| `lobby_state` | `LobbyStateMessage(LobbyStateSnapshot Lobby)` | Host -> All | Full authoritative room lobby state (slots, map, preset, settings, invite code) |
| `lobby_update` | `LobbyUpdateRequestMessage(string Action, int? SlotIndex, string? RaceId, int? TeamId, bool? IsReady)` | Client -> Host | Client updates own race, team, or ready state (host validates slot ownership!) |
| `chat` | `ChatMessage(string SenderDeviceId, string SenderName, int SenderPlayerId, string Scope, string Text, long SentUnixMs)` | Bidirectional | Lobby / All / Team chat (Host enforces `SenderDeviceId`/`SenderPlayerId` and filters `Team` chat to teammates only!) |
| `kick` | `KickPeerMessage(string Reason)` | Host -> Client | Host kicks peer or closes room |
| `match_start` | `MatchStartMessage(string MatchId, string ScenarioId, int TickRate, int MatchSeed, int InputDelayTicks, int HashIntervalTicks, bool AiTakeoverOnDisconnect, MatchParticipantDto[] Participants)` | Host -> All | Transitions lobby to battle; every peer builds identical `MatchSimulation` |
| `client_cmd` | `ClientCommandMessage(long ClientSeq, int TargetTickHint, ReplayCommandDto Command)` | Client -> Host | Local player command sent to authoritative Host |
| `tick_frame` | `TickFrameMessage(int Tick, ReplayCommandDto[] Commands, string? StateHash, bool Paused, string? PauseReason)` | Host -> All | Sealed authoritative tick bundle; drives client `MatchSimulation` |
| `pause_toggle` | `PauseToggleMessage(bool RequestPause)` | Client -> Host | Requests host-coordinated pause/resume |
| `resign` | `ResignMessage()` | Client -> Host | Player leaves/resigns cleanly (triggers optional AI takeover or defeat) |
| `catch_up` | `CatchUpSnapshotMessage(MatchStartMessage MatchStart, int CurrentTick, string CurrentHash, SealedTickDto[] History)` | Host -> Reconnecting Client | Reconnect fast-forward command log (GZip-compressed by `FrameCodec`) |
| `desync_report` | `DesyncReportMessage(int Tick, string LocalHash, string HostHash)` | Client -> Host | Telemetry when client detects a hash mismatch |
| `peer_status` | `PeerStatusMessage(string DeviceId, string DisplayName, int PlayerId, string Status, int? GraceSecondsRemaining)` | Host -> All | Status banners: `connected`, `disconnected`, `reconnecting`, `ai_takeover`, `reclaimed` |

---

### 3.3 `Vibecraft.Net/Transport`

#### `IPeerConnection.cs`
- `public interface IPeerConnection : IAsyncDisposable`
  - `string RemoteDeviceId { get; }`
  - `PeerEndpointKind TransportKind { get; }`
  - `string RemoteEndpointDescription { get; }`
  - `bool IsConnected { get; }`
  - `int LastRttMs { get; set; }`
  - `Task SendAsync(NetEnvelope envelope, CancellationToken ct = default);`
  - `Task<NetEnvelope?> ReceiveAsync(CancellationToken ct = default);`
  - `Task CloseAsync(CancellationToken ct = default);`
- `public interface IPeerListener : IAsyncDisposable`
  - `int BoundPort { get; }`
  - `PeerEndpoint LocalEndpoint { get; }`
  - `Task<IPeerConnection> AcceptAsync(CancellationToken ct = default);`
- `public interface IPeerTransport`
  - `Task<IPeerListener> ListenAsync(DeviceIdentity identity, int port, CancellationToken ct = default);`
  - `Task<IPeerConnection> ConnectAsync(DeviceIdentity identity, PeerEndpoint endpoint, string? expectedDeviceId, CancellationToken ct = default);`

#### `FramedPeerConnection.cs`
- Wraps any `Stream` + optional owner `IDisposable` (`TcpClient`, etc.).
- Uses a `SemaphoreSlim(1, 1)` around `SendAsync` so concurrent pings/ticks/chat are strictly serialized on the wire.
- `CloseAsync()` disposes stream cleanly and marks `IsConnected = false`.

#### `TlsTcpPeerTransport.cs`
- **Listen:** `TcpListener(IPAddress.Any, port)` (`NoDelay = true` on accepted `TcpClient`). On accept, upgrades to `SslStream` with `AuthenticateAsServerAsync`:
  - `ServerCertificate = identity.Certificate`
  - `ClientCertificateRequired = true`
  - `EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13`
  - `CertificateRevocationCheckMode = X509RevocationMode.NoCheck`
  - Custom `RemoteCertificateValidationCallback`: requires non-null client cert, extracts `X509Certificate2`, computes `remoteDeviceId = DeviceIdentity.ComputeDeviceId(cert)`, accepts iff `DeviceId.IsValid(remoteDeviceId)`.
- **Connect:** `TcpClient` (`NoDelay = true`) with connect timeout (`ct`), upgrades to `SslStream` with `AuthenticateAsClientAsync`:
  - `TargetHost = expectedDeviceId ?? "vibecraft-peer"`
  - `ClientCertificates = new X509CertificateCollection { identity.Certificate }`
  - Custom `RemoteCertificateValidationCallback`: requires non-null server cert, computes `serverDeviceId = DeviceIdentity.ComputeDeviceId(cert)`, and **if `expectedDeviceId` is provided, rejects unless `string.Equals(serverDeviceId, expectedDeviceId, StringComparison.OrdinalIgnoreCase)`**!
- Provide static helper `TlsTcpPeerTransport.AuthenticateClientStreamAsync(...)` and `AuthenticateServerStreamAsync(...)` so `RelayClient` reuses the EXACT same mutual-TLS handshake over relay-spliced streams!

#### `InMemoryPeerTransport.cs`
- `InMemoryNetworkHub` registers listeners by virtual port and virtual host (`"mem"`).
- `InMemoryPeerConnection` connects two `Channel<NetEnvelope>` pipes in memory, preserving real `DeviceIdentity.DeviceId` verification (still verifies `expectedDeviceId` matches the listener's `DeviceIdentity.DeviceId`!).
- Supports `SimulateDrop()` on a connection for deterministic disconnect/reconnect/AI-takeover unit tests!

#### `MultiPathDialer.cs`
- Given `(DeviceIdentity localIdentity, IPeerTransport directTransport, RelayClient? relayClient, string? expectedDeviceId, IReadOnlyList<PeerEndpoint> endpoints, CancellationToken ct)`:
  1. Deduplicates & sorts endpoints (`Loopback`, `LanDirect`, `WanDirect`, `Observed`, then `Relay`).
  2. Attempts direct endpoints in parallel (with a `2500ms` per-batch timeout); first successful `IPeerConnection` wins and cancels remaining pending dials (disposing any losing connections cleanly!).
  3. If all direct endpoints fail and any `Relay` endpoint is available (plus `expectedDeviceId` is known) and `relayClient` is configured, dials via `relayClient.ConnectThroughRelayAsync(...)` (which runs end-to-end mTLS over the relay tunnel!).
  4. Throws a clear `MultiplayerConnectionException` listing all attempted endpoints and failure reasons if every path fails.

---

### 3.4 `Vibecraft.Net/Discovery` & `Vibecraft.Net/Relay`

#### `LanDiscoveryService.cs`
- `LanBeacon` JSON record: `ProtocolVersion`, `GameVersion`, `DeviceId`, `DisplayName`, `RoomId`, `RoomName`, `ScenarioId`, `ModeSummary`, `HumanCount`, `MaxHumans`, `TotalSlots`, `ListenPort`, `TimestampUnixMs`.
- **Announcer:** When hosting, broadcasts UDP packet every 2000ms to both `239.255.77.77:27441` (multicast) and `255.255.255.255:27441` (broadcast, best-effort, swallows socket errors cleanly on restricted networks).
- **Listener:** Binds UDP port `27441` with `ReuseAddress = true`, joins multicast group `239.255.77.77` best-effort, ignores beacons from local `DeviceId`, attaches observed source IP (`RemoteEndPoint.Address`) as a `LanDirect` endpoint, expires rooms unseen for > 8 seconds, and exposes thread-safe `GetDiscoveredRooms()`.

#### `StunClient.cs`
- Pure .NET RFC 5389 UDP Binding Request (20-byte header: type `0x0001`, length `0x0000`, magic cookie `0x2112A442`, 12 random transaction bytes).
- Parses response attributes: verifies magic cookie + transaction ID, extracts `XOR-MAPPED-ADDRESS` (`0x0020`, XORing port with `0x2112` and IPv4 address with `0x2112A442`) or fallback `MAPPED-ADDRESS` (`0x0001`).
- `public static async Task<IPEndPoint?> DiscoverPublicEndpointAsync(string stunHost = "stun.l.google.com", int stunPort = 19302, int timeoutMs = 1500, CancellationToken ct = default)` — returns `null` cleanly on timeout/offline/firewall (never crashes).
- Expose pure parser `TryParseBindingResponse(ReadOnlySpan<byte> response, ReadOnlySpan<byte> transactionId, out IPEndPoint? mapped)` for deterministic unit testing!

#### `UpnpPortMapper.cs`
- Best-effort pure-.NET SSDP multicast (`239.255.255.250:1900`) `M-SEARCH` for `urn:schemas-upnp-org:device:InternetGatewayDevice:1`, fetches device XML `controlURL` for `WANIPConnection:1` / `WANPPPConnection:1`, invokes SOAP `AddPortMapping` (TCP, 1-hour lease) and `GetExternalIPAddress`.
- `TryMapPortAsync(int internalPort, int externalPort, string description, int timeoutMs = 2000, CancellationToken ct = default)` returns `UpnpMappingResult?` (`ExternalIp`, `ExternalPort`, `ControlUrl`, `ServiceType`).
- `TryUnmapPortAsync(UpnpMappingResult mapping, CancellationToken ct)` cleans up lease on host shutdown.

#### `RelayProtocol.cs`, `RelayServerCore.cs`, `RelayClient.cs` & `server/Vibecraft.Relay`
- **Simple, rock-solid Syncthing-style TCP Relay + Rendezvous protocol** on a single TCP port (default `27442`):
  - Every new TCP connection to `Vibecraft.Relay` sends ONE length-prefixed JSON control frame (`FrameCodec`):
    1. **`relay_register_host`**: `{ DeviceId, RoomId, RoomName, DisplayName, ScenarioId, HumanCount, MaxHumans, DirectEndpoints[] }`
       - Server keeps this TCP connection open as the Host's **control channel** and records the peer in its in-memory directory (`DeviceId -> RelayPeerRecord`).
       - Server replies `relay_registered`.
       - Whenever a Client wants a relay tunnel to this Host, Server allocates a random one-time `TunnelToken` and sends `relay_incoming_tunnel { TunnelToken, CallerDeviceId }` over the Host's control channel!
    2. **`relay_lookup`**: `{ DeviceId?, RoomId? }` -> Server replies `relay_lookup_result { Found, Peer? }` or `relay_room_list { Rooms[] }` (for `relay_list_rooms`), returning the Host's registered direct endpoints + relay availability!
    3. **`relay_dial_tunnel`**: `{ TargetDeviceId, CallerDeviceId }` (sent by Client on a fresh TCP connection)
       - Server looks up `TargetDeviceId`'s active Host control channel, creates a pending tunnel slot with `TunnelToken` (10s timeout), notifies Host via `relay_incoming_tunnel`, and waits for Host to open a fresh TCP connection sending `relay_accept_tunnel { TunnelToken }`.
       - Once both Client and Host tunnel sockets are paired, Server sends `relay_tunnel_ready` to BOTH sides and immediately enters **blind bidirectional byte-splicing** (`Task.WhenAny(clientStream.CopyToAsync(hostStream), hostStream.CopyToAsync(clientStream))`)!
       - Immediately after receiving `relay_tunnel_ready`, the Client runs `TlsTcpPeerTransport.AuthenticateClientStreamAsync` and the Host runs `TlsTcpPeerTransport.AuthenticateServerStreamAsync` **directly through the spliced TCP streams**!
       - Result: **zero plaintext visibility on the relay server**, full cryptographic `DeviceId` authentication, works through double-NAT / symmetric NAT / corporate firewalls!
  - `RelayServerCore` supports binding port `0` (`BoundPort` property) so `Vibecraft.Net.Tests` can spin up a real relay server in milliseconds and test full mTLS-over-relay end-to-end!

---

### 3.5 `Vibecraft.Net/Session`

#### `LobbyModels.cs`
- `public enum LobbySlotKind { Open, Human, Ai, Closed }`
- `public enum LobbyPresetKind { PvpOneVsOne, PvpTeams, PvpFfa, PveCoop, CustomMix }`
- `public sealed class LobbySlotState`:
  - `int SlotIndex` (`0..7`)
  - `LobbySlotKind Kind`
  - `string? PeerDeviceId`
  - `string DisplayName` (e.g. player name, `"AI (Normal)"`, `"Open Slot"`, `"Closed"`)
  - `string RaceId` (`"earthans"`, `"choir"`, `"rorgh"`, `"unwritten"`, or `"random"`)
  - `int TeamId` (`0..7`, displayed as Team 1..8)
  - `string AiDifficulty` (`"Easy"`, `"Normal"`, `"Hard"`)
  - `bool IsHost`
  - `bool IsReady`
  - `int PingMs`
  - `string TransportLabel` (`"Local"`, `"LAN"`, `"Direct"`, `"Relay"`)
  - `bool IsConnected`
- `public sealed class RoomSettings`:
  - `string RoomId` (short 8-char alphanumeric room code)
  - `string RoomSecret` (random 12-char join token)
  - `string RoomName`
  - `string ScenarioId` (default `"hearthline_crossing"` for 2p, auto-switches to `"fourfold_verge"` for 3–4 slots, `"ninefold_basin"` for 5–8 slots!)
  - `LobbyPresetKind Preset`
  - `bool SharePeerAddresses = true` (Syncthing-style introducer mode)
  - `bool AiTakeoverOnDisconnect = true`
  - `int InputDelayTicks = NetConstants.DefaultInputDelayTicks`
  - `bool RandomizeStartSlots = true`
- `LobbyValidator.ValidateForStart(RoomLobbyState lobby, MatchLibrary library, out string error)`:
  - Active slots (`Human` or `Ai`) count must be `>= 2` and `<= Math.Min(scenario.MaxPlayers, NetConstants.MaxRoomSlots)`.
  - Connected `Human` count must be `>= 1` and `<= NetConstants.MaxOnlinePlayers` (8).
  - Distinct teams among active slots must be `>= 2`.
  - Every connected non-host `Human` slot must have `IsReady == true`.
  - Every active slot's `RaceId` must be `"random"` or exist in `library.Catalog.Races`.
- `LobbyPresets.ApplyPreset(RoomLobbyState lobby, LobbyPresetKind preset, MatchLibrary library)`:
  - Preserves already-connected humans (moving them into the first slots!), configures remaining slots cleanly:
    - `PvpOneVsOne`: 2 slots (Slot 0 Host Team 0, Slot 1 Open Team 1, 2-player map).
    - `PvpTeams`: 4 slots default (Slots 0–1 Team 0, Slots 2–3 Team 1, Open/Human, `fourfold_verge`; Host can open up to 8 slots on `ninefold_basin` for 3v3/4v4!).
    - `PvpFfa`: up to 8 slots (each slot on its own team `0..7`, `fourfold_verge` for 4 or `ninefold_basin` for 5–8).
    - `PveCoop`: Humans on Team 0 (2–4 human slots, Host + Open) vs AI opponents on Team 1 (e.g., 2 Humans vs 2 AIs on `fourfold_verge` or 4 Humans vs 4 AIs on `ninefold_basin`, customizable up to 8 total slots!).
    - `CustomMix`: Opens/keeps current slots for arbitrary Human/AI/Team/Race editing up to 8 slots!

#### `MultiplayerHostSession.cs`
- Constructor accepts `DeviceIdentity`, `MatchLibrary`, `MovementTable`, `MovementSettings`, `PeerAddressBook`, `IPeerTransport`, optional `RelayClient`, optional `LanDiscoveryService`, `string hostDisplayName`, `RoomSettings?`.
- Lifecycle methods:
  - `Task StartHostingAsync(int listenPort = NetConstants.DefaultListenPort, bool enableLanDiscovery = true, bool enableNatHelpers = true, CancellationToken ct = default)`
    - Binds `IPeerListener`, enumerates local LAN endpoints, optionally runs `StunClient` + `UpnpPortMapper` asynchronously in background (updating endpoints & re-broadcasting `PeerDirectoryMessage` when discovered without delaying lobby startup!), optionally registers with `RelayClient` and accepts incoming relayed connections on the same accept loop!
    - Starts LAN beacon broadcaster and background accept/receive loops.
  - Lobby mutations (all broadcast `LobbyStateMessage` immediately):
    - `ApplyPreset(LobbyPresetKind preset)`
    - `SetScenario(string scenarioId)`
    - `SetSlotKind(int slotIndex, LobbySlotKind kind)` (Open / Ai / Closed; kicks peer if closing an occupied slot)
    - `SetSlotRace(int slotIndex, string raceId)`
    - `SetSlotTeam(int slotIndex, int teamId)`
    - `SetSlotAiDifficulty(int slotIndex, BotDifficulty difficulty)`
    - `SetRoomOptions(bool? sharePeerAddresses, bool? aiTakeoverOnDisconnect, string? roomName)`
    - `KickSlot(int slotIndex, string reason)`
    - `SendChat(string text, string scope = "lobby")`
    - `InviteTicket BuildInviteTicket()`
  - Match execution:
    - `bool TryStartMatch(out string error)`:
      - Validates lobby via `LobbyValidator`.
      - Generates `MatchSeed = Random.Shared.Next()`.
      - Deterministically resolves `"random"` races and start slots (`SkirmishPresets.PickStartSlots(scenario, activeCount, new Random(matchSeed))`).
      - Builds `MatchSimulation`, attaches `ReplayRecorder`, initializes `EconomyBot` + `BeliefState` + per-team `TeamCoordinator` for every `Ai` slot.
      - Broadcasts `MatchStartMessage` to all connected clients.
    - `void SubmitLocalCommand(PlayerCommand command)` — queues Host's own local player command (`PlayerId == HostPlayerId`).
    - `int Pump(double deltaSeconds)` — called from Godot `_Process` (or directly in tests via `StepAuthoritativeTick()`!):
      - Accumulates time at `1.0 / catalog.TickRate`, steps up to `MaxCatchupTicksPerFrame` ticks when `!IsPaused && Simulation.Outcome == Ongoing`:
        1. Collects all pending host + validated client commands for the current tick, sorted deterministically by `(PlayerId, ClientSeq)`.
        2. For each AI slot (and any disconnected human slot whose AI-takeover bot is active), calls `BotObservationAdapter.UpdateBelief` + `CreateContext(obs, belief, teamCoordinator)` + `bot.Decide(context)`, encoding and collecting emitted commands.
        3. Submits every collected command to `_simulation.Submit(command)` (also recorded by `_replayRecorder`), then calls `_simulation.Step()`.
        4. Stores `SealedTickDto(tick, commandDtos)` in `_sealedHistory` (for reconnect catch-up!).
        5. Every `HashCheckpointIntervalTicks`, computes `stateHash = _simulation.DeterminismHash()`.
        6. Broadcasts `TickFrameMessage` to all connected peers!
      - Updates disconnect grace timers (triggers AI takeover if enabled and grace expired).
      - Sends periodic `PingMessage` heartbeats and detects timed-out peers.
  - Reconnect handling:
    - When a peer with a `DeviceId` matching an in-match `Human` slot reconnects with matching `RoomId` + `RoomSecret`:
      - Disables any AI-takeover bot for that slot.
      - Sends `HelloAckMessage(Accepted: true, IsReconnect: true, ...)` followed immediately by `CatchUpSnapshotMessage(MatchStart, CurrentTick, CurrentHash, _sealedHistory.ToArray())`.
      - Buffers any ticks produced during the send so the peer never misses a tick, then resumes normal `TickFrameMessage` streaming and broadcasts `PeerStatusMessage(..., "reclaimed")`!
  - `IReadOnlyList<SessionEvent> PollEvents()` — drains thread-safe queue for UI/HUD updates.
  - Implements `IAsyncDisposable` (closes peers, stops LAN beacon, unmaps UPnP lease, unregisters relay).

#### `MultiplayerClientSession.cs`
- Constructor accepts `DeviceIdentity`, `MatchLibrary`, `MovementTable`, `MovementSettings`, `PeerAddressBook`, `IPeerTransport`, optional `RelayClient`, `string displayName`.
- Lifecycle methods:
  - `Task ConnectAsync(ParsedJoinTarget target, CancellationToken ct = default)`
    - Uses `MultiPathDialer` to connect with mTLS (`expectedDeviceId` verified).
    - Sends `HelloMessage` with local display name + local endpoints.
    - Awaits `HelloAckMessage`; updates `LocalSlotIndex`, `CurrentLobby`, saves Host into `PeerAddressBook`.
    - Starts background receive loop & heartbeat ping loop.
  - Lobby actions (send `LobbyUpdateRequestMessage`):
    - `SetMyRace(string raceId)`
    - `SetMyTeam(int teamId)`
    - `SetReady(bool ready)`
    - `SendChat(string text, string scope = "lobby")`
  - Match execution:
    - On receiving `MatchStartMessage`: instantiates local `MatchSimulation` + `ReplayRecorder`, sets `LocalPlayerId`, enqueues `MatchStartedEvent`.
    - On receiving `CatchUpSnapshotMessage`: instantiates local `MatchSimulation` + `ReplayRecorder`, replays every `SealedTickDto` (`0..CurrentTick`), verifies `DeterminismHash() == CurrentHash`, sets `LocalPlayerId`, enqueues `MatchStartedEvent(IsReconnect: true)`!
    - On receiving `TickFrameMessage`: inserts into `_incomingTicks[frame.Tick]`.
    - `void SubmitLocalCommand(PlayerCommand command)` — encodes via `ReplayCommandCodec.Encode`, increments `_nextClientSeq`, sends `ClientCommandMessage` asynchronously to Host!
    - `int Pump(double deltaSeconds)` (and `int AdvanceAvailableTicks(int maxTicks)` for deterministic tests!):
      - Applies consecutive ready frames `_incomingTicks.TryGetValue(_nextExpectedTick, out var frame)` up to `maxTicks`:
        1. Decodes each `ReplayCommandDto` via `ReplayCommandCodec.Decode` and submits to `_simulation.Submit(cmd)`.
        2. Calls `_simulation.Step()`.
        3. If `frame.StateHash is not null`, compares with `_simulation.DeterminismHash()`; on mismatch, emits `DesyncDetectedEvent` and sends `DesyncReportMessage` to Host!
        4. Advances `_nextExpectedTick++`.
      - Tracks `IsWaitingForHost` (true if no tick received for > 1.5s while unpaused and ongoing).
  - `Task RequestPauseToggleAsync(bool pause)` / `Task ResignAsync()`
  - `IReadOnlyList<SessionEvent> PollEvents()`
  - Implements `IAsyncDisposable`.

---

### 3.6 Client Integration (`client/Vibecraft.Client`)

#### A. `WorldView3D.cs` Updates (Minimal & Surgical)
1. Add field `private int _localPlayerId;` (default `0`).
2. Add optional parameter `int localPlayerId = 0` to `public void Build(MatchCatalog catalog, MatchSimulation match, TerrainGrid grid, bool spectator = false, int localPlayerId = 0)` and set `_localPlayerId = localPlayerId;`.
3. Add `public void SetLocalPlayer(int playerId)` (clears fog scratch and marks `_fogNeedsFullUpdate = true` when changed).
4. Update fog viewer at ~line 1146:
   - `var viewerId = _spectator ? _spectatorPerspectivePlayerId!.Value : _localPlayerId;`
5. Update `HideEnemy` at ~line 1957:
   ```csharp
   if (!_spectator)
   {
       if (ownerId == _localPlayerId || !match.ArePlayersHostile(_localPlayerId, ownerId))
       {
           return false;
       }

       return unit is not null
           ? !match.IsUnitVisibleTo(_localPlayerId, unit)
           : !match.IsPositionVisibleTo(_localPlayerId, position);
   }
   ```
   *(Also fix projectile fallback race lookup around line 2454 to check `match.Players.FirstOrDefault(p => p.Id == projectile.OwnerId)?.RaceId ?? "earthans"`.)*
   This guarantees **allied units/buildings in Co-op PvE and Team PvP are always visible**, fog of war matches `_localPlayerId` (`0..7`), and enemy stealth/fog works identically for every online player!

#### B. `Main.cs` Updates (Surgical Local-Player Generalization)
1. Add `ScreenMode.Multiplayer` to `enum ScreenMode`.
2. Add `private int _localPlayerId;` (default `0`; set to `primary.PlayerId` in `StartSkirmish` / `TryLoadSaveGame`, and to the assigned online slot's `PlayerId` in `StartOnlineMatch`).
3. Add `private bool IsOnlineMatch => _mpHost is not null || _mpClient is not null;`
4. Add `private void SubmitLocalCommand(PlayerCommand command)`:
   - Routes to `_mpHost.SubmitLocalCommand(command)` if hosting online, `_mpClient.SubmitLocalCommand(command)` if online client, or `_match?.Submit(command)` in offline single-player!
5. Replace all ~134 hardcoded player-`0` occurrences in `Main.cs` (observation, selection, hit-testing, building placement, HUD inspection, overlays, minimap, command construction, audio alerts, victory/defeat evaluation) to use `_localPlayerId` and `SubmitLocalCommand(...)`!
   - Crucial allied-entity rendering fixes in `Main.cs`:
     - In `DrawWorldOverlays` (buildings & units ~lines 12887, 13112) and `RenderMinimap` (~lines 10133, 10145): treat non-hostile players (`!_match.ArePlayersHostile(_localPlayerId, ownerId)`) as **visible allies** (draw their minimap dots and health bars in their `PlayerPalette` color, not hidden as enemies!).
     - In `IsBattleDecided()`: if `IsOnlineMatch`, return `_match.Outcome != MatchOutcome.Ongoing` (do NOT stop stepping ticks when `_localPlayerId` is eliminated while other teams are still fighting; instead switch `_world?.SetSpectatorPerspective(null)` / spectator mode when eliminated in an ongoing multiplayer match!).
     - In `_Process(double delta)`:
       - Call `PollMultiplayer(delta);` near the start of `_Process` (before early-returning on `ScreenMode.Title`/`Menu`/`Multiplayer`, so lobby network updates and LAN discovery run live!).
       - When `_screen == ScreenMode.Battle && IsOnlineMatch`: drive simulation via `StepOnlineBattle(delta)` instead of the local `AdvanceOneTick()` loop!
     - Disable `F9` quickload, `Tab` auto-play takeover, and `R` instant restart during `IsOnlineMatch` (show polite status message; `Space` sends host-synced pause request; `Enter` toggles in-battle chat input; `M` opens leave-match / returns to Multiplayer Lobby and auto-saves replay!).
6. Add CLI flags in `_Ready()`:
   - `--multiplayer`: opens `MultiplayerLobbyView` directly and prints `Vibecraft multiplayer: ok device=<shortId>`.
   - `--verify-multiplayer`: runs `RunMultiplayerSelfTest()` (defined in `Main.Multiplayer.cs`) and prints `Vibecraft multiplayer selftest: ok ...`.

#### C. `Main.Multiplayer.cs` (New `partial class Main`)
Keeps all multiplayer orchestration out of the 14k-line `Main.cs`:
- Manages:
  - `_netDirectory` (`ProjectSettings.GlobalizePath("user://net")`)
  - `_deviceIdentity` (`DeviceIdentity.LoadOrCreate(_netDirectory)`)
  - `_peerAddressBook` (`PeerAddressBook.Load(Path.Combine(_netDirectory, "peers.json"))`)
  - `_lanDiscovery` (`LanDiscoveryService`)
  - `_relayClient` (`RelayClient?`, created/updated when user configures a Relay URL)
  - `_mpHost` (`MultiplayerHostSession?`)
  - `_mpClient` (`MultiplayerClientSession?`)
  - `_multiplayerLobbyView` (`MultiplayerLobbyView?`)
  - In-battle chat log (`List<MultiplayerChatLine>`) + active chat input (`_chatInputOpen`, `_chatDraft`)
  - Online status banner state (`_mpBannerText`, `_mpPeerStatuses`, `_mpDesyncWarning`)
- Methods:
  - `InitializeMultiplayer()` / `ShutdownMultiplayer()` (hooked from `_Ready` and `_ExitTree`)
  - `OpenMultiplayerLobby()`
  - `HostOnlineRoom(string roomName, int listenPort, string relayAddress)`
  - `JoinOnlineRoom(string joinTargetInput, string relayAddress)`
  - `LeaveOnlineRoom()`
  - `StartOnlineBattle(MatchStartMessage startMsg, MatchSimulation sim, ReplayRecorder recorder, int localPlayerId)` — sets `_localPlayerId`, `_match`, `_currentSetup`, `_world.Build(..., spectator: false, localPlayerId: localPlayerId)`, centers camera on local player's start base, selects local starting workers, enters `ScreenMode.Battle`!
  - `PollMultiplayer(double delta)` — pumps `_mpHost` / `_mpClient` events onto Godot main thread, refreshes `MultiplayerLobbyView` on state changes, displays chat/status notifications, handles disconnect/reconnect banners.
  - `StepOnlineBattle(double delta)` — drives `_mpHost.Pump(delta)` or `_mpClient.Pump(delta)` and auto-saves replay when `_match.Outcome != MatchOutcome.Ongoing`.
  - `DrawMultiplayerBattleOverlay()` — draws compact online status pill in top bar (`HOST`/`CLIENT`, `P{id+1} · Team {t+1}`, peer count, RTT ms, pause/waiting/desync banners) and subtle bottom-left fading chat feed + Enter-to-chat input box.
  - `RunMultiplayerSelfTest()` — headless Godot verification:
    1. Opens `MultiplayerLobbyView` and verifies view built & visible (`DeviceId` valid).
    2. Spins up an in-memory `MultiplayerHostSession` + 2 `MultiplayerClientSession`s + 1 AI bot (2v2 PvE Co-op AND 3-player mixed PvP+AI check) using `InMemoryNetworkHub`.
    3. Verifies Syncthing-style `PeerDirectoryMessage` connection sharing updates all peers' `PeerAddressBook`.
    4. Starts the online match, injects player commands from Host (`P0`) and Clients (`P1`, `P2`), runs 40 authoritative ticks, verifies all 3 `MatchSimulation` instances have identical `DeterminismHash()` and `Tick == 40`.
    5. Loads the host/client match into `Main`'s `WorldView3D` with `_localPlayerId = 1` (verifying non-zero local player rendering & observation!).
    6. Prints `Vibecraft multiplayer selftest: ok device=<shortId> peers=3 tick=40 hash=<hash> shared_peers=<n>`.

#### D. `UI/MainMenuView.cs`
- Add `Action? _onMultiplayer` callback to `Configure(...)` (with default/updated call in `Main.cs`).
- Add `MULTIPLAYER` nav button right below `SKIRMISH` with compact non-overlapping vertical layout:
  - `CAMPAIGN` (y=220, h=40; sub y=262)
  - `SKIRMISH` (y=278, h=40; sub y=320)
  - `MULTIPLAYER` (y=336, h=40; sub y=378: `"Online PvP & Co-op PvE · Up to 8 players · Peer connection sharing"`)
  - `LOAD GAME` (y=396, h=38; sub y=436)
  - `REPLAYS` (y=452, h=36)
  - `HELP & CODEX` (y=492, h=38; sub y=532)
  - `SETTINGS & HOTKEYS` (y=548, h=36)
  - `QUIT` (y=588, h=36)
- Update footer label to `"v0.1.1  ·  Local & Online PvP/PvE (up to 8 players)  ·  4 Races  ·  31 Missions"`.
- Ensure `_navButtons.Count` is 8 (`>= 6` check in `RunUiSelfTest` still passes!).

#### E. `UI/MultiplayerLobbyView.cs` + `UI/MultiplayerLobbyView.tscn`
Matches the Hearthline 1280×720 layout and visual language (`HearthlineUi`, `UiPalette`, `GameFonts`, high-contrast support):
- **Header bar (y=0..76):**
  - `← MAIN MENU` (or `← LEAVE ROOM` when in room)
  - Title: `ONLINE MULTIPLAYER` (or room name when inside a room)
  - Mode/Tab indicator + Local Device Short ID pill (`ID: K3M9Q2P`) + `COPY MY ID` button (copies full Syncthing-style Device ID via `DisplayServer.ClipboardSet`).
- **View 1: Browse & Connect (when not in a room):**
  - **Left Column (Identity & Connection Sharing, x=28..408):**
    - Editable Display Name (`LineEdit`)
    - Full Device ID display + `COPY DEVICE ID` button
    - Listen Port (`27440`), optional Relay/Discovery Server (`host:port`) input
    - Connection Readiness badges: `LAN Discovery`, `STUN External IP`, `UPnP`, `Relay`
    - **Trusted Peers / Shared Address Book** list (from `PeerAddressBook`): shows known friends' Name, Short ID, last-known endpoint badge, and 1-click `JOIN` / `REMOVE` buttons!
  - **Middle Column (Host or Join, x=422..846):**
    - **Host Online Match** panel: Room Name input + Preset quick-select (`PvP 1v1`, `PvP Teams`, `PvP FFA`, `PvE Co-op`, `Custom Mix`) + primary gold `HOST ONLINE ROOM` button.
    - **Join Room** panel: Input accepting **Invite Code (`vcraft1:...`)**, **`host:port`**, **`deviceId@host:port`**, or a **Friend's Device ID** + `PASTE` + `JOIN ROOM` button.
    - Status / error message area.
  - **Right Column (Discovered LAN & Relay Rooms, x=860..1252):**
    - Live list of discovered LAN rooms (and Relay public rooms if a Relay is configured), showing Room Name, Host, Map, Mode, `Humans/Max`, and 1-click `JOIN` button + `REFRESH`.
- **View 2: Active Room Staging Lobby (when hosting or joined):**
  - **Left Column (Room Controls & Map, x=28..408):**
    - Preset selector buttons (`PvP 1v1`, `PvP Teams`, `PvP FFA`, `PvE Co-op`, `Custom`) (Host-editable, Client read-only)
    - Map selector with tactical preview texture (`GetScenarioPreviewTexture`) and `←` / `→` cycle buttons (auto-filters/highlights compatible maps for active slot count; 2p maps, `fourfold_verge` up to 4, `ninefold_basin` up to 8)
    - Toggles: `Share Peer Addresses (Syncthing Introducer)` and `AI Takeover on Disconnect`
    - **Invite & Connection Sharing Card**:
      - `COPY INVITE CODE` button (copies `vcraft1:...` ticket containing Device ID + LAN + WAN + Relay endpoints)
      - Connected endpoints readout (LAN / WAN / Relay)
  - **Middle Column (8-Player PvP / PvE Slot Roster, x=422..896):**
    - Up to 8 slot rows (`Slot 1` .. `Slot 8`, capped at `Math.Min(scenario.MaxPlayers, 8)`):
      - Color swatch (`PlayerPalette[slot]`), Slot role/name (Host / Peer Name + Short ID + transport badge `LAN`/`Direct`/`Relay` + RTT `ms` / `AI` / `Open` / `Closed`)
      - Host controls per slot: Cycle Slot Kind (`Open` / `AI` / `Closed`), AI Difficulty (`Easy`/`Normal`/`Hard`), Kick peer
      - Race selector (`Earthans` / `Choir` / `Rorgh` / `Unwritten` / `Random`) — editable by Host for AI/self and by each Client for their OWN slot!
      - Team selector (`T1`..`T8`) — editable by Host (and by Client for own slot)
      - Ready status pill (`HOST` / `READY` / `NOT READY`)
  - **Right Column (Lobby Chat & Shared Peers, x=910..1252):**
    - Shared Peer Mesh indicator (`N peers sharing addresses`)
    - Scrollable lobby chat messages
    - Chat input `LineEdit` + `SEND` button
  - **Bottom Action Bar (y=634..720):**
    - Validation status / error message on left
    - For Client: `READY` / `UNREADY` toggle button
    - For Host: primary gold `START ONLINE MATCH` button (enabled when `LobbyValidator.ValidateForStart` succeeds!)

---

## 4. Test Plan & Verification Suite

### 4.1 `tests/Vibecraft.Net.Tests` (xUnit — Fast, Deterministic, Zero Flakiness)

1. **`IdentityAndTicketTests.cs`**:
   - `DeviceId` deterministic derivation, 8×7 hyphenated formatting, Luhn-mod-32 validation rejects single-char typos and transpositions, short ID extraction.
   - `DeviceIdentity.LoadOrCreate` persists `device-cert.pem` + `device-key.pem` and reloads identical `DeviceId` and usable private key.
   - `InviteTicket` round-trip encode/decode (`vcraft1:...`) and `JoinTargetParser` for invite codes, `host:port`, `deviceId@host:port`, and DeviceId address-book lookup.
2. **`PeerAddressBookAndSharingTests.cs`**:
   - Persistent `peers.json` save/reload round-trip, endpoint deduplication & priority sorting (`LanDirect` before `WanDirect` before `Relay`).
   - Introducer `PeerDirectoryMessage` sharing: when Peer B and Peer C join Host A, Host A shares B's and C's DeviceIds + endpoints with each other and both persist them into their `PeerAddressBook`.
3. **`FrameCodecAndProtocolTests.cs`**:
   - Raw and GZip-compressed (`> 2048` bytes) `NetEnvelope` round-trip through `FrameCodec`.
   - Oversized / corrupted frame rejection (`InvalidDataException`).
   - All `NetMessages` types round-trip serialize/deserialize cleanly.
4. **`DiscoveryAndStunTests.cs`**:
   - `LanBeacon` JSON serialize/deserialize & expiry logic.
   - `StunClient.TryParseBindingResponse` parses RFC 5389 `XOR-MAPPED-ADDRESS` and `MAPPED-ADDRESS` packets accurately and rejects mismatched transaction IDs.
5. **`TlsTransportAndRelayTests.cs`**:
   - Real loopback `TlsTcpPeerTransport`: mutual TLS handshake succeeds when `expectedDeviceId` matches, **throws authentication failure when `expectedDeviceId` mismatches** (MITM/pinning protection!).
   - Real loopback `RelayServerCore` + `RelayClient`: Host registers, Client looks up Host by `DeviceId`, Client dials Host **through the relay tunnel**, end-to-end mTLS succeeds inside the spliced tunnel, bidirectional `NetEnvelope` messages pass intact, and mismatched `expectedDeviceId` still fails TLS pinning!
   - `MultiPathDialer`: fails unreachable direct endpoint and falls back automatically to working Relay endpoint!
6. **`MultiplayerLobbyTests.cs`**:
   - Preset checks: `PvpOneVsOne`, `PvpTeams` (2v2 / 4v4), `PvpFfa` (8 players on `ninefold_basin`), `PveCoop` (4 humans vs 4 AIs), `CustomMix`.
   - Enforcement of max 8 online human players (9th client join rejected cleanly with `"Room is full"`).
   - Validation rejects `< 2` active players, `< 2` distinct teams, unready clients, or incompatible 2p map with 4+ slots.
   - Client can change only its own slot's race/team/ready state (attempting to mutate another peer's slot is rejected by Host).
7. **`MultiplayerMatchSyncTests.cs`**:
   - **2-Player Online PvP** (Host + Client, `InMemoryNetworkHub`): both issue real commands (`MoveUnitsCommand`, `GatherCommand`, `TrainUnitCommand`), run 100 ticks, verify identical `DeterminismHash()` and command counts on Host and Client, and verify recorded `ReplayDocument` passes `ReplayPlayer.Verify`!
   - **4-Player Online PvE Co-op** (2 Humans on Team 0 vs 2 AIs on Team 1 on `fourfold_verge`): verifies shared allied vision between the 2 human players, AI bots running authoritatively on Host, identical `DeterminismHash()` on all peers after 120 ticks!
   - **8-Player Online Match** (8 online human clients in 8-player FFA / 4v4 on `ninefold_basin`, AND 4 Humans + 4 AIs mixed PvP/PvE): verifies all 8 peers receive sealed tick frames, issue commands for their respective `PlayerId` (`0..7`), and converge to the **exact same `DeterminismHash()`**!
   - **Real Loopback TCP+mTLS 4-Player Match**: verifies full real-socket mTLS gameplay (2 Humans + 2 AIs) over `TlsTcpPeerTransport`!
   - **Anti-Spoof Security**: Client assigned `PlayerId = 1` sends a `MoveUnitsCommand(PlayerId: 0, ...)` and a `SandboxGrantCommand(PlayerId: 1, ...)` -> Host rejects both; simulation state stays untouched!
   - **Disconnect + Reconnect Catch-Up**: Peer disconnects at tick 30, match continues to tick 80 (with AI takeover optionally active after grace), same `DeviceId` reconnects -> receives `CatchUpSnapshotMessage`, fast-forwards to tick 80, matches Host `DeterminismHash()`, reclaims manual control, and continues in sync to tick 110!
   - **Desync Detection**: Deliberately inject a local mutation on a test client -> verify `DesyncDetectedEvent` fires on the next checkpoint tick with exact tick and local/host hashes!

### 4.2 Headless Smoke Integration (`scripts/headless_smoke.sh`)
Add to `scripts/headless_smoke.sh`:
```bash
run_godot_case multiplayer_lobby "Vibecraft multiplayer: ok" --multiplayer
run_godot_case multiplayer_selftest "Vibecraft multiplayer selftest: ok" --verify-multiplayer
```

### 4.3 Final Verification Commands
Every single command below MUST succeed with zero errors:
1. `./test.sh` (runs `Vibecraft.Sim.Tests`, `Vibecraft.Ai.Tests`, and the new `Vibecraft.Net.Tests` in Release)
2. `dotnet build Vibecraft.sln -c Release --nologo` (verifies `Vibecraft.Sim`, `Vibecraft.Ai`, `Vibecraft.Net`, `Vibecraft.Relay`, `Vibecraft.Client`, `Vibecraft.DataValidator`, and all test projects compile cleanly with zero errors)
3. `./smoke.sh` (runs the full headless Godot smoke suite including existing UI/save/replay/campaign/perf tests + new `multiplayer_lobby` and `multiplayer_selftest` + `Vibecraft.DataValidator`)

---

## 5. Step-by-Step Implementation Order

Execute in this exact sequence, building and testing after each phase so issues are caught immediately:

1. **Phase 1 — Solution & `Vibecraft.Net` Identity + Protocol + Transport**
   - Create `net/Vibecraft.Net/Vibecraft.Net.csproj` and add it (plus `server/Vibecraft.Relay` and `tests/Vibecraft.Net.Tests`) to `Vibecraft.sln`.
   - Implement `Identity/*`, `Protocol/*`, `Transport/*`, `Discovery/*`, `Relay/*`.
   - Implement `server/Vibecraft.Relay/Program.cs` and `scripts/run_relay.sh`.
   - Write and pass `IdentityAndTicketTests`, `PeerAddressBookAndSharingTests`, `FrameCodecAndProtocolTests`, `DiscoveryAndStunTests`, `TlsTransportAndRelayTests`.

2. **Phase 2 — `Vibecraft.Net` Lobby & Authoritative Match Sessions**
   - Implement `Session/LobbyModels.cs`, `Session/SessionEvents.cs`, `Session/MultiplayerHostSession.cs`, `Session/MultiplayerClientSession.cs`.
   - Write and pass `MultiplayerLobbyTests` and `MultiplayerMatchSyncTests` (including 2p PvP, 4p PvE Co-op, 8p online match, real TCP+mTLS, anti-spoof, reconnect catch-up, AI takeover, desync detection).

3. **Phase 3 — Client Local-Player Generalization (`WorldView3D.cs` + `Main.cs`)**
   - Update `WorldView3D.cs` with `_localPlayerId` and allied visibility fix in `HideEnemy` and fog.
   - Refactor `Main.cs` to introduce `_localPlayerId` + `SubmitLocalCommand(PlayerCommand)` and replace hardcoded player-`0` checks + allied overlay/minimap visibility.
   - Verify `dotnet build client/Vibecraft.Client/Vibecraft.Client.csproj` and `./smoke.sh` still pass 100% before adding multiplayer UI!

4. **Phase 4 — Multiplayer UI, Client Wiring & Smoke Tests**
   - Reference `Vibecraft.Net` from `client/Vibecraft.Client/Vibecraft.Client.csproj`.
   - Create `UI/MultiplayerLobbyView.cs` + `UI/MultiplayerLobbyView.tscn`.
   - Update `UI/MainMenuView.cs` with the `MULTIPLAYER` button and updated layout/footer.
   - Create `Main.Multiplayer.cs` (`partial class Main`) wiring lobby, host/client polling, battle sync, in-game chat, reconnect/status banners, `--multiplayer`, and `--verify-multiplayer`.
   - Update `scripts/headless_smoke.sh`, `README.md`, and `docs/70-tech-architecture.md` to document online multiplayer and `Vibecraft.Relay`.
   - Run full verification: `./test.sh` and `./smoke.sh`.
