using Godot;

namespace Vibecraft.Client.UI;

public sealed record HotkeyActionRow(int Index, string Label, bool Selected);
public sealed record HotkeyIssueLine(string Text, Color Color);
public sealed record SettingsViewState(
    string ProfileName,
    int ActionCount,
    int ErrorCount,
    int WarningCount,
    IReadOnlyList<HotkeyActionRow> Rows,
    int Page,
    int PageCount,
    bool CanPrev,
    bool CanNext,
    string? SelectedActionId,
    string? SelectedName,
    string? SelectedMeta,
    string? SelectedDescription,
    string? Slot1Label,
    string? Slot2Label,
    bool CapturingSlot1,
    bool CapturingSlot2,
    bool CanClearSlot1,
    bool CanClearSlot2,
    bool CanBindSlot2,
    IReadOnlyList<HotkeyIssueLine> Issues,
    string? Error,
    string? Message,
    bool Capturing);

public partial class SettingsView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Action<int> _onSelect = _ => { };
    private Action _onPrevPage = () => { };
    private Action _onNextPage = () => { };
    private Action<string, int> _onStartCapture = (_, _) => { };
    private Action<string, int> _onClearSlot = (_, _) => { };
    private Action _onReset = () => { };
    private Action _onBack = () => { };
    private Control? _root;
    private bool _built;
    private SettingsViewState? _lastState;

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        Action<int> onSelect,
        Action onPrevPage,
        Action onNextPage,
        Action<string, int> onStartCapture,
        Action<string, int> onClearSlot,
        Action onReset,
        Action onBack)
    {
        _palette = palette;
        _fonts = fonts;
        _onSelect = onSelect;
        _onPrevPage = onPrevPage;
        _onNextPage = onNextPage;
        _onStartCapture = onStartCapture;
        _onClearSlot = onClearSlot;
        _onReset = onReset;
        _onBack = onBack;
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        _root = new Control { Position = Vector2.Zero, Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Stop };
        AddChild(_root);
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_lastState is not null)
        {
            Refresh(_lastState);
        }
    }

    public void Refresh(SettingsViewState state)
    {
        if (!_built || _root is null)
        {
            return;
        }

        _lastState = state;
        HearthlineUi.ClearChildren(_root);
        _root.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.97f), 0, 0, 1280, 720));
        _root.AddChild(HearthlineUi.Rect(_palette.Gold, 0, 0, 1280, 3));

        var kicker = HearthlineUi.Label(_palette, _fonts, "INPUT CONFIGURATION", 12, _palette.Gold, mono: true);
        kicker.Position = new Vector2(54, 42);
        _root.AddChild(kicker);
        var title = HearthlineUi.Label(_palette, _fonts, "SETTINGS & HOTKEYS", 36, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(52, 58);
        _root.AddChild(title);
        var summary = HearthlineUi.Label(_palette, _fonts,
            $"Profile: {state.ProfileName}  ·  {state.ActionCount} actions  ·  saved to user://hotkey_profile.json  ·  {state.ErrorCount} error(s), {state.WarningCount} warning(s)",
            12, _palette.Muted, mono: true);
        summary.Position = new Vector2(60, 112);
        _root.AddChild(summary);

        var back = HearthlineUi.Button(_palette, _fonts, "← BACK (ESC)", () => _onBack(), fontSize: 12);
        back.Position = new Vector2(1082, 42);
        back.Size = new Vector2(142, 36);
        _root.AddChild(back);

        var listPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.9f));
        listPanel.Position = new Vector2(54, 146);
        listPanel.Size = new Vector2(540, 476);
        _root.AddChild(listPanel);
        var listBox = new VBoxContainer();
        listBox.AddThemeConstantOverride("separation", 3);
        listPanel.AddChild(listBox);
        listBox.AddChild(HearthlineUi.Label(_palette, _fonts, "ACTIONS", 11, _palette.Gold, mono: true));
        foreach (var row in state.Rows)
        {
            var button = HearthlineUi.Button(_palette, _fonts, row.Label, () => _onSelect(row.Index),
                selected: row.Selected, fontSize: 11);
            button.CustomMinimumSize = new Vector2(0, 32);
            button.Alignment = HorizontalAlignment.Left;
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            listBox.AddChild(button);
        }

        var pager = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        pager.AddThemeConstantOverride("separation", 8);
        listBox.AddChild(pager);
        var prev = HearthlineUi.Button(_palette, _fonts, "◀ PREV", () => _onPrevPage(), fontSize: 11);
        prev.Disabled = !state.CanPrev;
        prev.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        pager.AddChild(prev);
        pager.AddChild(HearthlineUi.Label(_palette, _fonts, $"Page {state.Page + 1}/{state.PageCount}", 11, _palette.Muted, mono: true));
        var next = HearthlineUi.Button(_palette, _fonts, "NEXT ▶", () => _onNextPage(), fontSize: 11);
        next.Disabled = !state.CanNext;
        next.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        pager.AddChild(next);

        string? statusText;
        Color statusColor;
        if (!string.IsNullOrWhiteSpace(state.Error))
        {
            statusText = state.Error;
            statusColor = _palette.Danger;
        }
        else if (!string.IsNullOrWhiteSpace(state.Message))
        {
            statusText = state.Message;
            statusColor = state.Capturing ? _palette.GoldBright : _palette.Jade;
        }
        else if (state.Capturing)
        {
            statusText = "Press a key or mouse button... (Esc cancels)";
            statusColor = _palette.GoldBright;
        }
        else
        {
            statusText = null;
            statusColor = _palette.Muted;
        }

        if (statusText is not null)
        {
            var status = HearthlineUi.Label(_palette, _fonts, statusText, 12, statusColor, wrap: true);
            status.Position = new Vector2(56, 632);
            status.Size = new Vector2(536, 30);
            _root.AddChild(status);
        }

        var reset = HearthlineUi.Button(_palette, _fonts, "RESET CLASSIC", () => _onReset(), fontSize: 12);
        reset.Position = new Vector2(54, 666);
        reset.Size = new Vector2(190, 32);
        _root.AddChild(reset);

        var detailPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.9f), new Color(_palette.Gold, 0.35f), 1, 8);
        detailPanel.Position = new Vector2(614, 146);
        detailPanel.Size = new Vector2(612, 518);
        _root.AddChild(detailPanel);
        var detailBox = new VBoxContainer();
        detailBox.AddThemeConstantOverride("separation", 7);
        detailPanel.AddChild(detailBox);
        if (state.SelectedName is not null && state.SelectedActionId is not null)
        {
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "SELECTED ACTION", 11, _palette.Gold, mono: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, state.SelectedName, 21, _palette.GoldBright, display: true, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, state.SelectedMeta ?? string.Empty, 11, _palette.Muted, mono: true, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, state.SelectedDescription ?? "No description.", 12, _palette.Text, wrap: true));
            detailBox.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.8f), 0, 0, 578, 1f));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "Bindings — two slots; click a slot, then press a key or mouse button", 11, _palette.Muted, wrap: true));

            var slot1Row = new HBoxContainer();
            slot1Row.AddThemeConstantOverride("separation", 8);
            var slot1 = HearthlineUi.Button(_palette, _fonts,
                state.CapturingSlot1 ? "Press a key..." : $"Slot 1: {state.Slot1Label ?? "(unbound)"}",
                () => _onStartCapture(state.SelectedActionId, 0),
                selected: state.CapturingSlot1, fontSize: 12);
            slot1.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            slot1.CustomMinimumSize = new Vector2(0, 36);
            slot1Row.AddChild(slot1);
            var clear1 = HearthlineUi.Button(_palette, _fonts, "CLEAR 1", () => _onClearSlot(state.SelectedActionId, 0), fontSize: 11);
            clear1.Disabled = !state.CanClearSlot1;
            clear1.CustomMinimumSize = new Vector2(100, 36);
            slot1Row.AddChild(clear1);
            detailBox.AddChild(slot1Row);

            var slot2Row = new HBoxContainer();
            slot2Row.AddThemeConstantOverride("separation", 8);
            var slot2 = HearthlineUi.Button(_palette, _fonts,
                state.CapturingSlot2 ? "Press a key..." : $"Slot 2: {state.Slot2Label ?? "(empty)"}",
                () => _onStartCapture(state.SelectedActionId, 1),
                selected: state.CapturingSlot2, fontSize: 12);
            slot2.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            slot2.CustomMinimumSize = new Vector2(0, 36);
            slot2.Disabled = !state.CanBindSlot2;
            slot2.TooltipText = state.CanBindSlot2 ? "Add a second binding" : "Set slot 1 before adding a second binding.";
            slot2Row.AddChild(slot2);
            var clear2 = HearthlineUi.Button(_palette, _fonts, "CLEAR 2", () => _onClearSlot(state.SelectedActionId, 1), fontSize: 11);
            clear2.Disabled = !state.CanClearSlot2;
            clear2.CustomMinimumSize = new Vector2(100, 36);
            slot2Row.AddChild(clear2);
            detailBox.AddChild(slot2Row);

            detailBox.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.8f), 0, 0, 578, 1f));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "VALIDATION", 11, _palette.Gold, mono: true));
            if (state.Issues.Count == 0)
            {
                detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "No issues for this action.", 12, _palette.Jade));
            }
            else
            {
                foreach (var issue in state.Issues)
                {
                    detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, issue.Text, 11, issue.Color, wrap: true));
                }
            }

            var note = HearthlineUi.Label(_palette, _fonts,
                "Bindings apply immediately in battle (control groups, camera bookmarks, attack-move, hold, patrol, stop, select army/idle worker).",
                11, _palette.Muted, wrap: true);
            detailBox.AddChild(note);
        }
        else
        {
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "No hotkey action selected.", 14, _palette.Muted));
        }

        var hint = HearthlineUi.Label(_palette, _fonts,
            "LMB select / bind  ·  Up/Down select action  ·  PgUp/PgDn page  ·  Enter bind slot 1  ·  Esc back",
            11, _palette.Muted, mono: true);
        hint.Position = new Vector2(260, 674);
        _root.AddChild(hint);
    }
}
