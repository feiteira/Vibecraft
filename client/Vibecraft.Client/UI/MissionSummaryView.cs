using Godot;

namespace Vibecraft.Client.UI;

public sealed record MissionSummaryObjective(
    string Title,
    string Description,
    string StateText,
    bool Completed,
    bool Primary);

public sealed record MissionSummarySection(
    string Heading,
    IReadOnlyList<string> Lines,
    Color? Accent = null);

public sealed record MissionSummaryColumn(
    string Label,
    string RaceName,
    string RoleLine,
    Color Accent,
    bool IsLocal,
    bool IsWinner);

public sealed record MissionSummaryCell(
    string Text,
    bool Highlight = false);

public sealed record MissionSummaryRow(
    string Label,
    IReadOnlyList<MissionSummaryCell> Cells);

public sealed record MissionSummaryButton(
    string Id,
    string Label,
    bool Primary = false,
    bool Danger = false,
    string? Tooltip = null);

public sealed record MissionSummaryState(
    string Kicker,
    string Title,
    Color TitleColor,
    string Subtitle,
    string Description,
    string ModeLabel,
    string ScenarioName,
    string DurationText,
    string SummaryNote,
    Texture2D? Backdrop,
    IReadOnlyList<MissionSummarySection> Sections,
    IReadOnlyList<MissionSummaryObjective> Objectives,
    IReadOnlyList<MissionSummaryColumn> Columns,
    IReadOnlyList<MissionSummaryRow> Rows,
    IReadOnlyList<string> Highlights,
    IReadOnlyList<MissionSummaryButton> Actions,
    string DefaultActionId,
    string KeyHint);

