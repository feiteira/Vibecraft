using Vibecraft.Sim;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Bot;

public sealed record OwnUnit(
    int UnitId,
    string UnitTypeId,
    Vec2 Position,
    MovementClass MovementClass,
    float Radius,
    bool IsIdle,
    int? GatherNodeId = null,
    int StandardCooldownTicks = 0,
    bool HasPlantedStandard = false,
    int Hp = 0,
    int MaxHp = 0,
    int Shield = 0,
    int MaxShield = 0,
    bool IsSilenced = false,
    bool IsObserved = false,
    IReadOnlyDictionary<string, int>? AbilityCooldowns = null,
    string Reading = "A",
    bool IsScriptedLocked = false,
    int? BuildTargetBuildingId = null,
    string? Tag = null,
    string? DisplayName = null,
    StoryUnitRole? StoryRole = null,
    bool Invulnerable = false);
