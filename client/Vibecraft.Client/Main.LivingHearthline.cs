using Godot;
using Vibecraft.Client.UI;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;

namespace Vibecraft.Client;

public partial class Main
{
    private CampaignCatalog? _commandDeckCatalog;
    private CampaignProgress? _commandDeckProgress;
    private string _commandDeckProgressPath = string.Empty;
    private bool _commandDeckIsCustom;
    private LoadedCustomCampaign? _commandDeckCustomCampaign;
    private readonly Dictionary<string, Texture2D?> _customPortraitTextures = new(StringComparer.OrdinalIgnoreCase);

    private CampaignCatalog? MissionCampaignCatalog =>
        _activeMissionIsCustom ? _activeCustomCampaign?.Catalog : _campaignCatalog;

    private CampaignProgress? MissionCampaignProgress =>
        _activeMissionIsCustom ? _activeCustomProgress : _campaignProgress;

    private string MissionCampaignProgressPath =>
        _activeMissionIsCustom ? _activeCustomProgressPath : _campaignProgressPath;

    private string CustomCampaignProgressPath(string campaignId)
    {
        var directory = Path.GetDirectoryName(_campaignProgressPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            directory = ProjectSettings.GlobalizePath("user://");
        }

        return CampaignWorkshop.IsolatedProgressPath(directory, campaignId);
    }

