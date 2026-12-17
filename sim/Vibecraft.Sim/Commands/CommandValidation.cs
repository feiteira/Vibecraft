namespace Vibecraft.Sim.Commands;

internal static class CommandValidation
{
    public static IReadOnlyList<int> CopyUnitIds(IEnumerable<int> unitIds)
    {
        ArgumentNullException.ThrowIfNull(unitIds);

        var ids = unitIds.ToArray();
        if (ids.Length == 0)
        {
            throw new ArgumentException("A command must target at least one unit.", nameof(unitIds));
        }

        var seen = new HashSet<int>();
        foreach (var id in ids)
        {
            if (id < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(unitIds), "Unit ids must be non-negative.");
            }

            if (!seen.Add(id))
            {
                throw new ArgumentException($"Duplicate unit id {id}.", nameof(unitIds));
            }
        }

        return Array.AsReadOnly(ids);
    }

    public static int ValidateEntityId(int entityId, string parameterName)
    {
        if (entityId < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Entity id must be non-negative.");
        }

        return entityId;
    }

    public static string ValidateTypeId(string typeId, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(typeId))
        {
            throw new ArgumentException("Type id must not be empty.", parameterName);
        }

        return typeId;
    }

    public static Vec2 ValidatePoint(Vec2 point, string parameterName)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
        {
            throw new ArgumentException("Target must be finite.", parameterName);
        }

        return point;
    }
}
