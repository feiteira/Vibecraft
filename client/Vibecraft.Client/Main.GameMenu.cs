using Godot;
using Vibecraft.Client.UI;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Saves;

namespace Vibecraft.Client;

public partial class Main
{
    private GameMenuView? _gameMenuView;
    private bool _gameMenuOpen;
    private bool _gameMenuConfirmSurrender;
    private bool _gameMenuPauseBeforeOpen;
    private bool _gameMenuOnlinePausedByMenu;
    private string _gameMenuMessage = string.Empty;
    private bool _gameMenuMessageIsError;
    private bool _surrendered;
    private bool _returnToGameMenuFromSaveBrowser;
    private string _battleWindowTitle = string.Empty;

    private void InitializeGameMenuUi()
    {
        _gameMenuView = AddUiView<GameMenuView>("res://UI/GameMenuView.tscn");
        _gameMenuView.ZIndex = 20;
        _gameMenuView.Configure(UiPalette.Create(_highContrast), _gameFonts, HandleGameMenuAction);
    }

    private void ResetGameMenuState()
    {
        _gameMenuOpen = false;
        _gameMenuConfirmSurrender = false;
        _gameMenuPauseBeforeOpen = false;
        _gameMenuOnlinePausedByMenu = false;
        _gameMenuMessage = string.Empty;
        _gameMenuMessageIsError = false;
        _returnToGameMenuFromSaveBrowser = false;
        _surrendered = false;
    }

    private bool GameMenuCanSave() =>
        !IsOnlineMatch &&
        !_isEditorPlaytest &&
        _match is not null &&
        _replayPlayer is null &&
        _currentSetup is not null;

    private bool GameMenuCanLoad() =>
        !IsOnlineMatch &&
        !_isEditorPlaytest &&
        _match is not null &&
        _replayPlayer is null;

    private bool GameMenuCanSurrender() =>
        !_isEditorPlaytest &&
        _match is not null &&
        _replayPlayer is null &&
        !_match.IsSandbox &&
        !_aiOnlyMatch;

    private string GameMenuSurrenderDisabledReason()
    {
        if (_isEditorPlaytest)
        {
            return "Return to the Map Editor instead of surrendering a playtest.";
        }

        if (_match?.IsSandbox == true)
        {
            return "Experiment mode has no opponent to surrender to.";
        }

        if (_aiOnlyMatch)
        {
            return "Spectator matches cannot be surrendered.";
        }

        return "Surrender is unavailable right now.";
    }

    private (string Id, string Label, string Hint) GameMenuHubAction()
    {
        if (_isEditorPlaytest)
        {
            return ("return_editor", "RETURN TO MAP EDITOR", "Return to the Map Editor with your session and undo history intact.");
        }

        if (IsOnlineMatch)
        {
            if (IsCoopResultsContext())
            {
                return ("return_hub", "RETURN TO CO-OP HUB", "Leave the online chapter, save the replay, and return to the co-op hub.");
            }

            return ("return_hub", "RETURN TO MULTIPLAYER LOBBY", "Leave the online match, save the replay, and return to the multiplayer lobby.");
        }

        if (_activeCampaignMission is not null || _campaignState is not null)
        {
            return ("return_hub", "RETURN TO CAMPAIGN HUB", "Auto-save and return to the campaign mission hub.");
        }

        return ("return_hub", "RETURN TO SKIRMISH LOBBY", "Auto-save and return to the Skirmish Lobby.");
    }

    private string GameMenuModeLabel()
    {
        if (IsOnlineMatch)
        {
            return IsCoopResultsContext() ? "Co-op Campaign" : "Online Match";
        }

        if (_activeCampaignMission is not null || _campaignState is not null)
        {
            return "Campaign";
        }

        if (_match?.IsSandbox == true)
        {
            return "Experiment";
        }

        if (_aiOnlyMatch)
        {
            return "AI vs AI";
        }

        if (_match is not null)
        {
            var teamCount = _match.Players.Select(player => player.TeamId).Distinct().Count();
            if (teamCount == _match.Players.Count && _match.Players.Count > 2)
            {
                return "Free-for-All";
            }

            return _match.Players.Count > 2 ? $"Skirmish 1v{_match.Players.Count - 1}" : "Skirmish 1v1";
        }

        return "Battle";
    }