    private static int FindMissionIndexInCatalog(CampaignCatalog? catalog, string? missionId)
    {
        if (catalog is null || string.IsNullOrWhiteSpace(missionId))
        {
            return -1;
        }

        for (var index = 0; index < catalog.Missions.Count; index++)
        {
            if (string.Equals(catalog.Missions[index].Id, missionId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    // ------------------------------------------------------------------
    // Margin Workshop
    // ------------------------------------------------------------------

    private void RefreshWorkshopCampaigns()
    {
        if (string.IsNullOrWhiteSpace(_workshopInstallRoot))
        {
            _workshopCampaigns = Array.Empty<CustomCampaignInfo>();
            return;
        }

        _workshopCampaigns = CampaignWorkshop.Discover(_workshopInstallRoot);
        if (_workshopCampaigns.Count == 0)
        {
            _selectedCustomCampaignId = string.Empty;
            _selectedWorkshopCampaign = null;
            _selectedWorkshopCampaignKey = string.Empty;
            return;
        }

        if (string.IsNullOrWhiteSpace(_selectedCustomCampaignId) ||
            !_workshopCampaigns.Any(info => string.Equals(info.Id, _selectedCustomCampaignId, StringComparison.Ordinal)))
        {
            _selectedCustomCampaignId = _workshopCampaigns[0].Id;
        }
    }

    private CampaignProgress LoadCustomCampaignProgress(string campaignId)
    {
        var path = CustomCampaignProgressPath(campaignId);
        try
        {
            return CampaignProgressStore.Load(path);
        }
        catch
        {
            return new CampaignProgress();
        }
    }

    private LoadedCustomCampaign? GetSelectedWorkshopCampaign()
    {
        if (_library is null)
        {
            return null;
        }

        if (_workshopCampaigns.Count == 0)
        {
            RefreshWorkshopCampaigns();
        }

        var info = _workshopCampaigns.FirstOrDefault(candidate =>
                       string.Equals(candidate.Id, _selectedCustomCampaignId, StringComparison.Ordinal)) ??
                   _workshopCampaigns.FirstOrDefault();
        if (info is null)
        {
            return null;
        }

        var key = info.Id + "|" + _customCampaignLocale;
        if (_selectedWorkshopCampaign is not null &&
            string.Equals(_selectedWorkshopCampaignKey, key, StringComparison.Ordinal) &&
            string.Equals(_selectedWorkshopCampaign.Id, info.Id, StringComparison.Ordinal))
        {
            return _selectedWorkshopCampaign;
        }

        try
        {
            _selectedWorkshopCampaign = CampaignWorkshop.Load(
                info.Directory,
                _library.Catalog,
                _customCampaignLocale,
                _dataRoot);
            _selectedWorkshopCampaignKey = key;
            return _selectedWorkshopCampaign;
        }
        catch (Exception exception)
        {
            _workshopStatus = $"Unable to load campaign '{info.Id}': {exception.Message}";
            return null;
        }
    }

    private void InvalidateWorkshopCache()
    {
        _selectedWorkshopCampaign = null;
        _selectedWorkshopCampaignKey = string.Empty;
    }

    private IReadOnlyList<WorkshopMissionItem> GetWorkshopMissionItems(CustomCampaignInfo info)
    {
        var loaded = GetSelectedWorkshopCampaign();
        if (loaded is null || !string.Equals(loaded.Id, info.Id, StringComparison.Ordinal))
        {
            return info.MissionIds
                .Select(id => new WorkshopMissionItem(id, id, true, false))
                .ToArray();
        }

        var progress = LoadCustomCampaignProgress(info.Id);
        var items = new List<WorkshopMissionItem>();
        foreach (var mission in loaded.Catalog.Missions)
        {
            items.Add(new WorkshopMissionItem(
                mission.Id,
                mission.Name,
                progress.IsUnlocked(loaded.Catalog, mission.Id),
                progress.IsCompleted(mission.Id)));
        }

        return items;
    }

    private IReadOnlyList<string> GetWorkshopCodexTitles(CustomCampaignInfo info)
    {
        var loaded = GetSelectedWorkshopCampaign();
        if (loaded is null || !string.Equals(loaded.Id, info.Id, StringComparison.Ordinal))
        {
            return Array.Empty<string>();
        }

        return loaded.CodexEntries
            .Select(entry => loaded.Localization.Resolve(
                CampaignLocalization.CodexTitleKey(entry.Id),
                entry.Title))
            .ToArray();
    }

    private bool ImportWorkshopPack(string packPath)
    {
        if (_library is null || _table is null)
        {
            _workshopStatus = "Import rejected: match catalog is unavailable.";
            _campaignHubView?.SetWorkshopStatus(_workshopStatus);
            return false;
        }

        var outcome = CampaignWorkshop.TryImport(
            packPath,
            _workshopInstallRoot,
            _dataRoot,
            _library.Catalog,
            _table,
            _customCampaignLocale);
        if (!outcome.Ok || outcome.Campaign is null)
        {
            var detail = outcome.Error ?? "unknown validation error";
            if (outcome.MapIssues.Count > 0)
            {
                detail += " " + string.Join("; ", outcome.MapIssues.Take(3).Select(issue => $"{issue.Code}: {issue.Message}"));
            }

            _workshopStatus = $"IMPORT REJECTED — {detail}";
            _campaignHubView?.SetWorkshopStatus(_workshopStatus);
            return false;
        }

        _workshopStatus =
            $"IMPORT OK — {outcome.Campaign.Title} v{outcome.Campaign.Version} · CampaignPackArchive sandbox validation passed · " +
            $"MapValidator passed · {outcome.Campaign.MissionCount} missions · locales: {string.Join("/", outcome.Campaign.Locales)}";
        _selectedCustomCampaignId = outcome.Campaign.Id;
        _selectedWorkshopCampaign = null;
        _selectedWorkshopCampaignKey = string.Empty;
        RefreshWorkshopCampaigns();
        _campaignHubView?.SetWorkshopStatus(_workshopStatus);
        _campaignHubView?.Refresh();
        return true;
    }

    private void OpenWorkshopImportDialog()
    {
        if (DisplayServer.GetName() == "headless")
        {
            ImportWorkshopPack(SampleWorkshopPackPath());
            return;
        }

        var dialog = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            Title = "Import .vccamp Campaign Pack",
            Filters = new[] { "*.vccamp ; Vibecraft Campaign Pack" }
        };
        AddChild(dialog);
        dialog.FileSelected += path =>
        {
            ImportWorkshopPack(path);
            dialog.QueueFree();
        };
        dialog.Canceled += () => dialog.QueueFree();
        dialog.PopupCentered(new Vector2I(900, 600));
    }

    private string SampleWorkshopPackPath() =>
        Path.Combine(_dataRoot, "campaigns", "samples", "hearthline_margin_tale.vccamp");

    private void LaunchCustomWorkshopMission(string campaignId, string missionId)
    {
        if (_library is null)
        {
            return;
        }

        if (_workshopCampaigns.Count == 0)
        {
            RefreshWorkshopCampaigns();
        }

        var info = _workshopCampaigns.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, campaignId, StringComparison.Ordinal));
        if (info is null)
        {
            return;
        }

        _selectedCustomCampaignId = campaignId;
        _selectedWorkshopCampaign = null;
        _selectedWorkshopCampaignKey = string.Empty;
        var loaded = GetSelectedWorkshopCampaign();
        if (loaded is null)
        {
            return;
        }

        var missionIndex = FindMissionIndexInCatalog(loaded.Catalog, missionId);
        if (missionIndex < 0)
        {
            return;
        }

        _activeMissionIsCustom = false;
        _activeCustomCampaign = null;
        _activeCustomProgress = null;
        _activeCustomProgressPath = string.Empty;
        StartCustomCampaignMission(loaded, missionIndex);
    }

    private void ConfigureCampaignHubExtras()
    {
        _campaignHubView?.ConfigureExtras(new CampaignHubExtras(
            OpenCommandDeck: index => OpenCommandDeck(index),
            GetCustomCampaigns: () =>
            {
                RefreshWorkshopCampaigns();
                return _workshopCampaigns;
            },
            ImportCampaignPack: OpenWorkshopImportDialog,
            GetSelectedCustomCampaignId: () => _selectedCustomCampaignId,
            SelectCustomCampaign: id =>
            {
                _selectedCustomCampaignId = id;
                InvalidateWorkshopCache();
            },
            GetCustomLocale: _ => _customCampaignLocale,
            SetCustomLocale: (_, locale) =>
            {
                _customCampaignLocale = string.IsNullOrWhiteSpace(locale) ? "en" : locale.Trim().ToLowerInvariant();
                InvalidateWorkshopCache();
            },
            GetCustomMissions: GetWorkshopMissionItems,
            LaunchCustomMission: LaunchCustomWorkshopMission,
            GetCustomCodexTitles: GetWorkshopCodexTitles));
    }

    // ------------------------------------------------------------------
    // Command Deck
    // ------------------------------------------------------------------

    private void ConfigureCommandDeckView(UiPalette palette)
    {
        if (_commandDeckView is null || _campaignCatalog is null)
        {
            return;
        }

        ConfigureCommandDeckContext(palette, _campaignCatalog, _campaignProgress ?? new CampaignProgress(), null);
    }

    private void ConfigureCommandDeckContext(
        UiPalette palette,
        CampaignCatalog catalog,
        CampaignProgress progress,
        LoadedCustomCampaign? customCampaign)
    {
        if (_commandDeckView is null || _matchCatalogOrNull() is null)
        {
            return;
        }

        _commandDeckCatalog = catalog;
        _commandDeckProgress = progress;
        _commandDeckProgressPath = customCampaign is null
            ? _campaignProgressPath
            : CustomCampaignProgressPath(customCampaign.Id);
        _commandDeckIsCustom = customCampaign is not null;
        _commandDeckCustomCampaign = customCampaign;
        var matchCatalog = _library?.Catalog ?? _matchCatalogOrNull()!;
        _commandDeckView.DebugUnlockTrials = _debugUnlockTrials;
        _commandDeckView.Configure(
            palette,
            _gameFonts,
            _assetsRoot,
            catalog,
            matchCatalog,
            () => _commandDeckProgress ?? new CampaignProgress(),
            () => _commandDeckMissionIndex,
            index =>
            {
                if (_commandDeckIsCustom && _commandDeckCustomCampaign is not null)
                {
                    StartCustomCampaignMission(_commandDeckCustomCampaign, index);
                }
                else
                {
                    StartCampaignMission(index);
                }
            },
            CloseCommandDeck,
            id =>
            {
                if (string.Equals(id, "__default__", StringComparison.Ordinal))
                {
                    return GetEnvironmentTexture("keyart_bg_hearthline_default");
                }

                return GetEnvironmentTexture(id);
            },
            id => GetPortraitTexture(id) ?? TryGetCustomPortraitTexture(_commandDeckCustomCampaign ?? _activeCustomCampaign, id),
            MarkIntermissionSeen,
            SelectCampaignDoctrineOption,
            id => _activeTrialIds.Contains(id),
            (id, active) =>
            {
                if (active)
                {
                    _activeTrialIds.Add(id);
                }
                else
                {
                    _activeTrialIds.Remove(id);
                }
            },
            () => _invertedRegisterRace,
            race =>
            {
                var normalized = (race ?? string.Empty).Trim().ToLowerInvariant();
                _invertedRegisterRace = CuratorsTrialRuntime.CanonicalRaceOrder.Contains(normalized, StringComparer.Ordinal)
                    ? normalized
                    : string.Empty;
            },
            null,
            () => customCampaign?.Localization);
    }

    private MatchCatalog? _matchCatalogOrNull() => _library?.Catalog;

    private void OpenCommandDeck(int missionIndex)
    {
        if (_campaignCatalog is null || _library is null || _campaignCatalog.Missions.Count == 0)
        {
            return;
        }

        _commandDeckMissionIndex = Math.Clamp(missionIndex, 0, _campaignCatalog.Missions.Count - 1);
        _selectedCampaignIndex = _commandDeckMissionIndex;
        ConfigureCommandDeckContext(
            UiPalette.Create(_highContrast),
            _campaignCatalog,
            _campaignProgress ?? new CampaignProgress(),
            null);
        _screen = ScreenMode.CommandDeck;
        _world?.SetWorldVisible(false);
        _audio?.PlaySfx("ui_open");
        _audio?.PlayMusic("campaign");
        _commandDeckView?.Refresh();
        UpdateScreenViews();
        GetWindow().Title = "Vibecraft - Command Deck";
        RequestRedraw();
    }

    private void OpenCommandDeckForCustom(LoadedCustomCampaign campaign, CampaignProgress progress, int missionIndex)
    {
        if (_campaignCatalog is null || _library is null)
        {
            return;
        }

        _commandDeckMissionIndex = Math.Clamp(missionIndex, 0, campaign.Catalog.Missions.Count - 1);
        ConfigureCommandDeckContext(
            UiPalette.Create(_highContrast),
            campaign.Catalog,
            progress,
            campaign);
        _screen = ScreenMode.CommandDeck;
        _world?.SetWorldVisible(false);
        _audio?.PlaySfx("ui_open");
        _commandDeckView?.Refresh();
        UpdateScreenViews();
        GetWindow().Title = "Vibecraft - Command Deck";
        RequestRedraw();
    }

    private void OpenCommandDeckFromResults()
    {
        var wasCustom = _activeMissionIsCustom;
        var custom = _activeCustomCampaign;
        var customProgress = _activeCustomProgress;
        var missionId = _activeCampaignMission?.Id ?? _campaignState?.Mission.Id;
        var mission = _activeCampaignMission ?? _campaignState?.Mission;
        var builtInIndex = wasCustom ? -1 : FindCampaignMissionIndex(missionId);
        if (mission is not null && !wasCustom)
        {
            _campaignGroupId = mission.EffectiveGroupId;
            if (builtInIndex >= 0)
            {
                _selectedCampaignIndex = builtInIndex;
            }
        }

        var customIndex = wasCustom ? FindMissionIndexInCatalog(custom?.Catalog, missionId) : -1;
        ClearActiveBattleForNavigation();
        _audio?.PlaySfx("ui_open");
        if (wasCustom && custom is not null)
        {
            OpenCommandDeckForCustom(custom, customProgress ?? LoadCustomCampaignProgress(custom.Id), Math.Max(0, customIndex));
        }
        else
        {
            OpenCommandDeck(Math.Max(0, builtInIndex >= 0 ? builtInIndex : _selectedCampaignIndex));
        }
    }

    private void CloseCommandDeck()
    {
        var wasCustom = _commandDeckIsCustom;
        var customId = _commandDeckCustomCampaign?.Id ?? _selectedCustomCampaignId;
        _commandDeckIsCustom = false;
        _commandDeckCustomCampaign = null;
        _commandDeckCatalog = _campaignCatalog;
        _commandDeckProgress = _campaignProgress;
        _commandDeckProgressPath = _campaignProgressPath;
        _audio?.PlaySfx("ui_close");
        OpenCampaignHub();
        if (wasCustom && !string.IsNullOrWhiteSpace(customId))
        {
            _selectedCustomCampaignId = customId;
            _campaignHubView?.SetActiveTab("workshop");
        }
        else
        {
            _campaignHubView?.SetActiveTab("campaign");
        }
    }

    private void LaunchFromCommandDeck()
    {
        if (_commandDeckIsCustom && _commandDeckCustomCampaign is not null)
        {
            _audio?.PlaySfx("confirm");
            StartCustomCampaignMission(_commandDeckCustomCampaign, _commandDeckMissionIndex);
        }
        else
        {
            _audio?.PlaySfx("confirm");
            StartCampaignMission(_commandDeckMissionIndex);
        }
    }

    private void MarkIntermissionSeen(string intermissionId)
    {
        var progress = _commandDeckProgress;
        if (progress is null || string.IsNullOrWhiteSpace(intermissionId))
        {
            return;
        }

        if (!progress.SeenIntermissions.Add(intermissionId))
        {
            return;
        }

        SaveCommandDeckProgress();
    }

    private void SelectCampaignDoctrineOption(string raceId, string optionId)
    {
        var progress = _commandDeckProgress;
        var catalog = _commandDeckCatalog;
        if (progress is null || catalog is null || string.IsNullOrWhiteSpace(raceId) || string.IsNullOrWhiteSpace(optionId))
        {
            return;
        }

        CampaignDoctrineDefinition? doctrine = null;
        foreach (var candidate in catalog.Doctrines.Count > 0
                     ? catalog.Doctrines
                     : CampaignDoctrineModifiers.BuiltInDoctrines)
        {
            if (candidate.FindOption(optionId) is not null)
            {
                doctrine = candidate;
                break;
            }
        }

        if (doctrine is null)
        {
            return;
        }

        var existing = progress.SelectedDoctrines.TryGetValue(raceId, out var selected)
            ? selected.ToList()
            : new List<string>();
        existing.RemoveAll(id => doctrine.FindOption(id) is not null);
        existing.Add(optionId);
        progress.SelectedDoctrines[raceId] = existing.ToArray();
        SaveCommandDeckProgress();
    }

    private void SaveCommandDeckProgress()
    {
        if (_commandDeckProgress is null || string.IsNullOrWhiteSpace(_commandDeckProgressPath))
        {
            return;
        }

        try
        {
            CampaignProgressStore.Save(_commandDeckProgressPath, _commandDeckProgress);
        }
        catch
        {
            // Progress persistence must never break UI interaction.
        }
    }

    // ------------------------------------------------------------------
    // Codex campaign upgrades
    // ------------------------------------------------------------------

    private string? BuildCodexUnlockBadge(TechTreeEntry entry)
    {
        if (_campaignCatalog is null || _library is null)
        {
            return null;
        }

        if (entry.Kind is not (TechTreeEntryKind.Unit or TechTreeEntryKind.Building or TechTreeEntryKind.Upgrade or TechTreeEntryKind.Addon))
        {
            return null;
        }

        foreach (var mission in _campaignCatalog.Missions)
        {
            MatchScenario scenario;
            try
            {
                scenario = _library.GetScenario(mission.ScenarioId);
            }
            catch (KeyNotFoundException)
            {
                continue;
            }

            var slot = scenario.PlayerSlots.OrderBy(candidate => candidate.Slot).FirstOrDefault(candidate => candidate.Slot == 0)
                       ?? scenario.PlayerSlots.OrderBy(candidate => candidate.Slot).FirstOrDefault();
            var roster = slot?.Roster;
            if (roster is null)
            {
                continue;
            }

            var contains = entry.Kind switch
            {
                TechTreeEntryKind.Unit => (roster.Units ?? Array.Empty<string>()).Contains(entry.Id, StringComparer.Ordinal),
                TechTreeEntryKind.Building => (roster.Buildings ?? Array.Empty<string>()).Contains(entry.Id, StringComparer.Ordinal),
                TechTreeEntryKind.Upgrade => (roster.Upgrades ?? Array.Empty<string>()).Contains(entry.Id, StringComparer.Ordinal),
                TechTreeEntryKind.Addon => (roster.Addons ?? Array.Empty<string>()).Contains(entry.Id, StringComparer.Ordinal),
                _ => false
            };
            if (contains)
            {
                return $"Unlocked in Mission {mission.Id} — {mission.Name}";
            }
        }

        var raceMission = _campaignCatalog.Missions.FirstOrDefault(mission =>
            string.Equals(mission.RaceId, entry.RaceId, StringComparison.Ordinal));
        return raceMission is null
            ? null
            : $"Campaign roster — {raceMission.Id} onward";
    }

    private void AppendLedgerNotesForEntry(TechTreeEntry entry, List<string> notes)
    {
        if (_campaignCatalog is null)
        {
            return;
        }

        var progress = _activeMissionIsCustom && _activeCustomProgress is not null
            ? _activeCustomProgress
            : _campaignProgress;
        if (progress is null)
        {
            return;
        }

        foreach (var pair in progress.LedgerFlags
                     .Where(pair => pair.Key.StartsWith(entry.RaceId + ".", StringComparison.Ordinal) ||
                                    pair.Key.StartsWith("campaign.", StringComparison.Ordinal))
                     .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                     .Take(6))
        {
            notes.Add($"Ledger choice: {pair.Key} = {pair.Value}");
        }

        foreach (var mission in _campaignCatalog.GetMissionsForGroup(entry.RaceId))
        {
            if (!progress.IsCompleted(mission.Id))
            {
                continue;
            }

            var outcomeId = progress.GetOutcome(mission.Id);
            if (outcomeId is null)
            {
                continue;
            }

            var outcome = mission.FindOutcome(outcomeId);
            notes.Add(outcome is null
                ? $"Recorded outcome: {mission.Id} → {outcomeId}"
                : $"Recorded outcome: {mission.Name} → {outcome.Name}");
            if (notes.Count >= 8)
            {
                break;
            }
        }
    }

    private IReadOnlyList<CodexCustomLoreEntry> BuildActiveCustomLoreForEntry(TechTreeEntry entry)
    {
        var custom = _activeCustomCampaign;
        if (custom is null || custom.CodexEntries.Count == 0)
        {
            return Array.Empty<CodexCustomLoreEntry>();
        }

        return custom.CodexEntries
            .Where(item => string.IsNullOrWhiteSpace(item.RaceId) ||
                           string.Equals(item.RaceId, entry.RaceId, StringComparison.Ordinal))
            .Select(item => new CodexCustomLoreEntry(
                item.Id,
                custom.Localization.Resolve(CampaignLocalization.CodexTitleKey(item.Id), item.Title),
                item.Kind,
                custom.Localization.Resolve(CampaignLocalization.CodexBodyKey(item.Id), item.Body),
                item.PortraitId,
                item.RaceId))
            .ToArray();
    }

    private IReadOnlyList<string> BuildCodexLedgerNotes(TechTreeEntry entry)
    {
        var notes = new List<string>();
        AppendLedgerNotesForEntry(entry, notes);
        return notes;
    }

    private IReadOnlyList<CodexCustomLoreEntry> BuildActiveCustomCodexLore(TechTreeEntry entry) =>
        BuildActiveCustomLoreForEntry(entry);

    private CodexCampaignChronicleState BuildCodexCampaignChronicleState()
    {
        var builtInCatalog = _campaignCatalog;
        var progress = _campaignProgress ?? new CampaignProgress();
        var custom = _activeCustomCampaign;
        var eventCatalog = custom is { Catalog.HingeEvents.Count: > 0 }
            ? custom.Catalog
            : builtInCatalog;
        var missionLookupCatalog = eventCatalog ?? builtInCatalog;
        var events = new List<CodexChronicleEvent>();
        if (eventCatalog is not null)
        {
            foreach (var hinge in eventCatalog.HingeEvents)
            {
                var perspectives = new List<CodexChroniclePerspective>();
                foreach (var perspective in hinge.Perspectives ?? Array.Empty<HingeEventPerspective>())
                {
                    var mission = missionLookupCatalog?.Missions.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, perspective.MissionId, StringComparison.Ordinal));
                    var completed = progress.IsCompleted(perspective.MissionId);
                    var unlocked = missionLookupCatalog is not null &&
                                   missionLookupCatalog.Missions.Any(candidate =>
                                       string.Equals(candidate.Id, perspective.MissionId, StringComparison.Ordinal)) &&
                                   progress.IsUnlocked(missionLookupCatalog, perspective.MissionId);
                    string? ledgerNote = null;
                    if (completed)
                    {
                        var outcomeId = progress.GetOutcome(perspective.MissionId);
                        var outcome = outcomeId is null ? null : mission?.FindOutcome(outcomeId);
                        ledgerNote = outcome is not null
                            ? $"Ledger: {outcome.Name}"
                            : "Ledger: witnessed";
                    }

                    perspectives.Add(new CodexChroniclePerspective(
                        perspective.MissionId,
                        mission?.Name ?? perspective.MissionId,
                        perspective.Race,
                        perspective.Label ?? string.Empty,
                        unlocked,
                        completed,
                        ledgerNote,
                        $"campaign.completed.{perspective.MissionId}"));
                }

                events.Add(new CodexChronicleEvent(
                    hinge.Id,
                    hinge.Name,
                    hinge.Description ?? string.Empty,
                    hinge.SharedAnchors ?? Array.Empty<string>(),
                    perspectives));
            }
        }

