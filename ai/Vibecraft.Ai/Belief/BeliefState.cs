namespace Vibecraft.Ai.Belief;

public sealed class BeliefState : IBeliefState
{
    private readonly Dictionary<int, EnemyContact> _contacts = new();

    public IReadOnlyCollection<EnemyContact> KnownEnemies =>
        _contacts.Values.OrderBy(contact => contact.UnitId).ToArray();

    public bool TryGetContact(int unitId, out EnemyContact? contact) =>
        _contacts.TryGetValue(unitId, out contact);

    public void Update(int tick, IReadOnlyList<VisibleEnemy> visibleEnemies)
    {
        if (tick < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tick), "Tick must be non-negative.");
        }

        ArgumentNullException.ThrowIfNull(visibleEnemies);

        var seen = new HashSet<int>();
        foreach (var enemy in visibleEnemies)
        {
            ArgumentNullException.ThrowIfNull(enemy);

            if (enemy.UnitId < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(visibleEnemies), "Enemy unit id must be non-negative.");
            }

            if (string.IsNullOrWhiteSpace(enemy.UnitTypeId))
            {
                throw new ArgumentException("Enemy unit type id must not be empty.", nameof(visibleEnemies));
            }

            if (!float.IsFinite(enemy.Position.X) || !float.IsFinite(enemy.Position.Y))
            {
                throw new ArgumentException("Enemy position must be finite.", nameof(visibleEnemies));
            }

            if (!seen.Add(enemy.UnitId))
            {
                throw new ArgumentException($"Duplicate visible enemy id {enemy.UnitId}.", nameof(visibleEnemies));
            }
        }

        foreach (var contact in _contacts.Values)
        {
            if (contact.IsCurrentlyVisible)
            {
                _contacts[contact.UnitId] = contact with { IsCurrentlyVisible = false };
            }
        }

        foreach (var enemy in visibleEnemies)
        {
            _contacts[enemy.UnitId] = new EnemyContact(
                enemy.UnitId,
                enemy.UnitTypeId,
                enemy.Position,
                tick,
                true,
                enemy.IsBuilding,
                enemy.Hp,
                enemy.MaxHp,
                enemy.Shield,
                enemy.MaxShield);
        }
    }

    public bool Forget(int unitId) => _contacts.Remove(unitId);
}
