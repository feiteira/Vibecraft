using Vibecraft.Sim;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Bot;

public sealed record BotResourceNode(
    int NodeId,
    ResourceKind Kind,
    Vec2 Position,
    int Remaining,
    bool HasOwnHearthtap);
