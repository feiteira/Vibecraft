namespace Vibecraft.Sim.Input;

/// <summary>Ordered, duplicate-free selection of unit ids.</summary>
public sealed class SelectionState
{
    private readonly List<int> _unitIds = new();

    public IReadOnlyList<int> UnitIds => _unitIds;

    public int Count => _unitIds.Count;

    public bool Contains(int unitId) => _unitIds.Contains(unitId);

    public void Select(IEnumerable<int> unitIds)
    {
        ArgumentNullException.ThrowIfNull(unitIds);
        _unitIds.Clear();
        AddDistinct(unitIds);
    }

    public void Add(IEnumerable<int> unitIds)
    {
        ArgumentNullException.ThrowIfNull(unitIds);
        AddDistinct(unitIds);
    }

    public void Remove(IEnumerable<int> unitIds)
    {
        ArgumentNullException.ThrowIfNull(unitIds);
        var toRemove = new HashSet<int>(unitIds);
        _unitIds.RemoveAll(toRemove.Contains);
    }

    public void Clear() => _unitIds.Clear();

    private void AddDistinct(IEnumerable<int> unitIds)
    {
        var seen = new HashSet<int>(_unitIds);
        foreach (var unitId in unitIds)
        {
            if (seen.Add(unitId))
            {
                _unitIds.Add(unitId);
            }
        }
    }
}

/// <summary>
/// Control-group selection logic shared by the human client and tests. The bot
/// never uses this layer; it issues commands directly.
/// </summary>
public sealed class ControlGroupController
{
    public const int DefaultGroupCount = 10;

    private readonly List<int>[] _groups;

    public ControlGroupController(SelectionState? selection = null, int groupCount = DefaultGroupCount)
    {
        if (groupCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(groupCount), "At least one control group is required.");
        }

        Selection = selection ?? new SelectionState();
        _groups = new List<int>[groupCount];
        for (var i = 0; i < groupCount; i++)
        {
            _groups[i] = new List<int>();
        }
    }

    public SelectionState Selection { get; }

    public int GroupCount => _groups.Length;

    public int GetGroupSize(int groupIndex)
    {
        ValidateGroupIndex(groupIndex);
        return _groups[groupIndex].Count;
    }

    public IReadOnlyList<int> GetGroup(int groupIndex)
    {
        ValidateGroupIndex(groupIndex);
        return _groups[groupIndex].ToArray();
    }

    /// <summary>
    /// Replaces a group with the current selection. An empty selection is a no-op;
    /// use <see cref="RemoveSelectionFromGroup"/> or <see cref="StealSelectionToGroup"/> to change membership.
    /// </summary>
    public void CreateFromSelection(int groupIndex)
    {
        ValidateGroupIndex(groupIndex);
        if (Selection.Count == 0)
        {
            return;
        }

        _groups[groupIndex] = Selection.UnitIds.ToList();
    }

    public void AddSelectionToGroup(int groupIndex)
    {
        ValidateGroupIndex(groupIndex);
        AddDistinct(_groups[groupIndex], Selection.UnitIds);
    }

    public void RemoveSelectionFromGroup(int groupIndex)
    {
        ValidateGroupIndex(groupIndex);
        var toRemove = new HashSet<int>(Selection.UnitIds);
        _groups[groupIndex].RemoveAll(toRemove.Contains);
    }

    /// <summary>Adds the selection to a group and removes it from every other group.</summary>
    public void StealSelectionToGroup(int groupIndex)
    {
        ValidateGroupIndex(groupIndex);
        var selected = Selection.UnitIds.ToArray();
        if (selected.Length == 0)
        {
            return;
        }

        var selectedSet = selected.ToHashSet();
        for (var i = 0; i < _groups.Length; i++)
        {
            if (i != groupIndex)
            {
                _groups[i].RemoveAll(selectedSet.Contains);
            }
        }

        AddDistinct(_groups[groupIndex], selected);
    }

    /// <summary>
    /// Removes dead units from a group and selects the survivors. Returns an empty
    /// list without changing the current selection when the group is empty.
    /// </summary>
    public IReadOnlyList<int> RecallGroup(int groupIndex, Func<int, bool>? isAlive = null)
    {
        ValidateGroupIndex(groupIndex);
        if (isAlive is not null)
        {
            _groups[groupIndex].RemoveAll(unitId => !isAlive(unitId));
        }

        if (_groups[groupIndex].Count == 0)
        {
            return Array.Empty<int>();
        }

        Selection.Select(_groups[groupIndex]);
        return _groups[groupIndex].ToArray();
    }

    /// <summary>Removes dead units from every control group. Current selection is left to the caller.</summary>
    public void PruneDead(Func<int, bool> isAlive)
    {
        ArgumentNullException.ThrowIfNull(isAlive);
        foreach (var group in _groups)
        {
            group.RemoveAll(unitId => !isAlive(unitId));
        }
    }

    private void ValidateGroupIndex(int groupIndex)
    {
        if (groupIndex < 0 || groupIndex >= _groups.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(groupIndex),
                groupIndex,
                $"Control group index must be between 0 and {_groups.Length - 1}.");
        }
    }

    private static void AddDistinct(List<int> target, IEnumerable<int> unitIds)
    {
        var seen = new HashSet<int>(target);
        foreach (var unitId in unitIds)
        {
            if (seen.Add(unitId))
            {
                target.Add(unitId);
            }
        }
    }
}
