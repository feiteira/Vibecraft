using Godot;

namespace Vibecraft.Client.UI;

public sealed record ReplayBrowserItem(int Index, string Label, bool Valid, bool Selected);
public sealed record ReplayBrowserDetail(
    string Title,
    string ModeLine,
    string DurationLine,
    string OutcomeLine,
    string RecordedLine,
    string? CampaignLine,
    IReadOnlyList<(string Text, Color Color)> Players,
    string StatsLine,
    string HashLine,
    string FileName,
    bool Valid,
    string? Error);
public sealed record ReplayBrowserViewState(
    IReadOnlyList<ReplayBrowserItem> Items,
    int Page,
    int PageCount,
    bool CanPrev,
    bool CanNext,
    bool CanWatch,
    string Error,
    ReplayBrowserDetail? Detail);

public partial class ReplayBrowserView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private Action<int> _onSelect = _ => { };
    private Action _onPrevPage = () => { };
    private Action _onNextPage = () => { };
    private Action _onWatch = () => { };
    private Action _onRefresh = () => { };
    private Action _onBack = () => { };
    private Control? _root;
    private bool _built;
    private ReplayBrowserViewState? _lastState;

    public void Configure(
        UiPalette palette,
        GameFonts fonts,
        Action<int> onSelect,
        Action onPrevPage,
        Action onNextPage,
        Action onWatch,
        Action onRefresh,
        Action onBack)
    {
        _palette = palette;
        _fonts = fonts;
        _onSelect = onSelect;
        _onPrevPage = onPrevPage;
        _onNextPage = onNextPage;
        _onWatch = onWatch;
        _onRefresh = onRefresh;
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

    public void Refresh(ReplayBrowserViewState state)
    {
        if (!_built || _root is null)
        {
            return;
        }

        _lastState = state;
        HearthlineUi.ClearChildren(_root);
        _root.AddChild(HearthlineUi.Rect(new Color(_palette.Canvas, 0.97f), 0, 0, 1280, 720));
        _root.AddChild(HearthlineUi.Rect(_palette.Gold, 0, 0, 1280, 3));

        var kicker = HearthlineUi.Label(_palette, _fonts, "LOCAL ARCHIVE", 12, _palette.Gold, mono: true);
        kicker.Position = new Vector2(56, 42);
        _root.AddChild(kicker);
        var title = HearthlineUi.Label(_palette, _fonts, "REPLAYS", 38, new Color("F4EBDD"), display: true);
        title.Position = new Vector2(54, 58);
        _root.AddChild(title);
        var subtitle = HearthlineUi.Label(_palette, _fonts,
            "Saved local replays — deterministic command/observation logs · user://replays + showcase library",
            12, _palette.Muted, mono: true);
        subtitle.Position = new Vector2(60, 112);
        _root.AddChild(subtitle);

        var back = HearthlineUi.Button(_palette, _fonts, "← BACK (ESC)", () => _onBack(), fontSize: 12);
        back.Position = new Vector2(1082, 42);
        back.Size = new Vector2(142, 36);
        _root.AddChild(back);

        var listPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.9f));
        listPanel.Position = new Vector2(54, 146);
        listPanel.Size = new Vector2(530, 492);
        _root.AddChild(listPanel);
        var listBox = new VBoxContainer();
        listBox.AddThemeConstantOverride("separation", 6);
        listPanel.AddChild(listBox);
        listBox.AddChild(HearthlineUi.Label(_palette, _fonts, "REPLAY FILES", 11, _palette.Gold, mono: true));
        if (state.Items.Count == 0)
        {
            listBox.AddChild(HearthlineUi.Label(_palette, _fonts, "No saved replays yet.", 16, _palette.GoldBright));
            var empty = HearthlineUi.Label(_palette, _fonts,
                "Finish a skirmish or campaign mission to auto-save a replay here, or generate one with the AI runner: --matchup earthans-vs-choir --replay-out <path>.",
                12, _palette.Muted, wrap: true);
            listBox.AddChild(empty);
        }
        else
        {
            foreach (var item in state.Items)
            {
                var row = HearthlineUi.Button(_palette, _fonts, item.Label,
                    () => _onSelect(item.Index),
                    selected: item.Selected,
                    danger: !item.Valid,
                    fontSize: 11);
                row.CustomMinimumSize = new Vector2(0, 40);
                row.Alignment = HorizontalAlignment.Left;
                row.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                listBox.AddChild(row);
            }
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

        var refresh = HearthlineUi.Button(_palette, _fonts, "REFRESH (R)", () => _onRefresh(), fontSize: 12);
        refresh.CustomMinimumSize = new Vector2(0, 38);
        listBox.AddChild(refresh);
        if (!string.IsNullOrWhiteSpace(state.Error))
        {
            listBox.AddChild(HearthlineUi.Label(_palette, _fonts, state.Error, 12, _palette.Danger, wrap: true));
        }

        var detailData = state.Detail;
        var watch = HearthlineUi.Button(_palette, _fonts,
            state.CanWatch ? "WATCH REPLAY (ENTER)" : "WATCH REPLAY",
            () => _onWatch(), primary: state.CanWatch, fontSize: 14, displayFont: true);
        watch.Position = new Vector2(54, 650);
        watch.Size = new Vector2(240, 34);
        watch.Disabled = !state.CanWatch;
        watch.TooltipText = state.CanWatch
            ? "Load the log, verify hashes/observations, and open the seekable spectator view."
            : "Select a valid replay file first.";
        _root.AddChild(watch);

        var detailPanel = HearthlineUi.Panel(_palette, new Color(_palette.PanelSolid, _palette.HighContrast ? 0.99f : 0.9f), new Color(_palette.Gold, 0.35f), 1, 8);
        detailPanel.Position = new Vector2(604, 146);
        detailPanel.Size = new Vector2(622, 538);
        _root.AddChild(detailPanel);
        var detailBox = new VBoxContainer();
        detailBox.AddThemeConstantOverride("separation", 6);
        detailPanel.AddChild(detailBox);
        detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "SELECTED REPLAY", 11, _palette.Gold, mono: true));
        if (detailData is null)
        {
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                state.Items.Count > 0 ? "Select a replay from the list." : "No replay selected.",
                14, _palette.Muted, wrap: true));
        }
        else if (!detailData.Valid)
        {
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, $"Invalid replay: {detailData.Error ?? "unknown error"}", 14, _palette.Danger, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, $"File: {detailData.FileName}", 11, _palette.Muted, mono: true, wrap: true));
        }
        else
        {
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.Title, 22, new Color("F4EBDD"), display: true, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.ModeLine, 12, _palette.Muted, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.DurationLine, 12, _palette.Muted, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.OutcomeLine, 12, _palette.Text, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.RecordedLine, 11, _palette.Muted, wrap: true));
            if (detailData.CampaignLine is not null)
            {
                detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.CampaignLine, 11, _palette.Gold, wrap: true));
            }

            detailBox.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.8f), 0, 0, 588, 1f));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, "PLAYERS", 11, _palette.Gold, mono: true));
            foreach (var (text, color) in detailData.Players)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 8);
                row.AddChild(HearthlineUi.Rect(color, 0, 0, 10, 10));
                row.AddChild(HearthlineUi.Label(_palette, _fonts, text, 12, _palette.Text, mono: true));
                detailBox.AddChild(row);
            }

            detailBox.AddChild(HearthlineUi.Rect(new Color(_palette.PanelBorder, 0.8f), 0, 0, 588, 1f));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.StatsLine, 11, _palette.Muted, mono: true, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, detailData.HashLine, 11, _palette.Muted, mono: true, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts, $"File: {detailData.FileName}", 11, _palette.Muted, mono: true, wrap: true));
            detailBox.AddChild(HearthlineUi.Label(_palette, _fonts,
                "Watch Replay loads the log, checks hashes/observations, and opens the seekable spectator view.",
                11, _palette.Muted, wrap: true));
        }

        var hint = HearthlineUi.Label(_palette, _fonts,
            "LMB select  ·  Enter watch  ·  R refresh  ·  Esc back  ·  Replays are local JSON .vcreplay files",
            11, _palette.Muted, mono: true);
        hint.Position = new Vector2(60, 692);
        _root.AddChild(hint);
    }
}
