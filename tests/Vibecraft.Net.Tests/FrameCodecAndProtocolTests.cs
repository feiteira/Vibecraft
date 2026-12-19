using System.Buffers.Binary;
using Vibecraft.Net.Identity;
using Vibecraft.Net.Protocol;
using Vibecraft.Sim.Replays;

namespace Vibecraft.Net.Tests;

public class FrameCodecAndProtocolTests
{
    [Fact]
    public async Task FrameCodec_RoundTripsRawAndCompressed()
    {
        await using var stream = new MemoryStream();
        var small = NetEnvelope.Create(NetMessageKinds.Ping, new PingMessage(42));
        var large = NetEnvelope.Create(NetMessageKinds.Chat,
            new ChatMessage("dev", "name", 1, "lobby", new string('x', 5000), 7));
        await FrameCodec.WriteFrameAsync(stream, small);
        await FrameCodec.WriteFrameAsync(stream, large);
        stream.Position = 0;

        var first = await FrameCodec.ReadFrameAsync(stream);
        Assert.NotNull(first);
        Assert.Equal(NetMessageKinds.Ping, first!.Kind);
        Assert.Equal(42, first.DeserializePayload<PingMessage>().SentUnixMs);

        var second = await FrameCodec.ReadFrameAsync(stream);
        Assert.NotNull(second);
        Assert.Equal(NetMessageKinds.Chat, second!.Kind);
        Assert.Equal(5000, second.DeserializePayload<ChatMessage>().Text.Length);

        Assert.Null(await FrameCodec.ReadFrameAsync(stream));
    }

    [Fact]
    public async Task FrameCodec_RejectsOversizedAndUnknownFrames()
    {
        await using var oversized = new MemoryStream();
        var header = new byte[FrameCodec.HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0, 4), NetConstants.MaxFrameBytes + 1);
        header[4] = FrameCodec.FlagRaw;
        oversized.Write(header);
        oversized.Position = 0;
        await Assert.ThrowsAsync<InvalidDataException>(() => FrameCodec.ReadFrameAsync(oversized)!);

        await using var unknownFlag = new MemoryStream();
        var smallHeader = new byte[FrameCodec.HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(smallHeader.AsSpan(0, 4), 1);
        smallHeader[4] = 0x05;
        unknownFlag.Write(smallHeader);
        unknownFlag.WriteByte(0x7b);
        unknownFlag.Position = 0;
        await Assert.ThrowsAsync<InvalidDataException>(() => FrameCodec.ReadFrameAsync(unknownFlag)!);
    }

    [Fact]
    public async Task AllMessages_RoundTripThroughEnvelopes()
    {
        var identity = DeviceIdentity.CreateEphemeral();
        using (identity)
        {
            var lobby = RoomLobbySnapshot();
            var messages = new (string Kind, object Payload)[]
            {
                (NetMessageKinds.Hello, new HelloMessage(1, "0.1.1", "Me", "room", "secret", new[] { new PeerEndpoint(PeerEndpointKind.LanDirect, "10.0.0.1", 27440) })),
                (NetMessageKinds.HelloAck, new HelloAckMessage(true, null, identity.DeviceId, "room", "Room", 1, false, lobby)),
                (NetMessageKinds.Ping, new PingMessage(1)),
                (NetMessageKinds.Pong, new PongMessage(1)),
                (NetMessageKinds.PeerEndpoints, new PeerEndpointsAnnounceMessage(new[] { new PeerEndpoint(PeerEndpointKind.WanDirect, "1.2.3.4", 27440) })),
                (NetMessageKinds.PeerDirectory, new PeerDirectoryMessage(identity.DeviceId, new[] { new SharedPeerRecord(identity.DeviceId, "P", Array.Empty<PeerEndpoint>()) })),
                (NetMessageKinds.LobbyState, new LobbyStateMessage(lobby)),
                (NetMessageKinds.LobbyUpdate, new LobbyUpdateRequestMessage("race", 1, "choir", null, null)),
                (NetMessageKinds.Chat, new ChatMessage("d", "n", 1, "lobby", "hi", 9)),
                (NetMessageKinds.Kick, new KickPeerMessage("bye")),
                (NetMessageKinds.MatchStart, new MatchStartMessage("m", "hearthline_crossing", 20, 5, 2, 20, true, new[] { new MatchParticipantDto(0, "earthans", 0, 0, "Host", false, true) })),
                (NetMessageKinds.ClientCommand, new ClientCommandMessage(3, 1, new ReplayCommandDto { Kind = "stop_units", PlayerId = 1, UnitIds = new[] { 4 } })),
                (NetMessageKinds.TickFrame, new TickFrameMessage(5, new[] { new ReplayCommandDto { Kind = "stop_units", PlayerId = 1, UnitIds = new[] { 4 } } }, "abc", false, null)),
                (NetMessageKinds.PauseToggle, new PauseToggleMessage(true)),
                (NetMessageKinds.Resign, new ResignMessage()),
                (NetMessageKinds.CatchUp, new CatchUpSnapshotMessage(new MatchStartMessage("m", "s", 20, 1, 2, 20, true, Array.Empty<MatchParticipantDto>()), 10, "h", Array.Empty<SealedTickDto>())),
                (NetMessageKinds.DesyncReport, new DesyncReportMessage(4, "a", "b")),
                (NetMessageKinds.PeerStatus, new PeerStatusMessage("d", "n", 1, "connected", null))
            };

            await using var stream = new MemoryStream();
            foreach (var (kind, payload) in messages)
            {
                await FrameCodec.WriteFrameAsync(stream, NetEnvelope.Create(kind, payload));
            }

            stream.Position = 0;
            foreach (var (kind, _) in messages)
            {
                var envelope = await FrameCodec.ReadFrameAsync(stream);
                Assert.NotNull(envelope);
                Assert.Equal(kind, envelope!.Kind);
            }
        }
    }

    private static LobbyStateSnapshot RoomLobbySnapshot() =>
        new(
            new RoomSettingsSnapshot("ROOM", "SECRET", "Room", "hearthline_crossing", "PvpOneVsOne", true, true, 2, true),
            new[]
            {
                new LobbySlotSnapshot(0, "Human", null, "Host", "earthans", 0, "Normal", true, true, 12, "Local", true),
                new LobbySlotSnapshot(1, "Open", null, "Open Slot", "random", 1, "Normal", false, false, 0, "—", false)
            },
            1,
            8,
            "host",
            "Host",
            "vcraft1:abc");
}
