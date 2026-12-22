using Godot;

namespace Vibecraft.Client.UI;

public partial class CodexView : Control
{
    private const float ContentY = 202f;
    private const float ContentHeight = 446f;
    private const float DetailPanelX = 356f;
    private const float DetailPanelWidth = 884f;
    private const float DetailContentX = 370f;
    private const float DetailContentY = 212f;
    private const float PreviewX = 546f;
    private const float PreviewY = 228f;
    private const float PreviewWidth = 286f;
    private const float PreviewHeight = 174f;

    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Func<string, Texture2D?> _portraitLookup = _ => null;
    private Func<string, Texture2D?> _iconLookup = _ => null;
    private Func<string, Texture2D?> _artLookup = _ => null;
    private int _renderedLinkImageCount;
    private int _renderedManualImageCount;
    private Action<CodexTab> _onTab = _ => { };
    private Action<string> _onRace = _ => { };
    private Action<string> _onEntry = _ => { };
    private Action<string> _onOpenDetails = _ => { };
    private Action<string> _onViewInTree = _ => { };
    private Action<bool> _onGuided = _ => { };
    private Action<int> _onGuideStep = _ => { };
    private Action<int> _onManualPage = _ => { };
    private Action _onBack = () => { };
    private Control? _root;
    private CodexModelPreview? _modelPreview;
    private CodexViewState? _lastState;
    private bool _built;

    public CodexViewState? LastState => _lastState;
    public bool IsBuilt => _built;
    public int ModelPreviewCacheCount => _modelPreview?.CachedTemplateCount ?? 0;
    public bool ModelPreviewHasModel => _modelPreview?.HasModel == true;
    public bool ModelPreviewHasRenderStage => _modelPreview?.HasRenderStage == true;
    public Vector2I ModelPreviewRenderStageLogicalSize => _modelPreview?.RenderStageLogicalSize ?? Vector2I.Zero;
    public Vector2I ModelPreviewRenderStagePixelSize => _modelPreview?.RenderStagePixelSize ?? Vector2I.Zero;
    public Viewport.Msaa ModelPreviewRenderStageMsaa => _modelPreview?.RenderStageMsaa ?? Viewport.Msaa.Disabled;
    public bool ModelPreviewVisible => _modelPreview?.Visible == true;
    public string? PreviewedModelId => _modelPreview?.CurrentModelId;
    public bool PreviewedModelIsBuilding => _modelPreview?.CurrentModelIsBuilding == true;
    public int VisibleTabCount => _lastState?.Tabs.Count ?? 0;
    public int VisibleRaceCount => _lastState?.Races.Count ?? 0;
    public int RenderedLinkImageCount => _renderedLinkImageCount;
    public int RenderedManualImageCount => _renderedManualImageCount;

