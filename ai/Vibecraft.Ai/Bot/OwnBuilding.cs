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
    int ResearchQueueCount = 0,
    ConstructionMode ConstructionMode = ConstructionMode.WorkerChannel,
    bool IsPowerStalled = false,
    bool IsDraftStalled = false,
    int DraftingEchoHp = 0,
    int DraftingEchoMaxHp = 0,
    bool IsPowered = true,
    int InitChannelTicksRemaining = 0,
    bool ForagerConsumed = false);
