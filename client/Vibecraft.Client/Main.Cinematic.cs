using System.Globalization;
using Godot;
using Vibecraft.Client.UI;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Saves;

namespace Vibecraft.Client;

public partial class Main
{
    private StoryOverlayView? _storyOverlayView;
    private bool _cinematicInputLocked;
    private bool _storyHudSuppressed;
    private float _letterboxAmount;
    private Color _storyFadeColor = Colors.Black;
    private float _storyFadeAlpha;
    private float _storyFadeTarget;
    private float _storyFadeRate = 2f;
    private float _titleCardRemaining;
    private string _titleCardText = string.Empty;
    private string _titleCardSubtitle = string.Empty;
    private float _unlockBannerRemaining;
    private string _unlockBannerTitle = string.Empty;
    private string _unlockBannerSubtitle = string.Empty;
    private Texture2D? _unlockBannerIcon;
    private readonly List<StoryToastState> _storyToasts = new();
    private readonly List<StoryLogItem> _storyLogEntries = new();
    private readonly HashSet<string> _storyLogBarkIds = new(StringComparer.Ordinal);
    private string _storyLogFilter = "All";
    private int _storyLogDialogueIndex;
    private string _lastStoryEventSignature = string.Empty;
    private StoryObservation? _lastStoryObservation;
    private bool _storyLetterboxOverride;
    private float _storyToastClock;
    private bool _pendingImmediateStoryCommand;

    private sealed record StoryToastState(string Text, Color Color, float Remaining, float Duration);

    private void InitializeCinematicUi()
    {
        var palette = UiPalette.Create(_highContrast);
        _storyOverlayView = AddUiView<StoryOverlayView>("res://UI/StoryOverlayView.tscn");
        _storyOverlayView.ZIndex = 10;
        _storyOverlayView.Configure(palette, _gameFonts);
        _storyOverlayView.ContinueRequested += OnStoryContinueRequested;
        _storyOverlayView.ChoiceRequested += OnStoryChoiceRequested;
        _storyOverlayView.SkipRequested += OnStorySkipRequested;
        _storyOverlayView.FocusLocationRequested += OnStoryFocusLocationRequested;
        _storyOverlayView.HeroRequested += OnStoryHeroRequested;
        _storyOverlayView.LogFilterRequested += OnStoryLogFilterRequested;
        _storyOverlayView.LogCloseRequested += OnStoryLogCloseRequested;
        _world?.SetAccessibilitySettings(_accessibilitySettings);
    }

    private void OnStoryContinueRequested()
    {
        if (_match is null)
        {
            return;
        }

        SubmitLocalCommand(new AdvanceStoryCommand(_localPlayerId));
        _audio?.PlaySfx("click");
        RefreshStoryPresentationImmediate();
    }

    private void OnStoryChoiceRequested(string optionId)
    {
        if (_match is null || string.IsNullOrWhiteSpace(optionId))
        {
            return;
        }

        SubmitLocalCommand(new ChooseStoryOptionCommand(_localPlayerId, optionId));
        _audio?.PlaySfx("confirm");
        RefreshStoryPresentationImmediate();
    }

    private void OnStorySkipRequested()
    {
        if (_match is null)
        {
            return;
        }

        var sequenceId = _lastStoryObservation?.ActiveSequenceIds.FirstOrDefault() ??
                         _match.StoryDirector.ActiveSequenceIds.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(sequenceId))
        {
            return;
        }

