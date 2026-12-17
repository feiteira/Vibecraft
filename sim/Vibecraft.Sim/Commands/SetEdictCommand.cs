namespace Vibecraft.Sim.Commands;

public sealed record SetEdictCommand : PlayerCommand
{
    public SetEdictCommand(int playerId, string edictId)
        : base(playerId)
    {
        EdictId = CommandValidation.ValidateTypeId(edictId, nameof(edictId));
    }

    public string EdictId { get; }
}
