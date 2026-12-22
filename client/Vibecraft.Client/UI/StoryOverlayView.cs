using Godot;
using Vibecraft.Sim;

namespace Vibecraft.Client.UI;

public sealed record StoryPortraitVisual(
    Texture2D? Portrait,
    PortraitAnimation? Flipbook,
    string? FactionAccent,
    string? Role = null);

public sealed record StoryChoiceItem(string Id, string Label, string? Description = null);

public sealed record StoryToastItem(string Text, Color Color, float Alpha);

public sealed record StoryHeroItem(
    int UnitId,
    string DisplayName,
    Texture2D? Portrait,
    PortraitAnimation? Flipbook,
    float HpRatio,
    string Status,
    bool Fallen);

public sealed record StoryLogItem(
    int StoryTick,
    string Kind,
    string Speaker,
    string Text,
    Texture2D? Portrait,
    PortraitAnimation? Flipbook,
    Vec2? Location,
    string TimeLabel);

public sealed record StoryOverlaySnapshot(
    float LetterboxAmount,
    Color FadeColor,
    float FadeAlpha,
    bool Vignette,
    bool DialogueVisible,
    string Speaker,
    string Role,
    string Text,
    StoryPortraitVisual? DialogueVisual,
    int QueueIndex,
    int QueueCount,
    float SubtitleScale,
    bool HighContrast,
    bool ChoiceVisible,
    string ChoicePrompt,
    IReadOnlyList<StoryChoiceItem> Choices,
    int ChoiceSelectedIndex,
    bool ShowSkip,
    string SkipHint,
    bool BarkVisible,
    string BarkSpeaker,
    string BarkText,
    StoryPortraitVisual? BarkVisual,
    bool BossVisible,
    string BossName,
    string BossPhase,
    float BossHealthPercent,
    IReadOnlyList<string> BossPhaseNames,
    IReadOnlyList<StoryHeroItem> Heroes,
    IReadOnlyList<StoryToastItem> Toasts,
    bool TitleVisible,
    string TitleText,
    string TitleSubtitle,
    float TitleAlpha,
    bool UnlockVisible,
    string UnlockTitle,
    string UnlockSubtitle,
    Texture2D? UnlockIcon,
    bool LogVisible,
    IReadOnlyList<StoryLogItem> LogEntries,
    string LogFilter);

/// <summary>
/// Phase 2 story presentation overlay: letterbox/fade/vignette, animated flipbook comms,
/// choices, reactive barks, boss phase bar, hero strip, fanfares and F7 story log.
/// Drawn above BattleHudView; Main coordinates HUD suppression and click routing.
/// </summary>
public partial class StoryOverlayView : Control
{
    private UiPalette _palette = UiPalette.Create(false);
    private GameFonts _fonts = new();
    private StoryOverlaySnapshot? _snapshot;
    private double _uiTime;
    private double _flipbookStartTime;
    private PortraitAnimation? _activeDialogueFlipbook;
    private PortraitAnimation? _activeBarkFlipbook;
    private readonly List<Rect2> _choiceRects = new();
    private readonly List<Rect2> _heroRects = new();
    private readonly List<Rect2> _logFocusRects = new();
    private readonly List<StoryLogItem> _logFocusItems = new();
    private readonly List<(Rect2 Rect, string Filter)> _logFilterRects = new();
    private Rect2 _continueRect;
    private Rect2 _skipRect;
    private Rect2 _dialogueCardRect;
    private Rect2 _choicePanelRect;
    private Rect2 _logPanelRect;
    private Rect2 _logCloseRect;

    public event Action? ContinueRequested;
    public event Action<string>? ChoiceRequested;
    public event Action? SkipRequested;
    public event Action<Vec2>? FocusLocationRequested;
    public event Action<int>? HeroRequested;
    public event Action<string>? LogFilterRequested;
    public event Action? LogCloseRequested;

    public void Configure(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        MouseFilter = MouseFilterEnum.Ignore;
        Position = Vector2.Zero;
        Size = new Vector2(1280f, 720f);
    }

    public void ApplyPalette(UiPalette palette, GameFonts fonts)
    {
        _palette = palette;
        _fonts = fonts;
        if (_snapshot is not null)
        {
            UpdateSnapshot(_snapshot);
        }
    }

    public bool HasVisibleContent =>
        _snapshot is not null &&
        (_snapshot.LetterboxAmount > 0.001f ||
         _snapshot.FadeAlpha > 0.001f ||
         _snapshot.DialogueVisible ||
         _snapshot.ChoiceVisible ||
         _snapshot.BarkVisible ||
         _snapshot.BossVisible ||
         _snapshot.Heroes.Count > 0 ||
         _snapshot.Toasts.Count > 0 ||
         _snapshot.TitleVisible ||
         _snapshot.UnlockVisible ||
         _snapshot.LogVisible);