        SubmitLocalCommand(new SkipStorySequenceCommand(_localPlayerId, sequenceId));
        _audio?.PlaySfx("ui_close");
        ExitWitnessMode();
        _world?.RestorePlayerCameraState();
        RefreshStoryPresentationImmediate();
    }

    private void OnStoryFocusLocationRequested(Vec2 location)
    {
        if (ExitWitnessMode())
        {
            // Story log focus always snaps back to tactical navigation.
        }

        _cameraCenter = location;
        ClampCamera();
        _world?.RefreshCamera(_cellSize, _cameraCenter);
        _audio?.PlaySfx("camera");
        ShowStatus("Focused story location.", 1.5);
    }

    private void OnStoryHeroRequested(int unitId)
    {
        if (_match is null)
        {
            return;
        }

        var unit = _match.Units.FirstOrDefault(candidate => candidate.Id == unitId);
        if (unit is null)
        {
            return;
        }

        ExitWitnessMode();
        _selectedUnitIds.Clear();
        _selectedBuildingId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _selectedNodeId = null;
        _selectedUnitIds.Add(unitId);
        _cameraCenter = unit.Body.Position;
        ClampCamera();
        _world?.RefreshCamera(_cellSize, _cameraCenter);
        _audio?.PlaySfx("select");
        ShowStatus($"Focused hero: {unit.DisplayName ?? unit.Definition.Name}.", 1.5);
        BuildHudButtons();
        UpdateBattleHudView();
    }

    private void OnStoryLogFilterRequested(string filter)
    {
        _storyLogFilter = NormalizeStoryLogFilter(filter);
        RefreshStoryPresentationImmediate();
    }

    private void OnStoryLogCloseRequested()
    {
        _showStoryLog = false;
        RefreshStoryPresentationImmediate();
    }

    private static string NormalizeStoryLogFilter(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return "All";
        }

        return filter.Trim().ToLowerInvariant() switch
        {
            "dialogue" => "Dialogue",
            "bark" => "Bark",
            "choice" => "Choice",
            "objective" => "Objective",
            _ => "All"
        };
    }

    private void RefreshStoryPresentationImmediate()
    {
        if (_pendingImmediateStoryCommand)
        {
            _pendingImmediateStoryCommand = false;
            if (_match is not null && !IsOnlineMatch && _screen == ScreenMode.Battle)
            {
                // Apply the queued deterministic story command now so the UI reacts
                // on the same frame instead of waiting for the next simulation tick.
                AdvanceOneTick();
            }
        }

        if (_match is not null)
        {
            _lastObservation = _replayPlayer is not null
                ? _match.ObserveSpectator()
                : _match.Observe(_localPlayerId);
        }

        UpdateStoryPresentation(0.016, force: true);
        RequestRedraw();
    }

    private void ResetCinematicForMatch(string title, string subtitle)
    {
        _cinematicInputLocked = false;
        _storyHudSuppressed = false;
        _letterboxAmount = 0f;
        _storyFadeAlpha = 0f;
        _storyFadeTarget = 0f;
        _storyFadeColor = Colors.Black;
        _storyFadeRate = 2f;
        _storyToasts.Clear();
        _storyLogEntries.Clear();
        _storyLogBarkIds.Clear();
        _storyLogDialogueIndex = 0;
        _storyLogFilter = "All";
        _lastStoryEventSignature = string.Empty;
        _lastStoryObservation = null;
        _storyLetterboxOverride = false;
        _titleCardText = title;
        _titleCardSubtitle = subtitle;
        _titleCardRemaining = string.IsNullOrWhiteSpace(title) ? 0f : 4.2f;
        _unlockBannerRemaining = 0f;
        _unlockBannerTitle = string.Empty;
        _unlockBannerSubtitle = string.Empty;
        _unlockBannerIcon = null;
        _showStoryLog = false;
        _pendingImmediateStoryCommand = false;
        _world?.CameraDirector.Reset(_world);
        _world?.SetPovExcludedUnit(null);
        _world?.SetFogOverride(false);
        _world?.SetAccessibilitySettings(_accessibilitySettings);
    }

    private void OnMatchStartedCinematic()
    {
        if (_match is null)
        {
            return;
        }

        var title = _activeCampaignMission?.Name;
        var subtitle = _activeCampaignMission is not null
            ? $"Campaign · {_match.Catalog.GetRace(_humanRaceId).Name}"
            : _match.Scenario.Name;
        if (string.IsNullOrWhiteSpace(title))
        {
            title = _match.Scenario.Name;
        }

        ResetCinematicForMatch(title, subtitle);
        UpdateStoryPresentation(0.016, force: true);
        UpdateScreenViews();
    }

    private void UpdateCinematicState(double delta)
    {
        if (_storyOverlayView is null)
        {
            return;
        }

        if (_match is null || _screen is not (ScreenMode.Battle or ScreenMode.Replays))
        {
            if (_world is not null &&
                (_world.IsWitnessModeActive || _world.IsCinematicShotActive || _world.HasCapturedPlayerState))
            {
                _world.CameraDirector.Reset(_world);
            }

            _cinematicInputLocked = false;
            _storyHudSuppressed = false;
            _storyOverlayView.Visible = false;
            return;
        }

        UpdateStoryPresentation(delta, force: false);
    }

    private void UpdateStoryPresentation(double delta, bool force)
    {
        if (_storyOverlayView is null)
        {
            return;
        }

        if (_match is null)
        {
            _cinematicInputLocked = false;
            _storyHudSuppressed = false;
            _storyOverlayView.Visible = false;
            return;
        }

        var story = _lastObservation?.StoryObservation;
        if (story is null && IsOnlineMatch)
        {
            story = _match.StoryDirector.BuildObservation(
                _match.ObjectiveTracker?.Objectives,
                _match.DynamicWorld.QuietZones);
        }
        else if (story is null && (_match.StoryDirector.HasStoryFeatures || _match.Scenario.Story is not null))
        {
            story = _match.StoryDirector.BuildObservation(
                _match.ObjectiveTracker?.Objectives,
                _match.DynamicWorld.QuietZones);
        }

        _lastStoryObservation = story;
        _cinematicInputLocked = story?.InputLocked == true || _match.StoryDirector.IsInputLocked;
        if (_world is not null)
        {
            _world.IsCinematicLocked = _cinematicInputLocked;
        }

        var events = story?.EventsSinceLastTick ?? Array.Empty<StoryEvent>();
        var signature = story is null
            ? string.Empty
            : $"{story.StoryTick}:{string.Join("|", events.Select(entry => $"{entry.Kind}:{entry.Detail}"))}";
        if (force || !string.Equals(signature, _lastStoryEventSignature, StringComparison.Ordinal))
        {
            _lastStoryEventSignature = signature;
            ProcessStoryEvents(events, story);
        }

        SyncStoryLog(story);

        _storyToastClock += (float)delta;
        for (var i = _storyToasts.Count - 1; i >= 0; i--)
        {
            var toast = _storyToasts[i] with { Remaining = _storyToasts[i].Remaining - (float)delta };
            if (toast.Remaining <= 0f)
            {
                _storyToasts.RemoveAt(i);
            }
            else
            {
                _storyToasts[i] = toast;
            }
        }

        _titleCardRemaining = MathF.Max(0f, _titleCardRemaining - (float)delta);
        _unlockBannerRemaining = MathF.Max(0f, _unlockBannerRemaining - (float)delta);

        var letterboxTarget = _accessibilitySettings.LetterboxEnabled &&
                              (_storyLetterboxOverride ||
                               story?.Letterbox == true ||
                               _match.StoryDirector.LetterboxEnabled ||
                               _world?.CameraDirector.LetterboxRequested == true);
        if (delta <= 0.0 || force)
        {
            _letterboxAmount = letterboxTarget ? 1f : 0f;
            _storyFadeAlpha = _storyFadeTarget;
        }
        else
        {
            _letterboxAmount = MoveToward(_letterboxAmount, letterboxTarget ? 1f : 0f, (float)delta * 3.6f);
            _storyFadeAlpha = MoveToward(_storyFadeAlpha, _storyFadeTarget, (float)delta * MathF.Max(0.25f, _storyFadeRate));
        }

        var activeShot = _world?.CameraDirector.ActiveShot;
        _storyHudSuppressed =
            activeShot?.SuppressHud == true ||
            story?.HudVisible == false ||
            _world?.ShouldSuppressStoryHud == true ||
            (_cinematicInputLocked && _world?.IsPerspectiveCameraActive == true) ||
            (_storyFadeAlpha > 0.98f);

        var snapshot = BuildStoryOverlaySnapshot(story, activeShot);
        _storyOverlayView.UpdateSnapshot(snapshot);
        _storyOverlayView.Visible =
            (_screen is ScreenMode.Battle or ScreenMode.Replays) &&
            _storyOverlayView.HasVisibleContent;

        // Dynamic Soundscape Director integration.
        if (_audio is not null)
        {
            var focus = _world?.CameraFocusPoint2D ?? _cameraCenter;
            var inQuiet = story?.QuietZones.Any(zone => zone.Enabled && zone.Contains(focus)) == true;
            _audio.ApplyStorySoundscape(
                story,
                inQuiet,
                battleActive: _match.Outcome == MatchOutcome.Ongoing,
                victory: _match.Outcome == MatchOutcome.Winner);
        }
    }

    private StoryOverlaySnapshot BuildStoryOverlaySnapshot(
        StoryObservation? story,
        CameraShotDefinition? activeShot)
    {
        var tickRate = Math.Max(1, _match?.Catalog.TickRate ?? 20);
        var dialogue = story?.CurrentDialogue;
        var dialogueVisual = dialogue is null ? null : ResolveStoryVisual(dialogue.Speaker, dialogue.PortraitOrFlipbookId);
        var choice = story?.ActiveChoice;
        var choices = choice?.Options
            .Select(option => new StoryChoiceItem(option.Id, option.Label, option.Description))
            .ToArray() ?? Array.Empty<StoryChoiceItem>();
        var queueCount = Math.Max(1, (story?.DialogueQueueCount ?? 0) + 1);
        var showSkip = story?.ActiveSequenceIds.Count > 0 || _cinematicInputLocked;

        var bark = story?.ActiveBarks.FirstOrDefault();
        var barkVisual = bark is null ? null : ResolveStoryVisual(bark.Speaker, bark.PortraitOrFlipbookId);

        var bossStates = story?.BossStates ?? _match?.StoryDirector.BossStates ?? Array.Empty<BossPhaseState>();
        var boss = bossStates.FirstOrDefault(candidate => !candidate.IsDefeated);
        var heroStates = story?.HeroStates ?? _match?.StoryDirector.HeroStates ?? Array.Empty<StoryHeroState>();
        var heroes = new List<StoryHeroItem>();
        foreach (var hero in heroStates)
        {
            var unit = _match?.Units.FirstOrDefault(candidate => candidate.Id == hero.UnitId);
            var displayName = hero.DisplayName ??
                              unit?.DisplayName ??
                              unit?.Definition.Name ??
                              $"Hero {hero.UnitId}";
            var portrait = unit is not null
                ? GetEntityPortraitTexture(unit.TypeId, unit.Definition.RaceId)
                : null;
            var flipbook = unit is not null
                ? GetEntityPortraitVideo(unit.TypeId, unit.Definition.RaceId)
                : null;
            var hpRatio = unit is not null && unit.MaxHp > 0 && !hero.HasFallen
                ? Math.Clamp(unit.Hp / (float)unit.MaxHp, 0f, 1f)
                : 0f;
            var status = hero.HasFallen
                ? (hero.IsAwaitingRevive
                    ? $"Revive {Math.Max(0, (hero.PendingReviveStoryTick - (story?.StoryTick ?? 0)) / tickRate)}s"
                    : hero.Policy == StoryRevivePolicy.BleedoutRescue ? "Bleedout" : "Fallen")
                : $"{hpRatio * 100f:0}%";
            heroes.Add(new StoryHeroItem(
                hero.UnitId,
                displayName,
                portrait,
                flipbook,
                hpRatio,
                status,
                hero.HasFallen));
        }

        var filteredLog = _storyLogEntries
            .Where(entry => _storyLogFilter.Equals("All", StringComparison.OrdinalIgnoreCase) ||
                            _storyLogFilter.Equals("Dialogue", StringComparison.OrdinalIgnoreCase) && entry.Kind == "Dialogue" ||
                            _storyLogFilter.Equals("Bark", StringComparison.OrdinalIgnoreCase) && entry.Kind == "Bark" ||
                            _storyLogFilter.Equals("Choice", StringComparison.OrdinalIgnoreCase) && entry.Kind == "Choice" ||
                            _storyLogFilter.Equals("Objective", StringComparison.OrdinalIgnoreCase) && entry.Kind == "Objective")
            .ToArray();

        var toasts = _storyToasts
            .Select(toast => new StoryToastItem(
                toast.Text,
                toast.Color,
                Math.Clamp(toast.Remaining / MathF.Max(0.1f, toast.Duration), 0f, 1f)))
            .ToArray();

        return new StoryOverlaySnapshot(
            LetterboxAmount: _letterboxAmount,
            FadeColor: _storyFadeColor,
            FadeAlpha: _storyFadeAlpha,
            Vignette: _world?.IsPerspectiveCameraActive == true,
            DialogueVisible: dialogue is not null,
            Speaker: dialogue?.Speaker ?? string.Empty,
            Role: dialogueVisual?.Role ?? string.Empty,
            Text: dialogue?.Text ?? string.Empty,
            DialogueVisual: dialogueVisual,
            QueueIndex: 1,
            QueueCount: queueCount,
            SubtitleScale: _accessibilitySettings.SubtitleScale,
            HighContrast: _highContrast,
            ChoiceVisible: choice is not null,
            ChoicePrompt: choice?.Prompt ?? string.Empty,
            Choices: choices,
            ChoiceSelectedIndex: -1,
            ShowSkip: showSkip,
            SkipHint: "ESC · SKIP",
            BarkVisible: bark is not null,
            BarkSpeaker: bark?.Speaker ?? string.Empty,
            BarkText: bark?.Text ?? string.Empty,
            BarkVisual: barkVisual,
            BossVisible: boss is not null,
            BossName: boss?.DisplayName ?? string.Empty,
            BossPhase: boss?.PhaseName ?? string.Empty,
            BossHealthPercent: boss?.HealthPercent ?? 0f,
            BossPhaseNames: boss?.PhaseNames ?? Array.Empty<string>(),
            Heroes: heroes,
            Toasts: toasts,
            TitleVisible: _titleCardRemaining > 0f,
            TitleText: _titleCardText,
            TitleSubtitle: _titleCardSubtitle,
            TitleAlpha: Math.Clamp(_titleCardRemaining / 0.8f, 0f, 1f),
            UnlockVisible: _unlockBannerRemaining > 0f,
            UnlockTitle: _unlockBannerTitle,
            UnlockSubtitle: _unlockBannerSubtitle,
            UnlockIcon: _unlockBannerIcon,
            LogVisible: _showStoryLog,
            LogEntries: filteredLog,
            LogFilter: _storyLogFilter);
    }

    private StoryPortraitVisual? ResolveStoryVisual(string? speaker, string? portraitOrFlipbookId)
    {
        var rawId = (portraitOrFlipbookId ?? string.Empty).Trim();
        if (rawId.StartsWith("unit:", StringComparison.OrdinalIgnoreCase) ||
            rawId.StartsWith("building:", StringComparison.OrdinalIgnoreCase) ||
            rawId.StartsWith("char:", StringComparison.OrdinalIgnoreCase))
        {
            var split = rawId.IndexOf(':');
            rawId = split >= 0 ? rawId[(split + 1)..] : rawId;
        }

        string? gameId = null;
        if (_content is not null && !string.IsNullOrWhiteSpace(rawId) &&
            (_content.Catalog.Units.ContainsKey(rawId) || _content.Catalog.Buildings.ContainsKey(rawId)))
        {
            gameId = rawId;
        }

        if (gameId is null && _content is not null && !string.IsNullOrWhiteSpace(speaker))
        {
            var unit = _content.Catalog.Units.Values.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, speaker, StringComparison.OrdinalIgnoreCase));
            if (unit is not null)
            {
                gameId = unit.Id;
            }
            else
            {
                var building = _content.Catalog.Buildings.Values.FirstOrDefault(candidate =>
                    string.Equals(candidate.Name, speaker, StringComparison.OrdinalIgnoreCase));
                gameId = building?.Id;
            }
        }

        if (gameId is null && !string.IsNullOrWhiteSpace(rawId) &&
            (_portraitByGameId.ContainsKey(rawId) || _portraitVideoById.ContainsKey(rawId)))
        {
            gameId = rawId;
        }

        string? portraitId = null;
        Texture2D? staticPortrait = null;
        PortraitAnimation? flipbook = null;
        if (!string.IsNullOrWhiteSpace(gameId))
        {
            if (TryResolvePortraitIdForGameId(gameId!, out var resolvedId))
            {
                portraitId = resolvedId;
            }

            staticPortrait = GetEntityPortraitTexture(gameId!, null);
            flipbook = GetEntityPortraitVideo(gameId!);
        }

        if (staticPortrait is null && flipbook is null && !string.IsNullOrWhiteSpace(rawId))
        {
            if (_portraitFileById.ContainsKey(rawId) || _portraitVideoById.ContainsKey(rawId))
            {
                portraitId = rawId;
                staticPortrait = GetPortraitTexture(rawId);
                flipbook = GetFlipbookForPortraitId(rawId);
            }
            else if (TryResolvePortraitIdForGameId(rawId, out var byGameId))
            {
                portraitId = byGameId;
                staticPortrait = GetPortraitTexture(byGameId);
                flipbook = GetFlipbookForPortraitId(byGameId);
            }
        }

        if (staticPortrait is null && flipbook is null && !string.IsNullOrWhiteSpace(speaker))
        {
            var speakerPortrait = PortraitIdForSpeaker(speaker);
            if (!string.IsNullOrWhiteSpace(speakerPortrait))
            {
                portraitId = speakerPortrait;
                staticPortrait = GetPortraitTexture(speakerPortrait);
                flipbook = GetFlipbookForPortraitId(speakerPortrait);
            }
        }

        if (staticPortrait is null && flipbook is null)
        {
            var factionFallback = FactionForSpeaker(speaker);
            if (!string.IsNullOrWhiteSpace(factionFallback))
            {
                portraitId = factionFallback;
                staticPortrait = GetPortraitTexture(factionFallback);
            }
        }

        if (staticPortrait is null && flipbook is null)
        {
            return null;
        }

        var faction = FactionForPortraitOrSpeaker(portraitId, speaker);
        var role = ResolveSpeakerRole(speaker, gameId);
        return new StoryPortraitVisual(staticPortrait, flipbook, faction, role);
    }

    private PortraitAnimation? GetFlipbookForPortraitId(string portraitId)
    {
        if (string.IsNullOrWhiteSpace(portraitId) || !_portraitVideoById.TryGetValue(portraitId, out var metadata))
        {
            return null;
        }

        if (!_portraitVideoTextures.TryGetValue(portraitId, out var atlas))
        {
            atlas = LoadTextureFile(metadata.File);
            _portraitVideoTextures[portraitId] = atlas;
        }

        return atlas is null
            ? null
            : new PortraitAnimation(atlas, metadata.Columns, metadata.Rows, metadata.Frames, metadata.Fps);
    }

    private string ResolveSpeakerRole(string? speaker, string? gameId)
    {
        if (_content is not null && !string.IsNullOrWhiteSpace(gameId))
        {
            if (_content.Catalog.Units.TryGetValue(gameId, out var unit))
            {
                return $"{_content.Catalog.GetRace(unit.RaceId).Name} Unit · {unit.Role}";
            }

            if (_content.Catalog.Buildings.TryGetValue(gameId, out var building))
            {
                return $"{_content.Catalog.GetRace(building.RaceId).Name} Structure · {building.Role}";
            }
        }

        return string.IsNullOrWhiteSpace(speaker) ? "Hearthline Transmission" : "Command Channel";
    }

    private static string FactionForPortraitOrSpeaker(string? portraitId, string? speaker)
    {
        var combined = $"{portraitId} {speaker}".ToLowerInvariant();
        if (combined.Contains("curator", StringComparison.Ordinal))
        {
            return "curator";
        }

        if (combined.Contains("quiet", StringComparison.Ordinal))
        {
            return "quiet";
        }

        if (combined.Contains("earthans", StringComparison.Ordinal) ||
            combined.Contains("wen sora", StringComparison.Ordinal) ||
            combined.Contains("han rui", StringComparison.Ordinal) ||
            combined.Contains("ye", StringComparison.Ordinal) ||
            combined.Contains("artisan", StringComparison.Ordinal) ||
            combined.Contains("banner", StringComparison.Ordinal))
        {
            return "earthans";
        }

        if (combined.Contains("choir", StringComparison.Ordinal) ||
            combined.Contains("sable", StringComparison.Ordinal) ||
            combined.Contains("thistle", StringComparison.Ordinal) ||
            combined.Contains("understory", StringComparison.Ordinal) ||
            combined.Contains("forager", StringComparison.Ordinal) ||
            combined.Contains("wolfpack", StringComparison.Ordinal))
        {
            return "choir";
        }

        if (combined.Contains("rorgh", StringComparison.Ordinal) ||
            combined.Contains("first voice", StringComparison.Ordinal) ||
            combined.Contains("cantor", StringComparison.Ordinal) ||
            combined.Contains("ilun", StringComparison.Ordinal) ||
            combined.Contains("overchorus", StringComparison.Ordinal) ||
            combined.Contains("pilgrim", StringComparison.Ordinal))
        {
            return "rorgh";
        }

        if (combined.Contains("unwritten", StringComparison.Ordinal) ||
            combined.Contains("quill", StringComparison.Ordinal) ||
            combined.Contains("redactor", StringComparison.Ordinal) ||
            combined.Contains("draughtsman", StringComparison.Ordinal) ||
            combined.Contains("skirmisher", StringComparison.Ordinal))
        {
            return "unwritten";
        }

        return "earthans";
    }

    private static string FactionForSpeaker(string? speaker)
    {
        var text = (speaker ?? string.Empty).ToLowerInvariant();
        if (text.Contains("curator", StringComparison.Ordinal))
        {
            return "curator";
        }

        if (text.Contains("sable", StringComparison.Ordinal) ||
            text.Contains("thistle", StringComparison.Ordinal) ||
            text.Contains("understory", StringComparison.Ordinal))
        {
            return "choir";
        }

        if (text.Contains("first voice", StringComparison.Ordinal) ||
            text.Contains("cantor", StringComparison.Ordinal) ||
            text.Contains("overchorus", StringComparison.Ordinal))
        {
            return "rorgh";
        }

        if (text.Contains("quill", StringComparison.Ordinal) ||
            text.Contains("redactor", StringComparison.Ordinal) ||
            text.Contains("draughtsman", StringComparison.Ordinal))
        {
            return "unwritten";
        }

        return text.Length > 0 ? "earthans" : "curator";
    }

    private void ProcessStoryEvents(IReadOnlyList<StoryEvent> events, StoryObservation? story)
    {
        foreach (var storyEvent in events)
        {
            switch (storyEvent.Kind)
            {
                case "Fade":
                    ApplyFadeEvent(storyEvent.Detail);
                    break;
                case "Sfx":
                    if (!string.IsNullOrWhiteSpace(storyEvent.Detail))
                    {
                        _audio?.PlaySfx(storyEvent.Detail!);
                    }

                    break;
                case "Audio":
                    ApplyAudioEvent(storyEvent.Detail);
                    break;
                case "MusicMoodChanged":
                    if (TryParseStoryMood(storyEvent.Detail, out var mood))
                    {
                        _audio?.SetSoundscapeMood(mood);
                    }

                    break;
                case "VfxCue":
                    ApplyVfxCue(storyEvent.Detail);
                    break;
                case "RosterUnlocked":
                    ApplyRosterUnlockedEvent(storyEvent.Detail);
                    break;
                case "ObjectiveAdded":
                {
                    var description = ObjectiveDescription(story, storyEvent.Detail);
                    PushStoryToast($"New Objective: {description}", new Color("ffd166"));
                    AddStoryLogEntry("Objective", "Objective", description, null, _cameraCenter);
                    break;
                }
                case "ObjectiveCompleted":
                {
                    var objective = story?.Objectives.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, storyEvent.Detail, StringComparison.Ordinal));
                    var label = objective?.Definition.Primary == false
                        ? "Bonus Objective Complete"
                        : "Objective Complete";
                    PushStoryToast($"{label}: {ObjectiveDescription(story, storyEvent.Detail)}", new Color("9ee493"));
                    break;
                }
                case "ObjectiveFailed":
                    PushStoryToast($"Objective Failed: {ObjectiveDescription(story, storyEvent.Detail)}", new Color("ff8d7e"));
                    break;
                case "ChoiceSelected":
                    PushStoryToast("Ledger Choice Recorded", new Color("b89cff"));
                    AddStoryLogEntry("Choice", "Story Choice", $"Selected {storyEvent.Detail}", null, _cameraCenter);
                    break;
                case "BossSpotted":
                case "BossPhaseChanged":
                    PushStoryToast(storyEvent.Kind == "BossSpotted" ? "Boss Spotted" : "Boss Phase Changed", new Color("ff9d7e"));
                    break;
                case "HeroDown":
                    PushStoryToast("Hero Down", new Color("ff8d7e"));
                    break;
                case "HeroRevived":
                    PushStoryToast("Hero Revived", new Color("9ee493"));
                    break;
                case "CampaignFlagSet":
                    PushStoryToast("Hearthline Ledger Updated", new Color("b89cff"));
                    break;
                case "SequenceSkipped":
                    PushStoryToast("Sequence Skipped", new Color("93a4b8"), 1.8f);
                    break;
            }
        }
    }

    private void ApplyFadeEvent(string? detail)
    {
        var parts = (detail ?? string.Empty).Split('|');
        var enabled = parts.Length > 0 && string.Equals(parts[0], "true", StringComparison.OrdinalIgnoreCase);
        var colorText = parts.Length > 1 ? parts[1].Trim() : "#000000";
        _storyFadeColor = ParseStoryColor(colorText);
        _storyFadeTarget = enabled ? 1f : 0f;
        var durationTicks = parts.Length > 2 && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;
        var tickRate = Math.Max(1, _match?.Catalog.TickRate ?? 20);
        _storyFadeRate = durationTicks > 0
            ? tickRate / (float)Math.Max(1, durationTicks)
            : 4f;
    }

    private static Color ParseStoryColor(string value)
    {
        var text = value.Trim().ToLowerInvariant();
        if (text is "white")
        {
            return new Color(0.95f, 0.96f, 0.98f);
        }

        if (text is "quiet" or "indigo" or "quiet_indigo")
        {
            return new Color(0.16f, 0.14f, 0.38f);
        }

        if (text is "black" or "")
        {
            return Colors.Black;
        }

        if (!text.StartsWith('#'))
        {
            text = "#" + text;
        }

        try
        {
            return Color.FromHtml(text);
        }
        catch
        {
            return Colors.Black;
        }
    }

    private void ApplyAudioEvent(string? detail)
    {
        var parts = (detail ?? string.Empty).Split('|');
        var kind = parts.Length > 0 ? parts[0] : "sfx";
        var asset = parts.Length > 1 ? parts[1] : string.Empty;
        if (kind.Equals("sfx", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(asset))
        {
            _audio?.PlaySfx(asset);
        }
        else if (kind.Equals("music", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(asset))
        {
            _audio?.PlayMusic(asset);
        }
    }

    private void ApplyVfxCue(string? detail)
    {
        if (_world is null || _match is null)
        {
            return;
        }

        var parts = (detail ?? string.Empty).Split('|');
        var kind = parts.Length > 0 ? parts[0] : "burst";
        var target = parts.Length > 1 ? parts[1] : string.Empty;
        Vec2? position = null;
        if (!string.IsNullOrWhiteSpace(target))
        {
            if (int.TryParse(target, out var unitId))
            {
                var unit = _match.Units.FirstOrDefault(candidate => candidate.Id == unitId && candidate.IsAlive);
                position = unit?.Body.Position;
            }
            else
            {
                var area = _match.Scenario.Areas.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, target, StringComparison.Ordinal));
                if (area is not null)
                {
                    position = area.TargetPoint;
                }
                else
                {
                    var prop = _match.Scenario.Props.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, target, StringComparison.Ordinal));
                    if (prop is not null)
                    {
                        position = prop.Position;
                    }
                }
            }
        }

        position ??= _cameraCenter;
        if (kind is "warp" or "rift" or "rift_pulse" or "riftpulse")
        {
            _world.SpawnPortal(position.Value, new Color("b89cff"), kind == "warp" ? 2.2f : 3.0f, 0.8f);
        }
        else
        {
            _world.SpawnPulse(position.Value, new Color("8fe6ff"), kind == "beam" ? 2.8f : 2.0f, 0.6f);
        }
    }

    private void ApplyRosterUnlockedEvent(string? detail)
    {
        var parts = (detail ?? string.Empty).Split('|');
        var kind = parts.Length > 0 ? parts[0] : "units";
        var id = parts.Length > 1 ? parts[1] : string.Empty;
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        var display = id;
        var subtitle = "New roster option available";
        Texture2D? icon = null;
        if (_content is not null)
        {
            if (_content.Catalog.Units.TryGetValue(id, out var unit))
            {
                display = unit.Name;
                subtitle = $"{_content.Catalog.GetRace(unit.RaceId).Name} Unit · {unit.Role}";
                icon = GetEntityIconTexture(id) ?? GetEntityPortraitTexture(id, unit.RaceId);
            }
            else if (_content.Catalog.Buildings.TryGetValue(id, out var building))
            {
                display = building.Name;
                subtitle = $"{_content.Catalog.GetRace(building.RaceId).Name} Structure · {building.Role}";
                icon = GetEntityIconTexture(id) ?? GetEntityPortraitTexture(id, building.RaceId);
            }
            else if (_content.Catalog.Upgrades.TryGetValue(id, out var upgrade))
            {
                display = upgrade.Name;
                subtitle = "Tech upgrade unlocked";
            }
            else if (kind.Equals("addons", StringComparison.OrdinalIgnoreCase) &&
                     _content.Catalog.Addons.TryGetValue(id, out var addon))
            {
                display = addon.Name;
                subtitle = "Building add-on unlocked";
            }
        }

        _unlockBannerRemaining = 4.5f;
        _unlockBannerTitle = display;
        _unlockBannerSubtitle = subtitle;
        _unlockBannerIcon = icon;
        PushStoryToast($"New Unlock: {display}", new Color("ffd166"));
    }

    private string ObjectiveDescription(StoryObservation? story, string? objectiveId)
    {
        if (string.IsNullOrWhiteSpace(objectiveId))
        {
            return "Objective";
        }

        var objective = story?.Objectives.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, objectiveId, StringComparison.Ordinal));
        if (objective is not null && !string.IsNullOrWhiteSpace(objective.Definition.Description))
        {
            return objective.Definition.Description;
        }

        var scenarioObjective = _match?.Scenario.Objectives.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, objectiveId, StringComparison.Ordinal));
        return string.IsNullOrWhiteSpace(scenarioObjective?.Description)
            ? objectiveId!
            : scenarioObjective!.Description;
    }

    private static bool TryParseStoryMood(string? text, out StoryMusicMood mood)
    {
        mood = StoryMusicMood.Calm;
        var normalized = (text ?? string.Empty).Trim().ToLowerInvariant();
        return normalized switch
        {
            "calm" => SetMood(StoryMusicMood.Calm, out mood),
            "tension" => SetMood(StoryMusicMood.Tension, out mood),
            "battle" => SetMood(StoryMusicMood.Battle, out mood),
            "cinematic" => SetMood(StoryMusicMood.Cinematic, out mood),
            "quiet" => SetMood(StoryMusicMood.Quiet, out mood),
            "victory" => SetMood(StoryMusicMood.Victory, out mood),
            _ => false
        };

        static bool SetMood(StoryMusicMood value, out StoryMusicMood result)
        {
            result = value;
            return true;
        }
    }

    private void PushStoryToast(string text, Color color, float duration = 3.6f)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _storyToasts.Add(new StoryToastState(text, color, duration, duration));
        if (_storyToasts.Count > 4)
        {
            _storyToasts.RemoveAt(0);
        }
    }

    private void SyncStoryLog(StoryObservation? story)
    {
        if (_match is not null)
        {
            var history = _match.StoryDirector.DialogueHistory;
            while (_storyLogDialogueIndex < history.Count)
            {
                var line = history[_storyLogDialogueIndex++];
                AddStoryLogEntry("Dialogue", line.Speaker, line.Text, line.PortraitOrFlipbookId, _cameraCenter);
            }

            foreach (var bark in _match.StoryDirector.ActiveBarks)
            {
                if (_storyLogBarkIds.Add(bark.BarkId))
                {
                    AddStoryLogEntry("Bark", bark.Speaker, bark.Text, bark.PortraitOrFlipbookId, _cameraCenter);
                }
            }
        }

        if (_campaignState is not null)
        {
            foreach (var line in _campaignState.DialogueHistory)
            {
                var key = $"legacy|{line.Speaker}|{line.Text}";
                if (_storyLogBarkIds.Add(key))
                {
                    AddStoryLogEntry("Dialogue", line.Speaker, line.Text, null, _cameraCenter);
                }
            }
        }
    }

    private void AddStoryLogEntry(string kind, string speaker, string text, string? portraitOrFlipbookId, Vec2? location)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var visual = ResolveStoryVisual(speaker, portraitOrFlipbookId);
        var storyTick = _lastObservation?.StoryObservation?.StoryTick ?? _match?.StoryTick ?? 0;
        var tickRate = Math.Max(1, _match?.Catalog.TickRate ?? 20);
        var time = TimeSpan.FromSeconds(storyTick / (float)tickRate);
        _storyLogEntries.Add(new StoryLogItem(
            storyTick,
            kind,
            string.IsNullOrWhiteSpace(speaker) ? "Narrator" : speaker,
            text,
            visual?.Portrait,
            visual?.Flipbook,
            location ?? _cameraCenter,
            $"{time:mm\\:ss}"));
        if (_storyLogEntries.Count > 120)
        {
            _storyLogEntries.RemoveAt(0);
        }
    }

    private static float MoveToward(float current, float target, float maxDelta)
    {
        if (MathF.Abs(target - current) <= maxDelta)
        {
            return target;
        }

        return current + MathF.Sign(target - current) * maxDelta;
    }

    // ------------------------------------------------------------------
    // Input lock, story commands, story log & Witness Mode
    // ------------------------------------------------------------------

    private bool HasActiveStoryInteraction =>
        _match is not null &&
        (_match.StoryDirector.CurrentDialogue is not null ||
         _match.StoryDirector.ActiveChoice is not null ||
         _cinematicInputLocked ||
         _showStoryLog);

    private static bool IsCinematicAllowedSystemKey(Key keycode) =>
        keycode is Key.M or Key.F5 or Key.F7 or Key.F8 or Key.F9 or Key.F10 or Key.P;

    private bool HandleCinematicKey(Key keycode)
    {
        if (_match is null)
        {
            return false;
        }

        if (keycode == Key.F7)
        {
            ToggleStoryLog();
            return true;
        }

        if (keycode == Key.Escape && _showStoryLog)
        {
            _showStoryLog = false;
            RefreshStoryPresentationImmediate();
            return true;
        }

        if (keycode == Key.Escape && _world?.IsWitnessModeActive == true)
        {
            ExitWitnessMode();
            return true;
        }

        switch (keycode)
        {
            case Key.Space:
            case Key.Enter:
            case Key.KpEnter:
                if (_match.StoryDirector.CurrentDialogue is not null)
                {
                    SubmitLocalCommand(new AdvanceStoryCommand(_localPlayerId));
                    _audio?.PlaySfx("click");
                    RefreshStoryPresentationImmediate();
                    return true;
                }

                if (_match.StoryDirector.ActiveChoice is { Options.Count: > 0 } choice)
                {
                    SubmitLocalCommand(new ChooseStoryOptionCommand(_localPlayerId, choice.Options[0].Id));
                    _audio?.PlaySfx("confirm");
                    RefreshStoryPresentationImmediate();
                    return true;
                }

                return false;
            case Key.Escape:
                if (_match.StoryDirector.ActiveChoice is not null)
                {
                    OnStorySkipRequested();
                    return true;
                }

                if (_match.StoryDirector.ActiveSequenceIds.Count > 0)
                {
                    OnStorySkipRequested();
                    return true;
                }

                return false;
            case Key.Key1:
            case Key.Key2:
            case Key.Key3:
            case Key.Key4:
                if (_match.StoryDirector.ActiveChoice is { } activeChoice)
                {
                    var index = (int)(keycode - Key.Key1);
                    if (index >= 0 && index < activeChoice.Options.Count)
                    {
                        SubmitLocalCommand(new ChooseStoryOptionCommand(_localPlayerId, activeChoice.Options[index].Id));
                        _audio?.PlaySfx("confirm");
                        RefreshStoryPresentationImmediate();
                        return true;
                    }
                }

                return false;
            case Key.F5:
                QuickSave();
                return true;
            case Key.F9:
                QuickLoad();
                return true;
            case Key.P:
                _paused = !_paused;
                ShowStatus(_paused ? "Paused." : "Resumed.", 1.5);
                return true;
        }

        return false;
    }

    private bool TryHandleStoryKey(InputEventKey key)
    {
        if (_match is null || _replayPlayer is not null)
        {
            return false;
        }

        if (key.Keycode == Key.V && key.CtrlPressed)
        {
            CycleWitnessMode();
            return true;
        }

        if (_cinematicInputLocked || HasActiveStoryInteraction)
        {
            if (HandleCinematicKey(key.Keycode))
            {
                return true;
            }
        }

        return false;
    }

    private void ToggleStoryLog()
    {
        _showStoryLog = !_showStoryLog;
        _audio?.PlaySfx("ui_open");
        ShowStatus(_showStoryLog ? "Story log opened (F7)." : "Story log closed.", 1.5);
        RefreshStoryPresentationImmediate();
    }

    private bool CanUseWitnessMode() =>
        _replayPlayer is not null || (_screen == ScreenMode.Battle && _match is not null);

    private bool TryResolveWitnessUnit(out int unitId)
    {
        unitId = -1;
        if (_match is null)
        {
            return false;
        }

        var selected = SelectedUnitsAlive().FirstOrDefault(id =>
            _match.Units.Any(unit => unit.Id == id && unit.IsAlive));
        if (selected != 0 || _selectedUnitIds.Any(id => id == 0 && _match.Units.Any(unit => unit.Id == 0 && unit.IsAlive)))
        {
            if (_selectedUnitIds.Count > 0)
            {
                foreach (var id in _selectedUnitIds.OrderBy(id => id))
                {
                    if (_match.Units.Any(unit => unit.Id == id && unit.IsAlive))
                    {
                        unitId = id;
                        return true;
                    }
                }
            }
        }

        if (_selectedEnemyUnitId is int enemyUnitId &&
            _match.Units.Any(unit => unit.Id == enemyUnitId && unit.IsAlive))
        {
            unitId = enemyUnitId;
            return true;
        }

        if (_replayPlayer is not null)
        {
            var viewerId = _replayPerspectivePlayerId ?? _localPlayerId;
            var fallback = _match.Units
                .Where(unit => unit.IsAlive && (viewerId < 0 || unit.OwnerId == viewerId))
                .OrderBy(unit => unit.Id)
                .FirstOrDefault() ??
                _match.Units.Where(unit => unit.IsAlive).OrderBy(unit => unit.Id).FirstOrDefault();
            if (fallback is not null)
            {
                unitId = fallback.Id;
                return true;
            }
        }

        return false;
    }

    private bool CycleWitnessMode()
    {
        if (_match is null || _world is null || !CanUseWitnessMode())
        {
            return false;
        }

        if (!TryResolveWitnessUnit(out var unitId))
        {
            ShowStatus("Select a unit for Witness Mode (Ctrl+V).", 1.8);
            return false;
        }

        var mode = _world.CameraDirector.CycleWitness(unitId, _match, _world);
        _audio?.PlaySfx("camera");
        ShowStatus(
            mode switch
            {
                WitnessCameraMode.OverShoulder => "Witness Mode: Over-Shoulder Follow (Ctrl+V)",
                WitnessCameraMode.UnitPov => "Witness Mode: Unit PoV (Ctrl+V / Esc exits)",
                _ => "Witness Mode off: Tactical Ortho."
            },
            2.0);
        RequestRedraw();
        return true;
    }

    private bool ExitWitnessMode()
    {
        if (_world is null || !_world.IsWitnessModeActive)
        {
            return false;
        }

        var selectedUnitId = _world.CameraDirector.WitnessUnitId;
        _world.CameraDirector.ExitWitness(_world);
        _world.RestorePlayerCameraState();
        _selectedUnitIds.Clear();
        if (selectedUnitId >= 0 &&
            _match is not null &&
            _match.Units.Any(unit => unit.Id == selectedUnitId && unit.IsAlive && unit.OwnerId == _localPlayerId))
        {
            _selectedUnitIds.Add(selectedUnitId);
        }

        _audio?.PlaySfx("ui_close");
        ShowStatus("Witness Mode off - Tactical Ortho restored.", 1.5);
        RequestRedraw();
        return true;
    }

    private void HandleReplayWitnessKey(InputEventKey key)
    {
        if (key.Keycode == Key.V && key.CtrlPressed)
        {
            CycleWitnessMode();
            return;
        }

        if (key.Keycode == Key.Escape && _world?.IsWitnessModeActive == true)
        {
            ExitWitnessMode();
        }
    }

    private bool IsRosterItemAllowed(string kind, string id)
    {
        var allowed = kind switch
        {
            "units" => _lastObservation?.AllowedUnits ??
                       (_match is null ? null : _match.GetAllowedUnits(_localPlayerId)),
            "buildings" => _lastObservation?.AllowedBuildings ??
                           (_match is null ? null : _match.GetAllowedBuildings(_localPlayerId)),
            "upgrades" => _lastObservation?.AllowedUpgrades ??
                          (_match is null ? null : _match.GetAllowedUpgrades(_localPlayerId)),
            "addons" => _lastObservation?.AllowedAddons ??
                        (_match is null ? null : _match.GetAllowedAddons(_localPlayerId)),
            _ => null
        };
        return allowed is null || allowed.Contains(id, StringComparer.Ordinal);
    }

    private bool TryHandleOverlayClick(Vector2 position)
    {
        if (_storyOverlayView is null || !_storyOverlayView.Visible)
        {
            return false;
        }

        return _storyOverlayView.TryHandleClick(position);
    }

    // ------------------------------------------------------------------
    // Phase 2 headless selftests
    // ------------------------------------------------------------------

    private void RunCinematicSelfTest()
    {
        if (_match is null || _world is null)
        {
            GD.Print("Vibecraft cinematic selftest: FAILED (no active match)");
            return;
        }

        var tickRate = Math.Max(1, _match.Catalog.TickRate);
        var dt = 1.0 / tickRate;
        var unit = _match.Units.Where(candidate => candidate.IsAlive && candidate.OwnerId == _localPlayerId)
                       .OrderBy(candidate => candidate.Id).FirstOrDefault() ??
                   _match.Units.Where(candidate => candidate.IsAlive).OrderBy(candidate => candidate.Id).FirstOrDefault();
        if (unit is null)
        {
            GD.Print("Vibecraft cinematic selftest: FAILED (no unit)");
            return;
        }

        var unitId = unit.Id;
        var unitTarget = new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: unitId.ToString(CultureInfo.InvariantCulture));
        var allModesOk = true;
        var povExclusionOk = false;
        var povPoseOk = false;
        bool[] modeResults = new bool[8];
        var modes = Enum.GetValues<CameraShotMode>();
        foreach (var mode in modes)
        {
            var shot = new CameraShotDefinition(
                Id: $"selftest_{mode}",
                Name: $"Selftest {mode}",
                Mode: mode,
                Target: unitTarget,
                Keyframes: mode is CameraShotMode.Spline or CameraShotMode.Dolly
                    ? new[]
                    {
                        new CameraKeyframeDefinition(0f, new Vec3(unit.Body.Position.X - 6f, 5f, unit.Body.Position.Y - 5f), new Vec3(unit.Body.Position.X, 0.8f, unit.Body.Position.Y), 55f, 0f),
                        new CameraKeyframeDefinition(0.5f, new Vec3(unit.Body.Position.X, 6f, unit.Body.Position.Y - 8f), new Vec3(unit.Body.Position.X, 0.8f, unit.Body.Position.Y), 52f, 6f),
                        new CameraKeyframeDefinition(1f, new Vec3(unit.Body.Position.X + 5f, 4f, unit.Body.Position.Y + 4f), new Vec3(unit.Body.Position.X, 0.8f, unit.Body.Position.Y), 48f, 0f)
                    }
                    : null,
                Distance: 8f,
                Fov: 55f,
                DurationTicks: 60,
                BlendTicks: 0,
                Ease: CameraEase.Linear,
                Follow: mode == CameraShotMode.OverShoulder);

            _world.CameraDirector.PlayTestShot(shot, _match, _world);
            for (var i = 0; i < 8; i++)
            {
                _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
            }

            var modeOk = _world.CameraDirector.HasValidPose && _world.CameraDirector.ActiveShotId == shot.Id;
            if (mode == CameraShotMode.TacticalFocus)
            {
                modeOk &= _world.CameraDirector.IsOrthoTacticalFocusActive && !_world.CameraDirector.IsPerspectiveActive;
            }
            else
            {
                modeOk &= _world.CameraDirector.IsPerspectiveActive;
            }

            if (mode == CameraShotMode.UnitPov)
            {
                modeOk &= _world.CameraDirector.PovExcludedUnitId == unitId &&
                          _world.IsUnitPovExcluded(unitId) &&
                          _world.PovExclusionApplied &&
                          _world.IsUnitHiddenForPov(unitId);
                povExclusionOk = modeOk;
                if (_world.TryGetUnitPose(_match, unitId, shot.EyeHeightRatio, shot.EyeHeightOverride, 0f, out var povExpected) &&
                    _world.CameraDirector.HasValidPose)
                {
                    var pose = _world.CameraDirector.CurrentPose;
                    var expectedTop = povExpected.WorldPosition.Y + povExpected.EyeHeight;
                    povPoseOk = MathF.Abs(pose.Position.Y - expectedTop) < 0.35f;
                }
            }

            modeResults[(int)mode] = modeOk;
            allModesOk &= modeOk;
            _world.CameraDirector.EndShot(_world);
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
            if (mode == CameraShotMode.UnitPov)
            {
                povExclusionOk &= !_world.IsPovSelfExclusionActive &&
                                  _world.PovExcludedUnitId == -1 &&
                                  _world.OrthoCameraIsCurrent;
            }
        }

        // Spline Catmull-Rom math: passes through keys and progresses smoothly.
        var keys = new[]
        {
            new CameraKeyframeDefinition(0f, new Vec3(0f, 1f, 0f), new Vec3(0f, 0f, 1f), 55f, 0f),
            new CameraKeyframeDefinition(0.33f, new Vec3(2f, 3f, 1f), new Vec3(1f, 0f, 2f), 52f, 4f),
            new CameraKeyframeDefinition(0.66f, new Vec3(4f, 1f, 2f), new Vec3(2f, 0f, 3f), 50f, -3f),
            new CameraKeyframeDefinition(1f, new Vec3(6f, 2f, 0f), new Vec3(3f, 0f, 4f), 48f, 0f)
        };
        var kStart = CameraDirector.EvaluateKeyframe(keys, 0f, out var sp0, out var sl0, out var sf0, out _);
        var kEnd = CameraDirector.EvaluateKeyframe(keys, 1f, out var sp1, out var sl1, out var sf1, out _);
        var kMid = CameraDirector.EvaluateKeyframe(keys, 0.33f, out var spMid, out _, out _, out _);
        var splineOk = sp0.DistanceTo(new Vector3(0f, 1f, 0f)) < 0.02f &&
                       sp1.DistanceTo(new Vector3(6f, 2f, 0f)) < 0.02f &&
                       spMid.DistanceTo(new Vector3(2f, 3f, 1f)) < 0.08f &&
                       MathF.Abs(sf0 - 55f) < 0.1f && MathF.Abs(sf1 - 48f) < 0.1f &&
                       kStart.Fov == 55f && kEnd.Fov == 48f &&
                       CameraDirector.CatmullRom(
                           new Vector3(0f, 0f, 0f),
                           new Vector3(1f, 0f, 0f),
                           new Vector3(2f, 0f, 0f),
                           new Vector3(3f, 0f, 0f),
                           0.5f).DistanceTo(new Vector3(1.5f, 0f, 0f)) < 0.01f &&
                       MathF.Abs(kMid.T - 0.33f) < 0.05f;

        // Rig-derived PoV anchor ratio + override.
        var modelHeight = _world.ModelHeightOf(unit.TypeId, unit.Definition);
        var scale = _world.UnitVisualScale(unit.Definition);
        var poseOk = _world.TryGetUnitPose(_match, unitId, 0.82f, null, 0.10f, out var unitPose);
        var expectedEye = modelHeight * 0.82f + 0.10f;
        poseOk &= modelHeight > 0.2f && scale > 0.05f &&
                  MathF.Abs(unitPose.EyeHeight - expectedEye) < 0.02f &&
                  MathF.Abs((unitPose.HeadPosition.Y - unitPose.WorldPosition.Y) - unitPose.EyeHeight) < 0.02f;
        var overridePoseOk = _world.TryGetUnitPose(_match, unitId, 0.82f, 1.5f, 0.10f, out var overridePose) &&
                             MathF.Abs(overridePose.EyeHeight - 1.60f) < 0.05f;
        var taggedPoseOk = true;
        if (!string.IsNullOrWhiteSpace(unit.Tag))
        {
            taggedPoseOk = _world.TryGetTaggedUnitPose(_match, unit.Tag!, 0.82f, null, 0f, out var tagged) &&
                           tagged.UnitId == unitId;
        }

        // Terrain / cliff / water height clamp.
        var clampShot = new CameraShotDefinition(
            Id: "selftest_clamp",
            Name: "Selftest Clamp",
            Mode: CameraShotMode.Fixed,
            Target: unitTarget,
            Keyframes: new[]
            {
                new CameraKeyframeDefinition(
                    0f,
                    new Vec3(unit.Body.Position.X, -50f, unit.Body.Position.Y),
                    new Vec3(unit.Body.Position.X, 0.8f, unit.Body.Position.Y),
                    55f,
                    0f)
            },
            Fov: 55f,
            DurationTicks: 40,
            BlendTicks: 0);
        _world.CameraDirector.PlayTestShot(clampShot, _match, _world);
        for (var i = 0; i < 4; i++)
        {
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        }

        var clampMin = _world.CameraMinimumHeightAt(
            _world.CameraDirector.CurrentPose.Position.X,
            _world.CameraDirector.CurrentPose.Position.Z);
        var terrainClampOk = _world.CameraDirector.HasValidPose &&
                             _world.CameraDirector.CurrentPose.Position.Y >= _world.CameraDirector.CurrentPose.Position.Y - 0.001f &&
                             _world.CameraDirector.CurrentPose.Position.Y >= clampMin - 0.02f;
        _world.CameraDirector.EndShot(_world);

        // Missing/dead target hold + authored fallback.
        var fallbackShot = new CameraShotDefinition(
            Id: "selftest_fallback",
            Name: "Selftest Fallback",
            Mode: CameraShotMode.Fixed,
            Target: new StoryCameraTarget(StoryCameraTargetKind.Point, Point: new Vec2(4f, 4f)),
            Yaw: 35f,
            Pitch: -32f,
            Distance: 12f,
            Fov: 55f,
            DurationTicks: 60,
            BlendTicks: 0);
        _match.StoryDirector.AddCameraShot(fallbackShot);
        var missingTargetShot = new CameraShotDefinition(
            Id: "selftest_missing_target",
            Name: "Selftest Missing Target",
            Mode: CameraShotMode.UnitPov,
            Target: new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: "999999"),
            FallbackShotId: "selftest_fallback",
            DurationTicks: 60,
            BlendTicks: 0);
        var exceptions = 0;
        try
        {
            _world.CameraDirector.PlayTestShot(missingTargetShot, _match, _world);
            for (var i = 0; i < 25; i++)
            {
                _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
            }
        }
        catch
        {
            exceptions++;
        }

        var fallbackOk = exceptions == 0 &&
                         _world.CameraDirector.FallbackActivatedCount >= 1 &&
                         _world.CameraDirector.ActiveShotId == "selftest_fallback";
        _world.CameraDirector.EndShot(_world);

        var pullbackShot = new CameraShotDefinition(
            Id: "selftest_missing_no_fallback",
            Name: "Selftest Missing No Fallback",
            Mode: CameraShotMode.UnitPov,
            Target: new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: "999998"),
            DurationTicks: 60,
            BlendTicks: 0);
        try
        {
            _world.CameraDirector.PlayTestShot(pullbackShot, _match, _world);
            for (var i = 0; i < 25; i++)
            {
                _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
            }
        }
        catch
        {
            exceptions++;
        }

        var pullbackOk = exceptions == 0 &&
                         _world.CameraDirector.ActiveShotId == "__fallback_establishing";
        _world.CameraDirector.EndShot(_world);

        // ReduceMotion + shake scale.
        var originalCameraSettings = _accessibilitySettings;
        _accessibilitySettings = _accessibilitySettings with { ReduceMotion = true, CameraShakeScale = 1f };
        _world.SetAccessibilitySettings(_accessibilitySettings);
        var orbitShot = new CameraShotDefinition(
            Id: "selftest_orbit_motion",
            Name: "Orbit Motion",
            Mode: CameraShotMode.Orbit,
            Target: unitTarget,
            Distance: 9f,
            Fov: 55f,
            DurationTicks: 60,
            Shake: true);
        _world.CameraDirector.PlayTestShot(orbitShot, _match, _world);
        _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        var reducedPoseA = _world.CameraDirector.CurrentPose;
        for (var i = 0; i < 10; i++)
        {
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        }

        var reducedPoseB = _world.CameraDirector.CurrentPose;
        var reduceMotionOk = _accessibilitySettings.ReduceMotion &&
                             _world.CameraDirector.LastShakeMagnitude <= 0.0001f &&
                             reducedPoseA.Position.DistanceTo(reducedPoseB.Position) < 0.02f;
        _world.CameraDirector.EndShot(_world);

        _accessibilitySettings = _accessibilitySettings with { ReduceMotion = false, CameraShakeScale = 1f };
        _world.SetAccessibilitySettings(_accessibilitySettings);
        _world.CameraDirector.PlayTestShot(orbitShot, _match, _world);
        for (var i = 0; i < 3; i++)
        {
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        }

        var shakeOn = _world.CameraDirector.LastShakeMagnitude > 0.0001f;
        _world.CameraDirector.EndShot(_world);
        _accessibilitySettings = _accessibilitySettings with { CameraShakeScale = 0f };
        _world.SetAccessibilitySettings(_accessibilitySettings);
        _world.CameraDirector.PlayTestShot(orbitShot, _match, _world);
        for (var i = 0; i < 3; i++)
        {
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        }

        var shakeOff = _world.CameraDirector.LastShakeMagnitude <= 0.0001f;
        _world.CameraDirector.EndShot(_world);
        var shakeOk = shakeOn && shakeOff;
        _accessibilitySettings = originalCameraSettings;
        _world.SetAccessibilitySettings(_accessibilitySettings);

        // Exact player camera capture/restore.
        _cameraCenter = new Vec2(17.25f, 9.5f);
        _cellSize = 31f;
        ClampCamera();
        _world.RefreshCamera(_cellSize, _cameraCenter);
        var expectedCenter = _cameraCenter;
        var expectedCell = _cellSize;
        var expectedYaw = _world.YawDegrees;
        _world.CameraDirector.PlayTestShot(new CameraShotDefinition(
            Id: "selftest_restore",
            Name: "Restore",
            Mode: CameraShotMode.Establishing,
            Target: unitTarget,
            Yaw: 30f,
            Pitch: -30f,
            Distance: 12f,
            DurationTicks: 40,
            BlendTicks: 0), _match, _world);
        _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        var capturedWhileActive = _world.CameraDirector.IsPerspectiveActive && _world.HasCapturedPlayerState;
        _world.CameraDirector.EndShot(_world);
        _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        var restoreOk = capturedWhileActive &&
                        _world.OrthoCameraIsCurrent &&
                        !_world.IsPerspectiveCameraActive &&
                        _world.CurrentRequestedCameraCenter == expectedCenter &&
                        MathF.Abs(_world.CurrentRequestedCellSize - expectedCell) < 0.0001f &&
                        MathF.Abs(_world.YawDegrees - expectedYaw) < 0.0001f;

        // Atmosphere / Quiet uniform + narrative prop builder smoke.
        var propNode = WorldDressing.BuildNarrativePropPreview(
            _world.TerrainField!,
            new MapPropDefinition("selftest_monolith", "memory_monolith", new Vec2(5f, 5f), 20f, 1.2f, true, "selftest", "Memory Monolith", "#8fe6ff"),
            _world.CurrentBiome);
        var propOk = propNode is not null &&
                     propNode.GetChildren().OfType<MeshInstance3D>().Any();
        propNode?.QueueFree();
        var syntheticAtmosphere = new StoryObservation(
            Array.Empty<string>(),
            _match.Tick,
            _match.StoryTick,
            false,
            false,
            null,
            null,
            Array.Empty<StoryBarkState>(),
            Array.Empty<StoryObjectiveProgress>(),
            Array.Empty<QuietZoneState>(),
            StoryMusicMood.Cinematic,
            Array.Empty<string>(),
            Array.Empty<StoryEvent>(),
            Atmosphere: new StoryAtmosphereState("heartgrove", 0.85f, 60));
        _world.ApplyAtmosphereForTest(syntheticAtmosphere, 1.0);
        var atmosphereOk = _world.AtmosphereQuietTarget >= 0.8f &&
                           _world.AtmosphereQuietIntensity > 0.5f &&
                           _world.AtmosphereTintStrength > 0.02f;

        // Input lock: tactical clicks blocked, story commands/Space/Esc/digits work.
        _selectedUnitIds.Clear();
        _selectedBuildingId = null;
        _selectedNodeId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _match.StoryDirector.SetInputLocked(true, "selftest");
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var inputLocked = _cinematicInputLocked;
        HandleLeftClick(new Vector2(640f, 300f), false);
        HandleRightClick(new Vector2(640f, 300f));
        var clickBlocked = inputLocked && _selectedUnitIds.Count == 0 && _pendingBuildTypeId is null;

        _match.StoryDirector.EnqueueDialogue("General Han Rui", null, "Selftest advance line.", 10);
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var dialogueVisible = _match.StoryDirector.CurrentDialogue is not null;
        var advanceHandled = dialogueVisible && HandleCinematicKey(Key.Space);
        var advanceOk = advanceHandled && _match.StoryDirector.CurrentDialogue is null;

        var sequence = new StorySequenceDefinition(
            "selftest_skip_sequence",
            "Selftest Skip",
            Skippable: true,
            LockInput: true,
            Steps: new[] { new StorySequenceStepDefinition(StorySequenceStepKind.Wait, AtTick: 100) });
        _match.StoryDirector.AddSequence(sequence);
        _match.StoryDirector.StartSequence("selftest_skip_sequence");
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var skipHandled = HandleCinematicKey(Key.Escape);
        var skipOk = skipHandled &&
                     _match.StoryDirector.ActiveSequenceIds.All(id => id != "selftest_skip_sequence") &&
                     !_match.StoryDirector.IsInputLocked;
        _match.StoryDirector.SetInputLocked(false, "selftest");
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);

        // Mid-cutscene F5/F9 save/restore.
        var savedSavesDirectory = _savesDirectory;
        var tempSavesDir = Path.Combine(Path.GetTempPath(), $"vibecraft_cinematic_save_{Guid.NewGuid():N}");
        var saveLoadOk = false;
        try
        {
            Directory.CreateDirectory(tempSavesDir);
            _savesDirectory = tempSavesDir;
            var storyShot = new CameraShotDefinition(
                Id: "selftest_cutscene_save",
                Name: "Cutscene Save",
                Mode: CameraShotMode.Spline,
                Target: unitTarget,
                Keyframes: new[]
                {
                    new CameraKeyframeDefinition(0f, new Vec3(4f, 6f, 4f), new Vec3(unit.Body.Position.X, 0.8f, unit.Body.Position.Y), 55f, 0f),
                    new CameraKeyframeDefinition(1f, new Vec3(10f, 5f, 9f), new Vec3(unit.Body.Position.X, 0.8f, unit.Body.Position.Y), 50f, 5f)
                },
                DurationTicks: 120,
                BlendTicks: 0);
            _match.StoryDirector.AddCameraShot(storyShot);
            _match.StoryDirector.SetCameraShot("selftest_cutscene_save");
            _lastObservation = _match.Observe(_localPlayerId);
            UpdateStoryPresentation(dt, force: true);
            _world.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, dt);
            var shotActiveBeforeSave = _world.CameraDirector.IsShotActive;
            var savedTick = _match.Tick;
            HandleKey(new InputEventKey { Keycode = Key.F5, Pressed = true });
            var savePath = Path.Combine(tempSavesDir, "quicksave" + SaveFormat.FileExtension);
            var existsAfterF5 = File.Exists(savePath);
            AdvanceOneTick();
            HandleKey(new InputEventKey { Keycode = Key.F9, Pressed = true });
            saveLoadOk = shotActiveBeforeSave && existsAfterF5 &&
                         _match is not null &&
                         _match.Tick == savedTick &&
                         _world is not null &&
                         _world.OrthoCameraIsCurrent;
        }
        catch
        {
            saveLoadOk = false;
        }
        finally
        {
            _savesDirectory = savedSavesDirectory;
            try
            {
                if (Directory.Exists(tempSavesDir))
                {
                    Directory.Delete(tempSavesDir, recursive: true);
                }
            }
            catch
            {
                // Temp cleanup best-effort.
            }
        }

        var ok = allModesOk && splineOk && poseOk && overridePoseOk && taggedPoseOk &&
                 povPoseOk && povExclusionOk && terrainClampOk && fallbackOk && pullbackOk &&
                 reduceMotionOk && shakeOk && restoreOk && propOk && atmosphereOk &&
                 clickBlocked && advanceOk && skipOk && saveLoadOk;
        GD.Print(
            $"Vibecraft cinematic selftest: {(ok ? "ok" : "FAILED")} " +
            $"modes={modeResults.Count(value => value)}/8 spline={splineOk} pov_anchor={poseOk && overridePoseOk} " +
            $"pov_pose={povPoseOk} self_exclusion={povExclusionOk} terrain_clamp={terrainClampOk} " +
            $"fallback={fallbackOk && pullbackOk} reduce_motion={reduceMotionOk} shake={shakeOk} " +
            $"restore={restoreOk} input_lock={clickBlocked && advanceOk && skipOk} mid_cutscene_save={saveLoadOk} " +
            $"props={propOk} atmosphere={atmosphereOk}");
    }

    private void RunStorySelfTest()
    {
        if (_match is null || _world is null || _storyOverlayView is null || _battleHudView is null)
        {
            GD.Print("Vibecraft story selftest: FAILED (missing runtime/overlay)");
            return;
        }

        var tickRate = Math.Max(1, _match.Catalog.TickRate);
        var dt = 1.0 / tickRate;
        var originalObservation = _lastObservation;
        var originalShowLog = _showStoryLog;

        // Character portrait + animated flipbook comms.
        _match.StoryDirector.EnqueueDialogue("General Han Rui", null, "Hold the line at Ashfall Landing.", 80);
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var characterPortraitOk = _storyOverlayView.DialogueVisible &&
                                  _storyOverlayView.HasDialoguePortrait &&
                                  _storyOverlayView.DialogueSpeaker == "General Han Rui";
        SubmitLocalCommand(new AdvanceStoryCommand(_localPlayerId));
        RefreshStoryPresentationImmediate();

        _match.StoryDirector.EnqueueDialogue("Banner Guard", "earthans.banner_guard", "Sector clear, commander.", 80);
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        _storyOverlayView.StepAnimationForTest(0.02);
        var frameA = _storyOverlayView.CurrentFlipbookFrame;
        _storyOverlayView.StepAnimationForTest(0.12);
        var frameB = _storyOverlayView.CurrentFlipbookFrame;
        var flipbookOk = _storyOverlayView.DialogueVisible &&
                         _storyOverlayView.HasAnimatedFlipbook &&
                         frameA >= 0 && frameB >= 0 && frameB != frameA;
        SubmitLocalCommand(new AdvanceStoryCommand(_localPlayerId));
        RefreshStoryPresentationImmediate();

        // Reactive bark toast.
        _match.StoryDirector.ShowBark("Sable-of-Nine-Flights", "choir.forager", "Root-pod ready at the grove.", 120);
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var barkOk = _storyOverlayView.HasBarkToast &&
                     _storyOverlayView.BarkText.Contains("Root-pod", StringComparison.Ordinal);

        // Boss phase bar + hero strip.
        var ownUnit = _match.Units.Where(unit => unit.IsAlive && unit.OwnerId == _localPlayerId)
            .OrderBy(unit => unit.Id).FirstOrDefault();
        var enemyUnit = _match.Units.Where(unit => unit.IsAlive && unit.OwnerId != _localPlayerId)
            .OrderBy(unit => unit.Id).FirstOrDefault();
        if (ownUnit is not null)
        {
            _match.StoryDirector.RegisterHero(ownUnit.Id, StoryRevivePolicy.BleedoutRescue, "Selftest Hero");
        }

        if (enemyUnit is not null)
        {
            _match.StoryDirector.RegisterBoss(
                enemyUnit.Id,
                "Selftest Boss",
                new[]
                {
                    new BossPhaseDefinition("Phase I", 0.75f),
                    new BossPhaseDefinition("Phase II", 0.50f),
                    new BossPhaseDefinition("Phase III", 0.25f)
                });
        }

        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var bossOk = _storyOverlayView.HasBossPhaseBar &&
                     _storyOverlayView.BossHealthPercent >= 0f &&
                     !string.IsNullOrWhiteSpace(_storyOverlayView.BossPhaseName);
        var heroStripOk = _storyOverlayView.HeroStripCount > 0 && _storyOverlayView.HeroRects.Count == _storyOverlayView.HeroStripCount;

        // Roster unlock fanfare.
        _match.StoryDirector.UnlockRoster("units", new[] { "earthans.augur" }, "player");
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var unlockOk = _storyOverlayView.HasUnlockBanner &&
                       _storyOverlayView.UnlockTitle.Length > 0;

        // Structured choice submission via click and keyboard.
        _match.StoryDirector.ShowChoice(
            "Choose how to proceed",
            new[]
            {
                new StoryChoiceOption("selftest_option_a", "Open the gate"),
                new StoryChoiceOption("selftest_option_b", "Hold the line")
            },
            "selftest");
        _lastObservation = _match.Observe(_localPlayerId);
        UpdateStoryPresentation(dt, force: true);
        var choiceRendered = _storyOverlayView.HasChoice &&
                             _storyOverlayView.ChoiceButtonCount == 2 &&
                             _storyOverlayView.ChoiceLabels.Contains("Open the gate");
        var choiceClicked = _storyOverlayView.TryClickChoiceIndex(1);
        RefreshStoryPresentationImmediate();
        var choiceOk = choiceRendered && choiceClicked &&
                       _match.StoryDirector.ActiveChoice is null &&
                       _match.StoryDirector.LastSelectedOptionId == "selftest_option_b";

        // Solo F7 interactive story log with filter + focus location.
        _showStoryLog = false;
        HandleKey(new InputEventKey { Keycode = Key.F7, Pressed = true });
        RefreshStoryPresentationImmediate();
        var logVisible = _showStoryLog && _storyOverlayView.StoryLogVisible;
        var logCountOk = _storyOverlayView.StoryLogEntryCount > 0;
        OnStoryLogFilterRequested("Dialogue");
        RefreshStoryPresentationImmediate();
        var filterOk = _storyOverlayView.StoryLogFilter == "Dialogue";
        OnStoryLogFilterRequested("All");
        RefreshStoryPresentationImmediate();
        var focusRects = _storyOverlayView.StoryLogFocusRects;
        var focusOk = focusRects.Count > 0;
        if (focusOk)
        {
            var targetCenter = new Vec2(3f, 4f);
            _cameraCenter = targetCenter;
            ClampCamera();
            var rect = focusRects[0];
            var consumed = _storyOverlayView.TryHandleClick(rect.Position + rect.Size * 0.5f);
            focusOk = consumed;
        }

        var logOk = logVisible && logCountOk && filterOk && focusOk;
        _showStoryLog = false;
        RefreshStoryPresentationImmediate();

        // Roster-gated HUD build/train/research/addon buttons + observation allowlists.
        var gatingOk = false;
        if (originalObservation is not null && _content is not null)
        {
            _lastObservation = originalObservation with
            {
                AllowedUnits = new[] { "earthans.artisan" },
                AllowedBuildings = Array.Empty<string>(),
                AllowedUpgrades = Array.Empty<string>(),
                AllowedAddons = Array.Empty<string>()
            };
            var workers = _match.Units
                .Where(unit => unit.IsAlive && unit.OwnerId == _localPlayerId && unit.Definition.IsWorker)
                .OrderBy(unit => unit.Id)
                .ToArray();
            if (workers.Length > 0)
            {
                _selectedUnitIds.Clear();
                _selectedUnitIds.Add(workers[0].Id);
                _selectedBuildingId = null;
                BuildHudButtons();
                var lockedBuild = _buttons.Any(button =>
                    button.Label.StartsWith("Build ", StringComparison.Ordinal) &&
                    !button.Enabled &&
                    (button.DisabledHint?.Contains("Not available in this mission", StringComparison.Ordinal) ?? false));
                UpdateBattleHudView();
                var hudGates = _battleHudView.UserRosterAllows("units", "earthans.artisan") &&
                               !_battleHudView.UserRosterAllows("units", "earthans.banner_guard") &&
                               !_battleHudView.UserRosterAllows("buildings", "earthans.chancery");
                gatingOk = lockedBuild && hudGates;
            }

            _lastObservation = originalObservation;
            _selectedUnitIds.Clear();
            foreach (var worker in _match.Units.Where(unit =>
                         unit.IsAlive && unit.OwnerId == _localPlayerId && unit.Definition.IsWorker).Take(1))
            {
                _selectedUnitIds.Add(worker.Id);
            }

            BuildHudButtons();
            UpdateBattleHudView();
        }

        // Soundscape Director mood crossfade, ducking and Quiet hush.
        var probe = new AudioService(_assetsRoot);
        probe.SetSoundscapeMood(StoryMusicMood.Battle);
        var battleTrackOk = probe.CurrentMusicTrackKey == "battle";
        probe.SetSoundscapeMood(StoryMusicMood.Quiet);
        var quietTrackOk = probe.CurrentMusicTrackKey == "campaign" &&
                           probe.CurrentAmbientTrackKey == "ambient_margin";
        probe.SetDialogueDucking(true);
        var duckOnOk = probe.DialogueDuckingActive && MathF.Abs(probe.MusicDuckDb + 6f) < 0.001f;
        probe.SetDialogueDucking(false);
        var duckOffOk = !probe.DialogueDuckingActive && MathF.Abs(probe.MusicDuckDb) < 0.001f;
        probe.SetQuietZoneFocus(1f);
        var hushOk = probe.QuietHushAmount >= 0.999f &&
                     probe.CurrentAmbientTrackKey == "ambient_margin" &&
                     probe.EffectiveMusicVolumeDb < -16.5f;
        probe.SetQuietZoneFocus(0f);
        var soundscapeOk = battleTrackOk && quietTrackOk && duckOnOk && duckOffOk && hushOk &&
                           probe.MoodTransitionCount >= 2;
        probe.Free();

        _showStoryLog = originalShowLog;
        _lastObservation = originalObservation;
        GD.Print(
            $"Vibecraft story selftest: " +
            $"{(characterPortraitOk && flipbookOk && barkOk && bossOk && heroStripOk && unlockOk && choiceOk && logOk && gatingOk && soundscapeOk ? "ok" : "FAILED")} " +
            $"portrait={characterPortraitOk} flipbook={flipbookOk} bark={barkOk} boss={bossOk} hero_strip={heroStripOk} " +
            $"fanfare={unlockOk} choice={choiceOk} story_log={logOk} roster_gate={gatingOk} soundscape={soundscapeOk}");
    }

    private void RunWitnessSelfTest()
    {
        if (_match is null || _world is null)
        {
            GD.Print("Vibecraft witness selftest: FAILED (no active match)");
            return;
        }

        var tickRate = Math.Max(1, _match.Catalog.TickRate);
        var dt = 1.0 / tickRate;
        var unit = _match.Units.Where(candidate => candidate.IsAlive && candidate.OwnerId == _localPlayerId)
            .OrderBy(candidate => candidate.Id).FirstOrDefault() ??
            _match.Units.Where(candidate => candidate.IsAlive).OrderBy(candidate => candidate.Id).FirstOrDefault();
        if (unit is null)
        {
            GD.Print("Vibecraft witness selftest: FAILED (no unit)");
            return;
        }

        _selectedUnitIds.Clear();
        _selectedUnitIds.Add(unit.Id);
        _selectedBuildingId = null;
        _selectedEnemyUnitId = null;
        _selectedEnemyBuildingId = null;
        _selectedNodeId = null;
        _cameraCenter = new Vec2(14.5f, 8.25f);
        _cellSize = 28f;
        ClampCamera();
        _world.RefreshCamera(_cellSize, _cameraCenter);
        var expectedCenter = _cameraCenter;
        var expectedCell = _cellSize;
        var expectedYaw = _world.YawDegrees;

        var allowed = CanUseWitnessMode() && _world.IsWitnessModeAllowed;
        var toggle1 = CycleWitnessMode() && _world.CurrentWitnessMode == WitnessCameraMode.OverShoulder;
        for (var i = 0; i < 3; i++)
        {
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        }

        var overShoulderOk = toggle1 &&
                             _world.IsPerspectiveCameraActive &&
                             _world.CameraDirector.ActiveShotId == "__witness_over_shoulder" &&
                             _world.CameraDirector.HasValidPose &&
                             !_world.IsPovSelfExclusionActive;
        var toggle2 = CycleWitnessMode() && _world.CurrentWitnessMode == WitnessCameraMode.UnitPov;
        for (var i = 0; i < 4; i++)
        {
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        }

        var unitPovOk = toggle2 &&
                        _world.IsPerspectiveCameraActive &&
                        _world.CameraDirector.ActiveShotId == "__witness_unit_pov" &&
                        _world.PovExcludedUnitId == unit.Id &&
                        _world.IsUnitPovExcluded(unit.Id) &&
                        _world.PovExclusionApplied &&
                        _world.IsUnitHiddenForPov(unit.Id);
        var toggle3 = CycleWitnessMode() && _world.CurrentWitnessMode == WitnessCameraMode.Off;
        _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        var tacticalOk = toggle3 &&
                         !_world.IsPerspectiveCameraActive &&
                         _world.OrthoCameraIsCurrent &&
                         !_world.IsPovSelfExclusionActive &&
                         _world.CurrentRequestedCameraCenter == expectedCenter &&
                         MathF.Abs(_world.CurrentRequestedCellSize - expectedCell) < 0.0001f &&
                         MathF.Abs(_world.YawDegrees - expectedYaw) < 0.0001f;

        // Re-enter Witness Mode and verify Esc cleanly restores the camera.
        CycleWitnessMode();
        CycleWitnessMode();
        _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
        var escRestored = false;
        if (_world.IsWitnessModeActive)
        {
            HandleKey(new InputEventKey { Keycode = Key.Escape, Pressed = true });
            _world.UpdateView(_match, _lastObservation!, _cellSize, _cameraCenter, dt);
            escRestored = !_world.IsWitnessModeActive &&
                          !_world.IsPovSelfExclusionActive &&
                          _world.OrthoCameraIsCurrent &&
                          _world.CurrentRequestedCameraCenter == expectedCenter &&
                          MathF.Abs(_world.CurrentRequestedCellSize - expectedCell) < 0.0001f &&
                          MathF.Abs(_world.YawDegrees - expectedYaw) < 0.0001f;
        }

        var ok = allowed && overShoulderOk && unitPovOk && tacticalOk && escRestored;
        GD.Print(
            $"Vibecraft witness selftest: {(ok ? "ok" : "FAILED")} allowed={allowed} " +
            $"over_shoulder={overShoulderOk} unit_pov={unitPovOk} self_exclusion={unitPovOk} " +
            $"tactical_cycle={tacticalOk} esc_restore={escRestored}");
    }
}
