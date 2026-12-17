namespace Vibecraft.Sim.Commands;

public interface ICommandSink
{
    void Submit(PlayerCommand command);
}
