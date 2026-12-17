using Vibecraft.Sim;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Bot;

public sealed record OwnBuilding(
    int BuildingId,
    string BuildingTypeId,
    BuildingRole Role,
    Vec2 Position,
    float Radius,
    bool IsComplete,
    int QueueCount,
    bool IsIdle,
    string? AddonId = null,
    bool AddonComplete = false,
    IReadOnlyList<string>? ResearchQueueUpgradeIds = null,
    int ResearchQueueCount = 0);