        var ledgerChoices = new List<CodexLedgerChoice>();
        foreach (var pair in progress.LedgerFlags.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            ledgerChoices.Add(new CodexLedgerChoice(pair.Key, pair.Value, "Hearthline Ledger"));
        }

        if (builtInCatalog is not null)
        {
            foreach (var mission in builtInCatalog.Missions.OrderBy(mission => mission.Id, StringComparer.Ordinal))
            {
                if (!progress.IsCompleted(mission.Id))
                {
                    continue;
                }

                var outcomeId = progress.GetOutcome(mission.Id);
                if (outcomeId is null)
                {
                    continue;
                }

                var outcome = mission.FindOutcome(outcomeId);
                ledgerChoices.Add(new CodexLedgerChoice(
                    $"mission.{mission.Id}.outcome",
                    1,
                    outcome is not null ? $"{mission.Name} → {outcome.Name}" : $"{mission.Id} → {outcomeId}"));
            }
        }

        var customEntries = custom is null
            ? Array.Empty<CodexCustomLoreEntry>()
            : custom.CodexEntries
                .Select(entry => new CodexCustomLoreEntry(
                    entry.Id,
                    custom.Localization.Resolve(CampaignLocalization.CodexTitleKey(entry.Id), entry.Title),
                    entry.Kind,
                    custom.Localization.Resolve(CampaignLocalization.CodexBodyKey(entry.Id), entry.Body),
                    entry.PortraitId,
                    entry.RaceId))
                .ToArray();
        var customActive = custom is not null;
        var title = customActive
            ? $"{custom!.Catalog.Title} — Custom Campaign Chronicle"
            : builtInCatalog?.Title ?? "The Hearthline";
        var summary = customActive
            ? $"Custom campaign active: {custom!.Catalog.Title} · {custom.CodexEntries.Count} custom codex entries · " +
              $"isolated progress: campaign_progress_{custom.Id}.json"
            : $"Built-in campaign · {events.Count} canonical Hinge Events · {ledgerChoices.Count} ledger records · " +
              $"{progress.CompletedTrials.Count} Curator's Trials cleared";
        return new CodexCampaignChronicleState(
            title,
            summary,
            events,
            ledgerChoices,
            customEntries,
            progress.CompletedTrials.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            customActive,
            customActive ? custom!.Catalog.Title : null);
    }

    private Texture2D? TryGetCustomPortraitTexture(LoadedCustomCampaign? campaign, string portraitId)
    {
        if (campaign is null || string.IsNullOrWhiteSpace(portraitId))
        {
            return null;
        }

        var key = campaign.Id + ":" + portraitId;
        if (_customPortraitTextures.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var lookupId = portraitId;
        if (!campaign.Portraits.TryGetValue(lookupId, out var bytes))
        {
            var normalized = portraitId.Replace('-', '_');
            if (!campaign.Portraits.TryGetValue(normalized, out bytes))
            {
                _customPortraitTextures[key] = null;
                return null;
            }
        }

        Texture2D? texture = null;
        try
        {
            var image = new Image();
            var error = image.LoadPngFromBuffer(bytes);
            if (error == Error.Ok && !image.IsEmpty())
            {
                texture = ImageTexture.CreateFromImage(image);
            }
        }
        catch
        {
            texture = null;
        }

        _customPortraitTextures[key] = texture;
        return texture;
    }

    // ------------------------------------------------------------------
    // --verify-living-hearthline headless selftest
    // ------------------------------------------------------------------

    private void RunLivingHearthlineSelfTest()
    {
        if (_campaignCatalog is null || _library is null || _commandDeckView is null || _campaignHubView is null)
        {
            GD.Print("Vibecraft living hearthline selftest: FAILED views or catalog unavailable");
            return;
        }

        var failures = new List<string>();
        var savedProgress = _campaignProgress;
        var savedProgressPath = _campaignProgressPath;
        var savedSelection = _selectedCampaignIndex;
        var savedGroup = _campaignGroupId;
        var savedTrials = _activeTrialIds.ToArray();
        var savedInverted = _invertedRegisterRace;
        var savedSelectedCustom = _selectedCustomCampaignId;
        var savedLocale = _customCampaignLocale;
        var savedDebugUnlock = _debugUnlockTrials;
        var savedCustomCampaign = _activeCustomCampaign;
        var savedCustomProgress = _activeCustomProgress;
        var savedCustomProgressPath = _activeCustomProgressPath;
        var savedCustomFlag = _activeMissionIsCustom;
        var tempProgressPath = Path.Combine(Path.GetTempPath(), $"vibecraft_campaign_progress_selftest_{Guid.NewGuid():N}.json");
        var progress = new CampaignProgress();
        foreach (var race in new[] { "earthans", "choir", "rorgh", "unwritten" })
        {
            foreach (var suffix in new[] { "00", "01", "02", "05a", "06" })
            {
                progress.MarkCompleted($"{race}.{suffix}");
                progress.MissionMastery[$"{race}.{suffix}"] = new MissionMasteryRecord(Ideal: true);
            }

            progress.RecordOutcome($"{race}.04", "fallback");
        }

        progress.SetLedgerFlag("earthans.grove_spared", 1);
        progress.SetLedgerFlag("choir.consent_pact", 2);
        progress.SetLedgerFlag("rorgh.first_refusal_honored", 2);
        progress.SetLedgerFlag("unwritten.actual_people_saved", 1);
        progress.CompletedTrials.Add("speed_of_the_hearth");

        var commandDeckRacesOk = 0;
        var commandDeckKeyartOk = true;
        var commandDeckPreviewOk = true;
        var commandDeckCastOk = true;
        var commandDeckConversationOk = true;
        var commandDeckDoctrineOk = true;
        var doctrinePersistenceOk = true;
        var hingeOk = false;
        var echoInjectionOk = false;
        var trialsOk = false;
        var workshopOk = false;
        var localizationOk = false;
        var isolatedProgressOk = false;
        var customVictoryOk = false;
        var returnBuiltInOk = false;
        string hingeSummary = "none";
        string workshopSummary = "none";
        string trialsSummary = "none";
        var importedCampaignId = string.Empty;
        try
        {
            _campaignProgress = progress;
            _campaignProgressPath = tempProgressPath;
            _debugUnlockTrials = false;
            _activeTrialIds.Clear();
            _invertedRegisterRace = string.Empty;
            CampaignProgressStore.Save(tempProgressPath, progress);

            foreach (var race in new[] { "earthans", "choir", "rorgh", "unwritten" })
            {
                var missionIndex = FindCampaignMissionIndex($"{race}.01");
                if (missionIndex < 0)
                {
                    failures.Add($"command deck missing mission {race}.01");
                    continue;
                }

                _selectedCampaignIndex = missionIndex;
                OpenCommandDeck(missionIndex);
                var raceOk = _screen == ScreenMode.CommandDeck &&
                             _commandDeckView.Visible &&
                             _commandDeckView.CurrentRaceId == race &&
                             !string.IsNullOrWhiteSpace(_commandDeckView.CurrentDeckTitle) &&
                             _commandDeckView.ButtonCount > 0 &&
                             _commandDeckView.LaunchLabel.StartsWith("LAUNCH NEXT MISSION", StringComparison.Ordinal);
                if (raceOk)
                {
                    commandDeckRacesOk++;
                }
                else
                {
                    failures.Add($"command deck render {race}");
                }

                commandDeckKeyartOk &= _commandDeckView.HasKeyart &&
                                       GetEnvironmentTexture($"keyart_bg_{race}") is not null;
                commandDeckPreviewOk &= _commandDeckView.ModelPreviewVisible &&
                                        !string.IsNullOrWhiteSpace(_commandDeckView.PreviewedModelId);
                commandDeckCastOk &= _commandDeckView.CastCardCount == 3;
                commandDeckConversationOk &= _commandDeckView.AvailableIntermissionsCount > 0 &&
                                             _commandDeckView.ConversationLineCount > 0 &&
                                             !string.IsNullOrWhiteSpace(_commandDeckView.LastOpenedConversationId) &&
                                             progress.SeenIntermissions.Contains(_commandDeckView.LastOpenedConversationId);
                commandDeckDoctrineOk &= _commandDeckView.DoctrineOptionsRendered == 6;

                // Exercise a cast click + intermission mark-seen path.
                var beforeSeen = progress.SeenIntermissions.Count;
                _commandDeckView.SelectCastForTest(race == "earthans" ? "archivist_ye" : race == "choir" ? "sable_of_nine_flights" :
                    race == "rorgh" ? "the_first_voice" : "quill");
                commandDeckConversationOk &= progress.SeenIntermissions.Count >= beforeSeen;

                // Doctrine selection + re-spec persistence.
                var definitions = _campaignCatalog.Doctrines
                    .Where(doctrine => string.Equals(doctrine.RaceId, race, StringComparison.Ordinal))
                    .OrderBy(doctrine => doctrine.Tier)
                    .ThenBy(doctrine => doctrine.Id, StringComparer.Ordinal)
                    .ToArray();
                if (definitions.Length == 0)
                {
                    definitions = CampaignDoctrineModifiers.GetBuiltInDoctrines(race).ToArray();
                }

                var firstOption = definitions[0].OptionList[0];
                var secondOption = definitions[0].OptionList[1];
                SelectCampaignDoctrineOption(race, firstOption.Id);
                _commandDeckView.Refresh();
                var selectedFirst = progress.SelectedDoctrines.TryGetValue(race, out var selectedAfterFirst) &&
                                    selectedAfterFirst.Contains(firstOption.Id) &&
                                    _commandDeckView.SelectedDoctrineCount >= 1;
                SelectCampaignDoctrineOption(race, secondOption.Id);
                _commandDeckView.Refresh();
                var savedReload = CampaignProgressStore.Load(tempProgressPath);
                var selectedSecond = progress.SelectedDoctrines.TryGetValue(race, out var selectedAfterSecond) &&
                                     selectedAfterSecond.Contains(secondOption.Id) &&
                                     !selectedAfterSecond.Contains(firstOption.Id) &&
                                     savedReload.SelectedDoctrines.TryGetValue(race, out var savedOptions) &&
                                     savedOptions.Contains(secondOption.Id);
                doctrinePersistenceOk &= selectedFirst && selectedSecond;
            }

            // Hinge Chronicle 4-column view.
            OpenCampaignHub();
            _campaignHubView.SetActiveTab("hinge");
            hingeSummary = $"events={_campaignHubView.HingeEventsRendered} columns={_campaignHubView.HingeColumnHeaders} " +
                           $"buttons={_campaignHubView.HingePerspectiveButtonCount} echoFlags={_campaignHubView.HingeEchoFlagCount}";
            var expectedHingeTitles = _campaignCatalog.HingeEvents.Select(hinge => hinge.Name).ToArray();
            hingeOk = _campaignHubView.ActiveTabName == "hinge" &&
                      _campaignHubView.HingeEventsRendered == 4 &&
                      _campaignHubView.HingeEventTitles.SequenceEqual(expectedHingeTitles) &&
                      _campaignHubView.HingeColumnHeaders.Contains("Earthans", StringComparison.Ordinal) &&
                      _campaignHubView.HingeColumnHeaders.Contains("Choir", StringComparison.Ordinal) &&
                      _campaignHubView.HingeColumnHeaders.Contains("Rorgh", StringComparison.Ordinal) &&
                      _campaignHubView.HingeColumnHeaders.Contains("Unwritten", StringComparison.Ordinal) &&
                      _campaignHubView.HingePerspectiveButtonCount >= 4 &&
                      _campaignHubView.HingeEchoFlagCount >= 4;

            // Perspective Echo flag injection when launching a Hinge mission.
            var echoMissionIndex = FindCampaignMissionIndex("choir.01");
            if (echoMissionIndex >= 0)
            {
                StartCampaignMission(echoMissionIndex, allowLocked: true);
                var flags = _match?.InitialLedgerFlags;
                echoInjectionOk = _match is not null && flags is not null &&
                                  flags.TryGetValue("campaign.completed.earthans.01", out var completedFlag) &&
                                  completedFlag == 1 &&
                                  flags.TryGetValue("campaign.completed.earthans.06", out var completedFlag2) &&
                                  completedFlag2 == 1;
                if (!echoInjectionOk)
                {
                    failures.Add("perspective echo injection missing from campaign launch");
                }

                ClearActiveBattleForNavigation();
                OpenCampaignHub();
            }
            else
            {
                failures.Add("hinge mission choir.01 missing");
            }

            // Curator's Trials toggle + launch.
            var trialMissionIndex = FindCampaignMissionIndex("earthans.02");
            if (trialMissionIndex >= 0)
            {
                OpenCommandDeck(trialMissionIndex);
                var unlocked = _commandDeckView.TrialsUnlocked && _commandDeckView.TrialToggleCount == 4;
                _commandDeckView.ToggleTrialForTest(CuratorsTrialRuntime.AcceleratingQuietId);
                _commandDeckView.SelectInvertedRaceForTest("choir");
                var toggled = _activeTrialIds.Contains(CuratorsTrialRuntime.AcceleratingQuietId) &&
                              _commandDeckView.ActiveTrialCount == 1 &&
                              _commandDeckView.InvertedRegisterRace == "choir";
                LaunchFromCommandDeck();
                var launched = _screen == ScreenMode.Battle &&
                               _match is not null &&
                               _match.IsTrialActive(CuratorsTrialRuntime.AcceleratingQuietId) &&
                               _match.DynamicWorld.QuietZones.Count >= 3;
                trialsOk = unlocked && toggled && launched;
                trialsSummary = $"unlocked={unlocked} toggled={toggled} launched={launched}";
                if (!trialsOk)
                {
                    failures.Add($"curator's trials flow failed ({trialsSummary})");
                }

                ClearActiveBattleForNavigation();
                _activeTrialIds.Clear();
                _invertedRegisterRace = string.Empty;
                OpenCampaignHub();
            }
            else
            {
                failures.Add("trial mission earthans.02 missing");
            }

            // Margin Workshop import + localization + isolated custom progress + victory + clean return.
            var builtInCompletedBefore = _campaignProgress.CompletedMissionIds.Count;
            var imported = ImportWorkshopPack(SampleWorkshopPackPath());
            importedCampaignId = "hearthline_margin_tale";
            var discovered = _workshopCampaigns.Any(info =>
                string.Equals(info.Id, importedCampaignId, StringComparison.Ordinal));
            _selectedCustomCampaignId = importedCampaignId;
            _customCampaignLocale = "es";
            InvalidateWorkshopCache();
            _campaignHubView.SetActiveTab("workshop");
            _campaignHubView.Refresh();
            var workshopViewOk = _screen == ScreenMode.Campaign &&
                                 _campaignHubView.ActiveTabName == "workshop" &&
                                 _campaignHubView.WorkshopCampaignCount >= 1 &&
                                 _campaignHubView.SelectedWorkshopCampaignId == importedCampaignId &&
                                 _campaignHubView.WorkshopLocaleCount >= 3 &&
                                 _campaignHubView.WorkshopMissionCount == 2;
            var loadedSpanish = GetSelectedWorkshopCampaign();
            var spanishTitle = loadedSpanish?.Catalog.GetMission("hearthline_margin.01").Name ?? "none";
            localizationOk = loadedSpanish is not null &&
                             spanishTitle == "Un Borrador de Amanecer" &&
                             loadedSpanish.CodexEntries.Count == 2 &&
                             loadedSpanish.Portraits.ContainsKey("margin_ilse");
            _customCampaignLocale = "pt";
            InvalidateWorkshopCache();
            _campaignHubView.Refresh();
            var loadedPortuguese = GetSelectedWorkshopCampaign();
            localizationOk &= loadedPortuguese is not null &&
                               loadedPortuguese.Catalog.GetMission("hearthline_margin.01").Name == "Um Rascunho de Manhã" &&
                               loadedPortuguese.Localization.Resolve(
                                   CampaignLocalization.CodexTitleKey("margin.menders"), "fallback") == "Os Mantenedores da Margem";
            _customCampaignLocale = "es";
            InvalidateWorkshopCache();
            var customProgressPath = CustomCampaignProgressPath(importedCampaignId);
            isolatedProgressOk = !string.Equals(Path.GetFullPath(customProgressPath), Path.GetFullPath(_campaignProgressPath), StringComparison.Ordinal) &&
                                 Path.GetFileName(customProgressPath) == "campaign_progress_hearthline_margin_tale.json" &&
                                 builtInCompletedBefore == _campaignProgress.CompletedMissionIds.Count;
            LaunchCustomWorkshopMission(importedCampaignId, "hearthline_margin.01");
            var customStarted = _screen == ScreenMode.Battle &&
                                _activeMissionIsCustom &&
                                _activeCampaignMission?.Id == "hearthline_margin.01" &&
                                _activeCustomCampaign is not null &&
                                _activeCustomProgress is not null;
            var customChronicle = BuildCodexCampaignChronicleState();
            var customCodexOk = customChronicle.CustomCampaignActive &&
                                customChronicle.CustomEntries.Count == 2 &&
                                customChronicle.CustomEntries.Any(entry => entry.Title == "Los Curadores del Margen");
            var guard = 0;
            while (customStarted && _screen == ScreenMode.Battle && guard < 180)
            {
                AdvanceOneTick();
                guard++;
            }

            var customProgressOnDisk = CampaignProgressStore.Load(customProgressPath);
            customVictoryOk = customStarted &&
                              customProgressOnDisk.IsCompleted("hearthline_margin.01") &&
                              !_campaignProgress.IsCompleted("hearthline_margin.01") &&
                              builtInCompletedBefore == _campaignProgress.CompletedMissionIds.Count &&
                              customCodexOk;
            if (_screen == ScreenMode.Results)
            {
                HandleMissionSummaryAction("campaign_menu");
            }
            else
            {
                OpenCampaignHubFromResults();
            }

            _campaignHubView?.SetActiveTab("campaign");
            returnBuiltInOk = _screen == ScreenMode.Campaign &&
                              !_activeMissionIsCustom &&
                              _activeCustomCampaign is null &&
                              _campaignHubView is not null &&
                              _campaignHubView.ActiveTabName == "campaign" &&
                              _campaignCatalog.Missions.Count == 44 &&
                              _campaignProgress.CompletedMissionIds.Count == builtInCompletedBefore;
            workshopOk = imported && discovered && workshopViewOk && isolatedProgressOk && customVictoryOk && returnBuiltInOk;
            workshopSummary = $"imported={imported} discovered={discovered} view={workshopViewOk} " +
                              $"isolated={isolatedProgressOk} localized={localizationOk} customVictory={customVictoryOk} " +
                              $"return={returnBuiltInOk}";
            if (!workshopOk || !localizationOk)
            {
                failures.Add($"margin workshop flow failed ({workshopSummary}, customChronicle={customCodexOk})");
            }

            // Built-in Codex Campaign Chronicle tab renders ledger + hinge data.
            OpenCodexScreen(CodexTab.Campaign, null, null, false, null);
            var codexChronicleOk = _codexView is not null &&
                                   _codexView.Visible &&
                                   _codexView.LastState?.Chronicle is { } chronicle &&
                                   chronicle.Events.Count == 4 &&
                                   chronicle.LedgerChoices.Count > 0 &&
                                   chronicle.Title.Length > 0;
            if (!codexChronicleOk)
            {
                failures.Add("codex campaign chronicle tab");
            }

            var ok = commandDeckRacesOk == 4 && commandDeckKeyartOk && commandDeckPreviewOk &&
                     commandDeckCastOk && commandDeckConversationOk && commandDeckDoctrineOk &&
                     doctrinePersistenceOk && hingeOk && echoInjectionOk && trialsOk &&
                     workshopOk && localizationOk && codexChronicleOk && failures.Count == 0;
            GD.Print(
                $"Vibecraft living hearthline selftest: {(ok ? "ok" : "FAILED")} " +
                $"command_decks={commandDeckRacesOk}/4 keyart={commandDeckKeyartOk} preview3d={commandDeckPreviewOk} " +
                $"cast={commandDeckCastOk} intermissions={commandDeckConversationOk} doctrines={commandDeckDoctrineOk} " +
                $"doctrine_persist={doctrinePersistenceOk} hinge={hingeOk} perspective_echo={echoInjectionOk} " +
                $"trials={trialsOk} workshop={workshopOk} localization={localizationOk} " +
                $"codex_chronicle={codexChronicleOk} failures={failures.Count}");
            if (failures.Count > 0)
            {
                GD.Print("Vibecraft living hearthline failures: " + string.Join(" | ", failures));
            }
        }
        finally
        {
            _campaignProgress = savedProgress;
            _campaignProgressPath = savedProgressPath;
            _selectedCampaignIndex = savedSelection;
            _campaignGroupId = savedGroup;
            _activeTrialIds.Clear();
            foreach (var id in savedTrials)
            {
                _activeTrialIds.Add(id);
            }

            _invertedRegisterRace = savedInverted;
            _selectedCustomCampaignId = savedSelectedCustom;
            _customCampaignLocale = savedLocale;
            _debugUnlockTrials = savedDebugUnlock;
            _activeCustomCampaign = savedCustomCampaign;
            _activeCustomProgress = savedCustomProgress;
            _activeCustomProgressPath = savedCustomProgressPath;
            _activeMissionIsCustom = savedCustomFlag;
            InvalidateWorkshopCache();
            try
            {
                if (File.Exists(tempProgressPath))
                {
                    File.Delete(tempProgressPath);
                }
            }
            catch
            {
                // Temp cleanup is best-effort.
            }

            _commandDeckIsCustom = false;
            _commandDeckCustomCampaign = null;
            _commandDeckCatalog = _campaignCatalog;
            _commandDeckProgress = _campaignProgress;
            _commandDeckProgressPath = _campaignProgressPath;
            if (_campaignHubView is not null)
            {
                _campaignHubView.SetActiveTab("campaign");
            }

            if (_match is null && _library is not null)
            {
                StartDefaultQuickMatch();
            }

            UpdateScreenViews();
            RequestRedraw();
        }
    }
}