/// <summary>
/// Full-screen post-match report styled after a classic RTS score screen:
/// a Summary tab for outcome/objectives/highlights and a Comparison tab with
/// side-by-side player resource, APM, production and combat statistics.
/// </summary>
public partial class MissionSummaryView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Action<string> _onAction = _ => { };
    private Control? _dynamicRoot;
    private MissionSummaryState? _state;
    private bool _built;
    private int _activeTab;

    public int ButtonCount { get; private set; }
    public bool IsBuilt => _built;
    public string ActiveTabName => _activeTab == 0 ? "summary" : "comparison";
    public string? DefaultActionId => _state?.DefaultActionId;
    public MissionSummaryState? CurrentState => _state;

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
        _dynamicRoot = new Control
        {
            Position = Vector2.Zero,
            Size = new Vector2(1280, 720),
            MouseFilter = MouseFilterEnum.Stop
        };
        AddChild(_dynamicRoot);
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_built && _state is not null)
        {
            Build();
        }
    }

    public void Show(MissionSummaryState state)
    {
        _activeTab = 0;
        _state = state;
        if (_built)
        {
            Build();
        }
    }

    public void Refresh(MissionSummaryState state)
    {
        _state = state;
        if (_built)
        {
            Build();
        }
    }

    public void SelectTab(int tab)
    {
        var clamped = Math.Clamp(tab, 0, 1);
        if (clamped == _activeTab)
        {
            return;
        }

        _activeTab = clamped;
        if (_state is not null && _built)
        {
            Build();
        }
    }

    public void CycleTab(int delta)
    {
        SelectTab(((_activeTab + delta) % 2 + 2) % 2);
    }

    public void ActivateDefaultAction()
    {
        if (_state is not null && !string.IsNullOrWhiteSpace(_state.DefaultActionId))
        {
            _onAction(_state.DefaultActionId);
        }
    }

    public void ActivateAction(string actionId)
    {
        if (_state is not null && _state.Actions.Any(action => action.Id == actionId))
        {
            _onAction(actionId);
        }
    }

    private Button TrackButton(Button button)
    {
        ButtonCount++;
        return button;
    }

    private static Label FixedLabel(Label label, Vector2 position, Vector2 size, HorizontalAlignment alignment = HorizontalAlignment.Left)
    {
        label.Position = position;
        label.Size = size;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.HorizontalAlignment = alignment;
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        return label;
    }

    private void Build()
    {
        if (_dynamicRoot is null || _state is null)
        {
            return;
        }

        var state = _state;
        ButtonCount = 0;
        HearthlineUi.ClearChildren(_dynamicRoot);

        // Backdrop + dark veil.
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color("070B11"), 0, 0, 1280, 720));
        if (state.Backdrop is not null)
        {
            var preview = HearthlineUi.TextureRectFull(state.Backdrop, 1280, 720);
            preview.Modulate = new Color(1f, 1f, 1f, 0.16f);
            _dynamicRoot.AddChild(preview);
        }

        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.78f), 0, 0, 1280, 720));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.Gold, 0.95f), 0, 0, 1280, 3));

        // Header.
        var kicker = HearthlineUi.Label(_palette, _fonts, state.Kicker, 11, _palette.Gold, mono: true);
        FixedLabel(kicker, new Vector2(56, 20), new Vector2(760, 18));
        _dynamicRoot.AddChild(kicker);

        var title = HearthlineUi.Label(_palette, _fonts, state.Title, 40, state.TitleColor, display: true);
        FixedLabel(title, new Vector2(54, 34), new Vector2(860, 54));
        _dynamicRoot.AddChild(title);

        var subtitle = HearthlineUi.Label(_palette, _fonts, state.Subtitle, 16, new Color("F4EBDD"));
        FixedLabel(subtitle, new Vector2(56, 88), new Vector2(850, 24));
        _dynamicRoot.AddChild(subtitle);

        if (!string.IsNullOrWhiteSpace(state.Description))
        {
            var description = HearthlineUi.Label(_palette, _fonts, state.Description, 12, _palette.Muted, wrap: true);
            description.Position = new Vector2(56, 114);
            description.Size = new Vector2(880, 34);
            description.MaxLinesVisible = 2;
            description.ClipText = true;
            _dynamicRoot.AddChild(description);
        }

        // Right-side map/time card.
        var metaPanel = HearthlineUi.Panel(
            _palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.86f),
            new Color(_palette.Gold, 0.32f),
            1,
            8);
        metaPanel.Position = new Vector2(984, 22);
        metaPanel.Size = new Vector2(240, 92);
        _dynamicRoot.AddChild(metaPanel);
        var metaBox = new VBoxContainer();
        metaBox.AddThemeConstantOverride("separation", 4);
        metaPanel.AddChild(metaBox);
        metaBox.AddChild(HearthlineUi.Label(_palette, _fonts, state.ModeLabel.ToUpperInvariant(), 11, _palette.Gold, mono: true));
        var scenarioLabel = HearthlineUi.Label(_palette, _fonts, state.ScenarioName, 14, _palette.Text, wrap: true);
        scenarioLabel.MaxLinesVisible = 2;
        scenarioLabel.ClipText = true;
        metaBox.AddChild(scenarioLabel);
        metaBox.AddChild(HearthlineUi.Label(_palette, _fonts, $"Duration  {state.DurationText}", 11, _palette.Muted, mono: true));

        // Tabs.
        var summaryTab = TrackButton(HearthlineUi.Button(
            _palette,
            _fonts,
            "SUMMARY",
            () => SelectTab(0),
            primary: _activeTab == 0,
            fontSize: 12,
            displayFont: true));
        summaryTab.Position = new Vector2(56, 154);
        summaryTab.Size = new Vector2(178, 32);
        _dynamicRoot.AddChild(summaryTab);

        var compareTab = TrackButton(HearthlineUi.Button(
            _palette,
            _fonts,
            "COMPARISON",
            () => SelectTab(1),
            primary: _activeTab == 1,
            fontSize: 12,
            displayFont: true));
        compareTab.Position = new Vector2(242, 154);
        compareTab.Size = new Vector2(178, 32);
        _dynamicRoot.AddChild(compareTab);

        var tabHint = HearthlineUi.Label(
            _palette,
            _fonts,
            _activeTab == 0 ? "Outcome, objectives and highlights" : "Resources, APM, production and combat",
            11,
            _palette.Muted,
            mono: true);
        FixedLabel(tabHint, new Vector2(438, 160), new Vector2(460, 20));
        _dynamicRoot.AddChild(tabHint);

        if (_activeTab == 0)
        {
            BuildSummaryTab(state);
        }
        else
        {
            BuildComparisonTab(state);
        }

        // Bottom action bar.
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.PanelSolid, 0.90f), 56, 626, 1168, 58));
        _dynamicRoot.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.75f), 56, 626, 1168, 1));
        var actionsWidth = state.Actions.Sum(action => (action.Primary ? 232f : 188f) + 10f);
        var keyHintWidth = Math.Clamp(1208f - actionsWidth - 16f - 72f, 160f, 690f);
        var keyHint = HearthlineUi.Label(_palette, _fonts, state.KeyHint, 11, _palette.Muted, mono: true);
        FixedLabel(keyHint, new Vector2(72, 645), new Vector2(keyHintWidth, 20));
        _dynamicRoot.AddChild(keyHint);

        var buttonX = 1208f;
        for (var index = state.Actions.Count - 1; index >= 0; index--)
        {
            var action = state.Actions[index];
            var width = action.Primary ? 232f : 188f;
            buttonX -= width;
            var button = TrackButton(HearthlineUi.Button(
                _palette,
                _fonts,
                action.Label,
                () => _onAction(action.Id),
                primary: action.Primary,
                danger: action.Danger,
                fontSize: action.Primary ? 13 : 12,
                displayFont: true));
            button.Position = new Vector2(buttonX, 637);
            button.Size = new Vector2(width, 36);
            button.ClipText = false;
            if (!string.IsNullOrWhiteSpace(action.Tooltip))
            {
                button.TooltipText = action.Tooltip;
            }

            _dynamicRoot.AddChild(button);
            buttonX -= 10f;
        }
    }

    private void BuildSummaryTab(MissionSummaryState state)
    {
        var leftPanel = HearthlineUi.Panel(
            _palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.86f),
            new Color(_palette.PanelBorder, 0.65f),
            1,
            8);
        leftPanel.Position = new Vector2(56, 198);
        leftPanel.Size = new Vector2(720, 414);
        _dynamicRoot!.AddChild(leftPanel);
        var leftScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        leftPanel.AddChild(leftScroll);
        var leftBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        leftBox.AddThemeConstantOverride("separation", 6);
        leftScroll.AddChild(leftBox);

        foreach (var section in state.Sections)
        {
            leftBox.AddChild(HearthlineUi.Label(
                _palette,
                _fonts,
                section.Heading.ToUpperInvariant(),
                11,
                section.Accent ?? _palette.Gold,
                mono: true));
            foreach (var line in section.Lines)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                leftBox.AddChild(HearthlineUi.Label(_palette, _fonts, line, 12, _palette.Text, wrap: true));
            }

            leftBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) });
        }

        if (state.Objectives.Count > 0)
        {
            leftBox.AddChild(HearthlineUi.Label(_palette, _fonts, "OBJECTIVES", 11, _palette.Gold, mono: true));
            foreach (var objective in state.Objectives)
            {
                var completed = objective.Completed;
                var marker = completed ? "✓" : "○";
                var scope = objective.Primary ? "PRIMARY" : "BONUS";
                var objectiveTitle = $"{marker}  {objective.Title}  ·  {scope}";
                leftBox.AddChild(HearthlineUi.Label(
                    _palette,
                    _fonts,
                    objectiveTitle,
                    13,
                    completed ? _palette.Jade : _palette.Text,
                    wrap: false));
                var detailParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(objective.Description))
                {
                    detailParts.Add(objective.Description);
                }

                if (!string.IsNullOrWhiteSpace(objective.StateText))
                {
                    detailParts.Add(objective.StateText);
                }

                if (detailParts.Count > 0)
                {
                    leftBox.AddChild(HearthlineUi.Label(
                        _palette,
                        _fonts,
                        string.Join("  ·  ", detailParts),
                        11,
                        completed ? new Color(_palette.Muted, 0.95f) : _palette.Muted,
                        wrap: true));
                }

                leftBox.AddChild(new Control { CustomMinimumSize = new Vector2(0, 3) });
            }
        }

        var rightPanel = HearthlineUi.Panel(
            _palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.86f),
            new Color(_palette.PanelBorder, 0.65f),
            1,
            8);
        rightPanel.Position = new Vector2(792, 198);
        rightPanel.Size = new Vector2(432, 414);
        _dynamicRoot.AddChild(rightPanel);
        var rightBox = new VBoxContainer();
        rightBox.AddThemeConstantOverride("separation", 7);
        rightPanel.AddChild(rightBox);
        rightBox.AddChild(HearthlineUi.Label(_palette, _fonts, "HIGHLIGHTS", 11, _palette.Gold, mono: true));
        if (state.Highlights.Count == 0)
        {
            rightBox.AddChild(HearthlineUi.Label(_palette, _fonts, "No notable statistics recorded.", 12, _palette.Muted, wrap: true));
        }
        else
        {
            foreach (var highlight in state.Highlights)
            {
                rightBox.AddChild(HearthlineUi.Label(_palette, _fonts, $"•  {highlight}", 12, _palette.Text, wrap: true));
            }
        }

        rightBox.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        if (!string.IsNullOrWhiteSpace(state.SummaryNote))
        {
            var note = HearthlineUi.Label(_palette, _fonts, state.SummaryNote, 12, _palette.GoldBright, wrap: true);
            rightBox.AddChild(note);
        }
    }

    private void BuildComparisonTab(MissionSummaryState state)
    {
        var panel = HearthlineUi.Panel(
            _palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.98f : 0.88f),
            new Color(_palette.PanelBorder, 0.65f),
            1,
            8);
        panel.Position = new Vector2(56, 198);
        panel.Size = new Vector2(1168, 414);
        _dynamicRoot!.AddChild(panel);
        var host = new Control
        {
            CustomMinimumSize = new Vector2(1136, 386),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Pass
        };
        panel.AddChild(host);

        if (state.Columns.Count == 0)
        {
            host.AddChild(HearthlineUi.Label(_palette, _fonts, "No player statistics available.", 14, _palette.Muted));
            return;
        }

        const float labelWidth = 184f;
        var tableWidth = 1132f;
        var colWidth = Math.Max(70f, (tableWidth - labelWidth) / state.Columns.Count);
        const float headerHeight = 58f;

        // Header cells.
        for (var index = 0; index < state.Columns.Count; index++)
        {
            var column = state.Columns[index];
            var x = labelWidth + index * colWidth;
            if (column.IsLocal)
            {
                host.AddChild(HearthlineUi.Rect(new Color(column.Accent, 0.08f), x - 2, 0, colWidth - 3, headerHeight + state.Rows.Count * 25f + 4));
            }

            host.AddChild(HearthlineUi.Rect(column.Accent, x + 4, 2, colWidth - 12, 3));
            var nameLabel = FixedLabel(
                HearthlineUi.Label(_palette, _fonts, column.Label, 13, column.IsLocal ? _palette.GoldBright : _palette.Text, display: true),
                new Vector2(x, 8),
                new Vector2(colWidth - 8, 20),
                HorizontalAlignment.Center);
            host.AddChild(nameLabel);
            var raceLabel = FixedLabel(
                HearthlineUi.Label(_palette, _fonts, column.RaceName, 10, _palette.Muted, mono: true),
                new Vector2(x, 27),
                new Vector2(colWidth - 8, 14),
                HorizontalAlignment.Center);
            host.AddChild(raceLabel);
            var roleText = column.IsWinner ? $"★ WINNER · {column.RoleLine}" : column.RoleLine;
            var roleLabel = FixedLabel(
                HearthlineUi.Label(
                    _palette,
                    _fonts,
                    roleText,
                    9,
                    column.IsWinner ? _palette.GoldBright : _palette.Muted,
                    mono: true),
                new Vector2(x, 40),
                new Vector2(colWidth - 8, 14),
                HorizontalAlignment.Center);
            host.AddChild(roleLabel);
        }

        // Metric rows.
        var rowStart = headerHeight + 2f;
        var available = Math.Max(60f, 382f - rowStart);
        var rowHeight = Mathf.Min(27f, available / Math.Max(1, state.Rows.Count));
        for (var rowIndex = 0; rowIndex < state.Rows.Count; rowIndex++)
        {
            var row = state.Rows[rowIndex];
            var y = rowStart + rowIndex * rowHeight;
            if (rowIndex % 2 == 0)
            {
                host.AddChild(HearthlineUi.Rect(new Color(1f, 1f, 1f, 0.025f), 0, y, tableWidth, rowHeight - 1));
            }

            var label = FixedLabel(
                HearthlineUi.Label(_palette, _fonts, row.Label, 11, _palette.Muted, mono: true),
                new Vector2(6, y),
                new Vector2(labelWidth - 12, rowHeight),
                HorizontalAlignment.Left);
            host.AddChild(label);
            for (var columnIndex = 0; columnIndex < state.Columns.Count; columnIndex++)
            {
                var text = columnIndex < row.Cells.Count ? row.Cells[columnIndex].Text : "—";
                var highlight = columnIndex < row.Cells.Count && row.Cells[columnIndex].Highlight;
                var color = highlight ? _palette.GoldBright : _palette.Text;
                var cell = FixedLabel(
                    HearthlineUi.Label(_palette, _fonts, text, 11, color, mono: true),
                    new Vector2(labelWidth + columnIndex * colWidth, y),
                    new Vector2(colWidth - 8, rowHeight),
                    HorizontalAlignment.Center);
                host.AddChild(cell);
            }
        }
    }
}