    private GameMenuState BuildGameMenuState()
    {
        var match = _match;
        var scenarioName = match?.Scenario.Name ?? "Battle";
        var duration = match is null ? "00:00" : FormatMatchDuration(match.Tick, match.Catalog.TickRate);
        var raceName = _library?.Catalog.GetRace(_humanRaceId).Name ?? _humanRaceId;
        var modeLabel = GameMenuModeLabel();
        var contextLine = match is null
            ? modeLabel
            : $"{modeLabel}  ·  {scenarioName}  ·  {raceName}  ·  {duration}  ·  tick {match.Tick}";
        var messageColor = _gameMenuMessageIsError ? _paletteDangerForMenu() : FriendlyAccent;
        var pausedNow = !IsOnlineMatch || _mpHost?.IsPaused == true || _mpClient?.IsHostPaused == true;

        if (_gameMenuConfirmSurrender)
        {
            string confirmText;
            if (IsOnlineMatch)
            {
                confirmText =
                    "Surrender and leave the online room? The online replay is saved, you leave the match, " +
                    "and you return to your online lobby.";
            }
            else if (_activeCampaignMission is not null || _campaignState is not null)
            {
                confirmText =
                    "Surrender this battle? The mission will be recorded as failed, no campaign progress will be awarded, " +
                    "and the after-action report will open.";
            }
            else
            {
                confirmText =
                    "Surrender this battle? The match ends immediately as a defeat and the after-action report opens.";
            }

            var confirmActions = new[]
            {
                new GameMenuAction(
                    "cancel_surrender",
                    "CANCEL",
                    Primary: true,
                    Hint: "Return to the game menu without ending the battle."),
                new GameMenuAction(
                    "confirm_surrender",
                    IsOnlineMatch ? "CONFIRM SURRENDER & LEAVE" : "CONFIRM SURRENDER",
                    Primary: true,
                    Danger: true,
                    Hint: "End the battle now as a defeat.")
            };
            return new GameMenuState(
                "GAME MENU  ·  CONFIRM ACTION",
                "SURRENDER?",
                _paletteDangerForMenu(),
                scenarioName,
                contextLine,
                confirmText,
                _paletteDangerForMenu(),
                ConfirmingSurrender: true,
                confirmActions,
                "Esc Cancel  ·  Click Confirm Surrender to end the battle",
                Paused: pausedNow);
        }

        var actions = new List<GameMenuAction>
        {
            new(
                "resume",
                "RESUME MATCH",
                Primary: true,
                Hint: "Close the game menu and return to the battle (Esc / Enter)."),
            new(
                "save",
                "SAVE GAME",
                Enabled: GameMenuCanSave(),
                Hint: GameMenuCanSave()
                    ? "Write the current battle to user://saves/quicksave.vcsave (F5)."
                    : IsOnlineMatch
                        ? "Saving is unavailable during an online match."
                        : "No local match is available to save."),
            new(
                "load",
                "LOAD GAME",
                Enabled: GameMenuCanLoad(),
                Hint: GameMenuCanLoad()
                    ? "Open the local save archive. Your current battle stays paused if you cancel."
                    : IsOnlineMatch
                        ? "Loading is unavailable during an online match."
                        : "No local match is available to replace."),
            new(
                "surrender",
                IsOnlineMatch ? "SURRENDER & LEAVE" : "SURRENDER",
                Danger: true,
                Enabled: GameMenuCanSurrender(),
                Hint: GameMenuCanSurrender()
                    ? IsOnlineMatch
                        ? "Forfeit the online match and leave to the lobby."
                        : "End this battle immediately as a defeat."
                    : GameMenuSurrenderDisabledReason())
        };

        var hubAction = GameMenuHubAction();
        actions.Add(new GameMenuAction(hubAction.Id, hubAction.Label, Hint: hubAction.Hint));
        if (!_isEditorPlaytest)
        {
            actions.Add(new GameMenuAction(
                "return_main",
                "RETURN TO MAIN MENU",
                Hint: "Leave this battle and return to the title screen. Active battles are auto-saved and replays are flushed."));
        }

        var hint = !pausedNow
            ? "Esc Resume  ·  S Save  ·  L Load  ·  Online match continues while the menu is open"
            : _gameMenuOpen
                ? "Esc Resume  ·  Enter Resume  ·  S Save  ·  L Load  ·  Opening this menu pauses the match"
                : "Esc Resume  ·  S Save  ·  L Load";
        return new GameMenuState(
            "IN-GAME MENU",
            pausedNow ? "GAME PAUSED" : "GAME MENU",
            new Color("F4EBDD"),
            scenarioName,
            contextLine,
            _gameMenuMessage,
            messageColor,
            ConfirmingSurrender: false,
            actions,
            hint,
            Paused: pausedNow);
    }

