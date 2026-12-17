namespace Vibecraft.Sim.Commands;

public sealed record SetSuccessionCommand : PlayerCommand
{
    public SetSuccessionCommand(int playerId, string biomeId)
        : base(playerId)
    {
        BiomeId = CommandValidation.ValidateTypeId(biomeId, nameof(biomeId));
    }

    public string BiomeId { get; }
}