    public bool DialogueVisible => _snapshot?.DialogueVisible == true;
    public bool ChoiceVisible => _snapshot?.ChoiceVisible == true;
    public bool HasChoice => ChoiceVisible && _snapshot?.Choices.Count > 0;
    public int ChoiceButtonCount => _snapshot?.Choices.Count ?? 0;
    public IReadOnlyList<string> ChoiceLabels =>
        _snapshot?.Choices.Select(choice => choice.Label).ToArray() ?? Array.Empty<string>();
    public IReadOnlyList<Rect2> ChoiceButtonRects => _choiceRects;
    public Rect2 ContinueButtonRect => _continueRect;
    public Rect2 SkipButtonRect => _skipRect;
    public string DialogueSpeaker => _snapshot?.Speaker ?? string.Empty;
    public string DialogueText => _snapshot?.Text ?? string.Empty;
    public bool HasDialoguePortrait => _snapshot?.DialogueVisual?.Portrait is not null;
    public bool HasAnimatedFlipbook =>
        _snapshot?.DialogueVisual?.Flipbook is not null ||
        _snapshot?.BarkVisual?.Flipbook is not null;
    public bool HasBarkToast => _snapshot?.BarkVisible == true;
    public string BarkText => _snapshot?.BarkText ?? string.Empty;
    public bool HasBossPhaseBar => _snapshot?.BossVisible == true;
    public float BossHealthPercent => _snapshot?.BossHealthPercent ?? 0f;
    public string BossPhaseName => _snapshot?.BossPhase ?? string.Empty;
    public int HeroStripCount => _snapshot?.Heroes.Count ?? 0;
    public IReadOnlyList<Rect2> HeroRects => _heroRects;
    public bool HasTitleCard => _snapshot?.TitleVisible == true;
    public string TitleText => _snapshot?.TitleText ?? string.Empty;
    public bool HasUnlockBanner => _snapshot?.UnlockVisible == true;
    public string UnlockTitle => _snapshot?.UnlockTitle ?? string.Empty;
    public bool HasMilestoneToasts => _snapshot?.Toasts.Count > 0;
    public bool LetterboxVisible => _snapshot is not null && _snapshot.LetterboxAmount > 0.001f;
    public float LetterboxAmount => _snapshot?.LetterboxAmount ?? 0f;
    public float FadeAlpha => _snapshot?.FadeAlpha ?? 0f;
    public float SubtitleScaleApplied => _snapshot?.SubtitleScale ?? 1f;
    public bool HighContrastApplied => _snapshot?.HighContrast == true;
    public bool StoryLogVisible => _snapshot?.LogVisible == true;
    public int StoryLogEntryCount => _snapshot?.LogEntries.Count ?? 0;
    public string StoryLogFilter => _snapshot?.LogFilter ?? "All";
    public IReadOnlyList<string> StoryLogFilterLabels => new[] { "All", "Dialogue", "Bark", "Choice", "Objective" };
    public IReadOnlyList<Rect2> StoryLogFocusRects => _logFocusRects;

    public int CurrentFlipbookFrame
    {
        get
        {
            var animation = _snapshot?.DialogueVisual?.Flipbook ??
                            _snapshot?.BarkVisual?.Flipbook;
            if (animation is null || animation.Frames <= 0)
            {
                return -1;
            }

            var elapsed = Math.Max(0.0, _uiTime - _flipbookStartTime);
            var fps = MathF.Max(0.1f, animation.Fps);
            return (int)(elapsed * fps) % animation.Frames;
        }
    }

    public void StepAnimationForTest(double delta)
    {
        _uiTime += delta;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible || _snapshot is null)
        {
            return;
        }