    private Color _paletteDangerForMenu() => UiPalette.Create(_highContrast).Danger;

    private void RefreshGameMenu()
    {
        if (_gameMenuView is null || _match is null)
        {
            return;
        }

        _gameMenuView.Refresh(BuildGameMenuState());
    }

    private void OpenGameMenu()
    {
        if (_gameMenuOpen ||
            _screen != ScreenMode.Battle ||
            _match is null ||
            _content is null ||
            _replayPlayer is not null ||
            _isEditorPlaytest)
        {
            return;
        }

        _gameMenuOpen = true;
        _gameMenuConfirmSurrender = false;
        _gameMenuMessage = IsOnlineMatch
            ? _mpHost is not null
                ? "Online host — opening this menu pauses the room. Save and Load are unavailable online."
                : "Online match — Save and Load are unavailable; the match keeps running while the menu is open."
            : _match.IsSandbox
                ? "Experiment sandbox — there is no opponent to surrender to."
                : _aiOnlyMatch
                    ? "AI vs AI spectator — watch the battle or leave to the lobby/main menu."
                    : string.Empty;
        _gameMenuMessageIsError = false;
        _gameMenuPauseBeforeOpen = _paused;
        _gameMenuOnlinePausedByMenu = false;
        _dragSelecting = false;
        _cameraDragging = false;
        _draggingMinimap = false;
        ClearPendingTargetingModes();

        if (!IsOnlineMatch)
        {
            _paused = true;
        }
        else if (_mpHost is not null)
        {
            if (!_mpHost.IsPaused)
            {
                _mpHost.TogglePause();
                _gameMenuOnlinePausedByMenu = true;
            }
        }

        _audio?.PlaySfx("ui_open");
        RefreshGameMenu();
        UpdateScreenViews();
        UpdateBattleHudView();
        RequestRedraw();
    }

    private void CloseGameMenu(bool resume)
    {
        if (!_gameMenuOpen)
        {
            return;
        }

        _gameMenuOpen = false;
        _gameMenuConfirmSurrender = false;
        _gameMenuMessage = string.Empty;
        _gameMenuMessageIsError = false;

        if (IsOnlineMatch)
        {
            if (_mpHost is not null && _gameMenuOnlinePausedByMenu && _mpHost.IsPaused)
            {
                _mpHost.TogglePause();
            }
        }
        else
        {
            _paused = resume ? false : _gameMenuPauseBeforeOpen;
            if (!_paused)
            {
                _accumulator = 0;
            }
        }

        _gameMenuPauseBeforeOpen = false;
        _gameMenuOnlinePausedByMenu = false;
        _audio?.PlaySfx("ui_close");
        UpdateScreenViews();
        UpdateBattleHudView();
        RequestRedraw();
    }

    private void DismissGameMenuForNavigation()
    {
        _gameMenuOpen = false;
        _gameMenuConfirmSurrender = false;
        _gameMenuMessage = string.Empty;
        _gameMenuMessageIsError = false;
        _gameMenuPauseBeforeOpen = false;
        _gameMenuOnlinePausedByMenu = false;
        _returnToGameMenuFromSaveBrowser = false;
        _paused = false;
    }

