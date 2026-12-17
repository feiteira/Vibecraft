namespace Vibecraft.Ai.Belief;

public interface IBeliefState
{
    IReadOnlyCollection<EnemyContact> KnownEnemies { get; }

    bool TryGetContact(int unitId, out EnemyContact? contact);
}
