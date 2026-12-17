using Vibecraft.Sim;

namespace Vibecraft.Ai.Belief;

public sealed record VisibleEnemy(
    int UnitId,
    string UnitTypeId,
    Vec2 Position,
    bool IsBuilding = false,
    int Hp = 0,
    int MaxHp = 0,
    int Shield = 0,
    int MaxShield = 0);