    private void SetGameMenuMessage(string text, bool isError)
    {
        _gameMenuMessage = text;
        _gameMenuMessageIsError = isError;
        RefreshGameMenu();
    }

    private void HandleGameMenuAction(string actionId)
    {
        switch (actionId)
        {
            case "resume":
                _audio?.PlaySfx("click");
                CloseGameMenu(resume: true);
                break;
            case "save":
                _audio?.PlaySfx("click");
                SaveGameFromGameMenu();
                break;
            case "load":
                _audio?.PlaySfx("click");
                OpenLoadFromGameMenu();
                break;
            case "surrender":
                if (!GameMenuCanSurrender())
                {
                    SetGameMenuMessage(GameMenuSurrenderDisabledReason(), true);
                    break;
                }

                _audio?.PlaySfx("click");
                _gameMenuConfirmSurrender = true;
                _gameMenuMessage = string.Empty;
                _gameMenuMessageIsError = false;
                RefreshGameMenu();
                break;
            case "cancel_surrender":
                _audio?.PlaySfx("click");
                _gameMenuConfirmSurrender = false;
                _gameMenuMessage = string.Empty;
                _gameMenuMessageIsError = false;
                RefreshGameMenu();
                break;
            case "confirm_surrender":
                _audio?.PlaySfx("click");
                _gameMenuConfirmSurrender = false;
                SurrenderActiveMatch();
                break;
            case "return_hub":
                _audio?.PlaySfx("ui_close");
                LeaveBattleViaGameMenu(toMainMenu: false);
                break;
            case "return_main":
                _audio?.PlaySfx("ui_close");
                LeaveBattleViaGameMenu(toMainMenu: true);
                break;
            case "return_editor":
                _audio?.PlaySfx("ui_close");
                DismissGameMenuForNavigation();
                ReturnToEditorFromPlaytest();
                break;
        }
    }

    private void HandleGameMenuKey(InputEventKey key)
    {
        if (_gameMenuConfirmSurrender)
        {
            if (key.Keycode == Key.Escape)
            {
                _audio?.PlaySfx("click");
                _gameMenuConfirmSurrender = false;
                _gameMenuMessage = string.Empty;
                _gameMenuMessageIsError = false;
                RefreshGameMenu();
            }

            return;
        }

        switch (key.Keycode)
        {
            case Key.Escape:
            case Key.M:
                _audio?.PlaySfx("ui_close");
                CloseGameMenu(resume: false);
                break;
            case Key.Enter:
            case Key.KpEnter:
                _audio?.PlaySfx("click");
                CloseGameMenu(resume: true);
                break;
            case Key.S:
                if (GameMenuCanSave())
                {
                    _audio?.PlaySfx("click");
                    SaveGameFromGameMenu();
                }
                else
                {
                    _audio?.PlaySfx("error");
                    SetGameMenuMessage("Saving is unavailable here.", true);
                }

                break;
            case Key.L:
                if (GameMenuCanLoad())
                {
                    _audio?.PlaySfx("click");
                    OpenLoadFromGameMenu();
                }
                else
                {
                    _audio?.PlaySfx("error");
                    SetGameMenuMessage("Loading is unavailable here.", true);
                }

                break;
        }
    }

