namespace Vibecraft.Sim.Commands;

public sealed record UnloadTransportCommand : PlayerCommand
{
    public UnloadTransportCommand(int playerId, int transportUnitId)
        : base(playerId)
    {
        TransportUnitId = CommandValidation.ValidateEntityId(transportUnitId, nameof(transportUnitId));
    }

    public int TransportUnitId { get; }
}
