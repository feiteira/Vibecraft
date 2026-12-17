namespace Vibecraft.Sim.Commands;

public sealed record LoadTransportCommand : PlayerCommand
{
    public LoadTransportCommand(int playerId, int transportUnitId, IEnumerable<int> passengerUnitIds)
        : base(playerId)
    {
        TransportUnitId = CommandValidation.ValidateEntityId(transportUnitId, nameof(transportUnitId));
        PassengerUnitIds = CommandValidation.CopyUnitIds(passengerUnitIds);
        if (PassengerUnitIds.Contains(transportUnitId))
        {
            throw new ArgumentException("A transport cannot load itself.", nameof(passengerUnitIds));
        }
    }

    public int TransportUnitId { get; }

    public IReadOnlyList<int> PassengerUnitIds { get; }
}
