namespace Vibecraft.Sim.Input;

/// <summary>
/// Compiled lookup from physical key binding to action id. Unknown actions,
/// invalid bindings, reserved chords, and later duplicates in a conflict are
/// ignored; the validator identifies them for the editor.
/// </summary>
public sealed class HotkeyResolver
{
    private readonly Dictionary<KeyBinding, string> _actionByBinding;

    private HotkeyResolver(Dictionary<KeyBinding, string> actionByBinding)
    {
        _actionByBinding = actionByBinding;
    }

    public int Count => _actionByBinding.Count;

    public IReadOnlyDictionary<KeyBinding, string> Bindings => _actionByBinding;

    public static HotkeyResolver Compile(HotkeyProfile profile, HotkeyActionCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(catalog);

        var actionByBinding = new Dictionary<KeyBinding, string>();
        foreach (var action in catalog.Actions)
        {
            foreach (var raw in profile.GetBindingStrings(action.Id))
            {
                if (!KeyBinding.TryParse(raw, out var binding) || binding.IsReservedByOs(out _))
                {
                    continue;
                }

                // Catalog order wins when a malformed profile contains a conflict.
                actionByBinding.TryAdd(binding, action.Id);
            }
        }

        return new HotkeyResolver(actionByBinding);
    }

    public bool TryGetAction(KeyBinding input, out string actionId) =>
        _actionByBinding.TryGetValue(input, out actionId!);

    public bool TryGetAction(string input, out string actionId)
    {
        if (!KeyBinding.TryParse(input, out var binding))
        {
            actionId = string.Empty;
            return false;
        }

        return TryGetAction(binding, out actionId);
    }
}
