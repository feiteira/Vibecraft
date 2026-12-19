namespace Vibecraft.Net.Protocol;

/// <summary>Protocol-wide constants shared by hosts, clients and the relay server.</summary>
public static class NetConstants
{
    public const int ProtocolVersion = 1;
    public const int MaxOnlinePlayers = 8;
    public const int MaxRoomSlots = 8;
    public const int DefaultListenPort = 27440;
    public const int DefaultDiscoveryPort = 27441;
    public const int DefaultRelayPort = 27442;
    public const string MulticastGroup = "239.255.77.77";
    public const int MaxFrameBytes = 4 * 1024 * 1024;
    public const int CompressionThresholdBytes = 2048;
    public const int HashCheckpointIntervalTicks = 20;
    public const int DefaultInputDelayTicks = 2;
    public const int MaxCatchupTicksPerFrame = 4;
    public const int HeartbeatIntervalMs = 2000;
    public const int PeerTimeoutMs = 12000;
    public const int DisconnectGraceTicks = 300;
}
