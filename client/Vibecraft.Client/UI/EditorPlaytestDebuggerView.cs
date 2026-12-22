using Godot;
using Vibecraft.Sim;

namespace Vibecraft.Client.UI;

public sealed record EditorPlaytestDebuggerSnapshot(
    bool Paused,
    float Speed,
    bool DebuggerVisible,
    string ActiveSequenceId,
    IReadOnlyList<string> SequenceIds,
    string DebuggerText);

/// <summary>
/// Story-aware editor playtest telemetry overlay: speed selector (0.25x/1x/2x/4x),
/// pause/single-tick step, jump-to-sequence, force-skip, Witness Mode, regression
/// bug export, and the F3 Live Story Debugger panel.
/// </summary>
public partial class EditorPlaytestDebuggerView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private PanelContainer? _controlsPanel;
    private PanelContainer? _debuggerPanel;
    private Label? _debuggerLabel;
    private Button? _pauseButton;
    private Button? _debuggerButton;
    private Button? _witnessButton;
    private OptionButton? _sequenceOption;
    private readonly Dictionary<float, Button> _speedButtons = new();
    private string _lastSequenceSignature = string.Empty;
    private bool _built;

    public Action<float>? OnSpeedRequested { get; set; }
    public Action? OnPauseToggleRequested { get; set; }
    public Action? OnStepRequested { get; set; }
    public Action<string>? OnJumpSequenceRequested { get; set; }
    public Action? OnForceSkipRequested { get; set; }
    public Action? OnWitnessToggleRequested { get; set; }
    public Action? OnExportBugRequested { get; set; }
    public Action<bool>? OnDebuggerVisibilityChanged { get; set; }

    public bool DebuggerVisible { get; private set; }

    public void Configure(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Ignore;
        Build();
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built)
        {
            Build();
        }
    }

    private void Build()
    {
        HearthlineUi.ClearChildren(this);
        _speedButtons.Clear();

        _controlsPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, 0.93f), new Color(_palette.PanelBorder, 0.9f), 1, 6);
        _controlsPanel.Position = new Vector2(8, 54);
        _controlsPanel.Size = new Vector2(560, 64);
        _controlsPanel.MouseFilter = MouseFilterEnum.Stop;
        AddChild(_controlsPanel);
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 3);
        _controlsPanel.AddChild(root);

        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 3);
        row1.AddChild(HearthlineUi.Label(_palette, _fonts, "PLAYTEST", 9, _palette.Gold, mono: true));
        foreach (var speed in new[] { 0.25f, 1f, 2f, 4f })
        {
            var captured = speed;
            var button = HearthlineUi.Button(_palette, _fonts, $"{speed:0.##}x", () => OnSpeedRequested?.Invoke(captured), fontSize: 10);
            button.CustomMinimumSize = new Vector2(42, 24);
            _speedButtons[speed] = button;
            row1.AddChild(button);
        }

        _pauseButton = HearthlineUi.Button(_palette, _fonts, "PAUSE", () => OnPauseToggleRequested?.Invoke(), fontSize: 10);
        _pauseButton.CustomMinimumSize = new Vector2(64, 24);
        row1.AddChild(_pauseButton);
        var step = HearthlineUi.Button(_palette, _fonts, "STEP", () => OnStepRequested?.Invoke(), fontSize: 10);
        step.CustomMinimumSize = new Vector2(44, 24);
        row1.AddChild(step);
        _debuggerButton = HearthlineUi.Button(_palette, _fonts, "F3 DEBUG", ToggleDebugger, fontSize: 10);
        _debuggerButton.CustomMinimumSize = new Vector2(72, 24);
        row1.AddChild(_debuggerButton);
        root.AddChild(row1);

        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 3);
        _sequenceOption = new OptionButton
        {
            CustomMinimumSize = new Vector2(150, 24),
            ClipText = true
        };
        if (_fonts.Body is not null)
        {
            _sequenceOption.AddThemeFontOverride("font", _fonts.Body);
        }

        _sequenceOption.AddThemeFontSizeOverride("font_size", 10);
        row2.AddChild(_sequenceOption);
        var jump = HearthlineUi.Button(_palette, _fonts, "JUMP", () =>
        {
            if (_sequenceOption is not null && _sequenceOption.ItemCount > 0)
            {
                OnJumpSequenceRequested?.Invoke(_sequenceOption.GetItemText(_sequenceOption.Selected));
            }
        }, fontSize: 10);
        jump.CustomMinimumSize = new Vector2(48, 24);
        row2.AddChild(jump);
        var skip = HearthlineUi.Button(_palette, _fonts, "FORCE SKIP", () => OnForceSkipRequested?.Invoke(), fontSize: 10);
        skip.CustomMinimumSize = new Vector2(78, 24);
        row2.AddChild(skip);
        _witnessButton = HearthlineUi.Button(_palette, _fonts, "WITNESS", () => OnWitnessToggleRequested?.Invoke(), fontSize: 10);
        _witnessButton.CustomMinimumSize = new Vector2(68, 24);
        row2.AddChild(_witnessButton);
        var bug = HearthlineUi.Button(_palette, _fonts, "EXPORT BUG", () => OnExportBugRequested?.Invoke(), fontSize: 10);
        bug.CustomMinimumSize = new Vector2(82, 24);
        row2.AddChild(bug);
        root.AddChild(row2);

        _debuggerPanel = HearthlineUi.Panel(_palette, new Color(0.02f, 0.035f, 0.055f, 0.94f), new Color(_palette.Gold, 0.65f), 1, 6);
        _debuggerPanel.Position = new Vector2(874, 54);
        _debuggerPanel.Size = new Vector2(398, 610);
        _debuggerPanel.MouseFilter = MouseFilterEnum.Stop;
        _debuggerPanel.Visible = false;
        AddChild(_debuggerPanel);
        var debugBox = new VBoxContainer();
        debugBox.AddThemeConstantOverride("separation", 4);
        _debuggerPanel.AddChild(debugBox);
        debugBox.AddChild(HearthlineUi.Label(_palette, _fonts, "LIVE STORY DEBUGGER (F3)", 12, _palette.GoldBright, display: true));
        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(370, 560),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        debugBox.AddChild(scroll);
        _debuggerLabel = HearthlineUi.Label(_palette, _fonts, string.Empty, 10, _palette.Text, mono: true, wrap: true);
        _debuggerLabel.CustomMinimumSize = new Vector2(360, 0);
        scroll.AddChild(_debuggerLabel);
        _built = true;
        Visible = false;
    }

    public void ToggleDebugger()
    {
        DebuggerVisible = !DebuggerVisible;
        if (_debuggerPanel is not null)
        {
            _debuggerPanel.Visible = DebuggerVisible;
        }

        OnDebuggerVisibilityChanged?.Invoke(DebuggerVisible);
        UpdateButtonStyles(1f);
    }

    public void SetDebuggerVisible(bool visible)
    {
        DebuggerVisible = visible;
        if (_debuggerPanel is not null)
        {
            _debuggerPanel.Visible = visible;
        }
    }

    private void UpdateButtonStyles(float speed)
    {
        foreach (var pair in _speedButtons)
        {
            var selected = MathF.Abs(pair.Key - speed) < 0.01f;
            HearthlineUi.StyleButton(pair.Value, _palette, _fonts, false, false, 10, false, selected);
            pair.Value.CustomMinimumSize = new Vector2(42, 24);
        }

        if (_debuggerButton is not null)
        {
            HearthlineUi.StyleButton(_debuggerButton, _palette, _fonts, false, false, 10, false, DebuggerVisible);
            _debuggerButton.CustomMinimumSize = new Vector2(72, 24);
        }
    }

    public void UpdateSnapshot(EditorPlaytestDebuggerSnapshot snapshot)
    {
        if (!_built)
        {
            return;
        }

        DebuggerVisible = snapshot.DebuggerVisible;
        if (_debuggerPanel is not null)
        {
            _debuggerPanel.Visible = snapshot.DebuggerVisible;
        }

        if (_pauseButton is not null)
        {
            _pauseButton.Text = snapshot.Paused ? "RESUME" : "PAUSE";
        }

        UpdateButtonStyles(snapshot.Speed);
        if (_debuggerLabel is not null)
        {
            _debuggerLabel.Text = snapshot.DebuggerText;
        }

        if (_sequenceOption is not null)
        {
            var signature = string.Join("|", snapshot.SequenceIds);
            if (!string.Equals(signature, _lastSequenceSignature, StringComparison.Ordinal))
            {
                _lastSequenceSignature = signature;
                _sequenceOption.Clear();
                foreach (var sequenceId in snapshot.SequenceIds)
                {
                    _sequenceOption.AddItem(sequenceId);
                }

                if (snapshot.SequenceIds.Count > 0)
                {
                    var index = -1;
                    for (var i = 0; i < _sequenceOption.ItemCount; i++)
                    {
                        if (string.Equals(_sequenceOption.GetItemText(i), snapshot.ActiveSequenceId, StringComparison.Ordinal))
                        {
                            index = i;
                            break;
                        }
                    }

                    _sequenceOption.Selected = index >= 0 ? index : 0;
                }
            }
        }
    }
}
