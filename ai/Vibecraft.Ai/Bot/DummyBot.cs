using Vibecraft.Sim.Commands;

namespace Vibecraft.Ai.Bot;

public sealed class DummyBot : IBot
{
    public string Name => "AI-0 Dummy";

    public IReadOnlyList<PlayerCommand> Decide(BotContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Array.Empty<PlayerCommand>();
    }
}
