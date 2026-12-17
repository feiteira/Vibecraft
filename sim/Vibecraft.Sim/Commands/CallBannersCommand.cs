namespace Vibecraft.Sim.Commands;

public sealed record CallBannersCommand : PlayerCommand
{
    public CallBannersCommand(int playerId)
        : base(playerId)
    {
    }
}
