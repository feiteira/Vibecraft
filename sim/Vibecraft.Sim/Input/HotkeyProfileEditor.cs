namespace Vibecraft.Sim.Input;

public sealed record HotkeyEditResult(bool Success, HotkeyProfile Profile, string? Error);

/// <summary>
/// Validation-friendly editing helpers for the client hotkey settings screen.
/// Failed edits return the original profile unchanged plus a human-readable error.
/// </summary>
public static class HotkeyProfileEditor
{
    public const int MaxBindingsPerAction = 2;

    public static HotkeyEditResult TrySetBinding(
        HotkeyProfile profile,
        HotkeyActionCatalog catalog,
        string actionId,
        int slot,
        string rawBinding)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(catalog);
        if (!catalog.TryGetAction(actionId, out _))
        {
            return new HotkeyEditResult(false, profile, $"Unknown hotkey action '{actionId}'.");
        }

        if (slot < 0 || slot >= MaxBindingsPerAction)
        {
            return new HotkeyEditResult(false, profile, $"Binding slot must be 1 or {MaxBindingsPerAction}.");
        }

        if (!KeyBinding.TryParse(rawBinding, out var binding))
        {
            return new HotkeyEditResult(false, profile, $"Binding '{rawBinding}' is not valid.");
        }

        if (binding.IsReservedByOs(out var reservedReason))
        {
            return new HotkeyEditResult(false, profile, $"Binding '{binding}' is reserved: {reservedReason}");
        }

        var current = profile.GetBindingStrings(actionId).ToList();
        if (slot == 1 && current.Count < 1)
        {
            return new HotkeyEditResult(false, profile, "Set slot 1 before adding a second binding.");
        }

        var canonical = binding.ToString();
        if (current.Count > slot &&
            KeyBinding.TryParse(current[slot], out var existingBinding) &&
            string.Equals(existingBinding.ToString(), canonical, StringComparison.Ordinal))
        {
            return new HotkeyEditResult(false, profile, $"Slot {slot + 1} already uses '{canonical}'.");
        }

        if (current.Count > slot)
        {
            current[slot] = canonical;
        }
        else
        {
            current.Add(canonical);
        }

        return ValidateCandidate(profile, catalog, actionId, current);
    }

    public static HotkeyEditResult TryClearBinding(
        HotkeyProfile profile,
        HotkeyActionCatalog catalog,
        string actionId,
        int slot)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(catalog);
        if (!catalog.TryGetAction(actionId, out _))
        {
            return new HotkeyEditResult(false, profile, $"Unknown hotkey action '{actionId}'.");
        }

        if (slot < 0 || slot >= MaxBindingsPerAction)
        {
            return new HotkeyEditResult(false, profile, $"Binding slot must be 1 or {MaxBindingsPerAction}.");
        }

        var current = profile.GetBindingStrings(actionId).ToList();
        if (slot >= current.Count)
        {
            return new HotkeyEditResult(true, profile, null);
        }

        current.RemoveAt(slot);
        return ValidateCandidate(profile, catalog, actionId, current);
    }

    public static HotkeyEditResult ResetFrom(HotkeyProfile source, string newId = "custom", string newName = "Custom")
    {
        ArgumentNullException.ThrowIfNull(source);
        var clone = source.Clone(newId, newName);
        return new HotkeyEditResult(true, clone, null);
    }

    private static HotkeyEditResult ValidateCandidate(
        HotkeyProfile original,
        HotkeyActionCatalog catalog,
        string actionId,
        IReadOnlyList<string> bindings)
    {
        var candidate = original.Clone();
        candidate.SetBindings(actionId, bindings);
        var issues = HotkeyProfileValidator.Validate(candidate, catalog);
        var blocking = issues.FirstOrDefault(issue =>
            issue.Severity == HotkeyIssueSeverity.Error ||
            issue.Code is HotkeyIssueCodes.TooManyBindings or HotkeyIssueCodes.DuplicateBinding);
        if (blocking is not null)
        {
            return new HotkeyEditResult(false, original, blocking.Message);
        }

        return new HotkeyEditResult(true, candidate, null);
    }
}