    private void SaveGameFromGameMenu()
    {
        if (IsOnlineMatch)
        {
            _audio?.PlaySfx("error");
            SetGameMenuMessage("Saving is unavailable during an online match.", true);
            return;
        }

        if (_match is null || _replayPlayer is not null || _currentSetup is null)
        {
            _audio?.PlaySfx("error");
            SetGameMenuMessage("No active match to save.", true);
            return;
        }

        var path = Path.Combine(_savesDirectory, "quicksave" + SaveFormat.FileExtension);
        if (!SaveGameToPath(path, out var document, out var error))
        {
            _audio?.PlaySfx("error");
            SetGameMenuMessage($"Save failed: {error}", true);
            return;
        }

        _audio?.PlaySfx("confirm");
        var time = TimeSpan.FromSeconds(_match.Tick / (float)Math.Max(1, _match.Catalog.TickRate));
        _statusMessage = $"Game saved: {Path.GetFileName(path)} ({time:mm\\:ss}, tick {document!.Metadata.Tick}).";
        _statusTimer = 3.0;
        _gameMenuMessage = $"Saved  {Path.GetFileName(path)}  ·  {time:mm\\:ss}  ·  tick {document.Metadata.Tick}";
        _gameMenuMessageIsError = false;
        RefreshGameMenu();
    }

    private void OpenLoadFromGameMenu()
    {
        if (!GameMenuCanLoad())
        {
            _audio?.PlaySfx("error");
            SetGameMenuMessage(
                IsOnlineMatch ? "Loading is unavailable during an online match." : "Loading is unavailable here.",
                true);
            return;
        }

        _audio?.PlaySfx("ui_open");
        OpenSaveBrowser(fromGameMenu: true);
    }

    private void SurrenderActiveMatch()
    {
        if (!GameMenuCanSurrender())
        {
            SetGameMenuMessage(GameMenuSurrenderDisabledReason(), true);
            return;
        }

        if (IsOnlineMatch)
        {
            var coop = IsCoopResultsContext();
            SaveOnlineReplay();
            DismissGameMenuForNavigation();
            LeaveOnlineRoom();
            ClearActiveBattleForNavigation();
            _mpStatus = "You surrendered and left the online match.";
            if (coop)
            {
                OpenCoopCampaignHub();
            }
            else
            {
                OpenMultiplayerLobby();
            }

            return;
        }

        _surrendered = true;
        DismissGameMenuForNavigation();
        if (_activeRecorder is not null)
        {
            SaveActiveReplay();
        }

        if (!TryShowMissionResults(force: true))
        {
            _surrendered = false;
            _overlayReturnToTitle = false;
            ReturnToSkirmishMenu();
        }
    }

    private void LeaveBattleViaGameMenu(bool toMainMenu)
    {
        if (_isEditorPlaytest)
        {
            DismissGameMenuForNavigation();
            ReturnToEditorFromPlaytest();
            return;
        }

        if (IsOnlineMatch)
        {
            var coop = IsCoopResultsContext();
            SaveOnlineReplay();
            DismissGameMenuForNavigation();
            LeaveOnlineRoom();
            ClearActiveBattleForNavigation();
            if (toMainMenu)
            {
                OpenTitleScreen();
            }
            else if (coop)
            {
                OpenCoopCampaignHub();
            }
            else
            {
                OpenMultiplayerLobby();
            }

            return;
        }

        DismissGameMenuForNavigation();
        if (toMainMenu)
        {
            _overlayReturnToTitle = true;
            ReturnToSkirmishMenu();
            return;
        }

        if (_activeCampaignMission is not null || _campaignState is not null)
        {
            TryAutoSaveActiveMatch();
            OpenCampaignHubFromResults();
            return;
        }

        _overlayReturnToTitle = false;
        ReturnToSkirmishMenu();
    }

    private void ReturnFromSaveBrowser()
    {
        if (_returnToGameMenuFromSaveBrowser)
        {
            _returnToGameMenuFromSaveBrowser = false;
            _screen = ScreenMode.Battle;
            _world?.SetWorldVisible(true);
            if (_match is not null && _lastObservation is not null)
            {
                _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
            }

            _gameMenuOpen = true;
            _gameMenuConfirmSurrender = false;
            RefreshGameMenu();
            UpdateScreenViews();
            UpdateBattleHudView();
            if (!string.IsNullOrWhiteSpace(_battleWindowTitle))
            {
                GetWindow().Title = _battleWindowTitle;
            }

            _audio?.PlaySfx("ui_close");
            RequestRedraw();
            return;
        }

        ReturnToSkirmishMenu();
    }
}
