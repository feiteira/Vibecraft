using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;
using Vibecraft.Client.UI;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Replays;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client;

public partial class Main
{
    private sealed record EditorPlaytestOptions(
        CampaignDifficulty Difficulty,
        string? StartSequenceId = null,
        IReadOnlyDictionary<string, int>? LedgerFlags = null,
        CampaignDoctrineModifierSet? Doctrines = null);

    private sealed record EditorShotPreviewOutcome(
        bool Ok,
        string? Path,
        string ShotId,
        float SampleT,
        string Mode,
        float TerrainClearance,
        bool SelfExcluded,
        bool TargetVisible,
        string? Error = null);

    private sealed record EditorShotPreviewPlan(
        CameraShotDefinition Shot,
        bool SelfExcluded,
        bool TargetVisible,
        bool HasKeyframes,
        float DurationTicks,
        string? ExcludedUnitId = null);

    private bool _editorDirectorMode;
    private bool _editorDirectorDragging;
    private Vector3 _editorDirectorPosition;
    private float _editorDirectorYawDeg = 45f;
    private float _editorDirectorPitchDeg = -35f;
    private float _editorDirectorFov = 55f;

    private bool _editorPreviewActive;
    private bool _editorPreviewStatic;
    private string? _editorPreviewShotId;
    private string? _editorPreviewSequenceId;
    private int _editorPreviewSequenceTick;
    private bool _editorPreviewReduceMotion;

    private StoryAtmosphereState? _editorAtmospherePreview;

    private EditorPlaytestDebuggerView? _editorPlaytestDebuggerView;
    private bool _editorPlaytestStoryMode;
    private bool _editorPlaytestDebuggerVisible;
    private float _editorPlaytestSpeed = 1f;
    private CampaignDifficulty _editorPlaytestDifficulty = CampaignDifficulty.Standard;
    private IReadOnlyDictionary<string, int>? _editorPlaytestLedger;
    private CampaignDoctrineModifierSet? _editorPlaytestDoctrines;
    private string? _editorPlaytestStartSequenceId;
    private ReplayRecorder? _editorPlaytestRecorder;
    private readonly List<Dictionary<string, object?>> _editorPlaytestStoryCommands = new();

    public bool EditorDirectorMode => _editorDirectorMode;
    public bool EditorPreviewActive => _editorPreviewActive;
    public float EditorPlaytestSpeed => _editorPlaytestSpeed;

    private void ConfigureStoryStudioIntegration()
    {
        if (_mapEditorView is null)
        {
            return;
        }

        _mapEditorView.OnStoryStudioModeChanged = enabled =>
        {
            if (!enabled)
            {
                StopEditorCameraPreview();
                SetEditorDirectorMode(false);
                _mapEditorView?.SetWorldTool(StoryWorldTool.None);
            }

            _worldOverlayCanvas?.QueueRedraw();
            RequestRedraw();
            ShowEditorStatus(enabled
                ? "Story Studio ON — viewport-first narrative authoring (7 pages, timeline/node graph, F6 Director's Mode)."
                : "Classic Map Editor restored.");
        };
        _mapEditorView.OnDirectorModeChanged = SetEditorDirectorMode;
        _mapEditorView.OnPreviewShotRequested = (shotId, sampleT) => PreviewEditorCameraShot(shotId, sampleT, persistent: true);
        _mapEditorView.OnScrubSplineRequested = (shotId, sampleT) => PreviewEditorCameraShot(shotId, sampleT, persistent: false);
        _mapEditorView.OnPlaySequenceRequested = sequenceId => ApplyEditorSequencePreview(sequenceId, 0, live: true);
        _mapEditorView.OnScrubSequenceRequested = (sequenceId, tick) => ApplyEditorSequencePreview(sequenceId, tick, live: false);
        _mapEditorView.OnStopPreviewRequested = () =>
        {
            StopEditorCameraPreview();
            ShowEditorStatus("Preview stopped — editor camera restored.");
        };
        _mapEditorView.OnDropKeyframeRequested = DropDirectorKeyframe;
        _mapEditorView.OnSnapToUnitHeadRequested = () => SnapDirectorToUnit(unitPov: true);
        _mapEditorView.OnSnapToShoulderRequested = () => SnapDirectorToUnit(unitPov: false);
        _mapEditorView.OnTestDeathFallbackRequested = TestEditorDeathFallback;
        _mapEditorView.OnPreviewAtmosphereRequested = (biome, quiet) => PreviewEditorAtmosphere(biome, quiet);
        _mapEditorView.OnPreviewReduceMotionChanged = value =>
        {
            _editorPreviewReduceMotion = value;
            ApplyEditorPreviewAccessibility();
        };
        _mapEditorView.OnPlayStoryRequested = token => StartEditorPlaytestFromStudio(token, null);
        _mapEditorView.OnPlayFromBeatRequested = sequenceId => StartEditorPlaytestFromStudio("standard", sequenceId);
        _mapEditorView.OnPlayAsDifficultyRequested = token => StartEditorPlaytestFromStudio(token, null);
        _mapEditorView.OnExportBugReplayRequested = ExportEditorPlaytestBugReplay;
        _mapEditorView.OnTogglePlaytestDebuggerRequested = () =>
        {
            _editorPlaytestDebuggerVisible = !_editorPlaytestDebuggerVisible;
            if (_editorPlaytestDebuggerView is not null)
            {
                _editorPlaytestDebuggerView.SetDebuggerVisible(_editorPlaytestDebuggerVisible);
            }
        };
        _mapEditorView.OnCampaignPackExported = path => ShowEditorStatus($"Campaign pack exported: {path}");

        if (_editorPlaytestDebuggerView is null)
        {
            _editorPlaytestDebuggerView = new EditorPlaytestDebuggerView
            {
                ZIndex = 8
            };
            AddChild(_editorPlaytestDebuggerView);
            _editorPlaytestDebuggerView.Configure(UiPalette.Create(_highContrast), _gameFonts);
            _editorPlaytestDebuggerView.OnSpeedRequested = speed =>
            {
                SetEditorPlaytestSpeed(speed);
            };
            _editorPlaytestDebuggerView.OnPauseToggleRequested = () =>
            {
                if (!_isEditorPlaytest || _match is null)
                {
                    return;
                }

                _paused = !_paused;
                ShowStatus(_paused ? "Playtest paused." : "Playtest resumed.", 1.2);
            };
            _editorPlaytestDebuggerView.OnStepRequested = () =>
            {
                if (!_isEditorPlaytest || _match is null)
                {
                    return;
                }

                _paused = true;
                AdvanceOneTick();
                _lastObservation = _match.Observe(_localPlayerId);
                _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
                UpdateEditorPlaytestDebuggerOverlay();
            };
            _editorPlaytestDebuggerView.OnJumpSequenceRequested = PlaytestJumpToSequence;
            _editorPlaytestDebuggerView.OnForceSkipRequested = PlaytestForceSkip;
            _editorPlaytestDebuggerView.OnWitnessToggleRequested = PlaytestToggleWitness;
            _editorPlaytestDebuggerView.OnExportBugRequested = ExportEditorPlaytestBugReplay;
            _editorPlaytestDebuggerView.OnDebuggerVisibilityChanged = visible =>
            {
                _editorPlaytestDebuggerVisible = visible;
            };
        }
    }

    private void StartEditorPlaytestFromStudio(string difficultyToken, string? startSequenceId)
    {
        if (_mapEditorView is null)
        {
            return;
        }

        var difficulty = difficultyToken.Trim().ToLowerInvariant() switch
        {
            "story" => CampaignDifficulty.Story,
            "veteran" => CampaignDifficulty.Veteran,
            "master" => CampaignDifficulty.Master,
            _ => CampaignDifficulty.Standard
        };
        var ledger = _mapEditorView.PlaytestLedgerFlags.Count == 0
            ? null
            : (IReadOnlyDictionary<string, int>)new Dictionary<string, int>(_mapEditorView.PlaytestLedgerFlags, StringComparer.Ordinal);
        CampaignDoctrineModifierSet? doctrines = null;
        var doctrineInput = _mapEditorView.PlaytestDoctrineSelections;
        if (!string.IsNullOrWhiteSpace(doctrineInput))
        {
            var selections = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in doctrineInput.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var split = pair.IndexOf('=');
                if (split > 0)
                {
                    selections[pair[..split].Trim()] = pair[(split + 1)..].Trim();
                }
            }

            var definitions = new List<CampaignDoctrineDefinition>(CampaignDoctrineModifiers.BuiltInDoctrines);
            if (_editorSession?.CampaignManifest?.Doctrines is not null)
            {
                definitions.AddRange(_editorSession.CampaignManifest.Doctrines);
            }

            doctrines = CampaignDoctrineModifiers.Build(definitions, selections);
        }

