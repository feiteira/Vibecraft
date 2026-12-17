namespace Vibecraft.Sim.Commands;

public sealed record CensusCommand : PlayerCommand
{
    public CensusCommand(int playerId)
        : base(playerId)
    {
    }
}