        if (BackgroundNeedsAnimation())
        {
            _uiTime += delta;
            QueueRedraw();
        }
    }

    private bool BackgroundNeedsAnimation() =>
        HasAnimatedFlipbook || DialogueVisible || HasBarkToast || HasBossPhaseBar || HasTitleCard || HasUnlockBanner;

    public void UpdateSnapshot(StoryOverlaySnapshot snapshot)
    {
        var oldDialogueFlipbook = _activeDialogueFlipbook;
        var oldBarkFlipbook = _activeBarkFlipbook;
        _snapshot = snapshot;
        _activeDialogueFlipbook = snapshot.DialogueVisual?.Flipbook;
        _activeBarkFlipbook = snapshot.BarkVisual?.Flipbook;
        if (!Equals(oldDialogueFlipbook, _activeDialogueFlipbook) ||
            !Equals(oldBarkFlipbook, _activeBarkFlipbook))
        {
            _flipbookStartTime = _uiTime;
        }

        Layout();
        QueueRedraw();
    }

    private void Layout()
    {
        _choiceRects.Clear();
        _heroRects.Clear();
        _logFocusRects.Clear();
        _logFocusItems.Clear();
        _logFilterRects.Clear();
        _continueRect = default;
        _skipRect = default;
        _dialogueCardRect = default;
        _choicePanelRect = default;
        _logPanelRect = default;
        _logCloseRect = default;
        if (_snapshot is null)
        {
            return;
        }

        var snap = _snapshot;
        var bar = 56f * Math.Clamp(snap.LetterboxAmount, 0f, 1f);
        _dialogueCardRect = new Rect2(154f, 720f - bar - 202f, 972f, 156f);
        _continueRect = new Rect2(_dialogueCardRect.End.X - 132f, _dialogueCardRect.End.Y - 38f, 118f, 28f);
        _skipRect = new Rect2(_dialogueCardRect.End.X - 128f, _dialogueCardRect.Position.Y - 32f, 124f, 26f);
        if (snap.ChoiceVisible && snap.Choices.Count > 0)
        {
            var choiceHeight = 44f + snap.Choices.Count * 36f;
            _choicePanelRect = new Rect2(
                154f,
                MathF.Max(bar + 78f, _dialogueCardRect.Position.Y - choiceHeight - 10f),
                972f,
                choiceHeight);
            for (var i = 0; i < snap.Choices.Count; i++)
            {
                _choiceRects.Add(new Rect2(
                    _choicePanelRect.Position.X + 14f,
                    _choicePanelRect.Position.Y + 38f + i * 36f,
                    944f,
                    30f));
            }
        }

        for (var i = 0; i < snap.Heroes.Count; i++)
        {
            _heroRects.Add(new Rect2(12f, 140f + i * 84f, 118f, 76f));
        }

        if (snap.LogVisible)
        {
            _logPanelRect = new Rect2(150f, 76f, 980f, 568f);
            _logCloseRect = new Rect2(_logPanelRect.End.X - 92f, _logPanelRect.Position.Y + 12f, 78f, 26f);
            var filters = new[] { "All", "Dialogue", "Bark", "Choice", "Objective" };
            var x = _logPanelRect.Position.X + 18f;
            foreach (var filter in filters)
            {
                _logFilterRects.Add((new Rect2(x, _logPanelRect.Position.Y + 50f, 104f, 26f), filter));
                x += 110f;
            }

            var rowY = _logPanelRect.Position.Y + 92f;
            const float rowHeight = 46f;
            var maxRows = Math.Max(1, (int)((_logPanelRect.Size.Y - 114f) / rowHeight));
            var entries = snap.LogEntries.TakeLast(maxRows).Reverse().ToArray();
            for (var i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry.Location is not null)
                {
                    _logFocusRects.Add(new Rect2(_logPanelRect.End.X - 152f, rowY + 9f, 136f, 24f));
                    _logFocusItems.Add(entry);
                }

                rowY += rowHeight;
            }
        }
    }

    public bool TryHandleClick(Vector2 position)
    {
        if (_snapshot is null)
        {
            return false;
        }

        var snap = _snapshot;
        if (snap.LogVisible)
        {
            if (_logCloseRect.HasPoint(position))
            {
                LogCloseRequested?.Invoke();
                return true;
            }

            foreach (var (rect, filter) in _logFilterRects)
            {
                if (rect.HasPoint(position))
                {
                    LogFilterRequested?.Invoke(filter);
                    return true;
                }
            }

            for (var i = 0; i < _logFocusRects.Count && i < _logFocusItems.Count; i++)
            {
                if (_logFocusRects[i].HasPoint(position) && _logFocusItems[i].Location is Vec2 location)
                {
                    FocusLocationRequested?.Invoke(location);
                    return true;
                }
            }

            if (_logPanelRect.HasPoint(position))
            {
                return true;
            }
        }

        if (snap.ChoiceVisible)
        {
            for (var i = 0; i < _choiceRects.Count && i < snap.Choices.Count; i++)
            {
                if (_choiceRects[i].HasPoint(position))
                {
                    ChoiceRequested?.Invoke(snap.Choices[i].Id);
                    return true;
                }
            }

            if (_choicePanelRect.HasPoint(position))
            {
                return true;
            }
        }

        if (snap.DialogueVisible && _continueRect.HasPoint(position))
        {
            ContinueRequested?.Invoke();
            return true;
        }

        if (snap.ShowSkip && _skipRect.HasPoint(position))
        {
            SkipRequested?.Invoke();
            return true;
        }

        for (var i = 0; i < _heroRects.Count && i < snap.Heroes.Count; i++)
        {
            if (_heroRects[i].HasPoint(position))
            {
                HeroRequested?.Invoke(snap.Heroes[i].UnitId);
                return true;
            }
        }

        return snap.DialogueVisible && _dialogueCardRect.HasPoint(position);
    }

    public bool TryClickChoiceIndex(int index)
    {
        if (index < 0 || index >= _choiceRects.Count)
        {
            return false;
        }

        var rect = _choiceRects[index];
        return TryHandleClick(rect.Position + rect.Size * 0.5f);
    }

    public bool TryClickContinue()
    {
        if (_continueRect.Size.X <= 0f)
        {
            return false;
        }

        return TryHandleClick(_continueRect.Position + _continueRect.Size * 0.5f);
    }

    public bool TryClickSkip()
    {
        if (_skipRect.Size.X <= 0f)
        {
            return false;
        }

        return TryHandleClick(_skipRect.Position + _skipRect.Size * 0.5f);
    }

    public override void _Draw()
    {
        if (_snapshot is null)
        {
            return;
        }

        var snap = _snapshot;
        var bar = 56f * Math.Clamp(snap.LetterboxAmount, 0f, 1f);
        if (snap.Vignette)
        {
            DrawVignette();
        }

        DrawTitleCard(snap);
        DrawUnlockBanner(snap);
        DrawBossBar(snap, bar);
        DrawHeroStrip(snap);
        DrawToasts(snap, bar);
        DrawBarkToast(snap);
        DrawChoices(snap);
        DrawDialogueCard(snap);
        if (snap.FadeAlpha > 0.001f)
        {
            DrawRect(new Rect2(0f, 0f, 1280f, 720f), new Color(snap.FadeColor, Math.Clamp(snap.FadeAlpha, 0f, 1f)));
        }

        if (bar > 0.5f)
        {
            DrawRect(new Rect2(0f, 0f, 1280f, bar), Colors.Black);
            DrawRect(new Rect2(0f, 720f - bar, 1280f, bar), Colors.Black);
        }

        if (snap.LogVisible)
        {
            DrawStoryLog(snap);
        }
    }

    private void DrawVignette()
    {
        var dark = new Color(0f, 0f, 0f, 0.18f);
        DrawRect(new Rect2(0f, 0f, 1280f, 64f), dark);
        DrawRect(new Rect2(0f, 656f, 1280f, 64f), dark);
        DrawRect(new Rect2(0f, 0f, 70f, 720f), new Color(0f, 0f, 0f, 0.13f));
        DrawRect(new Rect2(1210f, 0f, 70f, 720f), new Color(0f, 0f, 0f, 0.13f));
    }

    private void DrawDialogueCard(StoryOverlaySnapshot snap)
    {
        if (!snap.DialogueVisible)
        {
            return;
        }

        var rect = _dialogueCardRect;
        var accent = AccentFor(snap.DialogueVisual?.FactionAccent);
        var fill = snap.HighContrast ? new Color(0f, 0f, 0f, 0.98f) : new Color(0.025f, 0.04f, 0.065f, 0.93f);
        var border = snap.HighContrast ? Colors.White : accent;
        DrawRect(rect, fill);
        DrawRect(rect, border, false, snap.HighContrast ? 2.2f : 1.6f);
        DrawRect(rect.Grow(-4f), new Color(accent, 0.30f), false, 1f);

        var portraitRect = new Rect2(rect.Position.X + 16f, rect.Position.Y + 22f, 112f, 112f);
        DrawCommsBezel(portraitRect, accent, snap.DialogueVisual, snap.HighContrast);

        var textX = portraitRect.End.X + 18f;
        var textWidth = rect.End.X - textX - 18f;
        var displayFont = _fonts.Display ?? ThemeDB.FallbackFont;
        var bodyFont = _fonts.Body ?? ThemeDB.FallbackFont;
        var monoFont = _fonts.Mono ?? ThemeDB.FallbackFont;
        DrawString(displayFont, new Vector2(textX, rect.Position.Y + 28f), snap.Speaker, HorizontalAlignment.Left, textWidth - 170f, 19, snap.HighContrast ? Colors.White : accent);
        var role = string.IsNullOrWhiteSpace(snap.Role) ? (snap.DialogueVisual?.Role ?? "Hearthline Transmission") : snap.Role;
        DrawString(monoFont, new Vector2(textX, rect.Position.Y + 46f), role.ToUpperInvariant(), HorizontalAlignment.Left, textWidth - 170f, 10, snap.HighContrast ? Colors.White : new Color("9db1c5"));

        var queueLabel = snap.QueueCount > 1 ? $"{Math.Max(1, snap.QueueIndex)}/{snap.QueueCount}" : "1/1";
        var queueRect = new Rect2(rect.End.X - 166f, rect.Position.Y + 14f, 52f, 22f);
        DrawRect(queueRect, new Color(0.04f, 0.06f, 0.09f, 0.95f));
        DrawRect(queueRect, new Color(border, 0.65f), false, 1f);
        DrawString(monoFont, queueRect.Position + new Vector2(0f, 16f), queueLabel, HorizontalAlignment.Center, queueRect.Size.X, 11, border);

        var subtitleSize = Math.Clamp((int)MathF.Round(15f * snap.SubtitleScale), 11, 24);
        var lineHeight = MathF.Max(16f, subtitleSize * 1.28f);
        DrawWrappedText(bodyFont, snap.Text, new Vector2(textX, rect.Position.Y + 70f), textWidth, subtitleSize, snap.HighContrast ? Colors.White : new Color("eef3f8"), lineHeight, 3);

        // Speaking pulse indicator.
        var pulse = 0.55f + 0.45f * MathF.Sin((float)_uiTime * 5.2f);
        DrawCircle(new Vector2(portraitRect.End.X - 6f, portraitRect.Position.Y + 8f), 4.4f, new Color(accent, pulse));

        // Continue button.
        if (snap.DialogueVisible && !snap.ChoiceVisible)
        {
            var continueFill = snap.HighContrast ? new Color(0.1f, 0.1f, 0.1f, 0.98f) : new Color(0.08f, 0.12f, 0.17f, 0.96f);
            DrawRect(_continueRect, continueFill);
            DrawRect(_continueRect, border, false, 1.2f);
            DrawString(monoFont, _continueRect.Position + new Vector2(0f, 19f), "CONTINUE", HorizontalAlignment.Center, _continueRect.Size.X, 11, border);
        }

        if (snap.ShowSkip)
        {
            DrawRect(_skipRect, snap.HighContrast ? Colors.Black : new Color(0.02f, 0.03f, 0.05f, 0.88f));
            DrawRect(_skipRect, new Color(border, 0.72f), false, 1f);
            DrawString(monoFont, _skipRect.Position + new Vector2(0f, 18f), string.IsNullOrWhiteSpace(snap.SkipHint) ? "ESC · SKIP" : snap.SkipHint, HorizontalAlignment.Center, _skipRect.Size.X, 10, border);
        }

        // Explicit footer control hint.
        DrawString(
            monoFont,
            new Vector2(rect.Position.X + 150f, rect.End.Y - 15f),
            "Space/Enter: Continue   ·   1-4: Choose   ·   F7: Story Log",
            HorizontalAlignment.Left,
            rect.Size.X - 300f,
            10,
            snap.HighContrast ? Colors.White : new Color("7e91a6"));
    }

    private void DrawCommsBezel(Rect2 rect, Color accent, StoryPortraitVisual? visual, bool highContrast)
    {
        var backing = highContrast ? Colors.Black : new Color(0.015f, 0.025f, 0.04f, 0.98f);
        DrawRect(rect.Grow(5f), backing);
        DrawRect(rect.Grow(5f), highContrast ? Colors.White : accent, false, 1.8f);
        DrawRect(rect.Grow(1f), new Color(accent, 0.45f), false, 1f);

        var drewArt = false;
        if (visual?.Flipbook is { } flipbook && flipbook.Atlas is not null && flipbook.Frames > 0)
        {
            var frame = CurrentFlipbookFrame;
            if (frame >= 0)
            {
                var columns = Math.Max(1, flipbook.Columns);
                var rows = Math.Max(1, flipbook.Rows);
                var frameWidth = MathF.Max(1f, flipbook.Atlas.GetWidth() / (float)columns);
                var frameHeight = MathF.Max(1f, flipbook.Atlas.GetHeight() / (float)rows);
                var column = frame % columns;
                var row = (frame / columns) % rows;
                DrawTextureRectRegion(
                    flipbook.Atlas,
                    rect,
                    new Rect2(column * frameWidth, row * frameHeight, frameWidth, frameHeight),
                    Colors.White);
                drewArt = true;
            }
        }

        if (!drewArt && visual?.Portrait is { } portrait)
        {
            DrawTextureRect(portrait, rect, false, Colors.White);
            drewArt = true;
        }

        if (!drewArt)
        {
            DrawRect(rect, new Color(0.05f, 0.075f, 0.11f, 1f));
            DrawCircle(rect.Position + new Vector2(rect.Size.X * 0.5f, rect.Size.Y * 0.42f), 22f, new Color(accent, 0.65f));
            DrawRect(new Rect2(rect.Position + new Vector2(26f, 70f), new Vector2(60f, 34f)), new Color(accent, 0.45f));
        }

        // Hearthline transmission scanlines + corner registration ticks.
        for (var y = rect.Position.Y + 4f; y < rect.End.Y; y += 8f)
        {
            DrawLine(new Vector2(rect.Position.X, y), new Vector2(rect.End.X, y), new Color(0f, 0f, 0f, 0.12f), 1f);
        }

        DrawLine(rect.Position + new Vector2(0f, 12f), rect.Position, accent, 2f);
        DrawLine(rect.Position, rect.Position + new Vector2(12f, 0f), accent, 2f);
        DrawLine(new Vector2(rect.End.X, rect.Position.Y), new Vector2(rect.End.X - 12f, rect.Position.Y), accent, 2f);
        DrawLine(new Vector2(rect.End.X, rect.Position.Y), new Vector2(rect.End.X, rect.Position.Y + 12f), accent, 2f);
    }

    private void DrawChoices(StoryOverlaySnapshot snap)
    {
        if (!snap.ChoiceVisible || snap.Choices.Count == 0)
        {
            return;
        }

        var rect = _choicePanelRect;
        var border = snap.HighContrast ? Colors.White : _palette.GoldBright;
        DrawRect(rect, snap.HighContrast ? Colors.Black : new Color(0.025f, 0.04f, 0.065f, 0.96f));
        DrawRect(rect, border, false, 1.6f);
        var display = _fonts.Display ?? ThemeDB.FallbackFont;
        var body = _fonts.Body ?? ThemeDB.FallbackFont;
        DrawString(display, new Vector2(rect.Position.X + 16f, rect.Position.Y + 25f), snap.ChoicePrompt, HorizontalAlignment.Left, rect.Size.X - 32f, 17, border);

        for (var i = 0; i < _choiceRects.Count && i < snap.Choices.Count; i++)
        {
            var option = snap.Choices[i];
            var optionRect = _choiceRects[i];
            var selected = i == snap.ChoiceSelectedIndex;
            DrawRect(optionRect, snap.HighContrast ? new Color(0.08f, 0.08f, 0.08f, 0.98f) : new Color(0.05f, 0.075f, 0.105f, 0.95f));
            DrawRect(optionRect, selected ? _palette.GoldBright : new Color(border, 0.55f), false, selected ? 2f : 1f);
            DrawString(body, optionRect.Position + new Vector2(10f, 20f), $"{i + 1}. {option.Label}", HorizontalAlignment.Left, optionRect.Size.X - 20f, 13, snap.HighContrast ? Colors.White : new Color("edf2f8"));
        }
    }

    private void DrawBarkToast(StoryOverlaySnapshot snap)
    {
        if (!snap.BarkVisible)
        {
            return;
        }

        var rect = new Rect2(838f, 94f, 428f, 104f);
        var accent = AccentFor(snap.BarkVisual?.FactionAccent);
        DrawRect(rect, snap.HighContrast ? new Color(0f, 0f, 0f, 0.98f) : new Color(0.025f, 0.04f, 0.06f, 0.90f));
        DrawRect(rect, snap.HighContrast ? Colors.White : accent, false, 1.4f);
        var portraitRect = new Rect2(rect.Position.X + 10f, rect.Position.Y + 12f, 78f, 78f);
        DrawCommsBezel(portraitRect, accent, snap.BarkVisual, snap.HighContrast);
        var mono = _fonts.Mono ?? ThemeDB.FallbackFont;
        var body = _fonts.Body ?? ThemeDB.FallbackFont;
        DrawString(mono, new Vector2(portraitRect.End.X + 12f, rect.Position.Y + 22f), snap.BarkSpeaker.ToUpperInvariant(), HorizontalAlignment.Left, rect.Size.X - 116f, 11, accent);
        DrawString(mono, new Vector2(rect.End.X - 74f, rect.Position.Y + 20f), "FIELD COMM", HorizontalAlignment.Right, 64f, 8, new Color(accent, 0.7f));
        DrawWrappedText(body, snap.BarkText, new Vector2(portraitRect.End.X + 12f, rect.Position.Y + 42f), rect.Size.X - 112f, 12, snap.HighContrast ? Colors.White : new Color("e7edf5"), 15f, 4);
    }

    private void DrawBossBar(StoryOverlaySnapshot snap, float letterboxBar)
    {
        if (!snap.BossVisible)
        {
            return;
        }

        var rect = new Rect2(340f, MathF.Max(letterboxBar + 8f, 78f), 600f, 52f);
        var border = snap.HighContrast ? Colors.White : new Color("ff8f6b");
        DrawRect(rect, snap.HighContrast ? Colors.Black : new Color(0.04f, 0.025f, 0.03f, 0.90f));
        DrawRect(rect, border, false, 1.5f);
        var display = _fonts.Display ?? ThemeDB.FallbackFont;
        var mono = _fonts.Mono ?? ThemeDB.FallbackFont;
        DrawString(display, new Vector2(rect.Position.X + 12f, rect.Position.Y + 17f), snap.BossName, HorizontalAlignment.Left, rect.Size.X * 0.62f, 14, border);
        DrawString(mono, new Vector2(rect.Position.X + rect.Size.X * 0.62f, rect.Position.Y + 16f), $"{snap.BossPhase} · {snap.BossHealthPercent * 100f:0}%", HorizontalAlignment.Right, rect.Size.X * 0.36f, 10, new Color("ffd6c4"));
        var barRect = new Rect2(rect.Position.X + 12f, rect.Position.Y + 24f, rect.Size.X - 24f, 12f);
        DrawRect(barRect, new Color(0.10f, 0.06f, 0.07f, 1f));
        DrawRect(new Rect2(barRect.Position, new Vector2(barRect.Size.X * Math.Clamp(snap.BossHealthPercent, 0f, 1f), barRect.Size.Y)), new Color("d85545"));
        DrawRect(new Rect2(barRect.Position, new Vector2(barRect.Size.X * Math.Clamp(snap.BossHealthPercent, 0f, 1f) * 0.45f, barRect.Size.Y * 0.45f)), new Color("ff9d7e"));
        foreach (var threshold in new[] { 0.75f, 0.50f, 0.25f })
        {
            var x = barRect.Position.X + barRect.Size.X * threshold;
            DrawLine(new Vector2(x, barRect.Position.Y - 2f), new Vector2(x, barRect.End.Y + 2f), new Color("fff2cf"), 1.6f);
        }

        DrawRect(barRect, new Color(border, 0.75f), false, 1f);
        if (snap.BossPhaseNames.Count > 0)
        {
            var labels = string.Join("  ·  ", snap.BossPhaseNames);
            DrawString(mono, new Vector2(rect.Position.X + 12f, rect.End.Y + 13f), labels, HorizontalAlignment.Left, rect.Size.X - 24f, 9, new Color("d4b7ae"));
        }
    }

    private void DrawHeroStrip(StoryOverlaySnapshot snap)
    {
        if (snap.Heroes.Count == 0)
        {
            return;
        }

        var mono = _fonts.Mono ?? ThemeDB.FallbackFont;
        var body = _fonts.Body ?? ThemeDB.FallbackFont;
        for (var i = 0; i < snap.Heroes.Count && i < _heroRects.Count; i++)
        {
            var hero = snap.Heroes[i];
            var rect = _heroRects[i];
            var accent = hero.Fallen ? new Color("ff8d7e") : _palette.Gold;
            DrawRect(rect, snap.HighContrast ? Colors.Black : new Color(0.03f, 0.045f, 0.07f, 0.88f));
            DrawRect(rect, snap.HighContrast ? Colors.White : new Color(accent, 0.65f), false, 1.2f);
            var portraitRect = new Rect2(rect.Position.X + 5f, rect.Position.Y + 5f, 34f, 40f);
            DrawCommsBezel(portraitRect, accent, new StoryPortraitVisual(hero.Portrait, hero.Flipbook, null, null), snap.HighContrast);
            DrawString(body, new Vector2(rect.Position.X + 44f, rect.Position.Y + 16f), hero.DisplayName, HorizontalAlignment.Left, 70f, 10, snap.HighContrast ? Colors.White : new Color("f1ebdf"));
            var hpRect = new Rect2(rect.Position.X + 44f, rect.Position.Y + 22f, 68f, 7f);
            DrawRect(hpRect, new Color(0.1f, 0.1f, 0.1f, 1f));
            var ratio = hero.Fallen ? 0f : Math.Clamp(hero.HpRatio, 0f, 1f);
            DrawRect(new Rect2(hpRect.Position, new Vector2(hpRect.Size.X * ratio, hpRect.Size.Y)), hero.HpRatio <= 0.3f ? _palette.Danger : _palette.Jade);
            DrawString(mono, new Vector2(rect.Position.X + 44f, rect.Position.Y + 45f), hero.Status, HorizontalAlignment.Left, 72f, 8, accent);
            DrawString(mono, new Vector2(rect.Position.X + 6f, rect.End.Y - 7f), hero.Fallen ? "BLEEDOUT / DOWN" : $"{ratio * 100f:0}% HP", HorizontalAlignment.Left, 108f, 8, new Color(accent, 0.85f));
        }
    }

    private void DrawToasts(StoryOverlaySnapshot snap, float letterboxBar)
    {
        if (snap.Toasts.Count == 0)
        {
            return;
        }

        var y = MathF.Max(letterboxBar + 137f, 148f);
        var display = _fonts.Display ?? ThemeDB.FallbackFont;
        foreach (var toast in snap.Toasts)
        {
            var rect = new Rect2(326f, y, 340f, 30f);
            var alpha = Math.Clamp(toast.Alpha, 0f, 1f);
            DrawRect(rect, new Color(0.03f, 0.045f, 0.065f, 0.88f * alpha));
            DrawRect(rect, new Color(toast.Color, 0.72f * alpha), false, 1f);
            DrawString(display, rect.Position + new Vector2(12f, 20f), toast.Text, HorizontalAlignment.Left, rect.Size.X - 24f, 12, new Color(toast.Color, alpha));
            y += 34f;
        }
    }

    private void DrawTitleCard(StoryOverlaySnapshot snap)
    {
        if (!snap.TitleVisible)
        {
            return;
        }

        var alpha = Math.Clamp(snap.TitleAlpha, 0f, 1f);
        if (alpha <= 0.001f)
        {
            return;
        }

        var rect = new Rect2(270f, 214f, 740f, 146f);
        DrawRect(rect, new Color(0.015f, 0.025f, 0.04f, 0.72f * alpha));
        DrawRect(rect, new Color(_palette.GoldBright, 0.75f * alpha), false, 1.5f);
        DrawRect(new Rect2(rect.Position.X + 90f, rect.Position.Y - 14f, rect.Size.X - 180f, 1.5f), new Color(_palette.GoldBright, 0.65f * alpha));
        var display = _fonts.Display ?? ThemeDB.FallbackFont;
        var mono = _fonts.Mono ?? ThemeDB.FallbackFont;
        DrawString(display, new Vector2(rect.Position.X, rect.Position.Y + 68f), snap.TitleText, HorizontalAlignment.Center, rect.Size.X, 34, new Color(0.96f, 0.92f, 0.84f, alpha));
        DrawString(mono, new Vector2(rect.Position.X, rect.Position.Y + 108f), snap.TitleSubtitle, HorizontalAlignment.Center, rect.Size.X, 12, new Color(0.65f, 0.75f, 0.86f, alpha));
    }

    private void DrawUnlockBanner(StoryOverlaySnapshot snap)
    {
        if (!snap.UnlockVisible)
        {
            return;
        }

        var pulse = 0.85f + 0.15f * MathF.Sin((float)_uiTime * 4.2f);
        var rect = new Rect2(368f, 166f, 544f, 96f);
        DrawRect(rect, snap.HighContrast ? Colors.Black : new Color(0.05f, 0.045f, 0.025f, 0.94f));
        DrawRect(rect, new Color(_palette.GoldBright, pulse), false, 2f);
        DrawRect(rect.Grow(-5f), new Color(_palette.Gold, 0.35f), false, 1f);
        var display = _fonts.Display ?? ThemeDB.FallbackFont;
        var mono = _fonts.Mono ?? ThemeDB.FallbackFont;
        var body = _fonts.Body ?? ThemeDB.FallbackFont;
        DrawString(mono, new Vector2(rect.Position.X, rect.Position.Y + 22f), "NEW UNIT UNLOCKED", HorizontalAlignment.Center, rect.Size.X, 11, _palette.GoldBright);
        if (snap.UnlockIcon is not null)
        {
            var iconRect = new Rect2(rect.Position.X + 18f, rect.Position.Y + 32f, 52f, 52f);
            DrawRect(iconRect, new Color(0f, 0f, 0f, 0.45f));
            DrawTextureRect(snap.UnlockIcon, iconRect, false, Colors.White);
            DrawRect(iconRect, _palette.Gold, false, 1f);
        }

        DrawString(display, new Vector2(rect.Position.X, rect.Position.Y + 54f), snap.UnlockTitle, HorizontalAlignment.Center, rect.Size.X, 23, new Color("fff0cf"));
        DrawString(body, new Vector2(rect.Position.X, rect.Position.Y + 79f), snap.UnlockSubtitle, HorizontalAlignment.Center, rect.Size.X, 12, new Color("d6c8a8"));
    }

    private void DrawStoryLog(StoryOverlaySnapshot snap)
    {
        var rect = _logPanelRect;
        DrawRect(new Rect2(0f, 0f, 1280f, 720f), new Color(0f, 0f, 0f, 0.54f));
        DrawRect(rect, snap.HighContrast ? Colors.Black : new Color(0.025f, 0.038f, 0.058f, 0.98f));
        DrawRect(rect, snap.HighContrast ? Colors.White : _palette.Gold, false, 1.8f);
        var display = _fonts.Display ?? ThemeDB.FallbackFont;
        var mono = _fonts.Mono ?? ThemeDB.FallbackFont;
        var body = _fonts.Body ?? ThemeDB.FallbackFont;
        DrawString(display, new Vector2(rect.Position.X + 18f, rect.Position.Y + 34f), "STORY LOG (F7)", HorizontalAlignment.Left, 300f, 22, snap.HighContrast ? Colors.White : _palette.GoldBright);

        DrawRect(rect, new Color(_palette.Gold, 0f));
        DrawRect(_logCloseRect, new Color(0.06f, 0.08f, 0.11f, 0.95f));
        DrawRect(_logCloseRect, snap.HighContrast ? Colors.White : _palette.Gold, false, 1f);
        DrawString(mono, _logCloseRect.Position + new Vector2(0f, 18f), "CLOSE", HorizontalAlignment.Center, _logCloseRect.Size.X, 10, snap.HighContrast ? Colors.White : _palette.GoldBright);

        foreach (var (filterRect, filter) in _logFilterRects)
        {
            var active = string.Equals(filter, snap.LogFilter, StringComparison.OrdinalIgnoreCase);
            DrawRect(filterRect, active ? new Color(0.16f, 0.13f, 0.07f, 0.98f) : new Color(0.045f, 0.065f, 0.09f, 0.95f));
            DrawRect(filterRect, active ? _palette.GoldBright : new Color(_palette.PanelBorder, 0.9f), false, active ? 1.8f : 1f);
            DrawString(mono, filterRect.Position + new Vector2(0f, 18f), filter.ToUpperInvariant(), HorizontalAlignment.Center, filterRect.Size.X, 10, active ? _palette.GoldBright : _palette.Muted);
        }

        var rowY = rect.Position.Y + 92f;
        const float rowHeight = 46f;
        var maxRows = Math.Max(1, (int)((rect.Size.Y - 114f) / rowHeight));
        var entries = snap.LogEntries.TakeLast(maxRows).Reverse().ToArray();
        if (entries.Length == 0)
        {
            DrawString(body, new Vector2(rect.Position.X + 18f, rowY + 22f), "No story beats recorded yet.", HorizontalAlignment.Left, rect.Size.X - 36f, 14, _palette.Muted);
            return;
        }

        var focusIndex = 0;
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i];
            var rowRect = new Rect2(rect.Position.X + 12f, rowY, rect.Size.X - 24f, rowHeight - 4f);
            DrawRect(rowRect, i % 2 == 0 ? new Color(0.04f, 0.057f, 0.08f, 0.88f) : new Color(0.03f, 0.045f, 0.065f, 0.88f));
            DrawRect(rowRect, new Color(_palette.PanelBorder, 0.45f), false, 1f);
            var portraitRect = new Rect2(rowRect.Position.X + 6f, rowRect.Position.Y + 5f, 32f, 32f);
            DrawCommsBezel(portraitRect, _palette.Gold, new StoryPortraitVisual(entry.Portrait, entry.Flipbook, null, null), snap.HighContrast);
            DrawString(mono, new Vector2(portraitRect.End.X + 10f, rowRect.Position.Y + 17f), $"{entry.Speaker}  ·  {entry.Kind.ToUpperInvariant()}  ·  {entry.TimeLabel}", HorizontalAlignment.Left, rowRect.Size.X - 300f, 10, _palette.GoldBright);
            DrawWrappedText(body, entry.Text, new Vector2(portraitRect.End.X + 10f, rowRect.Position.Y + 31f), rowRect.Size.X - 300f, 11, snap.HighContrast ? Colors.White : new Color("e7edf5"), 13f, 1);
            if (entry.Location is not null && focusIndex < _logFocusRects.Count)
            {
                var focusRect = _logFocusRects[focusIndex++];
                DrawRect(focusRect, new Color(0.08f, 0.11f, 0.15f, 0.96f));
                DrawRect(focusRect, new Color(_palette.Teal, 0.9f), false, 1f);
                DrawString(mono, focusRect.Position + new Vector2(0f, 17f), "FOCUS LOCATION", HorizontalAlignment.Center, focusRect.Size.X, 9, _palette.Teal);
            }

            rowY += rowHeight;
        }
    }

    private Color AccentFor(string? faction) => faction?.ToLowerInvariant() switch
    {
        "earthans" => new Color("e6b85c"),
        "choir" => new Color("5be8a8"),
        "rorgh" => new Color("f0d58a"),
        "unwritten" => new Color("8fe6ff"),
        "curator" or "quiet" => new Color("b89cff"),
        _ => _palette.GoldBright
    };

    private void DrawWrappedText(
        Font font,
        string text,
        Vector2 position,
        float maxWidth,
        int fontSize,
        Color color,
        float lineHeight,
        int maxLines)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8f)
        {
            return;
        }

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var line = string.Empty;
        var y = position.Y;
        var lines = 0;
        foreach (var word in words)
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            var size = font.GetStringSize(candidate, HorizontalAlignment.Left, -1, fontSize);
            if (size.X > maxWidth && line.Length > 0)
            {
                DrawString(font, new Vector2(position.X, y), line, HorizontalAlignment.Left, -1, fontSize, color);
                y += lineHeight;
                lines++;
                if (lines >= maxLines)
                {
                    return;
                }

                line = word;
            }
            else
            {
                line = candidate;
            }
        }

        if (line.Length > 0 && lines < maxLines)
        {
            DrawString(font, new Vector2(position.X, y), line, HorizontalAlignment.Left, -1, fontSize, color);
        }
    }
}
