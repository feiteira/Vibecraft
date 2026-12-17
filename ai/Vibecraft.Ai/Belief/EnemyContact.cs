using Vibecraft.Sim;

namespace Vibecraft.Ai.Belief;

public sealed record EnemyContact(
    int UnitId,
    string UnitTypeId,
    Vec2 LastSeenPosition,
    int LastSeenTick,
    bool IsCurrentlyVisible,
    bool IsBuilding,
    int Hp = 0,
    int MaxHp = 0,
    int Shield = 0,
    int MaxShield = 0);
