namespace Vibecraft.Sim.Commands;

public sealed record AdvanceStoryCommand : PlayerCommand
{
    public AdvanceStoryCommand(int playerId) : base(playerId) { }
}