    public void GetModelPreviewTextureMipmapStats(out int textureCount, out int mipmappedCount)
    {
        if (_modelPreview is null)
        {
            textureCount = 0;
            mipmappedCount = 0;
            return;
        }

        _modelPreview.GetCachedTextureMipmapStats(out textureCount, out mipmappedCount);
    }

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        string assetsRoot,
        Func<string, Texture2D?> portraitLookup,
        Func<string, Texture2D?> iconLookup,
        Func<string, Texture2D?> artLookup,
        Action<CodexTab> onTab,
        Action<string> onRace,
        Action<string> onEntry,
        Action<string> onOpenDetails,
        Action<string> onViewInTree,
        Action<bool> onGuided,
        Action<int> onGuideStep,
        Action<int> onManualPage,
        Action onBack)
    {
        _palette = palette;
        _fonts = fonts;
        _portraitLookup = portraitLookup;
        _iconLookup = iconLookup;
        _artLookup = artLookup;
        _onTab = onTab;
        _onRace = onRace;
        _onEntry = onEntry;
        _onOpenDetails = onOpenDetails;
        _onViewInTree = onViewInTree;
        _onGuided = onGuided;
        _onGuideStep = onGuideStep;
        _onManualPage = onManualPage;
        _onBack = onBack;
        _built = true;
        Position = Vector2.Zero;
        Size = new Vector2(1280, 720);
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;

        _root = new Control { Position = Vector2.Zero, Size = new Vector2(1280, 720), MouseFilter = MouseFilterEnum.Stop };
        AddChild(_root);

        _modelPreview = new CodexModelPreview();
        AddChild(_modelPreview);
        _modelPreview.Configure(assetsRoot, palette);
        _modelPreview.Position = new Vector2(PreviewX, PreviewY);
        _modelPreview.Size = new Vector2(PreviewWidth, PreviewHeight);
        _modelPreview.Visible = false;
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        _modelPreview?.ApplyPalette(palette);
        if (_lastState is not null)
        {
            Refresh(_lastState);
        }
    }

    public void Refresh(CodexViewState state)
    {
        if (!_built || _root is null)
        {
            return;
        }

        _lastState = state;
        _renderedLinkImageCount = 0;
        _renderedManualImageCount = 0;
        if (_modelPreview is not null)
        {
            _modelPreview.Visible = false;
        }

        HearthlineUi.ClearChildren(_root);
        BuildChrome(state);

        if (state.ShowRaceStrip)
        {
            BuildRaceStrip(state);
        }

        switch (state.ActiveTab)
        {
            case CodexTab.TechTrees:
                BuildTechTreeTab(state);
                break;
            case CodexTab.Manual:
                BuildManualTab(state);
                break;
            case CodexTab.Campaign:
                BuildCampaignTab(state);
                break;
            default:
                BuildBrowseTab(state);
                break;
        }

        var hint = state.ActiveTab switch
        {
            CodexTab.TechTrees => "Select a building card · click linked entries in the inspector · Guided Path walks each race in order",
            CodexTab.Manual => "◀ / ▶ or PageUp / PageDown flip pages · Esc returns to the menu",
            CodexTab.Campaign => "Campaign Chronicle · Hinge Event perspectives · Ledger choices · custom campaign lore",
            _ => "Choose an entry on the left · click linked names to cross-reference · Esc returns to the menu"
        };
        var footer = HearthlineUi.Label(_palette, _fonts, hint, 10, _palette.Muted, mono: true);
        footer.Position = new Vector2(52, 676);
        _root.AddChild(footer);
    }

    private void BuildChrome(CodexViewState state)
    {
        if (_root is null)
        {
            return;
        }

        _root.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.985f), 0, 0, 1280, 720));
        _root.AddChild(HearthlineUi.Rect(new Color(_palette.Teal, 0.045f), 0, 0, 1280, 100));
        _root.AddChild(HearthlineUi.Rect(_palette.Gold, 0, 0, 1280, 3));

        var kicker = HearthlineUi.Label(_palette, _fonts, "FIELD CODEX", 11, _palette.Gold, mono: true);
        kicker.Position = new Vector2(52, 18);
        _root.AddChild(kicker);
        var title = HearthlineUi.Label(_palette, _fonts, "HELP & CODEX", 32, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(50, 32);
        _root.AddChild(title);
        var summary = HearthlineUi.Label(_palette, _fonts, state.Summary, 10, _palette.Muted, mono: true);
        summary.Position = new Vector2(54, 76);
        _root.AddChild(summary);

        var back = HearthlineUi.Button(_palette, _fonts, "← BACK (ESC)", () => _onBack(), fontSize: 12);
        back.Position = new Vector2(1090, 30);
        back.Size = new Vector2(146, 34);
        _root.AddChild(back);

        var tabRow = new HBoxContainer
        {
            Position = new Vector2(52, 102),
            Size = new Vector2(900, 32)
        };
        tabRow.AddThemeConstantOverride("separation", 6);
        _root.AddChild(tabRow);
        foreach (var tab in state.Tabs)
        {
            var button = HearthlineUi.Button(_palette, _fonts, tab.Label, () => _onTab(tab.Tab),
                selected: tab.Selected, fontSize: 12, displayFont: true);
            button.CustomMinimumSize = new Vector2(TabWidth(tab.Tab), 32);
            button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            tabRow.AddChild(button);
        }

        if (state.ShowTreeToggle)
        {
            var guideToggle = new HBoxContainer
            {
                Position = new Vector2(938, 104),
                Size = new Vector2(298, 28)
            };
            guideToggle.AddThemeConstantOverride("separation", 6);
            _root.AddChild(guideToggle);
            var treeButton = HearthlineUi.Button(_palette, _fonts, "TECH TREE", () => _onGuided(false),
                selected: !state.GuidedMode, fontSize: 11, displayFont: true);
            treeButton.CustomMinimumSize = new Vector2(130, 28);
            guideToggle.AddChild(treeButton);
            var guidedButton = HearthlineUi.Button(_palette, _fonts, "GUIDED PATH", () => _onGuided(true),
                selected: state.GuidedMode, fontSize: 11, displayFont: true);
            guidedButton.CustomMinimumSize = new Vector2(150, 28);
            guideToggle.AddChild(guidedButton);
        }
    }

    private static float TabWidth(CodexTab tab) => tab switch
    {
        CodexTab.TechTrees => 122f,
        CodexTab.Units => 86f,
        CodexTab.Buildings => 112f,
        CodexTab.Upgrades => 178f,
        _ => 132f
    };

    private void BuildRaceStrip(CodexViewState state)
    {
        if (_root is null)
        {
            return;
        }

        var row = new HBoxContainer
        {
            Position = new Vector2(52, 146),
            Size = new Vector2(604, 32)
        };
        row.AddThemeConstantOverride("separation", 6);
        _root.AddChild(row);
        foreach (var race in state.Races)
        {
            var button = HearthlineUi.Button(_palette, _fonts, race.Label.ToUpperInvariant(),
                () => _onRace(race.Id), fontSize: 11, displayFont: true);
            button.CustomMinimumSize = new Vector2(146, 32);
            button.TooltipText = $"{race.Label} · Register of {race.Register}";
            if (race.Selected)
            {
                var fill = new Color(race.Accent.R * 0.24f, race.Accent.G * 0.24f, race.Accent.B * 0.24f, 0.96f);
                button.AddThemeStyleboxOverride("normal", HearthlineUi.PanelStyle(_palette, fill, new Color(race.Accent, 0.95f), 2, 6));
            }

            row.AddChild(button);
        }

        var epithet = HearthlineUi.Label(_palette, _fonts, state.RaceEpithet, 13, _palette.GoldBright, display: true);
        epithet.Position = new Vector2(672, 143);
        epithet.Size = new Vector2(556, 20);
        epithet.ClipText = true;
        _root.AddChild(epithet);
        var meta = HearthlineUi.Label(_palette, _fonts, state.RaceMeta, 10, _palette.Muted, wrap: true);
        meta.Position = new Vector2(672, 163);
        meta.Size = new Vector2(556, 30);
        meta.MaxLinesVisible = 2;
        _root.AddChild(meta);
    }

    private void BuildTechTreeTab(CodexViewState state)
    {
        if (_root is null || state.Tree is null)
        {
            return;
        }

        var diagramPanel = HearthlineUi.Panel(_palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.93f),
            new Color(_palette.Gold, 0.30f),
            1,
            8);
        diagramPanel.Position = new Vector2(40, ContentY);
        diagramPanel.Size = new Vector2(798, ContentHeight);
        _root.AddChild(diagramPanel);

        var canvas = new Control { MouseFilter = MouseFilterEnum.Ignore };
        diagramPanel.AddChild(canvas);

        var buildings = state.Tree.Buildings;
        var columnCount = Math.Max(1, buildings.Count == 0 ? 1 : buildings.Max(node => node.Column) + 1);
        var maxRows = Math.Max(1, buildings.Count == 0 ? 1 : buildings.Max(node => node.Row) + 1);
        const float columnGap = 12f;
        const float canvasWidth = 770f;
        const float canvasHeight = 426f;
        var rowGap = maxRows >= 5 ? 7f : 10f;
        var cardHeight = MathF.Min(88f, (canvasHeight - (maxRows - 1) * rowGap - 8f) / maxRows);
        var cardWidth = (canvasWidth - columnGap * (columnCount - 1)) / columnCount;
        var totalRowsHeight = maxRows * cardHeight + (maxRows - 1) * rowGap;
        var startY = MathF.Max(4f, (canvasHeight - totalRowsHeight) * 0.5f);

        var rects = new Dictionary<string, Rect2>(StringComparer.Ordinal);
        foreach (var node in buildings)
        {
            var x = node.Column * (cardWidth + columnGap);
            var y = startY + node.Row * (cardHeight + rowGap);
            rects[node.Id] = new Rect2(x, y, cardWidth, cardHeight);
        }

        var graphic = new CodexTreeGraphic
        {
            Position = Vector2.Zero,
            Size = new Vector2(canvasWidth, canvasHeight),
            MouseFilter = MouseFilterEnum.Ignore,
            Palette = _palette
        };
        foreach (var edge in state.Tree.Edges)
        {
            if (rects.TryGetValue(edge.FromId, out var from) && rects.TryGetValue(edge.ToId, out var to))
            {
                graphic.Arrows.Add((from, to, edge.Active));
            }
        }

        canvas.AddChild(graphic);

        foreach (var node in buildings)
        {
            if (!rects.TryGetValue(node.Id, out var rect))
            {
                continue;
            }

            AddTreeCard(canvas, rect, node);
        }

        if (buildings.Count == 0)
        {
            var empty = HearthlineUi.Label(_palette, _fonts, "No buildings found for this race.", 13, _palette.Muted);
            empty.Position = new Vector2(20, 20);
            canvas.AddChild(empty);
        }

        var inspector = HearthlineUi.Panel(_palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.93f),
            new Color(_palette.Gold, 0.30f),
            1,
            8);
        inspector.Position = new Vector2(852, ContentY);
        inspector.Size = new Vector2(388, ContentHeight);
        _root.AddChild(inspector);

        if (state.GuidedMode && state.Guide is not null)
        {
            BuildGuideInspector(inspector, state.Guide);
        }
        else if (state.Detail is not null)
        {
            BuildInspector(inspector, state.Detail);
        }
        else
        {
            var empty = HearthlineUi.Label(_palette, _fonts, "Select a building to inspect its branch.", 12, _palette.Muted, wrap: true);
            inspector.AddChild(empty);
        }
    }

    private void AddTreeCard(Control parent, Rect2 rect, CodexTreeBuildingNode node)
    {
        var (fill, border, width) = node.Tone switch
        {
            CodexNodeTone.Selected => (new Color(_palette.Gold.R * 0.25f, _palette.Gold.G * 0.25f, _palette.Gold.B * 0.25f, 0.96f), _palette.GoldBright, 2),
            CodexNodeTone.Prerequisite => (new Color(_palette.Gold.R * 0.13f, _palette.Gold.G * 0.13f, _palette.Gold.B * 0.13f, 0.95f), new Color(_palette.Gold, 0.88f), 1),
            CodexNodeTone.Unlock => (new Color(_palette.Teal.R * 0.12f, _palette.Teal.G * 0.12f, _palette.Teal.B * 0.12f, 0.95f), new Color(_palette.Teal, 0.88f), 1),
            _ => (new Color(0.06f, 0.09f, 0.13f, 0.95f), new Color(_palette.PanelBorder, 0.9f), 1)
        };
        var button = new Button
        {
            Position = rect.Position,
            Size = rect.Size,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            ClipContents = true,
            Modulate = node.Tone == CodexNodeTone.Dimmed ? new Color(1f, 1f, 1f, 0.38f) : Colors.White
        };
        button.Pressed += () => _onEntry(node.Id);
        button.AddThemeStyleboxOverride("normal", HearthlineUi.PanelStyle(_palette, fill, border, width, 6));
        button.AddThemeStyleboxOverride("hover", HearthlineUi.PanelStyle(_palette,
            new Color(_palette.Gold.R * 0.28f, _palette.Gold.G * 0.28f, _palette.Gold.B * 0.28f, 0.98f), _palette.GoldBright, 2, 6));
        button.AddThemeStyleboxOverride("pressed", HearthlineUi.PanelStyle(_palette,
            new Color(_palette.Gold.R * 0.34f, _palette.Gold.G * 0.34f, _palette.Gold.B * 0.34f, 1f), _palette.GoldBright, 2, 6));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        parent.AddChild(button);

        var accent = RaceAccent(node.Id);
        var compact = rect.Size.Y < 84f;
        var iconSize = compact ? 28f : 34f;
        var icon = _iconLookup(node.IconGameId ?? node.Id) ?? _portraitLookup(node.IconGameId ?? node.Id);
        var iconRect = new Rect2(8, compact ? 7 : 12, iconSize, iconSize);
        AddFramedTexture(button, iconRect, icon, new Color(accent, 0.55f), initials: Initials(node.Name), accent: accent, cover: false);

        var textX = compact ? 42f : 48f;
        var widthMinus = rect.Size.X - textX - 4f;
        var name = HearthlineUi.Label(_palette, _fonts, node.Name, compact ? 10 : 11, _palette.Text, wrap: true);
        name.Position = new Vector2(textX, compact ? 4 : 6);
        name.Size = new Vector2(widthMinus, compact ? 24 : 30);
        name.MaxLinesVisible = 2;
        name.ClipText = true;
        button.AddChild(name);

        var role = HearthlineUi.Label(_palette, _fonts, node.Role, 8, _palette.Muted, mono: true);
        role.Position = new Vector2(textX, compact ? 29 : 38);
        role.Size = new Vector2(widthMinus, 12);
        role.ClipText = true;
        button.AddChild(role);

        var cost = HearthlineUi.Label(_palette, _fonts, node.CostLine, compact ? 8 : 9, _palette.Muted, mono: true);
        cost.Position = new Vector2(8, compact ? 48 : 58);
        cost.Size = new Vector2(rect.Size.X - 16, 13);
        cost.ClipText = true;
        button.AddChild(cost);

        var counts = HearthlineUi.Label(_palette, _fonts, node.CountsLine, compact ? 8 : 9, _palette.Teal, mono: true);
        counts.Position = new Vector2(8, compact ? 61 : 72);
        counts.Size = new Vector2(rect.Size.X - 16, 13);
        counts.ClipText = true;
        button.AddChild(counts);
    }

    private void BuildGuideInspector(PanelContainer panel, CodexGuideState guide)
    {
        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 6);
        panel.AddChild(layout);

        var stageRow = new HBoxContainer();
        stageRow.AddThemeConstantOverride("separation", 8);
        var stepLabel = HearthlineUi.Label(_palette, _fonts, $"GUIDED PATH · STEP {guide.Index + 1}/{guide.Count}", 10, _palette.Gold, mono: true);
        stageRow.AddChild(stepLabel);
        if (guide.Optional)
        {
            stageRow.AddChild(HearthlineUi.Label(_palette, _fonts, "OPTIONAL", 9, _palette.Muted, mono: true));
        }

        layout.AddChild(stageRow);
        layout.AddChild(HearthlineUi.Label(_palette, _fonts, guide.Stage.ToUpperInvariant(), 9, _palette.Teal, mono: true));
        layout.AddChild(HearthlineUi.Label(_palette, _fonts, guide.Title, 19, _palette.GoldBright, display: true, wrap: true));

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        layout.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(body);

        body.AddChild(HearthlineUi.Label(_palette, _fonts, "WHAT TO DO", 9, _palette.Gold, mono: true));
        AddWrapLabel(body, guide.Instruction, 12, _palette.Text);
        body.AddChild(HearthlineUi.Label(_palette, _fonts, "WHY IT MATTERS", 9, _palette.Gold, mono: true));
        AddWrapLabel(body, guide.Why, 11, _palette.Muted);
        if (guide.Entries.Count > 0)
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "HIGHLIGHTED IN THE TREE", 9, _palette.Gold, mono: true));
            AddLinkItems(body, guide.Entries, preferDetails: true);
        }

        var nav = new HBoxContainer();
        nav.AddThemeConstantOverride("separation", 8);
        layout.AddChild(nav);
        var prev = HearthlineUi.Button(_palette, _fonts, "◀ PREV", () => _onGuideStep(guide.Index - 1), fontSize: 11);
        prev.Disabled = !guide.CanPrev;
        prev.CustomMinimumSize = new Vector2(104, 32);
        nav.AddChild(prev);
        var next = HearthlineUi.Button(_palette, _fonts, guide.CanNext ? "NEXT ▶" : "FINISH", () =>
            {
                if (guide.CanNext)
                {
                    _onGuideStep(guide.Index + 1);
                }
                else
                {
                    _onGuided(false);
                }
            },
            primary: true, fontSize: 11, displayFont: true);
        next.CustomMinimumSize = new Vector2(144, 32);
        next.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        nav.AddChild(next);
        var free = HearthlineUi.Button(_palette, _fonts, "FREE BROWSE", () => _onGuided(false), fontSize: 10);
        free.CustomMinimumSize = new Vector2(108, 32);
        nav.AddChild(free);
    }

    private void BuildInspector(PanelContainer panel, CodexDetailState detail)
    {
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        panel.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 5);
        scroll.AddChild(body);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        body.AddChild(header);
        var accent = RaceAccent(detail.RaceId);
        var texture = _portraitLookup(detail.PortraitGameId ?? string.Empty)
                      ?? _iconLookup(detail.IconGameId ?? detail.EntryId);
        AddFramedTextureFixed(header, 56, 56, texture, new Color(accent, 0.65f), Initials(detail.Name), accent, cover: false);

        var headText = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        headText.AddThemeConstantOverride("separation", 1);
        header.AddChild(headText);
        headText.AddChild(HearthlineUi.Label(_palette, _fonts, detail.KindLabel.ToUpperInvariant(), 9, _palette.Gold, mono: true));
        headText.AddChild(HearthlineUi.Label(_palette, _fonts, detail.Name, 18, _palette.GoldBright, display: true, wrap: true));
        headText.AddChild(HearthlineUi.Label(_palette, _fonts, detail.Subtitle, 10, _palette.Muted, wrap: true));

        if (detail.ShowOpenDetails)
        {
            var openLabel = detail.KindLabel.Equals("Building", StringComparison.OrdinalIgnoreCase)
                ? "OPEN BUILDING DETAILS →"
                : $"OPEN {detail.KindLabel.ToUpperInvariant()} DETAILS →";
            var openDetails = HearthlineUi.Button(_palette, _fonts, openLabel, () => _onOpenDetails(detail.EntryId),
                primary: true, fontSize: 10, displayFont: true);
            openDetails.CustomMinimumSize = new Vector2(0, 28);
            openDetails.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            openDetails.TooltipText = "Open the full browser page with portrait, 3D render, lore and links";
            body.AddChild(openDetails);
        }

        if (!string.IsNullOrWhiteSpace(detail.CostLine))
        {
            AddWrapLabel(body, detail.CostLine, 11, _palette.Text, mono: true);
        }

        if (!string.IsNullOrWhiteSpace(detail.TimingLine))
        {
            AddWrapLabel(body, detail.TimingLine, 10, _palette.Muted, mono: true);
        }

        if (detail.Chips.Count > 0)
        {
            AddChips(body, detail.Chips);
        }

        foreach (var note in detail.Notes)
        {
            AddWrapLabel(body, note, 11, _palette.Text);
        }

        foreach (var group in detail.LinkGroups)
        {
            if (group.Items.Count == 0)
            {
                continue;
            }

            body.AddChild(HearthlineUi.Label(_palette, _fonts, group.Title.ToUpperInvariant(), 9, _palette.Gold, mono: true));
            AddLinkItems(body, group.Items, preferDetails: true);
        }

        if (!string.IsNullOrWhiteSpace(detail.Lore))
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "LORE", 9, _palette.Gold, mono: true));
            AddWrapLabel(body, detail.Lore, 11, _palette.Text);
        }

        if (!string.IsNullOrWhiteSpace(detail.RaceLore))
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "RACE LORE", 9, _palette.Gold, mono: true));
            AddWrapLabel(body, detail.RaceLore, 10, _palette.Muted);
        }
    }

    private void BuildBrowseTab(CodexViewState state)
    {
        if (_root is null)
        {
            return;
        }

        var listPanel = HearthlineUi.Panel(_palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.93f),
            new Color(_palette.Gold, 0.30f),
            1,
            8);
        listPanel.Position = new Vector2(40, ContentY);
        listPanel.Size = new Vector2(304, ContentHeight);
        _root.AddChild(listPanel);

        var listLayout = new VBoxContainer();
        listLayout.AddThemeConstantOverride("separation", 6);
        listPanel.AddChild(listLayout);
        listLayout.AddChild(HearthlineUi.Label(_palette, _fonts, state.ListTitle.ToUpperInvariant(), 10, _palette.Gold, mono: true));
        var listScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        listLayout.AddChild(listScroll);
        var listBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        listBox.AddThemeConstantOverride("separation", 3);
        listScroll.AddChild(listBox);

        foreach (var row in state.ListRows)
        {
            var label = string.IsNullOrWhiteSpace(row.SubLabel) ? row.Label : $"{row.Label}  ·  {row.SubLabel}";
            var button = HearthlineUi.Button(_palette, _fonts, label, () => _onEntry(row.Id), selected: row.Selected, fontSize: 11);
            button.Alignment = HorizontalAlignment.Left;
            button.CustomMinimumSize = new Vector2(0, 28);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.TooltipText = row.Label;
            listBox.AddChild(button);
        }

        var detailPanel = HearthlineUi.Panel(_palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.93f),
            new Color(_palette.Gold, 0.30f),
            1,
            8);
        detailPanel.Position = new Vector2(DetailPanelX, ContentY);
        detailPanel.Size = new Vector2(DetailPanelWidth, ContentHeight);
        _root.AddChild(detailPanel);

        if (state.Detail is null)
        {
            var empty = HearthlineUi.Label(_palette, _fonts, "Select an entry to inspect it.", 13, _palette.Muted);
            detailPanel.AddChild(empty);
            return;
        }

        if (state.Detail.Show3DRender && state.Detail.ModelId is not null && _modelPreview is not null)
        {
            _modelPreview.ShowModel(state.Detail.ModelId, state.Detail.ModelIsBuilding, RaceAccent(state.Detail.RaceId));
            _modelPreview.Position = new Vector2(PreviewX, PreviewY);
            _modelPreview.Size = new Vector2(PreviewWidth, PreviewHeight);
            _modelPreview.Visible = true;
        }

        BuildBrowseDetail(detailPanel, state.Detail);
    }

    private void BuildBrowseDetail(PanelContainer detailPanel, CodexDetailState detail)
    {
        var content = new Control { MouseFilter = MouseFilterEnum.Ignore };
        detailPanel.AddChild(content);
        var accent = RaceAccent(detail.RaceId);

        if (detail.ShowViewInTree)
        {
            var viewTree = HearthlineUi.Button(_palette, _fonts, "VIEW IN TECH TREE →", () => _onViewInTree(detail.EntryId),
                fontSize: 10, displayFont: true);
            viewTree.Position = new Vector2(686, -2);
            viewTree.Size = new Vector2(170, 26);
            content.AddChild(viewTree);
        }

        var portrait = _portraitLookup(detail.PortraitGameId ?? string.Empty);
        var icon = _iconLookup(detail.IconGameId ?? detail.EntryId);
        var detailOrigin = new Vector2(DetailContentX, DetailContentY);

        float factsX;
        float factsWidth;
        if (detail.Show3DRender)
        {
            AddCaption(content, detail.ModelIsBuilding ? "PORTRAIT" : "HEADSHOT", new Vector2(0, 0));
            AddFramedTexture(content, new Rect2(0, 16, 160, 160), portrait, new Color(accent, 0.7f),
                Initials(detail.Name), accent, cover: true);
            AddCaption(content, "LIVE 3D RENDER · AUTO-ROTATE", new Vector2(176, 0));
            if (_modelPreview is not null)
            {
                _modelPreview.Position = detailOrigin + new Vector2(176, 16);
                _modelPreview.Size = new Vector2(PreviewWidth, PreviewHeight);
                _modelPreview.Visible = true;
            }

            factsX = 478f;
            factsWidth = 378f;
        }
        else if (portrait is not null)
        {
            AddCaption(content, "PORTRAIT", new Vector2(0, 0));
            AddFramedTexture(content, new Rect2(0, 16, 160, 160), portrait, new Color(accent, 0.7f),
                Initials(detail.Name), accent, cover: true);
            factsX = 176f;
            factsWidth = 680f;
        }
        else
        {
            AddCaption(content, "ICON", new Vector2(0, 0));
            AddFramedTexture(content, new Rect2(10, 34, 132, 132), icon, new Color(accent, 0.7f),
                Initials(detail.Name), accent, cover: false);
            factsX = 156f;
            factsWidth = 700f;
        }

        var facts = new VBoxContainer
        {
            Position = new Vector2(factsX, 24),
            Size = new Vector2(factsWidth, 162)
        };
        facts.AddThemeConstantOverride("separation", 2);
        content.AddChild(facts);
        facts.AddChild(HearthlineUi.Label(_palette, _fonts, detail.KindLabel.ToUpperInvariant(), 9, _palette.Gold, mono: true));
        facts.AddChild(HearthlineUi.Label(_palette, _fonts, detail.Name, 24, new Color("F4EBDD"), display: true, wrap: true));
        facts.AddChild(HearthlineUi.Label(_palette, _fonts, detail.Subtitle, 11, _palette.Muted, wrap: true));
        if (!string.IsNullOrWhiteSpace(detail.CostLine))
        {
            facts.AddChild(HearthlineUi.Label(_palette, _fonts, detail.CostLine, 12, _palette.GoldBright, mono: true, wrap: true));
        }

        if (!string.IsNullOrWhiteSpace(detail.TimingLine))
        {
            facts.AddChild(HearthlineUi.Label(_palette, _fonts, detail.TimingLine, 10, _palette.Muted, mono: true, wrap: true));
        }

        if (!string.IsNullOrWhiteSpace(detail.UnlockBadge))
        {
            facts.AddChild(HearthlineUi.Label(_palette, _fonts, detail.UnlockBadge!, 10, _palette.Jade, mono: true, wrap: true));
        }

        if (detail.Chips.Count > 0)
        {
            AddChips(facts, detail.Chips.Take(5).ToArray());
        }

        content.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.85f), 0, 192, 856, 1f));

        var scroll = new ScrollContainer
        {
            Position = new Vector2(0, 202),
            Size = new Vector2(856, 224),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = MouseFilterEnum.Stop
        };
        content.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(body);

        if (!string.IsNullOrWhiteSpace(detail.Lore))
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "LORE", 9, _palette.Gold, mono: true));
            AddWrapLabel(body, detail.Lore, 12, _palette.Text);
        }

        if (detail.Notes.Count > 0 || detail.Chips.Count > 0)
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "DETAILS", 9, _palette.Gold, mono: true));
            foreach (var note in detail.Notes)
            {
                AddWrapLabel(body, note, 11, _palette.Text);
            }
        }

        if (detail.LedgerNotes is { Count: > 0 })
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "HEARTHLINE LEDGER", 9, _palette.Gold, mono: true));
            foreach (var note in detail.LedgerNotes)
            {
                AddWrapLabel(body, note, 11, _palette.Teal);
            }
        }

        if (detail.CustomLore is { Count: > 0 })
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "CUSTOM CAMPAIGN LORE", 9, _palette.Gold, mono: true));
            foreach (var entry in detail.CustomLore)
            {
                AddWrapLabel(body, $"{entry.Title}: {entry.Body}", 11, _palette.Text);
            }
        }

        foreach (var group in detail.LinkGroups)
        {
            if (group.Items.Count == 0)
            {
                continue;
            }

            body.AddChild(HearthlineUi.Label(_palette, _fonts, group.Title.ToUpperInvariant(), 9, _palette.Gold, mono: true));
            AddLinkItems(body, group.Items);
        }

        if (!string.IsNullOrWhiteSpace(detail.RaceLore))
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "RACE LORE", 9, _palette.Gold, mono: true));
            AddWrapLabel(body, detail.RaceLore, 11, _palette.Muted);
        }
    }

    private void BuildCampaignTab(CodexViewState state)
    {
        if (_root is null)
        {
            return;
        }

        var chronicle = state.Chronicle ?? new CodexCampaignChronicleState(
            "Campaign Chronicle",
            "No campaign chronicle data available.",
            Array.Empty<CodexChronicleEvent>(),
            Array.Empty<CodexLedgerChoice>(),
            Array.Empty<CodexCustomLoreEntry>(),
            Array.Empty<string>(),
            false,
            null);
        var panel = HearthlineUi.Panel(_palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.93f),
            new Color(_palette.Gold, 0.32f),
            1,
            8);
        panel.Position = new Vector2(40, ContentY);
        panel.Size = new Vector2(1200, ContentHeight);
        _root.AddChild(panel);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        panel.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(body);

        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 10);
        body.AddChild(heading);
        heading.AddChild(HearthlineUi.Label(_palette, _fonts, "CAMPAIGN CHRONICLE", 10, _palette.Gold, mono: true));
        heading.AddChild(HearthlineUi.Label(_palette, _fonts, chronicle.Title, 20, _palette.GoldBright, display: true));
        if (chronicle.CustomCampaignActive)
        {
            heading.AddChild(HearthlineUi.Label(_palette, _fonts,
                $"CUSTOM CAMPAIGN ACTIVE: {chronicle.CustomCampaignTitle}", 10, _palette.Teal, mono: true));
        }

        AddWrapLabel(body, chronicle.Summary, 11, _palette.Muted);

        body.AddChild(HearthlineUi.Label(_palette, _fonts, "FOUR SIDES OF THE SAME MINUTE", 10, _palette.Gold, mono: true));
        if (chronicle.Events.Count == 0)
        {
            AddWrapLabel(body, "No Hinge Events recorded in this campaign.", 11, _palette.Muted);
        }

        foreach (var hinge in chronicle.Events)
        {
            var card = HearthlineUi.Panel(_palette, new Color(0.06f, 0.09f, 0.13f, 0.92f),
                new Color(_palette.Teal, 0.35f), 1, 6);
            body.AddChild(card);
            var cardBox = new VBoxContainer();
            cardBox.AddThemeConstantOverride("separation", 4);
            card.AddChild(cardBox);
            cardBox.AddChild(HearthlineUi.Label(_palette, _fonts, hinge.Name, 14, _palette.GoldBright, display: true));
            if (!string.IsNullOrWhiteSpace(hinge.Description))
            {
                AddWrapLabel(cardBox, hinge.Description, 10, _palette.Muted);
            }

            if (hinge.SharedAnchors.Count > 0)
            {
                AddWrapLabel(cardBox, $"Shared anchors: {string.Join(" · ", hinge.SharedAnchors)}", 9, _palette.Teal, mono: true);
            }

            var columns = new HBoxContainer();
            columns.AddThemeConstantOverride("separation", 6);
            cardBox.AddChild(columns);
            foreach (var race in new[] { "earthans", "choir", "rorgh", "unwritten" })
            {
                var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(260, 0) };
                column.AddThemeConstantOverride("separation", 3);
                columns.AddChild(column);
                column.AddChild(HearthlineUi.Label(_palette, _fonts, race.ToUpperInvariant(), 9,
                    RaceAccent(race), mono: true));
                var perspectives = hinge.Perspectives.Where(item =>
                    string.Equals(item.RaceId, race, StringComparison.Ordinal)).ToArray();
                if (perspectives.Length == 0)
                {
                    column.AddChild(HearthlineUi.Label(_palette, _fonts, "—", 9, _palette.Muted));
                }

                foreach (var perspective in perspectives)
                {
                    var stateText = perspective.Completed
                        ? $"COMPLETED · {perspective.MissionName}"
                        : perspective.Unlocked ? $"AVAILABLE · {perspective.MissionName}" : $"LOCKED · {perspective.MissionName}";
                    column.AddChild(HearthlineUi.Label(_palette, _fonts, stateText, 10,
                        perspective.Completed ? _palette.Jade : perspective.Unlocked ? _palette.Gold : _palette.Muted, wrap: true));
                    if (!string.IsNullOrWhiteSpace(perspective.Label))
                    {
                        column.AddChild(HearthlineUi.Label(_palette, _fonts, perspective.Label, 9, _palette.Text, wrap: true));
                    }

                    if (!string.IsNullOrWhiteSpace(perspective.LedgerNote))
                    {
                        column.AddChild(HearthlineUi.Label(_palette, _fonts, perspective.LedgerNote, 8, _palette.Muted, mono: true, wrap: true));
                    }

                    column.AddChild(HearthlineUi.Label(_palette, _fonts,
                        perspective.Completed ? $"Perspective Echo armed: {perspective.EchoFlag}" : perspective.EchoFlag,
                        8, new Color(_palette.Teal, perspective.Completed ? 0.95f : 0.55f), mono: true, wrap: true));
                }
            }
        }

        body.AddChild(HearthlineUi.Label(_palette, _fonts, "HEARTHLINE LEDGER CHOICES", 10, _palette.Gold, mono: true));
        if (chronicle.LedgerChoices.Count == 0)
        {
            AddWrapLabel(body, "No Hearthline Ledger choices recorded yet.", 11, _palette.Muted);
        }
        else
        {
            foreach (var choice in chronicle.LedgerChoices)
            {
                AddWrapLabel(body, $"• {choice.Flag} = {choice.Value}  ·  {choice.Source}", 10, _palette.Text);
            }
        }

        if (chronicle.CompletedTrials.Count > 0)
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "CURATOR'S TRIALS CLEARED", 10, _palette.Gold, mono: true));
            AddWrapLabel(body, string.Join(" · ", chronicle.CompletedTrials), 10, _palette.Plum);
        }

        body.AddChild(HearthlineUi.Label(_palette, _fonts, "CUSTOM CAMPAIGN LORE", 10, _palette.Gold, mono: true));
        if (chronicle.CustomEntries.Count == 0)
        {
            AddWrapLabel(body, "No custom campaign codex entries active.", 11, _palette.Muted);
        }
        else
        {
            foreach (var entry in chronicle.CustomEntries)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                body.AddChild(row);
                var portrait = _portraitLookup(entry.PortraitId ?? entry.Id) ??
                               (entry.RaceId is null ? null : _portraitLookup(entry.RaceId));
                AddFramedTextureFixed(row, 48, 48, portrait,
                    new Color(RaceAccent(entry.RaceId ?? "unwritten"), 0.6f),
                    string.IsNullOrWhiteSpace(entry.Title) ? "?" : entry.Title[..1].ToUpperInvariant(),
                    RaceAccent(entry.RaceId ?? "unwritten"), cover: true);
                var textBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                textBox.AddThemeConstantOverride("separation", 2);
                row.AddChild(textBox);
                textBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                    $"{entry.Title}  ·  {entry.Kind.ToUpperInvariant()}", 11, _palette.GoldBright, mono: true));
                AddWrapLabel(textBox, entry.Body, 10, _palette.Text);
            }
        }
    }

    private void BuildManualTab(CodexViewState state)
    {
        if (_root is null || state.ManualPages is null || state.ManualPages.Count == 0)
        {
            return;
        }

        var pageIndex = Math.Clamp(state.ManualPage, 0, state.ManualPages.Count - 1);
        var page = state.ManualPages[pageIndex];
        var panel = HearthlineUi.Panel(_palette,
            new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.93f),
            new Color(_palette.Gold, 0.32f),
            1,
            8);
        panel.Position = new Vector2(40, ContentY);
        panel.Size = new Vector2(1200, ContentHeight);
        _root.AddChild(panel);

        var layout = new VBoxContainer();
        layout.AddThemeConstantOverride("separation", 8);
        panel.AddChild(layout);

        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 10);
        layout.AddChild(heading);
        heading.AddChild(HearthlineUi.Label(_palette, _fonts, $"FIELD MANUAL · PAGE {pageIndex + 1}/{state.ManualPages.Count}", 10, _palette.Gold, mono: true));
        heading.AddChild(HearthlineUi.Label(_palette, _fonts, page.Title, 22, _palette.GoldBright, display: true));

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        layout.AddChild(scroll);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(body);
        if (page.Images is { Count: > 0 } images)
        {
            body.AddChild(HearthlineUi.Label(_palette, _fonts, "ILLUSTRATIONS", 9, _palette.Gold, mono: true));
            AddManualGallery(body, images);
        }

        foreach (var line in page.Lines)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            var bullet = HearthlineUi.Label(_palette, _fonts, "◆", 11, _palette.Gold);
            bullet.CustomMinimumSize = new Vector2(14, 0);
            bullet.SizeFlagsVertical = SizeFlags.ShrinkBegin;
            row.AddChild(bullet);
            var text = HearthlineUi.Label(_palette, _fonts, line, 13, _palette.Text, wrap: true);
            text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(text);
            body.AddChild(row);
        }

        var nav = new HBoxContainer();
        nav.AddThemeConstantOverride("separation", 10);
        layout.AddChild(nav);
        var prev = HearthlineUi.Button(_palette, _fonts, "◀ PREVIOUS", () => _onManualPage(pageIndex - 1), fontSize: 11);
        prev.Disabled = pageIndex <= 0;
        prev.CustomMinimumSize = new Vector2(140, 32);
        nav.AddChild(prev);
        var next = HearthlineUi.Button(_palette, _fonts,
            pageIndex >= state.ManualPages.Count - 1 ? "DONE" : "NEXT ▶",
            () =>
            {
                if (pageIndex >= state.ManualPages.Count - 1)
                {
                    _onBack();
                }
                else
                {
                    _onManualPage(pageIndex + 1);
                }
            },
            primary: true, fontSize: 11, displayFont: true);
        next.CustomMinimumSize = new Vector2(140, 32);
        nav.AddChild(next);

        var dots = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        dots.AddThemeConstantOverride("separation", 4);
        dots.Alignment = BoxContainer.AlignmentMode.End;
        nav.AddChild(dots);
        for (var i = 0; i < state.ManualPages.Count; i++)
        {
            var marker = HearthlineUi.Rect(
                i == pageIndex ? _palette.Gold : new Color(_palette.Muted, 0.35f),
                0, 0, i == pageIndex ? 18 : 8, 8);
            marker.CustomMinimumSize = new Vector2(i == pageIndex ? 18 : 8, 8);
            marker.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            dots.AddChild(marker);
        }
    }

    private void AddLinkItems(VBoxContainer body, IReadOnlyList<CodexLinkItem> items, bool preferDetails = false)
    {
        foreach (var item in items)
        {
            if (item.TargetId is not null)
            {
                var id = item.TargetId;
                var openDetails = preferDetails || item.OpenDetails;
                var visualId = string.IsNullOrWhiteSpace(item.ImageGameId) ? id : item.ImageGameId!;
                var texture = ResolveEntryVisual(visualId);
                if (texture is not null)
                {
                    _renderedLinkImageCount++;
                }

                var accent = RaceAccent(visualId);
                var button = new Button
                {
                    FocusMode = FocusModeEnum.None,
                    MouseDefaultCursorShape = CursorShape.PointingHand,
                    ClipContents = true,
                    CustomMinimumSize = new Vector2(0, 46),
                    SizeFlagsHorizontal = SizeFlags.ExpandFill
                };
                button.Pressed += () =>
                {
                    if (openDetails)
                    {
                        _onOpenDetails(id);
                    }
                    else
                    {
                        _onEntry(id);
                    }
                };
                HearthlineUi.StyleButton(button, _palette, _fonts, primary: item.Primary, fontSize: 10);
                button.TooltipText = openDetails ? "Open full details" : "Inspect in the tech tree";

                var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                row.AddThemeConstantOverride("separation", 9);
                button.AddChild(row);
                row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                row.OffsetLeft = 7;
                row.OffsetTop = 4;
                row.OffsetRight = -7;
                row.OffsetBottom = -4;

                AddFramedTextureFixed(row, 36, 36, texture, new Color(accent, 0.65f), Initials(item.Label), accent, cover: true);
                var textBox = new VBoxContainer
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    SizeFlagsVertical = SizeFlags.ExpandFill,
                    MouseFilter = MouseFilterEnum.Ignore,
                    Alignment = BoxContainer.AlignmentMode.Center
                };
                textBox.AddThemeConstantOverride("separation", 0);
                row.AddChild(textBox);

                var title = HearthlineUi.Label(_palette, _fonts, item.Label, 11, _palette.Text);
                title.ClipText = true;
                title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                textBox.AddChild(title);
                if (!string.IsNullOrWhiteSpace(item.SubLabel))
                {
                    var subtitle = HearthlineUi.Label(_palette, _fonts, item.SubLabel, 9, _palette.Muted, mono: true);
                    subtitle.ClipText = true;
                    subtitle.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
                    subtitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                    textBox.AddChild(subtitle);
                }

                body.AddChild(button);
            }
            else
            {
                var label = string.IsNullOrWhiteSpace(item.SubLabel) ? item.Label : $"{item.Label}  ·  {item.SubLabel}";
                AddWrapLabel(body, $"• {label}", 10, _palette.Muted);
            }
        }
    }

    private Texture2D? ResolveEntryVisual(string? gameId)
    {
        if (string.IsNullOrWhiteSpace(gameId))
        {
            return null;
        }

        return _portraitLookup(gameId) ?? _iconLookup(gameId);
    }

    private Texture2D? ResolveTutorialImage(TutorialImageData image)
    {
        return image.Kind switch
        {
            TutorialImageKind.Art => _artLookup(image.Id),
            TutorialImageKind.Icon => _iconLookup(image.Id),
            _ => _portraitLookup(image.Id)
        };
    }

    private void AddManualGallery(VBoxContainer body, IReadOnlyList<TutorialImageData> images)
    {
        var gallery = new HFlowContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseFilter = MouseFilterEnum.Ignore
        };
        gallery.AddThemeConstantOverride("h_separation", 10);
        gallery.AddThemeConstantOverride("v_separation", 10);
        body.AddChild(gallery);

        foreach (var image in images)
        {
            var texture = ResolveTutorialImage(image);
            if (texture is not null)
            {
                _renderedManualImageCount++;
            }

            var isArt = image.Kind == TutorialImageKind.Art;
            var width = isArt ? 230f : 140f;
            var imageHeight = isArt ? 129f : 140f;
            var accent = RaceAccent(image.AccentId ?? image.Id);
            var card = new PanelContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                CustomMinimumSize = new Vector2(width, imageHeight + 24f)
            };
            var cardStyle = HearthlineUi.PanelStyle(_palette, new Color("0A111A"), new Color(accent, 0.45f), 1, 6);
            cardStyle.ContentMarginLeft = 4f;
            cardStyle.ContentMarginRight = 4f;
            cardStyle.ContentMarginTop = 4f;
            cardStyle.ContentMarginBottom = 4f;
            card.AddThemeStyleboxOverride("panel", cardStyle);
            gallery.AddChild(card);

            var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            content.AddThemeConstantOverride("separation", 4);
            card.AddChild(content);

            var frame = new PanelContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                CustomMinimumSize = new Vector2(width - 10f, imageHeight)
            };
            var frameStyle = HearthlineUi.PanelStyle(_palette, new Color("070D14"), new Color(accent, 0.55f), 1, 4);
            frameStyle.ContentMarginLeft = 2f;
            frameStyle.ContentMarginRight = 2f;
            frameStyle.ContentMarginTop = 2f;
            frameStyle.ContentMarginBottom = 2f;
            frame.AddThemeStyleboxOverride("panel", frameStyle);
            content.AddChild(frame);

            if (texture is not null)
            {
                frame.AddChild(new TextureRect
                {
                    Texture = texture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    MouseFilter = MouseFilterEnum.Ignore
                });
            }
            else
            {
                var fallback = HearthlineUi.Label(_palette, _fonts, Initials(image.Caption), 18, new Color(accent, 0.9f), display: true);
                fallback.HorizontalAlignment = HorizontalAlignment.Center;
                fallback.VerticalAlignment = VerticalAlignment.Center;
                frame.AddChild(fallback);
            }

            var caption = HearthlineUi.Label(_palette, _fonts, image.Caption, 10, _palette.Text, wrap: true);
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            content.AddChild(caption);
        }
    }

    private void AddChips(Control parent, IReadOnlyList<CodexFactChip> chips)
    {
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 5);
        flow.AddThemeConstantOverride("v_separation", 4);
        if (parent is VBoxContainer)
        {
            var holder = new HFlowContainer();
            holder.AddThemeConstantOverride("h_separation", 5);
            holder.AddThemeConstantOverride("v_separation", 4);
            parent.AddChild(holder);
            flow = holder;
        }
        else
        {
            flow.Position = new Vector2(0, 142);
            flow.Size = new Vector2(360, 44);
            parent.AddChild(flow);
        }

        foreach (var chip in chips)
        {
            var style = HearthlineUi.PanelStyle(_palette, new Color(0.07f, 0.105f, 0.145f, 0.95f), new Color(_palette.Teal, 0.35f), 1, 5);
            style.ContentMarginLeft = 7f;
            style.ContentMarginRight = 7f;
            style.ContentMarginTop = 3f;
            style.ContentMarginBottom = 3f;
            var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            panel.AddThemeStyleboxOverride("panel", style);
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 5);
            row.AddChild(HearthlineUi.Label(_palette, _fonts, chip.Label, 8, _palette.Muted, mono: true));
            row.AddChild(HearthlineUi.Label(_palette, _fonts, chip.Value, 10, _palette.Text, mono: true));
            panel.AddChild(row);
            flow.AddChild(panel);
        }
    }

    private void AddWrapLabel(Control parent, string text, int fontSize, Color color, bool mono = false)
    {
        var label = HearthlineUi.Label(_palette, _fonts, text, fontSize, color, mono: mono, wrap: true);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        parent.AddChild(label);
    }

    private void AddCaption(Control parent, string text, Vector2 position)
    {
        var label = HearthlineUi.Label(_palette, _fonts, text, 9, _palette.Gold, mono: true);
        label.Position = position;
        parent.AddChild(label);
    }

    private void AddFramedTexture(
        Control parent,
        Rect2 rect,
        Texture2D? texture,
        Color border,
        string initials,
        Color accent,
        bool cover)
    {
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var style = HearthlineUi.PanelStyle(_palette, new Color("0B121B"), border, 1, 6);
        style.ContentMarginLeft = 3f;
        style.ContentMarginRight = 3f;
        style.ContentMarginTop = 3f;
        style.ContentMarginBottom = 3f;
        panel.AddThemeStyleboxOverride("panel", style);
        panel.Position = rect.Position;
        panel.Size = rect.Size;
        parent.AddChild(panel);

        if (texture is not null)
        {
            var image = new TextureRect
            {
                Texture = texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = cover ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            };
            panel.AddChild(image);
        }
        else
        {
            var fallback = HearthlineUi.Label(_palette, _fonts, initials, rect.Size.Y >= 72 ? 24 : 13,
                new Color(accent, 0.9f), display: true);
            fallback.HorizontalAlignment = HorizontalAlignment.Center;
            fallback.VerticalAlignment = VerticalAlignment.Center;
            panel.AddChild(fallback);
        }
    }

    private void AddFramedTextureFixed(
        Container parent,
        float width,
        float height,
        Texture2D? texture,
        Color border,
        string initials,
        Color accent,
        bool cover)
    {
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(width, height) };
        var style = HearthlineUi.PanelStyle(_palette, new Color("0B121B"), border, 1, 6);
        style.ContentMarginLeft = 3f;
        style.ContentMarginRight = 3f;
        style.ContentMarginTop = 3f;
        style.ContentMarginBottom = 3f;
        panel.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(panel);
        if (texture is not null)
        {
            panel.AddChild(new TextureRect
            {
                Texture = texture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = cover ? TextureRect.StretchModeEnum.KeepAspectCovered : TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            });
        }
        else
        {
            var fallback = HearthlineUi.Label(_palette, _fonts, initials, 18, new Color(accent, 0.9f), display: true);
            fallback.HorizontalAlignment = HorizontalAlignment.Center;
            fallback.VerticalAlignment = VerticalAlignment.Center;
            panel.AddChild(fallback);
        }
    }

    private static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return "?";
        }

        return parts.Length == 1
            ? parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant()
            : (char.ToUpperInvariant(parts[0][0]).ToString() + char.ToUpperInvariant(parts[1][0]));
    }

    public static Color RaceAccent(string? raceOrEntryId)
    {
        var id = raceOrEntryId ?? string.Empty;
        if (id.StartsWith("earthans", StringComparison.OrdinalIgnoreCase))
        {
            return new Color("E6B85C");
        }

        if (id.StartsWith("choir", StringComparison.OrdinalIgnoreCase))
        {
            return new Color("7FE0A5");
        }

        if (id.StartsWith("rorgh", StringComparison.OrdinalIgnoreCase))
        {
            return new Color("FFE29A");
        }

        if (id.StartsWith("unwritten", StringComparison.OrdinalIgnoreCase))
        {
            return new Color("5AD2E6");
        }

        return new Color("D6DCE2");
    }

    private partial class CodexTreeGraphic : Control
    {
        public UiPalette Palette { get; set; } = UiPalette.Create(false);

        public List<(Rect2 From, Rect2 To, bool Active)> Arrows { get; } = new();

        public override void _Draw()
        {
            foreach (var arrow in Arrows)
            {
                var start = new Vector2(arrow.From.Position.X + arrow.From.Size.X, arrow.From.Position.Y + arrow.From.Size.Y * 0.5f);
                var end = new Vector2(arrow.To.Position.X, arrow.To.Position.Y + arrow.To.Size.Y * 0.5f);
                var middleX = (start.X + end.X) * 0.5f;
                var color = arrow.Active
                    ? new Color(Palette.GoldBright, 0.92f)
                    : new Color(Palette.Muted, 0.30f);
                var width = arrow.Active ? 2f : 1.2f;
                DrawLine(start, new Vector2(middleX, start.Y), color, width, true);
                DrawLine(new Vector2(middleX, start.Y), new Vector2(middleX, end.Y), color, width, true);
                DrawLine(new Vector2(middleX, end.Y), end, color, width, true);
                DrawColoredPolygon(new[]
                {
                    end,
                    end + new Vector2(-7f, -4f),
                    end + new Vector2(-7f, 4f)
                }, color);
            }
        }
    }
}
