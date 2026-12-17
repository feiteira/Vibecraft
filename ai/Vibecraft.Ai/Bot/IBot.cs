using Vibecraft.Sim.Commands;

namespace Vibecraft.Ai.Bot;

public interface IBot
{
    string Name { get; }

    IReadOnlyList<PlayerCommand> Decide(BotContext context);
}
