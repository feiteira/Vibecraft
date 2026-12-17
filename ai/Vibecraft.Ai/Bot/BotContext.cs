using Vibecraft.Ai.Belief;

namespace Vibecraft.Ai.Bot;

public sealed record BotContext(
    int PlayerId,
    int Tick,
    IReadOnlyList<OwnUnit> OwnUnits,
    IBeliefState Belief,
    BotEconomy? Economy = null,
    IReadOnlyList<OwnBuilding>? OwnBuildings = null,
    IReadOnlyList<BotResourceNode>? ResourceNodes = null,
    TeamCoordinator? Team = null);
