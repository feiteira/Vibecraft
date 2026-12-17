namespace Vibecraft.Sim.Input;

public enum HotkeyIssueSeverity
{
    Warning,
    Error
}

public sealed record HotkeyValidationIssue(
    HotkeyIssueSeverity Severity,
    string Code,
    string Message,
    string? ActionId = null,
    KeyBinding? Binding = null);

public static class HotkeyIssueCodes
{
    public const string UnknownAction = "unknown-action";
    public const string ParseError = "parse-error";
    public const string ReservedChord = "reserved-chord";
    public const string UnboundAction = "unbound-action";
    public const string TooManyBindings = "too-many-bindings";
    public const string DuplicateBinding = "duplicate-binding";
    public const string Conflict = "conflict";
}

public static class HotkeyProfileValidator
{
    /// <summary>
    /// Validates bindings and conflicts. Conflicts are scoped to an action's
    /// conflict group, so two unit cards may reuse the same ability key.
    /// </summary>
    public static IReadOnlyList<HotkeyValidationIssue> Validate(
        HotkeyProfile profile,
        HotkeyActionCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(catalog);

        var issues = new List<HotkeyValidationIssue>();
        var seenByGroup = new Dictionary<string, Dictionary<KeyBinding, (string ActionId, int Index)>>(StringComparer.Ordinal);
        var unboundReported = new HashSet<string>(StringComparer.Ordinal);
        var bindings = profile.Bindings;

        foreach (var (actionId, rawBindings) in bindings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (!catalog.TryGetAction(actionId, out var action))
            {
                issues.Add(new HotkeyValidationIssue(
                    HotkeyIssueSeverity.Error,
                    HotkeyIssueCodes.UnknownAction,
                    $"Unknown action '{actionId}' has {rawBindings.Count} binding(s).",
                    actionId));
                continue;
            }

            var validBindings = new List<KeyBinding>();
            foreach (var raw in rawBindings)
            {
                if (!KeyBinding.TryParse(raw, out var binding))
                {
                    issues.Add(new HotkeyValidationIssue(
                        HotkeyIssueSeverity.Error,
                        HotkeyIssueCodes.ParseError,
                        $"Binding '{raw}' for '{actionId}' is not valid.",
                        actionId));
                    continue;
                }

                if (binding.IsReservedByOs(out var reason))
                {
                    issues.Add(new HotkeyValidationIssue(
                        HotkeyIssueSeverity.Error,
                        HotkeyIssueCodes.ReservedChord,
                        $"Binding '{binding}' for '{actionId}' is reserved: {reason}",
                        actionId,
                        binding));
                }

                validBindings.Add(binding);
            }

            if (validBindings.Count == 0)
            {
                if (unboundReported.Add(actionId))
                {
                    issues.Add(new HotkeyValidationIssue(
                        HotkeyIssueSeverity.Warning,
                        HotkeyIssueCodes.UnboundAction,
                        $"Action '{actionId}' has no valid binding.",
                        actionId));
                }

                continue;
            }

            if (validBindings.Count > 2)
            {
                issues.Add(new HotkeyValidationIssue(
                    HotkeyIssueSeverity.Warning,
                    HotkeyIssueCodes.TooManyBindings,
                    $"Action '{actionId}' has {validBindings.Count} bindings; the editor supports at most 2.",
                    actionId));
            }

            if (!seenByGroup.TryGetValue(action.ConflictGroup, out var groupBindings))
            {
                groupBindings = new Dictionary<KeyBinding, (string ActionId, int Index)>();
                seenByGroup[action.ConflictGroup] = groupBindings;
            }

            for (var index = 0; index < validBindings.Count; index++)
            {
                var binding = validBindings[index];
                if (groupBindings.TryGetValue(binding, out var existing))
                {
                    if (existing.ActionId == actionId)
                    {
                        issues.Add(new HotkeyValidationIssue(
                            HotkeyIssueSeverity.Warning,
                            HotkeyIssueCodes.DuplicateBinding,
                            $"Action '{actionId}' lists '{binding}' more than once.",
                            actionId,
                            binding));
                    }
                    else
                    {
                        issues.Add(new HotkeyValidationIssue(
                            HotkeyIssueSeverity.Error,
                            HotkeyIssueCodes.Conflict,
                            $"Binding '{binding}' is used by both '{existing.ActionId}' and '{actionId}' in conflict group '{action.ConflictGroup}'.",
                            actionId,
                            binding));
                    }
                }
                else
                {
                    groupBindings[binding] = (actionId, index);
                }
            }
        }

        foreach (var action in catalog.Actions)
        {
            if (!bindings.ContainsKey(action.Id) && unboundReported.Add(action.Id))
            {
                issues.Add(new HotkeyValidationIssue(
                    HotkeyIssueSeverity.Warning,
                    HotkeyIssueCodes.UnboundAction,
                    $"Action '{action.Id}' has no binding.",
                    action.Id));
            }
        }

        return issues;
    }
}