        StartEditorPlaytest(new EditorPlaytestOptions(difficulty, startSequenceId, ledger, doctrines));
    }



    /// <summary>
    /// Authors a complete mini v3 mission on the current editor session for --verify-editor.
    /// Covers all 13 objective kinds, roster allowlist, spline + unitPov shots, a
    /// choreographed sequence with structured choices, a reactive bark, a narrative prop
    /// and a Quiet zone.
    /// </summary>
    private bool AuthorStoryStudioSelftest(
        MapEditorSession session,
        MatchCatalog catalog,
        out bool rosterOk,
        out bool splinePovOk,
        out bool choreoOk,
        out bool barkOk,
        out bool propOk,
        out bool quietOk)
    {
        rosterOk = false;
        splinePovOk = false;
        choreoOk = false;
        barkOk = false;
        propOk = false;
        quietOk = false;

        var race = catalog.Races.TryGetValue("earthans", out var earthansRace) ? earthansRace : catalog.Races.Values.First();
        var raceId = race.Id;
        var enemyRaceId = catalog.Races.ContainsKey("choir") ? "choir" : raceId;
        var story = new StoryMissionDefinition(
            "selftest_mission",
            "selftest_arc",
            "ACT I",
            1,
            "Selftest: The Bridge Vigil",
            "Hold the bridge approach while the Ark archive is secured.",
            raceId,
            enemyRaceId,
            Subtitle: "A compact v3 authoring self-test.",
            StoryRecap: "Previously the scout crossed the River of Stars.",
            LevelKind: "tactical",
            HingeEventId: "hinge_selftest",
            ParTicks: 1800,
            AlliedAi: new[] { "ally" },
            AiDifficulty: "normal",
            EnemyAiCount: 1,
            AllowRaceChoice: false,
            DifficultyScaling: new CampaignDifficultyScaling(
                new CampaignDifficultyTierScaling(1.25f, 0.75f, 0.75f, 1.25f, 1.25f),
                new CampaignDifficultyTierScaling(1f, 1f, 1f, 1f, 1f),
                new CampaignDifficultyTierScaling(0.85f, 1.2f, 1.2f, 0.85f, 0.85f),
                new CampaignDifficultyTierScaling(0.7f, 1.45f, 1.45f, 0.7f, 0.7f)),
            StartingResources: new StoryStartingResources(250, 25),
            StartingForces: new StoryStartingForces(Player: new[] { "selftest_scout" }, Enemy: new[] { "selftest_ambush" }),
            FailOnHeadquartersLoss: false,
            Outcomes: new[]
            {
                new StoryOutcomeDefinition(
                    "victory",
                    "Victory",
                    "The bridge is held and the archive secured.",
                    new[] { "obj_hq" },
                    GrantLedgerFlags: new Dictionary<string, int> { ["selftest_flag"] = 1 }),
                new StoryOutcomeDefinition(
                    "fallback",
                    "Default Outcome",
                    "Mission concluded.",
                    Array.Empty<string>())
            },
            Cast: new[]
            {
                new CampaignStoryCastMember("han_rui", "General Han Rui", "general_han_rui", "earthans.artisan", "Hero", "earthans"),
                new CampaignStoryCastMember("sable", "Sable-of-Nine-Flights", "sable_of_nine_flights", "choir.wolfpack", "Ally", "choir")
            },
            Mastery: new StoryMasteryDefinition(1800, "obj_hq", IdealRequiresAllBonus: true));
        session.SetMissionStory(story);

        var roster = new ScenarioRosterRestriction(
            Units: race.UnitIds.Take(Math.Min(3, race.UnitIds.Count)).ToArray(),
            Buildings: race.BuildingIds.ToArray(),
            Upgrades: catalog.Upgrades.Values.Where(upgrade => upgrade.RaceId == raceId).Select(upgrade => upgrade.Id).ToArray(),
            Addons: catalog.Addons.Values.Where(addon => addon.RaceId == raceId).Select(addon => addon.Id).ToArray());
        session.SetPlayerRoster(0, roster);

        var center = new Vec2(session.Document.Width * 0.5f, session.Document.Height * 0.5f);
        var objectives = new[]
        {
            new StoryObjectiveDefinition("obj_hq", "Destroy the enemy headquarters", StoryObjectiveKind.DestroyEnemyHeadquarters, Primary: true),
            new StoryObjectiveDefinition("obj_all", "Clear all enemy structures", StoryObjectiveKind.DestroyAllEnemyBuildings, Primary: false),
            new StoryObjectiveDefinition("obj_survive", "Survive the assault", StoryObjectiveKind.SurviveTicks, TargetTicks: 200),
            new StoryObjectiveDefinition("obj_kills", "Repel enemy raiders", StoryObjectiveKind.KillEnemyUnits, TargetCount: 2),
            new StoryObjectiveDefinition("obj_escort", "Escort the artisan", StoryObjectiveKind.Escort, UnitTypeId: "earthans.artisan", AreaId: "area_z"),
            new StoryObjectiveDefinition("obj_capture", "Capture the bridge", StoryObjectiveKind.Capture, AreaId: "area_z", TargetTicks: 80),
            new StoryObjectiveDefinition("obj_boss", "Defeat the ridge captain", StoryObjectiveKind.Boss, UnitTypeId: "earthans.banner_guard"),
            new StoryObjectiveDefinition("obj_destroy_tag", "Destroy tagged ambush camp", StoryObjectiveKind.DestroyTaggedBuildings, TargetTag: "ridge_ambush"),
            new StoryObjectiveDefinition("obj_defend_tag", "Defend the staging ridge", StoryObjectiveKind.DefendTaggedBuildings, TargetTag: "ridge_ambush", TargetTicks: 100),
            new StoryObjectiveDefinition("obj_reach", "Reach the strike target", StoryObjectiveKind.ReachArea, AreaId: "area_z", Requires: new[] { "obj_hq" }),
            new StoryObjectiveDefinition("obj_protect", "Protect the scout", StoryObjectiveKind.ProtectTaggedUnits, TargetTag: "scout"),
            new StoryObjectiveDefinition("obj_produce", "Train a replacement artisan", StoryObjectiveKind.ProduceEntity, UnitTypeId: "earthans.artisan"),
            new StoryObjectiveDefinition("obj_counter", "Resolve the bridge signal", StoryObjectiveKind.CustomCounter, TargetCount: 3, VariableName: "selftest_counter", CounterLabel: "Signal", ShowProgressBar: true)
        };
        foreach (var objective in objectives)
        {
            session.UpsertObjective(objective);
        }

        var splineShot = new CameraShotDefinition(
            "shot_spline",
            "Bridge Sweep",
            CameraShotMode.Spline,
            Target: new StoryCameraTarget(StoryCameraTargetKind.Area, AreaId: "area_z"),
            Keyframes: new[]
            {
                new CameraKeyframeDefinition(0f, new Vec3(3f, 6f, 7f), new Vec3(16f, 0.6f, 10f), 55f, 0f),
                new CameraKeyframeDefinition(1f, new Vec3(11f, 5f, 15f), new Vec3(16f, 0.6f, 10f), 50f, 0f)
            },
            Fov: 55f,
            DurationTicks: 160,
            BlendTicks: 10,
            Ease: CameraEase.EaseInOut,
            Letterbox: true);
        var povShot = new CameraShotDefinition(
            "shot_pov",
            "Scout PoV",
            CameraShotMode.UnitPov,
            Target: new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: "scout"),
            LookAt: new StoryCameraTarget(StoryCameraTargetKind.Area, AreaId: "area_z"),
            EyeHeightRatio: 0.82f,
            ForwardOffset: 0.06f,
            Fov: 70f,
            DurationTicks: 120,
            Follow: true,
            Shake: false,
            FallbackShotId: "shot_spline");
        session.UpsertCameraShot(splineShot);
        session.UpsertCameraShot(povShot);

        var sequence = new StorySequenceDefinition(
            "seq_intro",
            "Bridge Vigil Intro",
            Skippable: true,
            LockInput: false,
            HoldSimulation: false,
            PauseAi: false,
            Steps: new[]
            {
                new StorySequenceStepDefinition(StorySequenceStepKind.Dialogue, 0, Speaker: "General Han Rui", Text: "Hold the bridge; the archive cannot fall.", PortraitOrFlipbookId: "general_han_rui", DurationTicks: 60),
                new StorySequenceStepDefinition(StorySequenceStepKind.CameraShot, 0, ShotId: "shot_pov"),
                new StorySequenceStepDefinition(StorySequenceStepKind.Choice, 60, Text: "How do we hold the crossing?",
                    Options: new[]
                    {
                        new StoryChoiceOption("hold", "Hold the line", "Dig in on the bridge.", SetVariable: new StoryVariableAssignment("selftest_counter", 1)),
                        new StoryChoiceOption("strike", "Strike the ridge", "Push into the staging ridge.", SetCampaignFlag: new StoryFlagAssignment("selftest_flag", 1))
                    }),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitFace, 0, TargetTag: "scout", LookAtAreaId: "area_z"),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitAnimate, 10, TargetTag: "scout", Clip: StoryAnimationClip.Attack),
                new StorySequenceStepDefinition(StorySequenceStepKind.UnitMovePath, 20, TargetTag: "scout", Path: new[] { new Vec2(4f, 10f), new Vec2(5f, 10f) }),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetUnitInvulnerable, 20, TargetTag: "scout", Invulnerable: true, DurationTicks: 40),
                new StorySequenceStepDefinition(StorySequenceStepKind.TransferOwnership, 30, TargetTag: "scout", Owner: "player"),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetVariable, 0, VariableName: "selftest_counter", Op: "set", Value: 1),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetCampaignFlag, 0, FlagName: "selftest_flag", Value: 1),
                new StorySequenceStepDefinition(StorySequenceStepKind.ObjectiveAdd, 0, ObjectiveId: "obj_reach"),
                new StorySequenceStepDefinition(StorySequenceStepKind.SetQuietZone, 0, QuietZoneId: "quiet_selftest", Action: "enable", Value: 1),
                new StorySequenceStepDefinition(StorySequenceStepKind.ModifyTerrain, 0, AreaId: "area_y", TerrainKind: TerrainKind.Land, StrandedPolicy: StrandedUnitPolicy.Rescue),
                new StorySequenceStepDefinition(StorySequenceStepKind.Wait, 120, DurationTicks: 40, Condition: new StoryStepCondition(StoryStepConditionKind.IfVariable, VariableName: "selftest_counter", Value: 1))
            });
        session.UpsertStorySequence(sequence);

        var bark = new StoryBarkDefinition(
            "bark_selftest",
            StoryBarkEventKind.FirstUnitTrained,
            "General Han Rui",
            "Reinforcements inbound. Hold fast!",
            PortraitOrFlipbookId: "general_han_rui",
            DurationTicks: 140,
            CooldownTicks: 400,
            MaxPlays: 2);
        session.UpsertStoryBark(bark);

        var prop = new MapPropDefinition(
            "prop_selftest",
            "memory_monolith",
            new Vec2(10f, 10f),
            15f,
            1.3f,
            false,
            "seed_vault_prop",
            "Ark Seed Archive",
            "#f5c45b");
        session.UpsertNarrativeProp(prop);

        var quiet = new QuietZoneDefinition(
            "quiet_selftest",
            "Margin Breach",
            MapAreaShape.Circle,
            new Vec2(24f, 10f),
            Vec2.Zero,
            Vec2.Zero,
            3.5f,
            true,
            QuietZoneEffect.SlowAndMute,
            0.5f,
            0.005f,
            5f,
            "seed_vault_prop");
        session.UpsertQuietZone(quiet);

        var doc = session.Document;
        rosterOk = session.GetPlayerRoster(0) is { } applied &&
                   applied.Units is { Count: > 0 } &&
                   applied.Buildings is { Count: > 0 };
        splinePovOk = doc.CameraShots.Any(shot => shot.Id == "shot_spline" && shot.Mode == CameraShotMode.Spline && shot.Keyframes?.Count >= 2) &&
                      doc.CameraShots.Any(shot => shot.Id == "shot_pov" && shot.Mode == CameraShotMode.UnitPov && shot.Target?.Kind == StoryCameraTargetKind.Unit);
        choreoOk = doc.StorySequences.Any(item =>
            item.Id == "seq_intro" &&
            item.StepList.Any(step => step.Kind == StorySequenceStepKind.Choice && step.Options?.Count == 2) &&
            item.StepList.Any(step => step.Kind == StorySequenceStepKind.UnitFace) &&
            item.StepList.Any(step => step.Kind == StorySequenceStepKind.UnitAnimate) &&
            item.StepList.Any(step => step.Kind == StorySequenceStepKind.UnitMovePath) &&
            item.StepList.Any(step => step.Kind == StorySequenceStepKind.TransferOwnership));
        barkOk = doc.StoryBarks.Any(item => item.Id == "bark_selftest" && item.EventKind == StoryBarkEventKind.FirstUnitTrained);
        propOk = doc.Props.Any(item => item.Id == "prop_selftest" && item.PropKind == "memory_monolith");
        quietOk = doc.QuietZones.Any(item => item.Id == "quiet_selftest" && item.Effect == QuietZoneEffect.SlowAndMute);
        return doc.Story is not null &&
               doc.Objectives.Count == 13 &&
               doc.Objectives.Select(item => item.Kind).Distinct().Count() == 13 &&
               rosterOk && splinePovOk && choreoOk && barkOk && propOk && quietOk;
    }

    private static Vec2 ResolveScenarioStartCenter(MatchScenario scenario, int slot)
    {
        var start = scenario.Starts.FirstOrDefault(candidate => candidate.Slot == slot);
        if (start is not null)
        {
            return start.Center;
        }

        var unit = scenario.PreplacedUnits.FirstOrDefault(candidate => candidate.OwnerSlot == slot);
        if (unit is not null)
        {
            return unit.Position;
        }

        var building = scenario.PreplacedBuildings.FirstOrDefault(candidate => candidate.OwnerSlot == slot);
        if (building is not null)
        {
            return building.Position;
        }

        if (scenario.Starts.Count > 0)
        {
            return scenario.Starts[0].Center;
        }

        return new Vec2(scenario.Grid.Width * 0.5f, scenario.Grid.Height * 0.5f);
    }

    private void CycleEditorPlaytestSpeed(int direction)
    {
        var speeds = new[] { 0.25f, 0.5f, 1f, 2f, 4f };
        var index = 0;
        for (var i = 0; i < speeds.Length; i++)
        {
            if (MathF.Abs(speeds[i] - _editorPlaytestSpeed) < 0.01f)
            {
                index = i;
                break;
            }
        }

        index = Math.Clamp(index + direction, 0, speeds.Length - 1);
        SetEditorPlaytestSpeed(speeds[index]);
    }

    private void SetEditorPlaytestSpeed(float speed)
    {
        _editorPlaytestSpeed = MathF.Abs(speed - 0.25f) < 0.02f
            ? 0.25f
            : MathF.Abs(speed - 0.5f) < 0.02f
                ? 0.5f
                : MathF.Abs(speed - 2f) < 0.02f
                    ? 2f
                    : MathF.Abs(speed - 4f) < 0.02f
                        ? 4f
                        : 1f;
        ShowStatus($"Playtest speed x{_editorPlaytestSpeed:0.##}.", 1.2);
        UpdateEditorPlaytestDebuggerOverlay();
    }

    private void PlaytestJumpToSequence(string? sequenceId)
    {
        if (!_isEditorPlaytest || _match is null || string.IsNullOrWhiteSpace(sequenceId))
        {
            return;
        }

        if (!_match.Scenario.StorySequences.Any(sequence => sequence.Id == sequenceId))
        {
            ShowStatus($"Unknown sequence '{sequenceId}'.", 1.5);
            return;
        }

        LogEditorPlaytestStoryCommand("start_sequence", sequenceId);
        _match.StoryDirector.StartSequence(sequenceId!);
        _lastObservation = _match.Observe(_localPlayerId);
        _world?.UpdateView(_match, _lastObservation, _cellSize, _cameraCenter, 0);
        ShowStatus($"Jumped to sequence '{sequenceId}'.", 1.5);
        UpdateEditorPlaytestDebuggerOverlay();
    }

    private void PlaytestForceSkip()
    {
        if (!_isEditorPlaytest || _match is null)
        {
            return;
        }

        var sequenceId = _lastObservation?.StoryObservation?.ActiveSequenceIds.FirstOrDefault() ??
                         _match.StoryDirector.ActiveSequenceIds.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(sequenceId))
        {
            ShowStatus("No active sequence to skip.", 1.2);
            return;
        }

        LogEditorPlaytestStoryCommand("skip_sequence", sequenceId);
        SubmitLocalCommand(new SkipStorySequenceCommand(_localPlayerId, sequenceId!));
        RefreshStoryPresentationImmediate();
        ShowStatus($"Force-skipped sequence '{sequenceId}'.", 1.5);
        UpdateEditorPlaytestDebuggerOverlay();
    }

    private void PlaytestToggleWitness()
    {
        if (!_isEditorPlaytest || _match is null || _world is null)
        {
            return;
        }

        if (_world.IsWitnessModeActive)
        {
            ExitWitnessMode();
            ShowStatus("Witness Mode off.", 1.2);
        }
        else if (!CycleWitnessMode())
        {
            ShowStatus("Select a unit to witness.", 1.5);
        }

        UpdateEditorPlaytestDebuggerOverlay();
    }

    private void LogEditorPlaytestStoryCommand(string kind, string? detail)
    {
        if (!_isEditorPlaytest)
        {
            return;
        }

        _editorPlaytestStoryCommands.Add(new Dictionary<string, object?>
        {
            ["simTick"] = _match?.SimTick ?? 0,
            ["storyTick"] = _match?.StoryTick ?? 0,
            ["kind"] = kind,
            ["detail"] = detail
        });
    }

    private void ExportEditorPlaytestBugReplay()
    {
        if (_match is null || _editorSession is null)
        {
            ShowStatus("No active editor playtest to export.", 1.8);
            return;
        }

        try
        {
            Directory.CreateDirectory(_customMapsDir);
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var path = Path.Combine(_customMapsDir, $"bug-{SanitizePackToken(_editorSession.Document.Id)}-{stamp}.vcreplay.json");
            using var scenarioDoc = JsonDocument.Parse(_match.Scenario.ToJson(indented: false));
            JsonNode? replayNode = null;
            if (_editorPlaytestRecorder is not null)
            {
                try
                {
                    replayNode = JsonNode.Parse(ReplayFile.Serialize(_editorPlaytestRecorder.Snapshot(_match)));
                }
                catch
                {
                    replayNode = null;
                }
            }

            var payload = new JsonObject
            {
                ["format"] = "vibecraft-editor-regression-replay",
                ["formatVersion"] = 1,
                ["createdUtc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["mapId"] = _editorSession.Document.Id,
                ["simTick"] = _match.SimTick,
                ["storyTick"] = _match.StoryTick,
                ["determinismHash"] = _match.DeterminismHash(),
                ["seed"] = _match.Scenario.Id,
                ["difficulty"] = _editorPlaytestDifficulty.ToString().ToLowerInvariant(),
                ["ledgerFlags"] = new JsonObject((_match.LedgerFlags ?? new Dictionary<string, int>())
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => KeyValuePair.Create(pair.Key, (JsonNode?)JsonValue.Create(pair.Value)))),
                ["scenario"] = JsonNode.Parse(scenarioDoc.RootElement.GetRawText()),
                ["storyCommands"] = JsonNode.Parse(JsonSerializer.Serialize(_editorPlaytestStoryCommands)),
                ["replay"] = replayNode
            };
            File.WriteAllText(path, payload.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            ShowStatus($"Bug regression replay exported: {path}", 3.0);
        }
        catch (Exception exception)
        {
            ShowStatus($"Bug replay export failed: {exception.Message}", 3.0);
        }
    }

    private static string SanitizePackToken(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (var ch in value)
        {
            builder.Append(char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_');
        }

        return builder.Length == 0 ? "map" : builder.ToString();
    }

    private string BuildEditorPlaytestDebuggerText()
    {
        if (_match is null)
        {
            return "No active match.";
        }

        var story = _lastObservation?.StoryObservation ?? _match.StoryObservation;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"SimTick: {_match.SimTick}   StoryTick: {_match.StoryTick}");
        sb.AppendLine($"Speed: x{_editorPlaytestSpeed:0.##}   Paused: {_paused}   Held: {story.SimulationHeld}   InputLocked: {story.InputLocked}");
        sb.AppendLine($"Difficulty: {_match.Difficulty}   Outcome: {_match.Outcome}");
        sb.AppendLine();
        var activeSequences = story.ActiveSequenceIds.Count > 0
            ? string.Join(", ", story.ActiveSequenceIds)
            : "(none)";
        sb.AppendLine($"ACTIVE SEQUENCE: {activeSequences}");
        var chooserStep = _match.StoryDirector.ActiveChoiceStep;
        sb.AppendLine($"ACTIVE STEP: {(chooserStep is null ? "(idle)" : chooserStep.Kind + " @" + chooserStep.AtTick)}");
        var shot = _match.StoryDirector.CurrentCameraShot;
        sb.AppendLine($"CURRENT SHOT: {(shot is null ? "(none)" : $"{shot.Id} [{shot.Mode}]")}");
        if (_world is not null && _world.CameraDirector.HasValidPose)
        {
            var pose = _world.CameraDirector.CurrentPose;
            sb.AppendLine($"  pose: ({pose.Position.X:0.0},{pose.Position.Y:0.0},{pose.Position.Z:0.0}) → ({pose.LookAt.X:0.0},{pose.LookAt.Y:0.0},{pose.LookAt.Z:0.0}) fov {pose.Fov:0}");
        }

        sb.AppendLine();
        var dialogue = story.CurrentDialogue;
        sb.AppendLine($"DIALOGUE QUEUE: {story.DialogueQueueCount} queued + current {(dialogue is null ? "(none)" : $"{dialogue.Speaker}: {dialogue.Text}")}");
        var activeBarks = story.ActiveBarks.Count == 0
            ? "(none)"
            : string.Join(", ", story.ActiveBarks.Select(bark => $"{bark.BarkId}({bark.RemainingTicks(story.StoryTick)}t)"));
        sb.AppendLine($"ACTIVE BARKS: {activeBarks}");
        var barkLog = _match.StoryDirector.BarkLog.TakeLast(4).ToArray();
        if (barkLog.Length > 0)
        {
            sb.AppendLine("BARK LOG: " + string.Join(" | ", barkLog.Select(b => $"{b.BarkId}@{b.StartedStoryTick}")));
        }

        sb.AppendLine();
        sb.AppendLine("OBJECTIVES:");
        foreach (var objective in story.Objectives)
        {
            sb.AppendLine($"  [{(objective.Definition.Primary ? "P" : "B")}] {objective.Id}: {objective.State} {objective.Progress}/{objective.Goal} {objective.Status}".TrimEnd());
        }

        sb.AppendLine();
        var variables = _match.StoryDirector.Variables;
        sb.AppendLine("VARIABLES: " + (variables.Count == 0 ? "(none)" : string.Join(", ", variables.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"))));
        var ledger = _match.LedgerFlags;
        sb.AppendLine("LEDGER FLAGS: " + (ledger.Count == 0 ? "(none)" : string.Join(", ", ledger.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"))));
        if (_editorPlaytestLedger is { Count: > 0 } simulated)
        {
            sb.AppendLine("SIMULATED LEDGER: " + string.Join(", ", simulated.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}")));
        }

        sb.AppendLine();
        var zones = story.QuietZones.Count > 0
            ? string.Join(", ", story.QuietZones.Select(z => $"{z.ZoneId} r={z.CurrentRadius:0.0} sev={z.Severity:0.00} enabled={z.Enabled}"))
            : "(none)";
        sb.AppendLine($"QUIET ZONES: {zones}");
        sb.AppendLine($"AI PAUSED: {(string.Join(",", _match.StoryDirector.PausedAiOwners) is { Length: > 0 } paused ? paused : "(none)")}");
        var unlocks = _match.StoryDirector.UnlockedRosterIds;
        sb.AppendLine("UNLOCKED ROSTER: " + (unlocks.Count == 0 ? "(default allowlist)" : string.Join(", ", unlocks)));
        var roster = _match.GetRosterRestriction(_localPlayerId);
        sb.AppendLine(roster is null
            ? "ROSTER ALLOWLIST: unrestricted"
            : $"ROSTER ALLOWLIST: {roster.Units?.Count ?? 0}u/{roster.Buildings?.Count ?? 0}b/{roster.Upgrades?.Count ?? 0}up/{roster.Addons?.Count ?? 0}add");
        var triggers = _match.TriggerRuntime?.ExecutionLog;
        if (triggers is { Count: > 0 })
        {
            sb.AppendLine();
            sb.AppendLine("TRIGGER LOG:");
            foreach (var record in triggers.TakeLast(6))
            {
                sb.AppendLine($"  t{record.Tick} {record.TriggerId}: {string.Join(",", record.TasksExecuted)}");
            }
        }

        if (_editorPlaytestStoryCommands.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("STORY COMMANDS: " + string.Join(" | ", _editorPlaytestStoryCommands.TakeLast(4).Select(c => $"{c["kind"]}@{c["simTick"]}")));
        }

        return sb.ToString();
    }

    private void UpdateEditorPlaytestDebuggerOverlay()
    {
        if (_editorPlaytestDebuggerView is null)
        {
            return;
        }

        var visible = _isEditorPlaytest && _screen == ScreenMode.Battle && _match is not null;
        _editorPlaytestDebuggerView.Visible = visible;
        if (!visible)
        {
            return;
        }

        var sequenceIds = _match?.Scenario.StorySequences.Select(sequence => sequence.Id).ToArray()
                          ?? Array.Empty<string>();
        var story = _lastObservation?.StoryObservation;
        var activeSequence = story?.ActiveSequenceIds.FirstOrDefault()
                             ?? _match?.StoryDirector.ActiveSequenceIds.FirstOrDefault()
                             ?? string.Empty;
        _editorPlaytestDebuggerView.UpdateSnapshot(new EditorPlaytestDebuggerSnapshot(
            _paused,
            _editorPlaytestSpeed,
            _editorPlaytestDebuggerVisible,
            activeSequence,
            sequenceIds,
            BuildEditorPlaytestDebuggerText()));
    }

    // ---------------------------------------------------------------------
    // Director's Mode free camera
    // ---------------------------------------------------------------------

    private void SetEditorDirectorMode(bool enabled)
    {
        if (_editorDirectorMode == enabled)
        {
            return;
        }

        if (_world is null)
        {
            _editorDirectorMode = enabled;
            return;
        }

        if (enabled)
        {
            if (_editorPreviewActive)
            {
                StopEditorCameraPreview();
            }

            _editorDirectorMode = true;
            _world.CapturePlayerCameraState();
            _world.SetCinematicCameraMode(perspective: true, orthoTacticalFocus: false);
            var center = _editorCameraCenter;
            var ground = _world.TerrainHeightAtPosition(center);
            var target = new Vector3(center.X, ground + 0.6f, center.Y);
            _editorDirectorPosition = target + new Vector3(7f, 8f, 7f);
            _editorDirectorYawDeg = 45f;
            _editorDirectorPitchDeg = -35f;
            _editorDirectorFov = 55f;
            _editorDirectorDragging = false;
            ApplyEditorDirectorCamera();
            ShowEditorStatus("Director's Mode ON — WASD fly, RMB look, wheel FOV, DROP KEYFRAME / SNAP (F6 exits).");
        }
        else
        {
            _editorDirectorMode = false;
            _editorDirectorDragging = false;
            _world.SetCinematicCameraMode(perspective: false, orthoTacticalFocus: false);
            _world.RestorePlayerCameraState();
            _world.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
            ShowEditorStatus("Director's Mode OFF.");
        }

        if (_mapEditorView is not null && _mapEditorView.DirectorMode != enabled)
        {
            _mapEditorView.SetDirectorMode(enabled);
        }

        _worldOverlayCanvas?.QueueRedraw();
        RequestRedraw();
    }

    private void ApplyEditorDirectorCamera()
    {
        if (_world is null || !_editorDirectorMode || _editorPreviewActive)
        {
            return;
        }

        var rotation = Basis.FromEuler(new Vector3(
            Mathf.DegToRad(_editorDirectorPitchDeg),
            Mathf.DegToRad(_editorDirectorYawDeg),
            0f));
        var forward = rotation * new Vector3(0f, 0f, -1f);
        var lookAt = _editorDirectorPosition + forward * 14f;
        _world.SetCinematicCameraMode(perspective: true, orthoTacticalFocus: false);
        _world.ApplyPerspectivePose(new CameraPose(
            _editorDirectorPosition,
            lookAt,
            CameraDirector.ClampFov(_editorDirectorFov),
            0f));
    }

    private void ProcessEditorDirectorCamera(double delta)
    {
        if (!_editorDirectorMode || _world is null || _editorPreviewActive)
        {
            return;
        }

        if (_mapEditorView is not null && !_mapEditorView.IsTextInputFocused && !_mapEditorView.IsModalOpen)
        {
            var rotation = Basis.FromEuler(new Vector3(
                Mathf.DegToRad(_editorDirectorPitchDeg),
                Mathf.DegToRad(_editorDirectorYawDeg),
                0f));
            var forward = rotation * new Vector3(0f, 0f, -1f);
            var planarForward = new Vector3(forward.X, 0f, forward.Z);
            if (planarForward.LengthSquared() < 1e-5f)
            {
                planarForward = Vector3.Forward;
            }

            planarForward = planarForward.Normalized();
            var right = planarForward.Cross(Vector3.Up).Normalized();
            var move = Vector3.Zero;
            if (Input.IsKeyPressed(Key.W))
            {
                move += planarForward;
            }

            if (Input.IsKeyPressed(Key.S))
            {
                move -= planarForward;
            }

            if (Input.IsKeyPressed(Key.D))
            {
                move += right;
            }

            if (Input.IsKeyPressed(Key.A))
            {
                move -= right;
            }

            if (Input.IsKeyPressed(Key.E))
            {
                move += Vector3.Up;
            }

            if (Input.IsKeyPressed(Key.Q))
            {
                move -= Vector3.Up;
            }

            if (move.LengthSquared() > 0f)
            {
                var speed = (Input.IsKeyPressed(Key.Shift) ? 26f : 12f) * (float)delta;
                _editorDirectorPosition += move.Normalized() * speed;
            }
        }

        ApplyEditorDirectorCamera();
    }

    private void DropDirectorKeyframe()
    {
        if (_editorSession is null || _world is null)
        {
            return;
        }

        if (!_editorDirectorMode)
        {
            SetEditorDirectorMode(true);
        }

        var rotation = Basis.FromEuler(new Vector3(
            Mathf.DegToRad(_editorDirectorPitchDeg),
            Mathf.DegToRad(_editorDirectorYawDeg),
            0f));
        var forward = rotation * new Vector3(0f, 0f, -1f);
        var lookAt = _editorDirectorPosition + forward * 14f;
        var position = new Vector3(_editorDirectorPosition.X, _editorDirectorPosition.Y, _editorDirectorPosition.Z);
        var look = new Vec3(lookAt.X, lookAt.Y, lookAt.Z);

        var selectedId = _mapEditorView?.SelectedStoryItem.Kind is StorySelectionKind.CameraShot or StorySelectionKind.CameraKeyframe
            ? _mapEditorView.SelectedStoryItem.Key
            : _editorSession.Document.CameraShots.FirstOrDefault()?.Id;
        var shot = _editorSession.Document.CameraShots.FirstOrDefault(candidate => candidate.Id == selectedId);
        if (shot is null)
        {
            var id = NextUniqueDocumentId("director_shot", _editorSession.Document.CameraShots.Select(s => s.Id));
            shot = new CameraShotDefinition(
                id,
                "Director Shot",
                CameraShotMode.Spline,
                Keyframes: new[]
                {
                    new CameraKeyframeDefinition(0f, new Vec3(position.X, position.Y, position.Z), look, _editorDirectorFov, 0f)
                },
                DurationTicks: 160,
                Fov: _editorDirectorFov);
            _editorSession.UpsertCameraShot(shot);
        }
        else
        {
            var keys = (shot.Keyframes ?? Array.Empty<CameraKeyframeDefinition>()).ToList();
            var playhead = _mapEditorView?.StoryPlayheadTick ?? 0;
            var t = shot.DurationTicks > 0
                ? Math.Clamp(playhead / (float)shot.DurationTicks, 0f, 1f)
                : (keys.Count == 0 ? 0f : Math.Clamp((keys.Count) / (float)(keys.Count + 1), 0f, 1f));
            var newKey = new CameraKeyframeDefinition(t, new Vec3(position.X, position.Y, position.Z), look, _editorDirectorFov, 0f);
            keys = keys.Where(key => MathF.Abs(key.T - t) > 0.001f).ToList();
            keys.Add(newKey);
            keys = keys.OrderBy(key => key.T).ToList();
            _editorSession.UpsertCameraShot(shot with
            {
                Keyframes = keys,
                Mode = shot.Mode is CameraShotMode.Spline or CameraShotMode.Dolly ? shot.Mode : CameraShotMode.Spline,
                Fov = shot.Fov ?? _editorDirectorFov
            });
        }

        ShowEditorStatus($"Dropped keyframe on '{shot!.Id}' at ({position.X:0.0}, {position.Y:0.0}, {position.Z:0.0}).");
        RefreshEditorUi();
        _mapEditorView?.SelectStoryItem(StorySelectionKind.CameraShot, shot.Id);
        _worldOverlayCanvas?.QueueRedraw();
    }

    private PreplacedUnitDefinition? ResolveStoryUnitForSnap()
    {
        if (_editorSession is null)
        {
            return null;
        }

        var doc = _editorSession.Document;
        if (_mapEditorView?.SelectedStoryItem.Kind == StorySelectionKind.PreplacedUnit)
        {
            var selected = doc.PreplacedUnits.FirstOrDefault(unit => unit.Id == _mapEditorView.SelectedStoryItem.Key);
            if (selected is not null)
            {
                return selected;
            }
        }

        if (_storySelectionIsLiveEditorSelection() && _editorSelection.Kind == EditorSelectionKind.PreplacedUnit)
        {
            var selected = doc.PreplacedUnits.FirstOrDefault(unit => unit.Id == _editorSelection.Key);
            if (selected is not null)
            {
                return selected;
            }
        }

        return doc.PreplacedUnits.FirstOrDefault();
    }

    private bool _storySelectionIsLiveEditorSelection() => _editorSession is not null;

    private bool TryGetEditorUnitPose(PreplacedUnitDefinition unit, float eyeHeightRatio, float? eyeHeightOverride, float forwardOffset, out UnitCameraPose pose)
    {
        pose = null!;
        if (_world is null)
        {
            return false;
        }

        UnitDefinition? definition = null;
        _library?.Catalog.Units.TryGetValue(unit.UnitTypeId, out definition);
        var groundY = _world.TerrainHeightAtPosition(unit.Position);
        var flight = definition?.MovementClass switch
        {
            MovementClass.Air => 0.62f,
            MovementClass.Hover => 0.20f,
            _ => 0f
        };
        var worldY = groundY + flight;
        if (definition?.MovementClass == MovementClass.Aquatic)
        {
            worldY = MathF.Min(groundY, -0.04f);
        }

        var yaw = unit.FacingDeg * MathF.PI / 180f;
        var modelHeight = definition is null ? 1.25f : MathF.Max(0.4f, _world.ModelHeightOf(unit.UnitTypeId, definition));
        var ratio = float.IsFinite(eyeHeightRatio) && eyeHeightRatio > 0f ? eyeHeightRatio : 0.82f;
        var eyeHeight = eyeHeightOverride is float authored && authored > 0f ? authored : modelHeight * ratio;
        eyeHeight = MathF.Max(0.25f, eyeHeight + forwardOffset);
        var forward = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
        var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
        var worldPosition = new Vector3(unit.Position.X, worldY, unit.Position.Y);
        pose = new UnitCameraPose(
            -1,
            unit.UnitTypeId,
            unit.Tag,
            worldPosition,
            groundY,
            flight,
            yaw,
            1f,
            modelHeight,
            eyeHeight,
            worldPosition + Vector3.Up * eyeHeight,
            forward,
            right,
            true);
        return true;
    }

    private void SnapDirectorToUnit(bool unitPov)
    {
        if (_editorSession is null || _world is null)
        {
            return;
        }

        var unit = ResolveStoryUnitForSnap();
        if (unit is null)
        {
            ShowEditorStatus("No pre-placed unit to snap to.");
            return;
        }

        if (_editorPreviewActive)
        {
            StopEditorCameraPreview();
        }

        if (!_editorDirectorMode)
        {
            SetEditorDirectorMode(true);
        }

        var shot = _editorSession.Document.CameraShots.FirstOrDefault(candidate =>
                       candidate.Id == _mapEditorView?.SelectedStoryItem.Key)
                   ?? _editorSession.Document.CameraShots.FirstOrDefault();
        var eyeRatio = unitPov ? 0.82f : 0.82f;
        TryGetEditorUnitPose(unit, eyeRatio, null, 0f, out var pose);

        Vector3 cameraPosition;
        Vector3 lookAt;
        if (unitPov)
        {
            cameraPosition = pose.HeadPosition;
            lookAt = pose.HeadPosition + pose.Forward * 12f;
        }
        else
        {
            var offset = shot?.Offset is { } authoredOffset
                ? new Vector3(authoredOffset.X, authoredOffset.Y, authoredOffset.Z)
                : new Vector3(0.75f, 0.35f, 3.2f);
            cameraPosition = pose.WorldPosition
                             + Vector3.Up * (pose.EyeHeight + offset.Y)
                             - pose.Forward * MathF.Max(0.8f, offset.Z)
                             + pose.Right * offset.X;
            lookAt = pose.WorldPosition + Vector3.Up * (pose.EyeHeight * 0.72f) + pose.Forward * 2.4f;
        }

        var direction = (lookAt - cameraPosition).Normalized();
        _editorDirectorPosition = cameraPosition;
        _editorDirectorYawDeg = Mathf.RadToDeg(MathF.Atan2(-direction.X, -direction.Z));
        _editorDirectorPitchDeg = Mathf.RadToDeg(MathF.Asin(Math.Clamp(direction.Y, -0.999f, 0.999f)));
        _editorDirectorFov = unitPov ? 70f : 62f;
        ApplyEditorDirectorCamera();

        // Also author/update the selected camera shot so the snap is durable.
        var shotId = shot?.Id ?? NextUniqueDocumentId("shot_pov", _editorSession.Document.CameraShots.Select(s => s.Id));
        var target = new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: unit.Id);
        var updated = (shot ?? new CameraShotDefinition(shotId, unitPov ? "Unit PoV" : "Over-Shoulder", CameraShotMode.UnitPov))
            with
            {
                Mode = unitPov ? CameraShotMode.UnitPov : CameraShotMode.OverShoulder,
                Target = target,
                EyeHeightRatio = unitPov ? 0.82f : 0.82f,
                ForwardOffset = unitPov ? 0.06f : 0f,
                Fov = unitPov ? 70f : 62f,
                Follow = true,
                DurationTicks = shot?.DurationTicks > 0 ? shot.DurationTicks : 160
            };
        _editorSession.UpsertCameraShot(updated);
        RefreshEditorUi();
        _mapEditorView?.SelectStoryItem(StorySelectionKind.CameraShot, shotId);
        ShowEditorStatus(unitPov
            ? $"Snapped to unit head PoV ({unit.Id}) — shot '{shotId}'."
            : $"Snapped to over-shoulder ({unit.Id}) — shot '{shotId}'.");
        _worldOverlayCanvas?.QueueRedraw();
    }

    private string NextUniqueDocumentId(string prefix, IEnumerable<string> existing)
    {
        var set = existing.ToHashSet(StringComparer.Ordinal);
        for (var i = 1; i < 10000; i++)
        {
            var candidate = $"{prefix}_{i}";
            if (!set.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{prefix}_{Guid.NewGuid():N}";
    }

    private void TestEditorDeathFallback()
    {
        if (_editorSession is null || _world is null)
        {
            return;
        }

        var shotId = _mapEditorView?.SelectedStoryItem.Kind is StorySelectionKind.CameraShot or StorySelectionKind.CameraKeyframe
            ? _mapEditorView.SelectedStoryItem.Key
            : _editorSession.Document.CameraShots.FirstOrDefault()?.Id;
        var shot = _editorSession.Document.CameraShots.FirstOrDefault(candidate => candidate.Id == shotId)
                   ?? _editorSession.Document.CameraShots.FirstOrDefault();
        if (shot is null)
        {
            ShowEditorStatus("Create a camera shot before testing death fallback.");
            return;
        }

        if (_editorDirectorMode)
        {
            SetEditorDirectorMode(false);
        }

        StopEditorCameraPreview();
        var before = _world.CameraDirector.FallbackActivatedCount;
        var missing = shot with
        {
            Id = "__selftest_missing_target",
            Mode = CameraShotMode.UnitPov,
            Target = new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: "__missing_unit_selftest"),
            Keyframes = null
        };
        _world.CameraDirector.Configure(20, _accessibilitySettings);
        _world.CameraDirector.PlayTestShot(missing, null, _world);
        var ticks = Math.Max(20, _world.CameraDirector.LostTargetHoldTicks + 6);
        for (var i = 0; i < ticks; i++)
        {
            _world.CameraDirector.Update(null, null, 1.0 / 20.0, _world);
        }

        var fallbackTriggered = _world.CameraDirector.FallbackActivatedCount > before;
        ShowEditorStatus(fallbackTriggered
            ? $"Death fallback OK — fell back to '{_world.CameraDirector.LastFallbackShotId ?? "establishing"}'."
            : "Death fallback did not trigger within hold window.");
        _world.CameraDirector.Reset(_world);
        _world.SetAccessibilitySettings(_accessibilitySettings);
        _worldOverlayCanvas?.QueueRedraw();
    }

    // ---------------------------------------------------------------------
    // Camera shot preview + capture diagnostics
    // ---------------------------------------------------------------------

    private bool TryResolveEditorTarget(
        MapDocument doc,
        StoryCameraTarget? target,
        out Vector3 point,
        out PreplacedUnitDefinition? unit)
    {
        unit = null;
        point = Vector3.Zero;
        if (target is null || _world is null)
        {
            return false;
        }

        switch (target.Kind)
        {
            case StoryCameraTargetKind.Unit:
            {
                var key = target.UnitId;
                if (string.IsNullOrWhiteSpace(key))
                {
                    return false;
                }

                unit = doc.PreplacedUnits.FirstOrDefault(candidate =>
                           string.Equals(candidate.Id, key, StringComparison.Ordinal) ||
                           string.Equals(candidate.Tag, key, StringComparison.Ordinal)) ??
                       doc.PreplacedUnits.FirstOrDefault(candidate =>
                           string.Equals(candidate.UnitTypeId, key, StringComparison.Ordinal));
                if (unit is null)
                {
                    return false;
                }

                TryGetEditorUnitPose(unit, 0.82f, null, 0f, out var pose);
                point = pose.HeadPosition;
                return true;
            }
            case StoryCameraTargetKind.Tag:
            {
                if (string.IsNullOrWhiteSpace(target.Tag))
                {
                    return false;
                }

                unit = doc.PreplacedUnits.FirstOrDefault(candidate =>
                    string.Equals(candidate.Tag, target.Tag, StringComparison.Ordinal));
                if (unit is null)
                {
                    return false;
                }

                TryGetEditorUnitPose(unit, 0.82f, null, 0f, out var pose);
                point = pose.HeadPosition;
                return true;
            }
            case StoryCameraTargetKind.Area:
            {
                var area = doc.Areas.FirstOrDefault(candidate => string.Equals(candidate.Id, target.AreaId, StringComparison.Ordinal));
                if (area is null)
                {
                    return false;
                }

                var p = area.TargetPoint;
                point = new Vector3(p.X, _world.TerrainHeightAtPosition(p) + 0.6f, p.Y);
                return true;
            }
            case StoryCameraTargetKind.Prop:
            {
                var prop = doc.Props.FirstOrDefault(candidate => string.Equals(candidate.Id, target.PropId, StringComparison.Ordinal));
                if (prop is null)
                {
                    return false;
                }

                point = new Vector3(prop.Position.X, _world.TerrainHeightAtPosition(prop.Position) + 1f, prop.Position.Y);
                return true;
            }
            case StoryCameraTargetKind.Point:
                if (target.Point is not Vec2 pointValue)
                {
                    return false;
                }

                point = new Vector3(pointValue.X, _world.TerrainHeightAtPosition(pointValue) + 0.5f, pointValue.Y);
                return true;
            default:
                return false;
        }
    }

    private EditorShotPreviewPlan? BuildEditorShotPreviewPlan(MapDocument doc, CameraShotDefinition shot)
    {
        if (_world is null)
        {
            return null;
        }

        var targetVisible = false;
        var selfExcluded = false;
        var center = new Vec2(doc.Width * 0.5f, doc.Height * 0.5f);
        var hasExplicitTarget = TryResolveEditorTarget(doc, shot.Target, out var targetPoint, out var targetUnit);
        if (shot.Target is null)
        {
            targetPoint = new Vector3(center.X, _world.TerrainHeightAtPosition(center) + 0.5f, center.Y);
            targetVisible = true;
        }
        else
        {
            targetVisible = hasExplicitTarget;
        }

        // Unit PoV / over-shoulder resolve against pre-placed editor units.
        if (shot.Mode is CameraShotMode.UnitPov or CameraShotMode.OverShoulder)
        {
            if (targetUnit is null && TryResolveEditorTarget(
                    doc,
                    shot.Target ?? new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: doc.PreplacedUnits.FirstOrDefault()?.Id),
                    out var fallbackPoint,
                    out var fallbackUnit))
            {
                targetUnit = fallbackUnit;
                targetPoint = fallbackPoint;
                targetVisible = targetUnit is not null;
            }

            if (targetUnit is null)
            {
                return new EditorShotPreviewPlan(
                    new CameraShotDefinition(
                        shot.Id,
                        shot.Name,
                        CameraShotMode.Fixed,
                        Target: new StoryCameraTarget(StoryCameraTargetKind.Point, Point: new Vec2(center.X, center.Y)),
                        Keyframes: new[]
                        {
                            new CameraKeyframeDefinition(0f,
                                new Vec3(center.X + 7f, _world.TerrainHeightAtPosition(center) + 7f, center.Y + 7f),
                                new Vec3(center.X, 0.5f, center.Y),
                                shot.Fov ?? 60f,
                                0f)
                        },
                        Fov: shot.Fov ?? 60f),
                    false,
                    false,
                    true,
                    shot.DurationTicks > 0 ? shot.DurationTicks : 160);
            }

            TryGetEditorUnitPose(targetUnit, shot.EyeHeightRatio, shot.EyeHeightOverride, shot.ForwardOffset, out var pose);
            Vector3 cameraPos;
            Vector3 lookAt;
            string? excludedUnitId = null;
            if (shot.Mode == CameraShotMode.UnitPov)
            {
                cameraPos = pose.HeadPosition;
                lookAt = shot.LookAt is not null && TryResolveEditorTarget(doc, shot.LookAt, out var lookPoint, out _)
                    ? lookPoint
                    : pose.HeadPosition + pose.Forward * 12f;
                selfExcluded = true;
                excludedUnitId = targetUnit.Id;
            }
            else
            {
                var offset = shot.Offset is { } authoredOffset
                    ? new Vector3(authoredOffset.X, authoredOffset.Y, authoredOffset.Z)
                    : new Vector3(0.75f, 0.35f, 3.2f);
                cameraPos = pose.WorldPosition
                            + Vector3.Up * (pose.EyeHeight + offset.Y)
                            - pose.Forward * MathF.Max(0.8f, offset.Z)
                            + pose.Right * offset.X;
                lookAt = shot.LookAt is not null && TryResolveEditorTarget(doc, shot.LookAt, out var lookPoint, out _)
                    ? lookPoint
                    : pose.WorldPosition + Vector3.Up * (pose.EyeHeight * 0.72f) + pose.Forward * 2.4f;
            }

            var fov = CameraDirector.ClampFov(shot.Fov ?? (shot.Mode == CameraShotMode.UnitPov ? 70f : 62f));
            var resolved = new CameraShotDefinition(
                shot.Id,
                shot.Name,
                CameraShotMode.Fixed,
                Target: new StoryCameraTarget(StoryCameraTargetKind.Point, Point: new Vec2(targetPoint.X, targetPoint.Z)),
                Keyframes: new[]
                {
                    new CameraKeyframeDefinition(
                        0f,
                        new Vec3(cameraPos.X, cameraPos.Y, cameraPos.Z),
                        new Vec3(lookAt.X, lookAt.Y, lookAt.Z),
                        fov,
                        shot.Roll ?? 0f)
                },
                Fov: fov,
                DurationTicks: shot.DurationTicks,
                BlendTicks: shot.BlendTicks,
                Ease: shot.Ease,
                Follow: shot.Follow,
                Shake: shot.Shake,
                IgnoreFog: shot.IgnoreFog,
                Letterbox: shot.Letterbox,
                SuppressHud: shot.SuppressHud,
                PipInset: shot.PipInset,
                FallbackShotId: shot.FallbackShotId);
            return new EditorShotPreviewPlan(resolved, selfExcluded, targetVisible, true, shot.DurationTicks > 0 ? shot.DurationTicks : 160, excludedUnitId);
        }

        // Spline / dolly / fixed keyframes: evaluate the Catmull-Rom rail at sampleT when requested.
        if (shot.Keyframes is { Count: > 0 } && shot.Mode is CameraShotMode.Spline or CameraShotMode.Dolly or CameraShotMode.Fixed)
        {
            var plan = new EditorShotPreviewPlan(shot, false, targetVisible, true, shot.DurationTicks > 0 ? shot.DurationTicks : 160);
            return plan;
        }

        var pointTarget = new StoryCameraTarget(StoryCameraTargetKind.Point, Point: new Vec2(targetPoint.X, targetPoint.Z));
        var resolvedShot = shot with
        {
            Target = pointTarget,
            LookAt = shot.LookAt is not null && TryResolveEditorTarget(doc, shot.LookAt, out _, out _)
                ? shot.LookAt
                : shot.LookAt
        };
        return new EditorShotPreviewPlan(
            resolvedShot,
            false,
            targetVisible,
            false,
            shot.DurationTicks > 0 ? shot.DurationTicks : 160);
    }

    private static CameraShotDefinition ResolvePlanShotAtSample(EditorShotPreviewPlan plan, float sampleT)
    {
        var shot = plan.Shot;
        if (plan.HasKeyframes && shot.Keyframes is { Count: > 0 } keys &&
            shot.Mode is CameraShotMode.Spline or CameraShotMode.Dolly or CameraShotMode.Fixed)
        {
            CameraDirector.EvaluateKeyframe(keys, Math.Clamp(sampleT, 0f, 1f), out var position, out var lookAt, out var fov, out var roll);
            return new CameraShotDefinition(
                shot.Id,
                shot.Name,
                CameraShotMode.Fixed,
                Target: shot.Target,
                Keyframes: new[]
                {
                    new CameraKeyframeDefinition(
                        0f,
                        new Vec3(position.X, position.Y, position.Z),
                        new Vec3(lookAt.X, lookAt.Y, lookAt.Z),
                        fov,
                        roll)
                },
                Fov: shot.Fov ?? fov,
                DurationTicks: shot.DurationTicks,
                BlendTicks: shot.BlendTicks,
                Ease: shot.Ease,
                Follow: shot.Follow,
                Shake: shot.Shake,
                IgnoreFog: shot.IgnoreFog,
                Letterbox: shot.Letterbox,
                SuppressHud: shot.SuppressHud,
                PipInset: shot.PipInset,
                FallbackShotId: shot.FallbackShotId);
        }

        return shot;
    }

    private AccessibilitySettings EditorPreviewSettings() =>
        _accessibilitySettings with { ReduceMotion = _editorPreviewReduceMotion || _accessibilitySettings.ReduceMotion };

    private void ApplyEditorPreviewAccessibility()
    {
        if (_world is null)
        {
            return;
        }

        _world.SetAccessibilitySettings(_editorPreviewActive ? EditorPreviewSettings() : _accessibilitySettings);
        if (_editorPreviewActive)
        {
            _world.CameraDirector.Configure(20, EditorPreviewSettings());
        }
    }

    private void SeekEditorCameraDirector(CameraShotDefinition shot, float sampleT)
    {
        if (_world is null)
        {
            return;
        }

        _world.CameraDirector.Configure(20, EditorPreviewSettings());
        _world.CameraDirector.PlayTestShot(shot, null, _world);
        var duration = shot.DurationTicks > 0 ? shot.DurationTicks : 160;
        var targetElapsed = Math.Clamp(sampleT, 0f, 1f) * duration / 20f;
        if (shot.Keyframes is { Count: > 0 })
        {
            targetElapsed = 0f;
        }

        if (targetElapsed <= 0f)
        {
            _world.CameraDirector.Update(null, null, 0.0, _world);
            return;
        }

        var chunks = Math.Max(1, (int)MathF.Ceiling(targetElapsed / 0.5f));
        var step = targetElapsed / chunks;
        for (var i = 0; i < chunks; i++)
        {
            _world.CameraDirector.Update(null, null, step, _world);
        }
    }

    private EditorShotPreviewOutcome PreviewEditorCameraShot(string shotId, float sampleT, bool persistent, bool capture = false, string? outputPath = null)
    {
        if (_editorSession is null || _world is null)
        {
            return new EditorShotPreviewOutcome(false, null, shotId, sampleT, "none", 0f, false, false, "Editor session unavailable.");
        }

        var doc = _editorSession.Document;
        var shot = doc.CameraShots.FirstOrDefault(candidate => string.Equals(candidate.Id, shotId, StringComparison.Ordinal))
                   ?? doc.CameraShots.FirstOrDefault(candidate => string.Equals(candidate.Id, shotId, StringComparison.OrdinalIgnoreCase));
        if (shot is null)
        {
            return new EditorShotPreviewOutcome(false, null, shotId, sampleT, "none", 0f, false, false, $"Camera shot '{shotId}' does not exist.");
        }

        return PreviewEditorCameraShotDefinition(shot, sampleT, persistent, capture, outputPath);
    }

    private EditorShotPreviewOutcome PreviewEditorCameraShotDefinition(CameraShotDefinition shot, float sampleT, bool persistent, bool capture = false, string? outputPath = null)
    {
        if (_editorSession is null || _world is null)
        {
            return new EditorShotPreviewOutcome(false, null, shot.Id, sampleT, "none", 0f, false, false, "Editor session unavailable.");
        }

        var doc = _editorSession.Document;
        var plan = BuildEditorShotPreviewPlan(doc, shot);
        if (plan is null)
        {
            return new EditorShotPreviewOutcome(false, null, shot.Id, sampleT, shot.Mode.ToString(), 0f, false, false, "Unable to resolve shot target.");
        }

        var resolved = ResolvePlanShotAtSample(plan, sampleT);
        var staticFrame = capture || !persistent || sampleT > 0.0001f;
        if (persistent && !capture)
        {
            if (_editorDirectorMode)
            {
                SetEditorDirectorMode(false);
            }

            StopEditorCameraPreview();
        }
        else if (capture)
        {
            // Preserve any active editor preview / director camera state around capture.
            if (_editorPreviewActive || _editorDirectorMode)
            {
                // Capture is a one-off framing operation; camera state is restored afterward.
            }

            if (_editorDirectorMode)
            {
                _world.SetCinematicCameraMode(perspective: false, orthoTacticalFocus: false);
                _world.RestorePlayerCameraState();
            }

            if (_editorPreviewActive)
            {
                _world.CameraDirector.Reset(_world);
                _editorPreviewActive = false;
                _editorPreviewStatic = false;
                _editorPreviewShotId = null;
            }
        }

        _world.SetAccessibilitySettings(EditorPreviewSettings());
        SeekEditorCameraDirector(resolved, staticFrame ? (sampleT > 0f || plan.HasKeyframes ? sampleT : 0f) : 0f);
        if (staticFrame)
        {
            _world.CameraDirector.Update(null, null, 0.0, _world);
        }

        var hasPose = _world.CameraDirector.HasValidPose;
        var pose = _world.CameraDirector.CurrentPose;
        var clearance = hasPose
            ? pose.Position.Y - _world.TerrainHeightAtPosition(new Vec2(pose.Position.X, pose.Position.Z))
            : 0f;
        if (float.IsNaN(clearance) || float.IsInfinity(clearance))
        {
            clearance = 0f;
        }

        var outcome = new EditorShotPreviewOutcome(
            true,
            null,
            shot.Id,
            Math.Clamp(sampleT, 0f, 1f),
            shot.Mode.ToString(),
            clearance,
            plan.SelfExcluded,
            plan.TargetVisible);

        if (capture)
        {
            string? savedPath = null;
            string? captureError = null;
            try
            {
                savedPath = string.IsNullOrWhiteSpace(outputPath)
                    ? Path.Combine(Path.GetTempPath(), $"vibecraft-shot-{SanitizePackToken(shot.Id)}-{Guid.NewGuid():N}.png")
                    : Path.GetFullPath(outputPath!);
                var directory = Path.GetDirectoryName(savedPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                try
                {
                    RenderingServer.ForceDraw();
                }
                catch
                {
                    // Best-effort frame flush; stage texture is still readable when present.
                }

                var image = _world.CaptureStageImage();
                if (image is null || image.GetWidth() <= 0 || image.GetHeight() <= 0)
                {
                    image = Image.CreateEmpty(640, 360, false, Image.Format.Rgba8);
                    image.Fill(new Color(0.04f, 0.07f, 0.11f));
                }

                var error = image.SavePng(savedPath);
                if (error != Error.Ok)
                {
                    var fallback = Image.CreateEmpty(640, 360, false, Image.Format.Rgba8);
                    fallback.Fill(new Color(0.04f, 0.07f, 0.11f));
                    error = fallback.SavePng(savedPath);
                }

                if (error != Error.Ok)
                {
                    captureError = $"SavePng failed: {error}";
                }
            }
            catch (Exception exception)
            {
                captureError = exception.Message;
            }

            _world.CameraDirector.Reset(_world);
            _world.SetEditorPovExcludedUnit(null);
            _world.SetAccessibilitySettings(_editorPreviewActive ? EditorPreviewSettings() : _accessibilitySettings);
            if (_editorDirectorMode)
            {
                ApplyEditorDirectorCamera();
            }

            return new EditorShotPreviewOutcome(
                captureError is null,
                savedPath,
                shot.Id,
                outcome.SampleT,
                outcome.Mode,
                outcome.TerrainClearance,
                outcome.SelfExcluded,
                outcome.TargetVisible,
                captureError);
        }

        _editorPreviewActive = true;
        _editorPreviewStatic = staticFrame;
        _editorPreviewShotId = shot.Id;
        if (!persistent)
        {
            // Scrub frames stay frozen until stopped or re-scrubbed.
            _editorPreviewStatic = true;
        }

        if (persistent && !staticFrame)
        {
            _world.CameraDirector.Update(null, null, 0.0, _world);
        }

        ApplyEditorPreviewAccessibility();
        _world.SetEditorPovExcludedUnit(plan.ExcludedUnitId);

        ShowEditorStatus($"Previewing shot '{shot.Id}' [{shot.Mode}] t={outcome.SampleT:0.00} clearance={outcome.TerrainClearance:0.00}m.");
        _worldOverlayCanvas?.QueueRedraw();
        return outcome;
    }

    private void StopEditorCameraPreview(bool restoreDirector = true)
    {
        if (_world is null)
        {
            _editorPreviewActive = false;
            _editorPreviewStatic = false;
            _editorPreviewShotId = null;
            _editorAtmospherePreview = null;
            return;
        }

        if (_world.CameraDirector.IsShotActive || _editorPreviewActive)
        {
            _world.CameraDirector.Reset(_world);
        }

        _editorPreviewActive = false;
        _editorPreviewStatic = false;
        _editorPreviewShotId = null;
        _editorPreviewSequenceId = null;
        _editorPreviewSequenceTick = 0;
        _world.SetPovExcludedUnit(null);
        _world.SetEditorPovExcludedUnit(null);
        _world.SetFogOverride(false);
        _world.SetPipInset(false, null);
        _world.SetAccessibilitySettings(_accessibilitySettings);

        if (_editorAtmospherePreview is not null)
        {
            _editorAtmospherePreview = null;
            _world.SetEditorAtmosphere(null, 0f, 0.0, null);
        }

        if (restoreDirector && _editorDirectorMode)
        {
            ApplyEditorDirectorCamera();
        }
        else if (!_editorDirectorMode)
        {
            _world.SetCinematicCameraMode(perspective: false, orthoTacticalFocus: false);
            _world.UpdateEditorView(_editorCellSize, _editorCameraCenter, 0);
        }

        _worldOverlayCanvas?.QueueRedraw();
    }

    private void PreviewEditorAtmosphere(string biome, float quietIntensity)
    {
        if (_world is null)
        {
            return;
        }

        _editorAtmospherePreview = new StoryAtmosphereState(biome, Math.Clamp(quietIntensity, 0f, 1f), 0);
        _world.SetEditorAtmosphere(biome, Math.Clamp(quietIntensity, 0f, 1f), 0.0, _editorSession?.Document.QuietZones);
        ShowEditorStatus($"Atmosphere preview: {biome} quiet={quietIntensity:0.00}.");
    }

    private void ProcessEditorAtmospherePreview(double delta)
    {
        if (_world is null || _editorAtmospherePreview is null || _screen != ScreenMode.MapEditor)
        {
            return;
        }

        if (_editorSession is not null && _editorAtmospherePreview is StoryAtmosphereState state)
        {
            _world.SetEditorAtmosphere(state.Biome, state.QuietIntensity, delta, _editorSession.Document.QuietZones);
        }
    }

    private void ApplyEditorSequencePreview(string sequenceId, int tick, bool live)
    {
        if (_editorSession is null)
        {
            return;
        }

        var sequence = _editorSession.Document.StorySequences.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, sequenceId, StringComparison.Ordinal));
        if (sequence is null)
        {
            ShowEditorStatus($"Sequence '{sequenceId}' not found.");
            return;
        }

        _editorPreviewSequenceId = sequence.Id;
        _editorPreviewSequenceTick = Math.Max(0, tick);
        _mapEditorView?.SetStoryPlayheadTick(_editorPreviewSequenceTick);
        _mapEditorView?.SelectStoryItem(StorySelectionKind.Sequence, sequence.Id);

        var cameraStep = sequence.StepList
            .Where(step => step.Kind == StorySequenceStepKind.CameraShot &&
                           step.AtTick <= Math.Max(0, tick) &&
                           !string.IsNullOrWhiteSpace(step.ShotId))
            .OrderByDescending(step => step.AtTick)
            .FirstOrDefault();
        if (cameraStep?.ShotId is string shotId && _editorSession.Document.CameraShots.Any(shot => shot.Id == shotId))
        {
            if (live)
            {
                PreviewEditorCameraShot(shotId, 0f, persistent: true);
            }
            else
            {
                var duration = Math.Max(1, sequence.StepList
                    .Where(step => step.AtTick > cameraStep.AtTick)
                    .Select(step => step.AtTick - cameraStep.AtTick)
                    .DefaultIfEmpty(Math.Max(60, cameraStep.DurationTicks > 0 ? cameraStep.DurationTicks : 120))
                    .Min());
                var sample = Math.Clamp((tick - cameraStep.AtTick) / (float)duration, 0f, 1f);
                PreviewEditorCameraShot(shotId, sample, persistent: false);
            }
        }
        else
        {
            var dialogue = sequence.StepList
                .Where(step => step.Kind == StorySequenceStepKind.Dialogue && step.AtTick <= tick)
                .OrderBy(step => step.AtTick)
                .LastOrDefault();
            ShowEditorStatus(dialogue is null
                ? $"Sequence '{sequence.Id}' @ StoryTick {tick}."
                : $"Sequence '{sequence.Id}' @ {tick}: {dialogue.Speaker}: {dialogue.Text}");
        }
    }

    private void ProcessEditorStoryPreview(double delta)
    {
        if (_world is null || !_editorPreviewActive)
        {
            return;
        }

        if (_editorPreviewStatic || _editorPreviewShotId is null)
        {
            return;
        }

        _world.CameraDirector.Configure(20, EditorPreviewSettings());
        _world.CameraDirector.Update(null, null, delta, _world);
    }

    // ---------------------------------------------------------------------
    // Story Studio 3D gizmos / overlay drawing
    // ---------------------------------------------------------------------

    private Vector2 ProjectWorld3D(Vector3 point)
    {
        if (_world is null)
        {
            return Vector2.Zero;
        }

        return _world.ProjectWorldToScreen(new Vec2(point.X, point.Z), point.Y, 0f);
    }

    private void DrawGroundCircle(Vec2 center, float radius, Color color, float width)
    {
        if (_world is null || radius <= 0.01f)
        {
            return;
        }

        const int segments = 32;
        var points = new Vector2[segments + 1];
        for (var i = 0; i < segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            var world = center + new Vec2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
            var height = _world.TerrainHeightAtPosition(world) + 0.06f;
            points[i] = ProjectWorld3D(new Vector3(world.X, height, world.Y));
        }

        points[segments] = points[0];
        DrawPolyline(points, color, width);
    }

    private void DrawStoryStudioGizmos(MapDocument doc, Font font)
    {
        if (_world is null || _mapEditorView is null)
        {
            return;
        }

        var show = _mapEditorView.StoryStudioMode || _editorPreviewActive || _editorDirectorMode;
        if (!show)
        {
            return;
        }

        // Quiet zones: radius rings + expansion preview + rect bounds.
        foreach (var zone in doc.QuietZones)
        {
            var selected = _mapEditorView.SelectedStoryItem.Kind == StorySelectionKind.QuietZone &&
                           _mapEditorView.SelectedStoryItem.Key == zone.Id;
            var color = selected ? new Color("ff86c8") : new Color(0.80f, 0.42f, 0.78f, 0.72f);
            if (zone.Shape == MapAreaShape.Circle)
            {
                DrawGroundCircle(zone.Center, zone.Radius, color, selected ? 2.6f : 1.6f);
                if (zone.MaxRadius is float maxRadius && maxRadius > zone.Radius)
                {
                    DrawGroundCircle(zone.Center, maxRadius, new Color(color, 0.35f), 1.2f);
                }

                var centerScreen = ProjectWorld3D(new Vector3(zone.Center.X, _world.TerrainHeightAtPosition(zone.Center) + 0.4f, zone.Center.Y));
                DrawPill($"{zone.Id} r{zone.Radius:0.0}", centerScreen, color);
            }
            else
            {
                var corners = new[]
                {
                    new Vec2(zone.Min.X, zone.Min.Y),
                    new Vec2(zone.Max.X, zone.Min.Y),
                    new Vec2(zone.Max.X, zone.Max.Y),
                    new Vec2(zone.Min.X, zone.Max.Y)
                };
                var points = corners.Select(corner => ProjectWorld3D(
                    new Vector3(corner.X, _world.TerrainHeightAtPosition(corner) + 0.05f, corner.Y))).ToArray();
                DrawColoredPolygon(points, new Color(color, 0.10f));
                for (var i = 0; i < 4; i++)
                {
                    DrawLine(points[i], points[(i + 1) % 4], color, selected ? 2.4f : 1.5f);
                }

                DrawPill(zone.Id, (points[0] + points[2]) * 0.5f, color);
            }
        }

        // Objective region drag rings.
        foreach (var objective in doc.Objectives)
        {
            if (!objective.HasRegion || objective.RegionCenter is not Vec2 regionCenter)
            {
                continue;
            }

            var selected = _mapEditorView.SelectedStoryItem.Kind == StorySelectionKind.Objective &&
                           _mapEditorView.SelectedStoryItem.Key == objective.Id;
            var color = selected ? new Color("ffd166") : objective.Primary ? new Color("7fe0a5") : new Color("93a8bb");
            DrawGroundCircle(regionCenter, objective.RegionRadius, color, selected ? 2.4f : 1.4f);
            var centerScreen = ProjectWorld3D(new Vector3(regionCenter.X, _world.TerrainHeightAtPosition(regionCenter) + 0.35f, regionCenter.Y));
            DrawPill(objective.Id, centerScreen, color);
        }

        // Narrative prop rings.
        foreach (var prop in doc.Props)
        {
            var selected = _mapEditorView.SelectedStoryItem.Kind == StorySelectionKind.Prop &&
                           _mapEditorView.SelectedStoryItem.Key == prop.Id;
            var color = selected ? new Color("ffd166") : new Color(0.82f, 0.66f, 0.36f, 0.72f);
            var radius = MathF.Max(0.8f, 1.25f * prop.Scale);
            DrawGroundCircle(prop.Position, radius, color, selected ? 2.4f : 1.4f);
            var yaw = prop.YawDeg * MathF.PI / 180f;
            var arrowEnd = prop.Position + new Vec2(MathF.Sin(yaw) * radius * 1.4f, MathF.Cos(yaw) * radius * 1.4f);
            var a = ProjectWorld3D(new Vector3(prop.Position.X, _world.TerrainHeightAtPosition(prop.Position) + 0.2f, prop.Position.Y));
            var b = ProjectWorld3D(new Vector3(arrowEnd.X, _world.TerrainHeightAtPosition(arrowEnd) + 0.2f, arrowEnd.Y));
            DrawLine(a, b, color, selected ? 2.4f : 1.4f);
            DrawPill(prop.Label ?? prop.Id, a + new Vector2(0f, -10f), color);
        }

        // Actor facing arrows for pre-placed units.
        foreach (var unit in doc.PreplacedUnits)
        {
            var ground = _world.TerrainHeightAtPosition(unit.Position) + 0.12f;
            var yaw = unit.FacingDeg * MathF.PI / 180f;
            var dir = new Vec2(MathF.Sin(yaw), MathF.Cos(yaw));
            var start = new Vector3(unit.Position.X, ground, unit.Position.Y);
            var endWorld = unit.Position + dir * 1.6f;
            var end = new Vector3(endWorld.X, _world.TerrainHeightAtPosition(endWorld) + 0.12f, endWorld.Y);
            var a = ProjectWorld3D(start);
            var b = ProjectWorld3D(end);
            var color = unit.StoryRole is StoryUnitRole.Hero
                ? new Color("7fe0a5")
                : unit.StoryRole is StoryUnitRole.Boss
                    ? new Color("ff7568")
                    : new Color(0.72f, 0.86f, 0.96f, 0.72f);
            DrawLine(a, b, color, 1.6f);
            var side = (b - a).Orthogonal().Normalized() * 5f;
            DrawColoredPolygon(new[] { b, b - (b - a).Normalized() * 10f + side, b - (b - a).Normalized() * 10f - side }, color);
            if (unit.StoryRole is not null || !string.IsNullOrWhiteSpace(unit.DisplayName))
            {
                DrawPill(unit.DisplayName ?? unit.Id, a + new Vector2(0f, -14f), color);
            }
        }

        // Camera shots: frustum wireframes, spline Catmull-Rom rails, keyframe markers, look-at beams.
        foreach (var shot in doc.CameraShots)
        {
            var selected = _mapEditorView.SelectedStoryItem.Kind is StorySelectionKind.CameraShot or StorySelectionKind.CameraKeyframe &&
                           _mapEditorView.SelectedStoryItem.Key == shot.Id;
            var color = selected ? new Color("ffd166") : new Color(0.38f, 0.84f, 1f, 0.62f);

            var keys = shot.Keyframes;
            if (keys is { Count: > 0 })
            {
                // Spline rail sampled with the same Catmull-Rom evaluation used at runtime.
                var samples = 28;
                var rail = new Vector2[samples + 1];
                for (var i = 0; i <= samples; i++)
                {
                    var t = i / (float)samples;
                    CameraDirector.EvaluateKeyframe(keys, t, out var pos, out var look, out _, out _);
                    rail[i] = ProjectWorld3D(pos);
                }

                DrawPolyline(rail, new Color(color, selected ? 0.95f : 0.55f), selected ? 2.4f : 1.4f);
                for (var i = 0; i < keys.Count; i++)
                {
                    var key = keys[i];
                    var keyScreen = ProjectWorld3D(new Vector3(key.Position.X, key.Position.Y, key.Position.Z));
                    var selectedKey = selected &&
                                      _mapEditorView.SelectedStoryItem.Kind == StorySelectionKind.CameraKeyframe &&
                                      _mapEditorView.SelectedStoryItem.Index == i;
                    DrawCircle(keyScreen, selectedKey ? 7f : 5f, selectedKey ? new Color("ffd166") : new Color("9fe6ff"));
                    DrawArc(keyScreen, selectedKey ? 9f : 7f, 0f, MathF.Tau, 18, Colors.White, 1f);
                    DrawString(font, keyScreen + new Vector2(7f, -6f), $"K{i + 1}@{key.T:0.00}", HorizontalAlignment.Left, -1, 9, color);
                    var lookScreen = ProjectWorld3D(new Vector3(key.LookAt.X, key.LookAt.Y, key.LookAt.Z));
                    DrawLine(keyScreen, lookScreen, new Color(1f, 0.82f, 0.4f, selected ? 0.75f : 0.35f), 1f);
                }
            }

            // Frustum + look-at beam from a representative pose (first keyframe or orbit approximation).
            Vector3 camPos;
            Vector3 targetPos;
            float fov;
            if (keys is { Count: > 0 })
            {
                camPos = new Vector3(keys[0].Position.X, keys[0].Position.Y, keys[0].Position.Z);
                targetPos = new Vector3(keys[0].LookAt.X, keys[0].LookAt.Y, keys[0].LookAt.Z);
                fov = keys[0].Fov <= 0f ? 55f : keys[0].Fov;
            }
            else
            {
                camPos = new Vector3(doc.Width * 0.5f, 6f, doc.Height * 0.5f);
                targetPos = new Vector3(doc.Width * 0.5f, 0.6f, doc.Height * 0.5f);
                var targetVisible = TryResolveEditorTarget(doc, shot.Target, out var targetPoint, out var targetUnit);
                if (targetVisible)
                {
                    targetPos = targetPoint;
                    if (targetUnit is not null && shot.Mode is CameraShotMode.UnitPov or CameraShotMode.OverShoulder)
                    {
                        TryGetEditorUnitPose(targetUnit, shot.EyeHeightRatio, shot.EyeHeightOverride, shot.ForwardOffset, out var unitPose);
                        if (shot.Mode == CameraShotMode.UnitPov)
                        {
                            camPos = unitPose.HeadPosition;
                            targetPos = camPos + unitPose.Forward * 10f;
                        }
                        else
                        {
                            var offset = shot.Offset is { } authoredOffset
                                ? new Vector3(authoredOffset.X, authoredOffset.Y, authoredOffset.Z)
                                : new Vector3(0.75f, 0.35f, 3.2f);
                            camPos = unitPose.WorldPosition + Vector3.Up * (unitPose.EyeHeight + offset.Y)
                                     - unitPose.Forward * MathF.Max(0.8f, offset.Z) + unitPose.Right * offset.X;
                            targetPos = unitPose.WorldPosition + Vector3.Up * (unitPose.EyeHeight * 0.72f) + unitPose.Forward * 2.4f;
                        }
                    }
                    else
                    {
                        var yaw = shot.Yaw ?? 35f;
                        var pitch = shot.Pitch ?? -30f;
                        var distance = MathF.Max(1.5f, shot.Distance ?? 10f);
                        if (shot.Mode == CameraShotMode.Fixed && shot.Offset is { } offset)
                        {
                            camPos = targetPos + new Vector3(offset.X, offset.Y, offset.Z);
                        }
                        else
                        {
                            var rotation = Basis.FromEuler(new Vector3(
                                pitch * MathF.PI / 180f,
                                yaw * MathF.PI / 180f,
                                0f));
                            var forward = rotation * new Vector3(0f, 0f, -1f);
                            camPos = targetPos - forward * distance;
                        }
                    }
                }

                fov = CameraDirector.ClampFov(shot.Fov ?? 55f);
            }

            var direction = (targetPos - camPos);
            if (direction.LengthSquared() < 1e-4f)
            {
                direction = new Vector3(0f, 0f, -1f);
            }

            var forwardDir = direction.Normalized();
            var up = MathF.Abs(forwardDir.Dot(Vector3.Up)) > 0.98f ? Vector3.Right : Vector3.Up;
            var right = forwardDir.Cross(up).Normalized();
            var camUp = right.Cross(forwardDir).Normalized();
            var far = 2.4f;
            var halfHeight = MathF.Tan(Mathf.DegToRad(fov) * 0.5f) * far;
            var halfWidth = halfHeight * 1.6f;
            var farCenter = camPos + forwardDir * far;
            var corners = new[]
            {
                farCenter + right * halfWidth + camUp * halfHeight,
                farCenter - right * halfWidth + camUp * halfHeight,
                farCenter - right * halfWidth - camUp * halfHeight,
                farCenter + right * halfWidth - camUp * halfHeight
            };
            var camScreen = ProjectWorld3D(camPos);
            var cornerScreens = corners.Select(ProjectWorld3D).ToArray();
            for (var i = 0; i < 4; i++)
            {
                DrawLine(camScreen, cornerScreens[i], color, selected ? 1.8f : 1f);
                DrawLine(cornerScreens[i], cornerScreens[(i + 1) % 4], color, selected ? 1.8f : 1f);
            }

            DrawLine(camScreen, ProjectWorld3D(targetPos), new Color(1f, 0.82f, 0.4f, selected ? 0.9f : 0.42f), selected ? 1.8f : 1f);
            var targetScreen = ProjectWorld3D(targetPos);
            DrawArc(targetScreen, 6f, 0f, MathF.Tau, 16, new Color(1f, 0.82f, 0.4f, 0.9f), 1.4f);
            DrawPill(shot.Id, camScreen + new Vector2(0f, -12f), color);
        }

        // Choreography paths (selected sequence).
        var activeSequenceId = _mapEditorView.SelectedStoryItem.Kind is StorySelectionKind.Sequence or StorySelectionKind.SequenceStep
            ? _mapEditorView.SelectedStoryItem.Key
            : _editorPreviewSequenceId;
        var activeSequence = doc.StorySequences.FirstOrDefault(sequence =>
            string.Equals(sequence.Id, activeSequenceId, StringComparison.Ordinal));
        if (activeSequence is not null)
        {
            var stepIndex = 0;
            foreach (var step in activeSequence.StepList)
            {
                var highlight = _mapEditorView.SelectedStoryItem.Kind == StorySelectionKind.SequenceStep &&
                                _mapEditorView.SelectedStoryItem.Index == stepIndex;
                stepIndex++;
                if (step.Kind is not (StorySequenceStepKind.UnitMovePath or StorySequenceStepKind.UnitFace or StorySequenceStepKind.UnitAnimate))
                {
                    continue;
                }

                var unit = doc.PreplacedUnits.FirstOrDefault(candidate =>
                               (!string.IsNullOrWhiteSpace(step.UnitId) && string.Equals(candidate.Id, step.UnitId, StringComparison.Ordinal)) ||
                               (!string.IsNullOrWhiteSpace(step.TargetTag) && string.Equals(candidate.Tag, step.TargetTag, StringComparison.Ordinal)) ||
                               (!string.IsNullOrWhiteSpace(step.TargetId) && string.Equals(candidate.Id, step.TargetId, StringComparison.Ordinal)))
                           ?? doc.PreplacedUnits.FirstOrDefault();
                if (unit is null)
                {
                    continue;
                }

                var start = new Vector3(unit.Position.X, _world.TerrainHeightAtPosition(unit.Position) + 0.15f, unit.Position.Y);
                var pathColor = highlight ? new Color("ff86c8") : new Color(0.86f, 0.50f, 0.72f, 0.55f);
                if (step.Kind == StorySequenceStepKind.UnitMovePath)
                {
                    var previous = start;
                    foreach (var waypoint in step.Path ?? Array.Empty<Vec2>())
                    {
                        var next = new Vector3(waypoint.X, _world.TerrainHeightAtPosition(waypoint) + 0.15f, waypoint.Y);
                        var a = ProjectWorld3D(previous);
                        var b = ProjectWorld3D(next);
                        DrawLine(a, b, pathColor, highlight ? 2.2f : 1.4f);
                        DrawCircle(b, highlight ? 5.5f : 4f, pathColor);
                        DrawString(font, b + new Vector2(5f, -4f), $"@{waypoint.X:0.0},{waypoint.Y:0.0}", HorizontalAlignment.Left, -1, 8, pathColor);
                        previous = next;
                    }
                }
                else
                {
                    var marker = ProjectWorld3D(start + Vector3.Up * 1.1f);
                    DrawArc(marker, 9f, 0f, MathF.Tau, 16, pathColor, highlight ? 2.2f : 1.2f);
                    DrawString(font, marker + new Vector2(8f, -6f), step.Kind == StorySequenceStepKind.UnitFace ? "face" : (step.Clip?.ToString() ?? "anim"), HorizontalAlignment.Left, -1, 8, pathColor);
                }
            }
        }
    }

    private void DrawStoryTriggerFlowLinks(MapDocument doc, Font font)
    {
        if (_mapEditorView is null || _world is null)
        {
            return;
        }

        var triggerTasks = doc.Triggers.SelectMany(trigger => trigger.TaskList.Select(task => (trigger, task)))
            .Where(pair => pair.task.Kind == TriggerTaskKind.PlayStorySequence && !string.IsNullOrWhiteSpace(pair.task.TargetId))
            .ToArray();
        if (triggerTasks.Length == 0)
        {
            return;
        }

        foreach (var (trigger, task) in triggerTasks)
        {
            var sequence = doc.StorySequences.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, task.TargetId, StringComparison.Ordinal));
            if (sequence is null)
            {
                continue;
            }

            Vec2? anchor = null;
            foreach (var step in sequence.StepList)
            {
                if (step.Kind == StorySequenceStepKind.CameraShot && !string.IsNullOrWhiteSpace(step.ShotId))
                {
                    var shot = doc.CameraShots.FirstOrDefault(candidate => candidate.Id == step.ShotId);
                    if (shot?.Target is not null && TryResolveEditorTarget(doc, shot.Target, out var point, out _))
                    {
                        anchor = new Vec2(point.X, point.Z);
                        break;
                    }
                }

                if (step.Kind is StorySequenceStepKind.ObjectiveAdd or StorySequenceStepKind.ObjectiveComplete or StorySequenceStepKind.ObjectiveFail &&
                    !string.IsNullOrWhiteSpace(step.ObjectiveId))
                {
                    var objective = doc.Objectives.FirstOrDefault(candidate => candidate.Id == step.ObjectiveId);
                    if (objective?.AreaId is string areaId)
                    {
                        var area = doc.Areas.FirstOrDefault(candidate => candidate.Id == areaId);
                        anchor ??= area?.TargetPoint;
                    }
                    else if (objective?.RegionCenter is Vec2 center)
                    {
                        anchor ??= center;
                    }
                }

                if (step.Kind == StorySequenceStepKind.ModifyTerrain && !string.IsNullOrWhiteSpace(step.AreaId))
                {
                    var area = doc.Areas.FirstOrDefault(candidate => candidate.Id == step.AreaId);
                    anchor ??= area?.TargetPoint;
                }
            }

            if (anchor is Vec2 target)
            {
                var triggerLabel = $"TRIGGER {trigger.Id}";
                var screen = ProjectWorld3D(new Vector3(target.X, _world.TerrainHeightAtPosition(target) + 0.7f, target.Y));
                DrawLine(screen, screen + new Vector2(24f, -18f), new Color(0.55f, 0.9f, 1f, 0.75f), 1.4f);
                DrawPill($"{triggerLabel} → {sequence.Id}", screen + new Vector2(24f, -18f), new Color("8fe6ff"));
            }
        }
    }
}
