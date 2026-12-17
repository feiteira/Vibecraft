using System.Text;

namespace Vibecraft.Sim.Input;

[Flags]
public enum KeyModifiers
{
    None = 0,
    Ctrl = 1 << 0,
    Shift = 1 << 1,
    Alt = 1 << 2,
    Meta = 1 << 3
}

/// <summary>
/// A physical key or mouse button plus modifiers. Stored in canonical form so
/// equality, dictionary lookups, and conflict detection are layout-independent.
/// </summary>
public readonly record struct KeyBinding
{
    private static readonly Dictionary<string, string> CanonicalCodes = BuildCanonicalCodes();
    private static readonly Dictionary<string, string> CodeAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Esc"] = "Escape",
        ["Return"] = "Enter",
        ["Del"] = "Delete",
        ["Ins"] = "Insert",
        ["PgUp"] = "PageUp",
        ["PgDn"] = "PageDown",
        ["Up"] = "ArrowUp",
        ["Down"] = "ArrowDown",
        ["Left"] = "ArrowLeft",
        ["Right"] = "ArrowRight",
        ["Tilde"] = "Backquote",
        ["Grave"] = "Backquote",
        ["MouseLeft"] = "Mouse1",
        ["MouseRight"] = "Mouse2",
        ["MouseMiddle"] = "Mouse3",
        ["MouseBack"] = "Mouse4",
        ["MouseForward"] = "Mouse5",
        ["ScrollUp"] = "WheelUp",
        ["ScrollDown"] = "WheelDown"
    };

    private static readonly IReadOnlyDictionary<KeyBinding, string> ReservedChords = BuildReservedChords();

    public KeyBinding(string code, KeyModifiers modifiers = KeyModifiers.None)
    {
        if (!TryNormalizeCode(code, out var canonicalCode))
        {
            throw new ArgumentException($"Unknown key code '{code}'.", nameof(code));
        }

        Code = canonicalCode;
        Modifiers = modifiers;
    }

    public string Code { get; }

    public KeyModifiers Modifiers { get; }

    public static bool TryParse(string? text, out KeyBinding binding)
    {
        binding = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts.Any(part => part.Length == 0))
        {
            return false;
        }

        var modifiers = KeyModifiers.None;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (!TryParseModifier(parts[i], out var modifier) || modifiers.HasFlag(modifier))
            {
                return false;
            }

            modifiers |= modifier;
        }

        if (!TryNormalizeCode(parts[^1], out var code))
        {
            return false;
        }

        binding = new KeyBinding(code, modifiers);
        return true;
    }

    public static KeyBinding Parse(string text)
    {
        if (!TryParse(text, out var binding))
        {
            throw new FormatException($"Invalid key binding '{text}'.");
        }

        return binding;
    }

    public static bool TryGetReservedReason(KeyBinding binding, out string reason) =>
        ReservedChords.TryGetValue(binding, out reason!);

    public bool IsReservedByOs(out string reason) => TryGetReservedReason(this, out reason);

    public override string ToString()
    {
        var builder = new StringBuilder();
        if (Modifiers.HasFlag(KeyModifiers.Ctrl))
        {
            builder.Append("Ctrl+");
        }

        if (Modifiers.HasFlag(KeyModifiers.Shift))
        {
            builder.Append("Shift+");
        }

        if (Modifiers.HasFlag(KeyModifiers.Alt))
        {
            builder.Append("Alt+");
        }

        if (Modifiers.HasFlag(KeyModifiers.Meta))
        {
            builder.Append("Meta+");
        }

        builder.Append(Code);
        return builder.ToString();
    }

    public string ToDisplayString() => ToString();

    private static bool TryParseModifier(string token, out KeyModifiers modifier)
    {
        switch (token.Trim().ToUpperInvariant())
        {
            case "CTRL":
            case "CONTROL":
                modifier = KeyModifiers.Ctrl;
                return true;
            case "SHIFT":
                modifier = KeyModifiers.Shift;
                return true;
            case "ALT":
            case "OPTION":
            case "OPT":
                modifier = KeyModifiers.Alt;
                return true;
            case "META":
            case "CMD":
            case "COMMAND":
            case "WIN":
            case "SUPER":
                modifier = KeyModifiers.Meta;
                return true;
            default:
                modifier = KeyModifiers.None;
                return false;
        }
    }

    private static bool TryNormalizeCode(string token, out string code)
    {
        code = string.Empty;
        token = token.Trim();
        if (token.Length == 0)
        {
            return false;
        }

        if (token.Length == 1 && char.IsLetterOrDigit(token[0]))
        {
            var upper = char.ToUpperInvariant(token[0]);
            if (upper is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                code = upper.ToString();
                return true;
            }
        }

        if (CodeAliases.TryGetValue(token, out var aliased))
        {
            token = aliased;
        }

        if (CanonicalCodes.TryGetValue(token, out var canonical))
        {
            code = canonical;
            return true;
        }

        return false;
    }

    private static Dictionary<string, string> BuildCanonicalCodes()
    {
        var codes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var c = 'A'; c <= 'Z'; c++)
        {
            codes[c.ToString()] = c.ToString();
        }

        for (var d = '0'; d <= '9'; d++)
        {
            codes[d.ToString()] = d.ToString();
        }

        for (var n = 1; n <= 24; n++)
        {
            codes[$"F{n}"] = $"F{n}";
        }

        for (var n = 0; n <= 9; n++)
        {
            codes[$"Numpad{n}"] = $"Numpad{n}";
        }

        for (var n = 1; n <= 5; n++)
        {
            codes[$"Mouse{n}"] = $"Mouse{n}";
        }

        foreach (var name in new[]
                 {
                     "Backquote", "Minus", "Equal", "BracketLeft", "BracketRight", "Backslash",
                     "Semicolon", "Quote", "Comma", "Period", "Slash", "Tab", "Space", "Enter",
                     "Escape", "Backspace", "Delete", "Insert", "Home", "End", "PageUp", "PageDown",
                     "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "CapsLock", "Pause",
                     "WheelUp", "WheelDown", "NumpadAdd", "NumpadSubtract", "NumpadMultiply",
                     "NumpadDivide", "NumpadDecimal", "NumpadEnter"
                 })
        {
            codes[name] = name;
        }

        return codes;
    }

    private static IReadOnlyDictionary<KeyBinding, string> BuildReservedChords()
    {
        var reserved = new Dictionary<KeyBinding, string>
        {
            [new KeyBinding("F4", KeyModifiers.Alt)] = "Alt+F4 closes the active window on Windows and Linux.",
            [new KeyBinding("Tab", KeyModifiers.Alt)] = "Alt+Tab switches windows on Windows and Linux.",
            [new KeyBinding("Tab", KeyModifiers.Alt | KeyModifiers.Shift)] = "Alt+Shift+Tab switches windows on Windows and Linux.",
            [new KeyBinding("Delete", KeyModifiers.Ctrl | KeyModifiers.Alt)] = "Ctrl+Alt+Delete is reserved by the operating system.",
            [new KeyBinding("Tab", KeyModifiers.Meta)] = "Meta+Tab switches applications on macOS.",
            [new KeyBinding("Q", KeyModifiers.Meta)] = "Meta+Q quits applications on macOS.",
            [new KeyBinding("W", KeyModifiers.Meta)] = "Meta+W closes windows on macOS.",
            [new KeyBinding("H", KeyModifiers.Meta)] = "Meta+H hides applications on macOS.",
            [new KeyBinding("M", KeyModifiers.Meta)] = "Meta+M minimizes windows on macOS.",
            [new KeyBinding("Space", KeyModifiers.Meta)] = "Meta+Space opens Spotlight on macOS.",
            [new KeyBinding("Backquote", KeyModifiers.Meta)] = "Meta+Backquote cycles windows on macOS."
        };

        return reserved;
    }
}
