using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;

namespace Vibecraft.Ai.Tests;

public class DummyBotTests
{
    [Fact]
    public void DummyBot_ReturnsNoCommands()
    {
        var bot = new DummyBot();
        var context = new BotContext(0, 0, Array.Empty<OwnUnit>(), new BeliefState());

        Assert.Equal("AI-0 Dummy", bot.Name);
        Assert.Empty(bot.Decide(context));
    }

    [Fact]
    public void DummyBot_RejectsNullContext()
    {
        var bot = new DummyBot();
        Assert.Throws<ArgumentNullException>(() => bot.Decide(null!));
    }
}
