using Godot;

namespace Vibecraft.Client.UI;

public sealed record GameMenuAction(
    string Id,
    string Label,
    bool Primary = false,
    bool Danger = false,
    bool Enabled = true,
    string? Hint = null);

public sealed record GameMenuState(
    string Kicker,
    string Title,
    Color TitleColor,
    string Subtitle,
    string ContextLine,
    string Message,
    Color MessageColor,
    bool ConfirmingSurrender,
    IReadOnlyList<GameMenuAction> Actions,
    string FooterHint,
    bool Paused = true);

/// <summary>
/// In-battle game menu overlay. Opening it pauses offline matches and groups
/// Resume, Save, Load, Surrender, Return to Hub and Return to Main Menu behind
/// one clear Hearthline-styled panel.
/// </summary>
public partial class GameMenuView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Action<string> _onAction = _ => { };
    private Control? _root;
    private GameMenuState? _lastState;
    private bool _built;

    public bool IsBuilt => _built;
    public bool ConfirmingSurrender => _lastState?.ConfirmingSurrender == true;
    public string Title => _lastState?.Title ?? string.Empty;
    public string Message => _lastState?.Message ?? string.Empty;
    public int ActionButtonCount { get; private set; }

    public void Configure(UiPalette palette, GameFonts fonts, Action<string> onAction)
    {
        _palette = palette;
        _fonts = fonts;
        _onAction = onAction;
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        _root = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(1280, 720),
            MouseFilter = MouseFilterEnum.Stop
        };
        AddChild(_root);
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built && _lastState is not null)
        {
            Rebuild();
        }
    }

    public void Refresh(GameMenuState state)
    {
        _lastState = state;
        if (_built)
        {
            Rebuild();
        }
    }

    private static ColorRect Divider(Color color, float height)
    {
        return new ColorRect
        {
            Color = color,
            CustomMinimumSize = new Vector2(0f, height),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
    }

    private void Rebuild()
    {
        if (!_built || _root is null || _lastState is null)
        {
            return;
        }

        var state = _lastState;
        HearthlineUi.ClearChildren(_root);
        ActionButtonCount = 0;

        _root.AddChild(HearthlineUi.Rect(new Color(0.008f, 0.013f, 0.021f, 0.80f), 0, 0, 1280, 720, MouseFilterEnum.Stop));
        _root.AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.38f), 0, 0, 1280, 2));
        _root.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.7f), 0, 718, 1280, 2));

        var panel = HearthlineUi.Panel(
            _palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.96f),
            state.ConfirmingSurrender ? new Color(_palette.Danger, 0.85f) : new Color(_palette.Gold, 0.58f),
            state.ConfirmingSurrender ? 2 : 1,
            10);
        var panelHeight = state.ConfirmingSurrender ? 438f : 624f;
        panel.Position = new Vector2(360f, (720f - panelHeight) * 0.5f);
        panel.Size = new Vector2(560f, panelHeight);
        _root.AddChild(panel);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        panel.AddChild(box);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        var kicker = HearthlineUi.Label(_palette, _fonts, state.Kicker, 11, _palette.Gold, mono: true);
        kicker.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        header.AddChild(kicker);
        var badgeText = state.ConfirmingSurrender ? "CONFIRM" : state.Paused ? "PAUSED" : "ONLINE";
        var badge = HearthlineUi.Label(
            _palette,
            _fonts,
            badgeText,
            10,
            state.ConfirmingSurrender ? _palette.Danger : _palette.GoldBright,
            mono: true);
        header.AddChild(badge);
        box.AddChild(header);

        var title = HearthlineUi.Label(_palette, _fonts, state.Title, 30, state.TitleColor, display: true);
        title.CustomMinimumSize = new Vector2(0f, 42f);
        box.AddChild(title);

        var subtitle = HearthlineUi.Label(_palette, _fonts, state.Subtitle, 15, _palette.Text, wrap: true);
        box.AddChild(subtitle);

        var context = HearthlineUi.Label(_palette, _fonts, state.ContextLine, 10, _palette.Muted, mono: true, wrap: true);
        box.AddChild(context);

        box.AddChild(Divider(new Color(_palette.PanelBorder, 0.85f), 1.2f));

        var message = HearthlineUi.Label(_palette, _fonts, state.Message, 11, state.MessageColor, wrap: true);
        message.CustomMinimumSize = new Vector2(0f, 38f);
        message.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        box.AddChild(message);

        var actions = new VBoxContainer();
        actions.AddThemeConstantOverride("separation", 8);
        actions.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        box.AddChild(actions);

        var addedExitDivider = false;
        foreach (var action in state.Actions)
        {
            if (!addedExitDivider &&
                action.Id is "return_hub" or "return_main" or "return_editor")
            {
                actions.AddChild(Divider(new Color(_palette.PanelBorder, 0.8f), 1.2f));
                addedExitDivider = true;
            }

            var dangerSolid = action.Danger && action.Primary;
            var button = HearthlineUi.Button(
                _palette,
                _fonts,
                action.Label,
                () => _onAction(action.Id),
                primary: action.Primary && !action.Danger,
                danger: action.Danger,
                fontSize: action.Primary ? 15 : 14,
                displayFont: action.Primary || action.Danger,
                selected: dangerSolid);
            button.CustomMinimumSize = new Vector2(0f, action.Primary ? 50f : 44f);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.Disabled = !action.Enabled;
            if (!string.IsNullOrWhiteSpace(action.Hint))
            {
                button.TooltipText = action.Hint;
            }

            if (action.Danger)
            {
                button.AddThemeColorOverride("font_color", _palette.Danger.Lightened(0.10f));
                button.AddThemeColorOverride("font_hover_color", _palette.HighContrast ? Colors.White : _palette.Danger.Lightened(0.28f));
                button.AddThemeColorOverride("font_pressed_color", _palette.Danger.Lightened(0.28f));
            }

            actions.AddChild(button);
            ActionButtonCount++;
        }

        box.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

        var footer = HearthlineUi.Label(_palette, _fonts, state.FooterHint, 10, _palette.Muted, mono: true, wrap: true);
        footer.HorizontalAlignment = HorizontalAlignment.Center;
        footer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        box.AddChild(footer);
    }
}
