using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>Rich roster unlock record (kind/slot/id) while observation exposes ids.</summary>
public sealed record StoryRosterUnlock(string Kind, string Id, string? Owner, int StoryTick);

public sealed record StoryDirectorSaveState(
    string? ActiveCameraShotId = null,
    CameraShotDefinition? ActiveCameraShot = null,
    Dictionary<string, int>? SequenceFinishedCounts = null,
    StoryEvent[]? Events = null);

/// <summary>
/// Deterministic dual-clock story runtime. StoryTick always advances while
/// SimTick is frozen whenever a holdSimulation sequence is active.
/// </summary>
public sealed class StoryDirector
{
    public const int BarkMinimumSpacingTicks = 180;
    public const int DefaultDialogueDurationTicks = 120;
    public const int DefaultHeroReviveDelayTicks = 300;
    public const int DefaultBleedoutTicks = 180;
    public const float DefaultRescueRadius = 2f;

    private sealed class ActiveSequence
    {
        public ActiveSequence(
            StorySequenceDefinition definition,
            int startStoryTick,
            StoryMusicMood previousMusicMood,
            string? previousAtmosphereBiome,
            float previousQuietIntensity,
            int previousAtmosphereDurationTicks)
        {
            Definition = definition;
            StartStoryTick = startStoryTick;
            PreviousMusicMood = previousMusicMood;
            PreviousAtmosphereBiome = previousAtmosphereBiome;
            PreviousQuietIntensity = previousQuietIntensity;
            PreviousAtmosphereDurationTicks = previousAtmosphereDurationTicks;
            OrderedSteps = definition.StepList
                .Select((step, index) => (Step: step, Index: index))
                .OrderBy(pair => pair.Step.AtTick)
                .ThenBy(pair => pair.Index)
                .ToArray();
            Processed = new bool[definition.StepList.Count];
        }

        public StorySequenceDefinition Definition { get; }

        public int StartStoryTick { get; }

        public StoryMusicMood PreviousMusicMood { get; }

        public string? PreviousAtmosphereBiome { get; }

        public float PreviousQuietIntensity { get; }

        public int PreviousAtmosphereDurationTicks { get; }

        public (StorySequenceStepDefinition Step, int Index)[] OrderedSteps { get; }

        public bool[] Processed { get; }

        public bool AllProcessed => Processed.All(value => value);
    }

    private sealed class QueuedDialogue
    {
        public QueuedDialogue(StoryLine line, string sequenceId, int declarationIndex)
        {
            Line = line;
            SequenceId = sequenceId;
            DeclarationIndex = declarationIndex;
        }

        public StoryLine Line { get; }

        public string SequenceId { get; }

        public int DeclarationIndex { get; }
    }

    private sealed class ActiveBark
    {
        public ActiveBark(StoryBarkState state)
        {
            State = state;
        }

        public StoryBarkState State { get; }
    }

    private sealed class HeroRuntime
    {
        public HeroRuntime(int unitId, StoryRevivePolicy policy, string? displayName, string? tag)
        {
            UnitId = unitId;
            Policy = policy;
            DisplayName = displayName;
            Tag = tag;
        }

        public int UnitId { get; set; }

        public StoryRevivePolicy Policy { get; set; }

        public string? DisplayName { get; }

        public string? Tag { get; }

        public MatchUnit? Unit { get; set; }

        public bool SeenAlive { get; set; }

        public bool HasFallen { get; set; }

        public int FallenStoryTick { get; set; } = -1;

        public int PendingReviveStoryTick { get; set; } = -1;

        public int RevivedCount { get; set; }

        public Vec2 FallenPosition { get; set; }
    }

    private sealed class HeroRegistration
    {
        public HeroRegistration(int? unitId, string? tag, StoryRevivePolicy policy, string? displayName)
        {
            UnitId = unitId;
            Tag = tag;
            Policy = policy;
            DisplayName = displayName;
        }

        public int? UnitId { get; }

        public string? Tag { get; }

        public StoryRevivePolicy Policy { get; }

        public string? DisplayName { get; }
    }

    private sealed class BossRuntime
    {
        public BossRuntime(int unitId, string displayName, IReadOnlyList<BossPhaseDefinition> phases)
        {
            UnitId = unitId;
            DisplayName = displayName;
            Phases = phases
                .OrderByDescending(phase => phase.HealthPercentThreshold)
                .ToArray();
        }

        public int UnitId { get; set; }

        public string DisplayName { get; }

        public IReadOnlyList<BossPhaseDefinition> Phases { get; }

        public MatchUnit? Unit { get; set; }

        public bool Seen { get; set; }

        public int PhaseIndex { get; set; }

        public int LastCrossedCount { get; set; }

        public float HealthPercent { get; set; } = 1f;

        public bool Defeated { get; set; }
    }

    private sealed class BossRegistration
    {
        public BossRegistration(int? unitId, string? tag, IReadOnlyList<BossPhaseDefinition> phases, string? displayName)
        {
            UnitId = unitId;
            Tag = tag;
            Phases = phases;
            DisplayName = displayName;
        }

        public int? UnitId { get; }

        public string? Tag { get; }

        public IReadOnlyList<BossPhaseDefinition> Phases { get; }

        public string? DisplayName { get; }
    }

    private readonly StoryMissionDefinition? _story;
    private readonly Dictionary<string, StorySequenceDefinition> _sequencesById = new(StringComparer.Ordinal);
    private readonly List<StorySequenceDefinition> _sequences = new();
    private readonly Dictionary<string, CameraShotDefinition> _cameraShotsById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StoryBarkDefinition> _barksById = new(StringComparer.Ordinal);
    private readonly List<StoryBarkDefinition> _barks = new();
    private readonly Dictionary<string, MapAreaDefinition> _areasById = new(StringComparer.Ordinal);
    private readonly List<QuietZoneDefinition> _quietZoneDefinitions = new();
    private readonly List<ActiveSequence> _activeSequences = new();
    private readonly Queue<QueuedDialogue> _dialogueQueue = new();
    private readonly List<StoryLine> _dialogueHistory = new();
    private readonly List<StoryEvent> _events = new();
    private readonly List<ActiveBark> _activeBarks = new();
    private readonly List<StoryBarkState> _barkLog = new();
    private readonly Dictionary<string, int> _barkPlayCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _barkCooldownUntil = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _sequenceFinishedCounts = new(StringComparer.Ordinal);
    private readonly Dictionary<int, float> _committedFacing = new();
    private readonly Dictionary<string, int> _variables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _ledgerFlags = new(StringComparer.Ordinal);
    private readonly List<StoryLedgerWrite> _ledgerWrites = new();
    private readonly List<string> _rosterUnlocks = new();
    private readonly HashSet<string> _rosterUnlockSet = new(StringComparer.Ordinal);
    private readonly List<StoryRosterUnlock> _rosterUnlockEntries = new();
    private readonly Dictionary<int, StoryActorOverride> _actorOverrides = new();
    private readonly Dictionary<int, string> _overrideOwner = new();
    private readonly Dictionary<int, bool> _committedInvulnerability = new();
    private readonly HashSet<string> _pausedAiOwners = new(StringComparer.Ordinal);
    private readonly HashSet<string> _externalInputLocks = new(StringComparer.Ordinal);
    private readonly List<HeroRegistration> _heroRegistrations = new();
    private readonly List<HeroRuntime> _heroRuntimes = new();
    private readonly List<BossRegistration> _bossRegistrations = new();
    private readonly List<BossRuntime> _bossRuntimes = new();
    private readonly HashSet<string> _autoEventTriggers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StoryObjectiveState> _localObjectiveStates = new(StringComparer.Ordinal);

    private StoryLine? _currentDialogue;
    private string? _currentDialogueSourceSequenceId;
    private int _currentDialogueRemainingTicks;
    private StoryChoice? _activeChoice;
    private ActiveSequence? _activeChoiceSequence;
    private StorySequenceStepDefinition? _activeChoiceStep;
    private int _lastBarkStoryTick = -10000;
    private CameraShotDefinition? _activeCameraShot;
    private string? _activeCameraShotId;
    private bool _letterbox;
    private bool _hudVisible = true;
    private bool _hasStepped;
    private bool _defeat;
    private string? _defeatReason;
    private int _simTick;
    private int _storyTick;
    private MatchSimulation? _lastMatch;
    private ObjectiveTracker? _objectiveTracker;
    private DynamicWorldRuntime? _dynamicWorld;
    private CampaignDifficulty _difficulty;
    private int _humanPlayerId;
    private IReadOnlyList<int> _alliedPlayerIds;
    private string? _atmosphereBiome;
    private bool _forceHeroFailMission;
    private float _quietIntensity;
    private int _atmosphereDurationTicks;
    private StoryMusicMood _musicMood = StoryMusicMood.Calm;

    public StoryDirector(
        StoryMissionDefinition? story = null,
        IReadOnlyList<StorySequenceDefinition>? sequences = null,
        IReadOnlyList<CameraShotDefinition>? cameraShots = null,
        IReadOnlyList<StoryBarkDefinition>? barks = null,
        IReadOnlyList<QuietZoneDefinition>? quietZones = null,
        IReadOnlyList<MapPropDefinition>? props = null,
        IReadOnlyList<MapAreaDefinition>? areas = null,
        CampaignDifficulty difficulty = CampaignDifficulty.Standard,
        IReadOnlyDictionary<string, int>? initialVariables = null,
        IReadOnlyDictionary<string, int>? ledgerFlags = null,
        int humanPlayerId = 0,
        IReadOnlyList<int>? alliedPlayerIds = null)
    {
        _story = story;
        _difficulty = difficulty;
        _humanPlayerId = humanPlayerId;
        _alliedPlayerIds = alliedPlayerIds is { Count: > 0 }
            ? alliedPlayerIds.Distinct().OrderBy(id => id).ToArray()
            : new[] { humanPlayerId };
        SetSequences(sequences);
        SetCameraShots(cameraShots);
        SetBarks(barks);
        SetQuietZones(quietZones);
        SetAreas(areas);
        _ = props;
        if (initialVariables is not null)
        {
            foreach (var pair in initialVariables)
            {
                _variables[pair.Key] = pair.Value;
            }
        }

        if (ledgerFlags is not null)
        {
            foreach (var pair in ledgerFlags.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                _ledgerFlags[pair.Key] = pair.Value;
            }
        }
    }

    public StoryDirector(
        IReadOnlyList<StorySequenceDefinition> sequences,
        CampaignDifficulty difficulty = CampaignDifficulty.Standard,
        IReadOnlyDictionary<string, int>? variables = null,
        IReadOnlyDictionary<string, int>? ledgerFlags = null,
        IReadOnlyList<StoryBarkDefinition>? barks = null,
        IReadOnlyList<CameraShotDefinition>? cameraShots = null,
        IReadOnlyList<QuietZoneDefinition>? quietZones = null,
        IReadOnlyList<MapAreaDefinition>? areas = null)
        : this(
            story: null,
            sequences: sequences,
            cameraShots: cameraShots,
            barks: barks,
            quietZones: quietZones,
            props: null,
            areas: areas,
            difficulty: difficulty,
            initialVariables: variables,
            ledgerFlags: ledgerFlags)
    {
    }

    public StoryDirector(
        MatchScenario scenario,
        IReadOnlyList<StorySequenceDefinition>? sequences = null,
        CampaignDifficulty difficulty = CampaignDifficulty.Standard,
        IReadOnlyDictionary<string, int>? variables = null,
        IReadOnlyDictionary<string, int>? ledgerFlags = null)
        : this(
            story: null,
            sequences: sequences,
            cameraShots: null,
            barks: null,
            quietZones: null,
            props: null,
            areas: scenario?.Areas,
            difficulty: difficulty,
            initialVariables: variables,
            ledgerFlags: ledgerFlags)
    {
        ArgumentNullException.ThrowIfNull(scenario);
    }

    public bool IsSimulationHeld => _activeSequences.Any(sequence => sequence.Definition.HoldSimulation);

    public bool IsInputLocked =>
        _externalInputLocks.Count > 0 ||
        _activeSequences.Any(sequence => sequence.Definition.LockInput);

    public IReadOnlyList<string> ActiveSequenceIds =>
        _activeSequences.Select(sequence => sequence.Definition.Id).ToArray();

    public StoryLine? CurrentDialogue => _currentDialogue;

    public int CurrentDialogueRemainingTicks => _currentDialogueRemainingTicks;

    public StoryChoice? ActiveChoice => _activeChoice;

    public StorySequenceStepDefinition? ActiveChoiceStep => _activeChoiceStep;

    public IReadOnlyList<StoryEvent> EventsSinceLastTick => _events;

    public IReadOnlyList<StoryLine> DialogueHistory => _dialogueHistory;

    public int DialogueQueueCount => _dialogueQueue.Count;

    public IReadOnlyList<StoryBarkState> ActiveBarks =>
        _activeBarks.Select(bark => bark.State).ToArray();

    public IReadOnlyList<StoryBarkState> BarkLog => _barkLog;

    public IReadOnlyList<string> RosterUnlocks => _rosterUnlocks;

    public IReadOnlyList<string> UnlockedRosterIds => _rosterUnlocks;

    public IReadOnlyList<StoryRosterUnlock> RosterUnlockEntries => _rosterUnlockEntries;

    public IReadOnlyDictionary<string, int> Variables => _variables;

    public IReadOnlyDictionary<string, int> LedgerFlags => _ledgerFlags;

    public IReadOnlyDictionary<string, int> GrantedLedgerFlags => _ledgerFlags;

    public IReadOnlyList<StoryLedgerWrite> LedgerWrites => _ledgerWrites;

    public IReadOnlyList<StoryActorOverride> ActorOverrides =>
        _actorOverrides.Values.OrderBy(entry => entry.UnitId).ToArray();

    public IReadOnlyCollection<string> PausedAiOwners => _pausedAiOwners;

    public bool LetterboxEnabled => _letterbox;

    public bool HudVisible => _hudVisible;

    public StoryMusicMood MusicMood => _musicMood;

    public string? AtmosphereBiome => _atmosphereBiome;

    public float QuietIntensity => _quietIntensity;

    public StoryAtmosphereState Atmosphere =>
        new(_atmosphereBiome, _quietIntensity, _atmosphereDurationTicks);

    public string? ActiveCameraShotId => _activeCameraShotId;

    public CameraShotDefinition? CurrentCameraShot => _activeCameraShot;

    public int StoryTick => _storyTick;

    public int SimTick => _simTick;

    public CampaignDifficulty Difficulty => _difficulty;

    public int HumanPlayerId => _humanPlayerId;

    public IReadOnlyList<int> AlliedPlayerIds => _alliedPlayerIds;

    public bool IsDefeat => _defeat;

    public string? DefeatReason => _defeatReason;

    public int HeroReviveDelayTicks { get; set; } = DefaultHeroReviveDelayTicks;

    /// <summary>
    /// Curator's Trial "One Draft": when true every registered hero uses the
    /// FailMission revive policy regardless of its authored policy.
    /// </summary>
    public bool ForceHeroFailMission
    {
        get => _forceHeroFailMission;
        set
        {
            _forceHeroFailMission = value;
            if (!value)
            {
                return;
            }

            foreach (var hero in _heroRuntimes)
            {
                hero.Policy = StoryRevivePolicy.FailMission;
            }
        }
    }

    public int BleedoutTicks { get; set; } = DefaultBleedoutTicks;

    public float RescueRadius { get; set; } = DefaultRescueRadius;

    public IReadOnlyList<StoryHeroState> HeroStates =>
        _heroRuntimes
            .OrderBy(hero => hero.UnitId)
            .Select(hero => new StoryHeroState(
                hero.UnitId,
                hero.Policy,
                hero.DisplayName,
                hero.Tag,
                hero.HasFallen,
                hero.FallenStoryTick,
                hero.PendingReviveStoryTick,
                hero.RevivedCount))
            .ToArray();

    public IReadOnlyList<BossPhaseState> BossStates =>
        _bossRuntimes
            .OrderBy(boss => boss.UnitId)
            .Select(BuildBossState)
            .ToArray();

    public IReadOnlyList<BossPhaseState> BossPhases => BossStates;

    public bool HasStoryState => HasStoryFeatures;

    public bool HasStoryFeatures =>
        _story is not null ||
        _sequences.Count > 0 ||
        _barks.Count > 0 ||
        _cameraShotsById.Count > 0 ||
        _quietZoneDefinitions.Count > 0 ||
        _heroRegistrations.Count > 0 ||
        _bossRegistrations.Count > 0 ||
        _activeSequences.Count > 0 ||
        _events.Count > 0;

    public void SetSequences(IReadOnlyList<StorySequenceDefinition>? sequences)
    {
        _sequences.Clear();
        _sequencesById.Clear();
        if (sequences is null)
        {
            return;
        }

        foreach (var sequence in sequences)
        {
            AddSequence(sequence);
        }
    }

    public void AddSequence(StorySequenceDefinition sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        _sequencesById[sequence.Id] = sequence;
        if (!_sequences.Any(existing => string.Equals(existing.Id, sequence.Id, StringComparison.Ordinal)))
        {
            _sequences.Add(sequence);
        }
    }

    public void SetCameraShots(IReadOnlyList<CameraShotDefinition>? cameraShots)
    {
        _cameraShotsById.Clear();
        if (cameraShots is null)
        {
            return;
        }

        foreach (var shot in cameraShots)
        {
            _cameraShotsById[shot.Id] = shot;
        }
    }

    public void AddCameraShot(CameraShotDefinition shot)
    {
        ArgumentNullException.ThrowIfNull(shot);
        _cameraShotsById[shot.Id] = shot;
    }

    public void SetBarks(IReadOnlyList<StoryBarkDefinition>? barks)
    {
        _barks.Clear();
        _barksById.Clear();
        if (barks is null)
        {
            return;
        }

        foreach (var bark in barks)
        {
            AddBark(bark);
        }
    }

    public void AddBark(StoryBarkDefinition bark)
    {
        ArgumentNullException.ThrowIfNull(bark);
        _barksById[bark.Id] = bark;
        if (!_barks.Any(existing => string.Equals(existing.Id, bark.Id, StringComparison.Ordinal)))
        {
            _barks.Add(bark);
        }
    }

    public void SetQuietZones(IReadOnlyList<QuietZoneDefinition>? quietZones)
    {
        _quietZoneDefinitions.Clear();
        if (quietZones is not null)
        {
            _quietZoneDefinitions.AddRange(quietZones);
        }
    }

    public void SetAreas(IReadOnlyList<MapAreaDefinition>? areas)
    {
        _areasById.Clear();
        if (areas is null)
        {
            return;
        }

        foreach (var area in areas)
        {
            _areasById[area.Id] = area;
        }
    }

    public void AttachObjectiveTracker(ObjectiveTracker? tracker)
    {
        _objectiveTracker = tracker;
    }

    public void AttachDynamicWorld(DynamicWorldRuntime? runtime)
    {
        _dynamicWorld = runtime;
    }

    public DynamicWorldRuntime? DynamicWorld => _dynamicWorld;

    public ObjectiveTracker? ObjectiveTracker => _objectiveTracker;

    public void SetDifficulty(CampaignDifficulty difficulty) => _difficulty = difficulty;

    public void SetHumanPlayerId(int playerId) => _humanPlayerId = playerId;

    public void SetAlliedPlayerIds(IReadOnlyList<int>? playerIds)
    {
        _alliedPlayerIds = playerIds is { Count: > 0 }
            ? playerIds.Distinct().OrderBy(id => id).ToArray()
            : new[] { _humanPlayerId };
    }

    public void SetVariable(string variableName, int value)
    {
        if (string.IsNullOrWhiteSpace(variableName))
        {
            return;
        }

        _variables[variableName] = value;
    }

    public void SetLedgerFlag(string flagName, int value)
    {
        if (string.IsNullOrWhiteSpace(flagName))
        {
            return;
        }

        _ledgerFlags[flagName] = value;
        _ledgerWrites.Add(new StoryLedgerWrite(flagName, value, _storyTick));
    }

    public int GetVariable(string variableName) =>
        _variables.TryGetValue(variableName, out var value) ? value : 0;

    public bool GetLedgerFlag(string flagName, out int value) =>
        _ledgerFlags.TryGetValue(flagName, out value);

    public void SetInputLocked(bool locked, string source = "external")
    {
        var changed = locked
            ? _externalInputLocks.Add(source)
            : _externalInputLocks.Remove(source);
        if (changed)
        {
            EmitEvent(locked ? "InputLocked" : "InputUnlocked", source);
        }
    }

    public bool IsAiPaused(string? owner)
    {
        if (_activeSequences.Any(sequence => sequence.Definition.PauseAi))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(owner))
        {
            return _pausedAiOwners.Count > 0;
        }

        var normalized = owner.Trim().ToLowerInvariant();
        return _pausedAiOwners.Contains(normalized) ||
               _pausedAiOwners.Contains("all") ||
               _pausedAiOwners.Contains("enemy") && normalized is "enemy" or "enemy1" or "enemy2";
    }

    public bool IsRosterUnlocked(string id) => _rosterUnlockSet.Contains(id);

    public StoryActorOverride? GetActorOverride(int unitId) =>
        _actorOverrides.TryGetValue(unitId, out var entry) ? entry : null;

    public float? GetForcedFacing(int unitId)
    {
        if (_actorOverrides.TryGetValue(unitId, out var entry) && entry.ForcedFacingDeg is float facing)
        {
            return facing;
        }

        return _committedFacing.TryGetValue(unitId, out var committed) ? committed : null;
    }

    public StoryAnimationClip? GetForcedClip(int unitId) =>
        _actorOverrides.TryGetValue(unitId, out var entry) ? entry.ForcedClip : null;

    public IReadOnlyList<Vec2>? GetWaypoints(int unitId) =>
        _actorOverrides.TryGetValue(unitId, out var entry) ? entry.Waypoints : null;

    public bool IsUnitInvulnerable(int unitId) =>
        (_actorOverrides.TryGetValue(unitId, out var entry) && entry.Invulnerable) ||
        (_committedInvulnerability.TryGetValue(unitId, out var committed) && committed);

    public int GetSequenceFinishedCount(string sequenceId) =>
        !string.IsNullOrWhiteSpace(sequenceId) &&
        _sequenceFinishedCounts.TryGetValue(sequenceId, out var count)
            ? count
            : 0;

    public bool TryAdvanceDialogue()
    {
        if (_currentDialogue is null)
        {
            return false;
        }

        AdvanceDialogue();
        return true;
    }

    public bool TrySkipSequence(string sequenceId, MatchSimulation? match = null)
    {
        if (string.IsNullOrWhiteSpace(sequenceId))
        {
            return false;
        }

        var active = _activeSequences.FirstOrDefault(sequence =>
            string.Equals(sequence.Definition.Id, sequenceId, StringComparison.Ordinal));
        if (active is null || !active.Definition.Skippable)
        {
            return false;
        }

        SkipSequence(sequenceId, match);
        return true;
    }

    public void EnqueueDialogue(string speaker, string? portraitOrFlipbookId, string text, int durationTicks = 0, int priority = 0)
    {
        var line = new StoryLine(
            speaker ?? string.Empty,
            portraitOrFlipbookId,
            text ?? string.Empty,
            durationTicks > 0 ? durationTicks : DefaultDialogueDurationTicks,
            priority);
        _dialogueQueue.Enqueue(new QueuedDialogue(line, string.Empty, -1));
        EmitEvent("Dialogue", $"{line.Speaker}: {line.Text}");
        PromoteDialogueIfIdle();
    }

    public void ShowChoice(string prompt, IReadOnlyList<StoryChoiceOption>? options, string sequenceId = "trigger")
    {
        var safeOptions = options is { Count: > 0 } ? options : Array.Empty<StoryChoiceOption>();
        _activeChoice = new StoryChoice(sequenceId, prompt ?? string.Empty, safeOptions, _storyTick);
        _activeChoiceSequence = null;
        _activeChoiceStep = null;
        EmitEvent("Choice", prompt ?? string.Empty);
    }

    public bool ShowBark(string speaker, string? portraitOrFlipbookId, string text, int durationTicks = 140)
    {
        var bark = new StoryBarkDefinition(
            $"inline:{_storyTick}:{speaker}:{text}",
            StoryBarkEventKind.IdleNudge,
            speaker ?? string.Empty,
            text ?? string.Empty,
            PortraitOrFlipbookId: portraitOrFlipbookId,
            DurationTicks: durationTicks > 0 ? durationTicks : 140,
            CooldownTicks: 0,
            MaxPlays: 0);
        return TryPlayBarkDefinition(bark, null);
    }

    public bool TryGetCameraShot(string shotId, out CameraShotDefinition shot)
    {
        shot = null!;
        if (string.IsNullOrWhiteSpace(shotId) || !_cameraShotsById.TryGetValue(shotId, out var found))
        {
            return false;
        }

        shot = found;
        return true;
    }

    public StoryDirectorSaveState CaptureSaveState() =>
        new(
            _activeCameraShotId,
            _activeCameraShot,
            new Dictionary<string, int>(_sequenceFinishedCounts, StringComparer.Ordinal),
            _events.ToArray());

    public void ApplySaveState(StoryDirectorSaveState? state)
    {
        if (state is null)
        {
            return;
        }

        if (state.ActiveCameraShotId is not null)
        {
            _activeCameraShotId = state.ActiveCameraShotId;
            if (state.ActiveCameraShot is not null)
            {
                _cameraShotsById[state.ActiveCameraShot.Id] = state.ActiveCameraShot;
                _activeCameraShot = state.ActiveCameraShot;
            }
            else if (!string.IsNullOrWhiteSpace(_activeCameraShotId) &&
                     _cameraShotsById.TryGetValue(_activeCameraShotId, out var shot))
            {
                _activeCameraShot = shot;
            }
            else
            {
                _activeCameraShot = null;
            }
        }

        if (state.SequenceFinishedCounts is not null)
        {
            _sequenceFinishedCounts.Clear();
            foreach (var pair in state.SequenceFinishedCounts)
            {
                _sequenceFinishedCounts[pair.Key] = pair.Value;
            }
        }

        if (state.Events is not null)
        {
            _events.Clear();
            _events.AddRange(state.Events);
        }
    }

    public void SetCameraShot(string shotId)
    {
        _activeCameraShotId = shotId ?? string.Empty;
        _activeCameraShot = !string.IsNullOrWhiteSpace(shotId) && _cameraShotsById.TryGetValue(shotId, out var shot)
            ? shot
            : null;
        EmitEvent("CameraShotStarted", _activeCameraShotId);
    }

    public void EndCameraShot(string? shotId = null)
    {
        var ended = shotId ?? _activeCameraShotId;
        _activeCameraShot = null;
        _activeCameraShotId = null;
        EmitEvent("CameraShotEnded", ended);
    }

    public void SetLetterbox(bool enabled)
    {
        _letterbox = enabled;
        EmitEvent("Letterbox", enabled ? "true" : "false");
    }

    public void FadeScreen(bool enabled, string? color, int durationTicks)
    {
        EmitEvent("Fade", $"{enabled.ToString().ToLowerInvariant()}|{color ?? "#000000"}|{durationTicks}");
    }

    public void SetHudVisible(bool visible)
    {
        _hudVisible = visible;
        EmitEvent("Hud", visible ? "true" : "false");
    }

    public void PlaySfx(string? sfxId) => EmitEvent("Sfx", sfxId ?? string.Empty);

    public void PlayAudio(string? assetId, string? kind)
    {
        EmitEvent("Audio", $"{kind ?? "sfx"}|{assetId ?? string.Empty}");
    }

    public void SetMusicMood(StoryMusicMood mood)
    {
        _musicMood = mood;
        EmitEvent("MusicMoodChanged", EnumParsing.ToSnake(_musicMood));
    }

    public void SetAtmosphere(string? biome, float quietIntensity, int durationTicks)
    {
        _atmosphereBiome = biome;
        _quietIntensity = quietIntensity;
        _atmosphereDurationTicks = durationTicks;
        EmitEvent(
            "AtmosphereChanged",
            $"{_atmosphereBiome ?? string.Empty}|{_quietIntensity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}");
    }

    public void SpawnVfxCue(StoryVfxKind vfxKind, string? target)
    {
        EmitEvent("VfxCue", $"{EnumParsing.ToSnake(vfxKind)}|{target ?? string.Empty}");
    }

    public void SetAiPaused(string? owner, bool paused) => ApplyAiPaused(owner, paused);

    public void UnlockRoster(string kind, IReadOnlyList<string>? ids, string? owner)
    {
        var normalizedKind = string.IsNullOrWhiteSpace(kind) ? "units" : kind.Trim().ToLowerInvariant();
        foreach (var id in ids ?? Array.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            if (_rosterUnlockSet.Add(id))
            {
                _rosterUnlocks.Add(id);
            }

            _rosterUnlockEntries.Add(new StoryRosterUnlock(normalizedKind, id, owner, _storyTick));
            EmitEvent("RosterUnlocked", $"{normalizedKind}|{id}|{owner ?? string.Empty}");
        }
    }

    public void SetActorFacing(int unitId, float facingDeg, string source = "trigger")
    {
        UpdateOverride(unitId, source, current => current with { ForcedFacingDeg = facingDeg });
    }

    public void SetActorClip(int unitId, StoryAnimationClip clip, string source = "trigger")
    {
        UpdateOverride(unitId, source, current => current with { ForcedClip = clip });
    }

    public void SetActorWaypoints(int unitId, IReadOnlyList<Vec2> path, MatchSimulation? match = null, string source = "trigger")
    {
        UpdateOverride(unitId, source, current => current with { Waypoints = path });
        if (match is not null)
        {
            var unit = match.Units.FirstOrDefault(candidate => candidate.Id == unitId);
            if (unit is not null && unit.IsAlive && path.Count > 0)
            {
                unit.Body.SetPath(path);
                unit.Order = UnitOrderKind.Move;
                unit.ScriptedOrderLockUntilTick = Math.Max(unit.ScriptedOrderLockUntilTick, _simTick + 300);
            }
        }
    }

    public void SetActorInvulnerable(int unitId, bool invulnerable, string source = "trigger")
    {
        UpdateOverride(unitId, source, current => current with { Invulnerable = invulnerable });
    }

    public void TransferActorOwner(int unitId, int ownerId, MatchSimulation? match = null, string source = "trigger")
    {
        UpdateOverride(unitId, source, current => current with { TransferToOwnerId = ownerId });
        SetUnitOwner(unitId, ownerId, match);
        EmitEvent("TransferOwnership", $"{unitId}|{ownerId}");
    }

    private static void SetUnitOwner(int unitId, int ownerId, MatchSimulation? match)
    {
        match?.SetUnitOwner(unitId, ownerId);
    }

    public void ModifyLedgerFlag(string flagName, string? op, int value)
    {
        if (string.IsNullOrWhiteSpace(flagName))
        {
            return;
        }

        _ledgerFlags.TryGetValue(flagName, out var current);
        var next = op?.Trim().ToLowerInvariant() switch
        {
            "add" or "+" => current + value,
            "sub" or "-" or "subtract" => current - value,
            _ => value
        };
        SetCampaignFlagInternal(flagName, next);
    }

    public bool ActivateObjective(string objectiveId, int tick = -1) =>
        _objectiveTracker is not null
            ? _objectiveTracker.TryActivateObjective(objectiveId, tick >= 0 ? tick : _simTick)
            : (_localObjectiveStates[objectiveId] = StoryObjectiveState.Active) == StoryObjectiveState.Active;

    public bool CompleteObjective(string objectiveId)
    {
        var result = _objectiveTracker?.CompleteObjective(objectiveId) ?? false;
        _localObjectiveStates[objectiveId] = StoryObjectiveState.Completed;
        return result || true;
    }

    public bool FailObjective(string objectiveId, string? status = null)
    {
        var result = _objectiveTracker?.FailObjective(objectiveId, status) ?? false;
        _localObjectiveStates[objectiveId] = StoryObjectiveState.Failed;
        return result || true;
    }

    public StoryObjectiveState GetObjectiveStatePublic(string objectiveId) => GetObjectiveState(objectiveId);

    public void StartSequence(string sequenceId)
    {
        if (string.IsNullOrWhiteSpace(sequenceId) || !_sequencesById.TryGetValue(sequenceId, out var sequence))
        {
            return;
        }

        if (_activeSequences.Any(active => string.Equals(active.Definition.Id, sequenceId, StringComparison.Ordinal)))
        {
            return;
        }

        _activeSequences.Add(new ActiveSequence(
            sequence,
            _storyTick + 1,
            _musicMood,
            _atmosphereBiome,
            _quietIntensity,
            _atmosphereDurationTicks));
        EmitEvent("SequenceStarted", sequenceId);
    }

    public void AdvanceDialogue()
    {
        if (_currentDialogue is null)
        {
            return;
        }

        var ended = _currentDialogue;
        _currentDialogue = null;
        _currentDialogueSourceSequenceId = null;
        _currentDialogueRemainingTicks = 0;
        EmitEvent("DialogueEnded", ended.Speaker);
        PromoteDialogueIfIdle();
        CompleteFinishedSequences();
    }

    public void ChooseOption(string optionId)
    {
        if (_activeChoice is null || string.IsNullOrWhiteSpace(optionId))
        {
            return;
        }

        var option = _activeChoice.Options.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, optionId, StringComparison.Ordinal));
        if (option is null)
        {
            return;
        }

        var sequenceId = _activeChoice.SequenceId;
        _activeChoice = null;
        _activeChoiceSequence = null;
        _activeChoiceStep = null;
        ApplyChoiceOption(option, sequenceId);
        CompleteFinishedSequences();
    }

    public bool TryChooseOption(string optionId)
    {
        if (_activeChoice is null || string.IsNullOrWhiteSpace(optionId))
        {
            return false;
        }

        if (!_activeChoice.Options.Any(candidate => string.Equals(candidate.Id, optionId, StringComparison.Ordinal)))
        {
            return false;
        }

        ChooseOption(optionId);
        return true;
    }

    public void SkipSequence(string sequenceId) => SkipSequence(sequenceId, null);

    public void SkipSequence(string sequenceId, MatchSimulation? match)
    {
        if (string.IsNullOrWhiteSpace(sequenceId))
        {
            return;
        }

        var active = _activeSequences.FirstOrDefault(sequence =>
            string.Equals(sequence.Definition.Id, sequenceId, StringComparison.Ordinal));
        if (active is null)
        {
            return;
        }

        if (!active.Definition.Skippable)
        {
            return;
        }

        if (match is not null)
        {
            _lastMatch = match;
        }

        var effectiveMatch = match ?? _lastMatch;
        var jumps = new List<string>();
        foreach (var (step, index) in active.OrderedSteps)
        {
            if (active.Processed[index])
            {
                continue;
            }

            if (step.Condition is not null && !EvaluateCondition(step.Condition, effectiveMatch))
            {
                active.Processed[index] = true;
                continue;
            }

            active.Processed[index] = true;
            CommitStepForSkip(active, step, index, effectiveMatch, jumps);
        }

        // Drop any pending presentation from the skipped sequence.
        if (_currentDialogueSourceSequenceId is not null &&
            string.Equals(_currentDialogueSourceSequenceId, sequenceId, StringComparison.Ordinal))
        {
            _currentDialogue = null;
            _currentDialogueSourceSequenceId = null;
            _currentDialogueRemainingTicks = 0;
        }

        var remainingQueue = new List<QueuedDialogue>();
        while (_dialogueQueue.Count > 0)
        {
            var queued = _dialogueQueue.Dequeue();
            if (!string.Equals(queued.SequenceId, sequenceId, StringComparison.Ordinal))
            {
                remainingQueue.Add(queued);
            }
        }

        foreach (var queued in remainingQueue)
        {
            _dialogueQueue.Enqueue(queued);
        }

        if (_activeChoiceSequence is not null &&
            string.Equals(_activeChoiceSequence.Definition.Id, sequenceId, StringComparison.Ordinal))
        {
            _activeChoice = null;
            _activeChoiceSequence = null;
            _activeChoiceStep = null;
        }

        ClearOverridesForSequence(sequenceId);
        _activeCameraShot = null;
        _activeCameraShotId = null;
        _letterbox = false;
        _hudVisible = true;
        _pausedAiOwners.Clear();
        _musicMood = active.PreviousMusicMood;
        _atmosphereBiome = active.PreviousAtmosphereBiome;
        _quietIntensity = active.PreviousQuietIntensity;
        _atmosphereDurationTicks = active.PreviousAtmosphereDurationTicks;

        _activeSequences.Remove(active);
        _sequenceFinishedCounts[sequenceId] = GetSequenceFinishedCount(sequenceId) + 1;
        if (_externalInputLocks.Count > 0)
        {
            _externalInputLocks.Clear();
            EmitEvent("InputUnlocked", null);
        }
        EmitEvent("CameraShotEnded", null);
        EmitEvent("Letterbox", "false");
        EmitEvent("Hud", "true");
        EmitEvent("InputUnlocked", null);
        EmitEvent("setAiPaused", "false");
        EmitEvent("SequenceSkipped", sequenceId);

        PromoteDialogueIfIdle();
        foreach (var jump in jumps)
        {
            if (!string.Equals(jump, sequenceId, StringComparison.Ordinal))
            {
                StartSequence(jump);
            }
        }
    }

    public void Step(MatchSimulation? match = null)
    {
        if (_hasStepped)
        {
            _events.Clear();
        }

        _hasStepped = true;
        _storyTick++;
        if (match is not null)
        {
            _lastMatch = match;
            if (!IsSimulationHeld)
            {
                _simTick = match.Tick;
            }

            ResolveRegistrations(match);
        }
        else if (!IsSimulationHeld)
        {
            _simTick++;
        }

        RemoveExpiredBarks();
        AdvanceDialogueTimer();
        ProcessActiveSequences(match);
        ProcessHeroes(match);
        ProcessBosses(match);
        ProcessAutoBarks(match);
        CompleteFinishedSequences();
        if (match is not null)
        {
            ProcessAutoEvents(match);
        }
    }

    private void AdvanceDialogueTimer()
    {
        if (_currentDialogue is not null)
        {
            if (_currentDialogueRemainingTicks > 0)
            {
                _currentDialogueRemainingTicks--;
            }

            if (_currentDialogueRemainingTicks <= 0)
            {
                var ended = _currentDialogue;
                _currentDialogue = null;
                _currentDialogueSourceSequenceId = null;
                EmitEvent("DialogueEnded", ended.Speaker);
            }
        }

        PromoteDialogueIfIdle();
    }

    private void PromoteDialogueIfIdle()
    {
        if (_currentDialogue is not null || _dialogueQueue.Count == 0)
        {
            return;
        }

        var queued = _dialogueQueue.Dequeue();
        _currentDialogue = queued.Line;
        _currentDialogueSourceSequenceId = queued.SequenceId;
        _currentDialogueRemainingTicks = Math.Max(1, queued.Line.DurationTicks);
        _dialogueHistory.Add(queued.Line);
    }

    private void ProcessActiveSequences(MatchSimulation? match)
    {
        var snapshot = _activeSequences.ToArray();
        foreach (var sequence in snapshot)
        {
            if (!_activeSequences.Contains(sequence))
            {
                continue;
            }

            var relativeTick = _storyTick - sequence.StartStoryTick;
            if (relativeTick < 0)
            {
                continue;
            }

            foreach (var (step, index) in sequence.OrderedSteps)
            {
                if (sequence.Processed[index])
                {
                    continue;
                }

                if (step.AtTick > relativeTick)
                {
                    break;
                }

                if (_activeChoice is not null && _activeChoiceSequence == sequence)
                {
                    break;
                }

                if (step.Kind == StorySequenceStepKind.Choice && _activeChoice is not null)
                {
                    break;
                }

                sequence.Processed[index] = true;
                if (step.Condition is not null && !EvaluateCondition(step.Condition, match))
                {
                    EmitEvent("StepSkipped", $"{sequence.Definition.Id}:{index}");
                    continue;
                }

                ExecuteStep(sequence, step, index, match);
                if (_activeChoice is not null && _activeChoiceSequence == sequence)
                {
                    break;
                }
            }
        }
    }

    private void CompleteFinishedSequences()
    {
        for (var i = _activeSequences.Count - 1; i >= 0; i--)
        {
            var sequence = _activeSequences[i];
            if (!sequence.AllProcessed)
            {
                continue;
            }

            if (_activeChoiceSequence == sequence && _activeChoice is not null)
            {
                continue;
            }

            if (SequenceHasPendingDialogue(sequence.Definition.Id))
            {
                continue;
            }

            _activeSequences.RemoveAt(i);
            ClearOverridesForSequence(sequence.Definition.Id);
            _sequenceFinishedCounts[sequence.Definition.Id] =
                GetSequenceFinishedCount(sequence.Definition.Id) + 1;
            EmitEvent("SequenceFinished", sequence.Definition.Id);
        }
    }

    private bool SequenceHasPendingDialogue(string sequenceId)
    {
        if (_currentDialogue is not null &&
            string.Equals(_currentDialogueSourceSequenceId, sequenceId, StringComparison.Ordinal))
        {
            return true;
        }

        return _dialogueQueue.Any(queued =>
            string.Equals(queued.SequenceId, sequenceId, StringComparison.Ordinal));
    }

    private bool EvaluateCondition(StoryStepCondition condition, MatchSimulation? match)
    {
        _ = match;
        switch (condition.Kind)
        {
            case StoryStepConditionKind.IfVariable:
            {
                var name = condition.VariableName ?? string.Empty;
                if (_variables.TryGetValue(name, out var variableValue))
                {
                    return variableValue == condition.Value;
                }

                if (_ledgerFlags.TryGetValue(name, out var ledgerValue))
                {
                    return ledgerValue == condition.Value;
                }

                return condition.Value == 0;
            }
            case StoryStepConditionKind.IfCampaignFlag:
            {
                var name = condition.FlagName ?? condition.VariableName ?? string.Empty;
                int value;
                if (!_ledgerFlags.TryGetValue(name, out value))
                {
                    _variables.TryGetValue("campaign." + name, out value);
                }

                return value == condition.Value;
            }
            case StoryStepConditionKind.IfObjectiveState:
            {
                var objectiveId = condition.ObjectiveId ?? condition.VariableName ?? string.Empty;
                var state = GetObjectiveState(objectiveId);
                return state == (condition.ObjectiveState ?? StoryObjectiveState.Active);
            }
            case StoryStepConditionKind.IfDifficulty:
                return condition.Difficulty is null || _difficulty == condition.Difficulty.Value;
            default:
                return false;
        }
    }

    private StoryObjectiveState GetObjectiveState(string objectiveId)
    {
        if (_objectiveTracker is not null)
        {
            return _objectiveTracker.GetObjectiveState(objectiveId);
        }

        return _localObjectiveStates.TryGetValue(objectiveId, out var state)
            ? state
            : StoryObjectiveState.Locked;
    }

    private void ExecuteStep(
        ActiveSequence sequence,
        StorySequenceStepDefinition step,
        int index,
        MatchSimulation? match)
    {
        var sequenceId = sequence.Definition.Id;
        switch (step.Kind)
        {
            case StorySequenceStepKind.Dialogue:
            {
                var line = new StoryLine(
                    step.Speaker ?? string.Empty,
                    step.PortraitOrFlipbookId,
                    step.Text ?? string.Empty,
                    step.DurationTicks > 0 ? step.DurationTicks : DefaultDialogueDurationTicks,
                    Priority: 0);
                _dialogueQueue.Enqueue(new QueuedDialogue(line, sequenceId, index));
                EmitEvent("Dialogue", $"{line.Speaker}: {line.Text}");
                PromoteDialogueIfIdle();
                break;
            }
            case StorySequenceStepKind.Choice:
            {
                var options = step.Options ??
                              (step.OptionsIds is not null
                                  ? step.OptionsIds
                                      .Select(optionId => new StoryChoiceOption(optionId, optionId))
                                      .ToArray()
                                  : Array.Empty<StoryChoiceOption>());
                _activeChoice = new StoryChoice(
                    sequenceId,
                    step.Text ?? string.Empty,
                    options,
                    _storyTick);
                _activeChoiceSequence = sequence;
                _activeChoiceStep = step;
                EmitEvent("Choice", step.Text ?? string.Empty);
                break;
            }
            case StorySequenceStepKind.CameraShot:
            {
                var shotId = step.ShotId ?? step.TargetId ?? string.Empty;
                _activeCameraShotId = shotId;
                _activeCameraShot = _cameraShotsById.TryGetValue(shotId, out var shot) ? shot : null;
                EmitEvent("CameraShotStarted", shotId);
                break;
            }
            case StorySequenceStepKind.EndCameraShot:
            {
                var shotId = step.ShotId ?? _activeCameraShotId;
                _activeCameraShot = null;
                _activeCameraShotId = null;
                EmitEvent("CameraShotEnded", shotId);
                break;
            }
            case StorySequenceStepKind.Letterbox:
                _letterbox = step.Enabled;
                EmitEvent("Letterbox", step.Enabled ? "true" : "false");
                break;
            case StorySequenceStepKind.Fade:
                EmitEvent("Fade", $"{step.Enabled.ToString().ToLowerInvariant()}|{step.Color ?? "#000000"}|{step.DurationTicks}");
                break;
            case StorySequenceStepKind.Hud:
                _hudVisible = step.Enabled;
                EmitEvent("Hud", step.Enabled ? "true" : "false");
                break;
            case StorySequenceStepKind.Sfx:
                EmitEvent("Sfx", step.SfxId ?? string.Empty);
                break;
            case StorySequenceStepKind.MusicMood:
                _musicMood = step.Mood ?? StoryMusicMood.Calm;
                EmitEvent("MusicMoodChanged", EnumParsing.ToSnake(_musicMood));
                break;
            case StorySequenceStepKind.Atmosphere:
                _atmosphereBiome = step.Biome;
                _quietIntensity = step.QuietIntensity;
                _atmosphereDurationTicks = step.DurationTicks;
                EmitEvent("AtmosphereChanged", $"{_atmosphereBiome ?? string.Empty}|{_quietIntensity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}");
                break;
            case StorySequenceStepKind.VfxCue:
            {
                var kind = step.VfxKind is StoryVfxKind vfxKind ? EnumParsing.ToSnake(vfxKind) : "burst";
                var target = step.TargetId ?? step.TargetTag ?? step.AreaId ?? step.UnitId ?? string.Empty;
                EmitEvent("VfxCue", $"{kind}|{target}");
                break;
            }
            case StorySequenceStepKind.UnitFace:
                ExecuteUnitFace(sequenceId, step, match);
                break;
            case StorySequenceStepKind.UnitAnimate:
            {
                var clip = step.Clip ?? StoryAnimationClip.Idle;
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    UpdateOverride(unitId, sequenceId, current => current with { ForcedClip = clip });
                    if (unit is not null)
                    {
                        unit.ForcedClip = clip;
                    }

                    EmitEvent("UnitAnimate", $"{unitId}|{EnumParsing.ToSnake(clip)}");
                }

                break;
            }
            case StorySequenceStepKind.UnitMovePath:
            {
                var path = step.Path ?? Array.Empty<Vec2>();
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    UpdateOverride(unitId, sequenceId, current => current with { Waypoints = path });
                    if (unit is not null && path.Count > 0)
                    {
                        unit.Body.SetPath(path);
                        unit.Order = UnitOrderKind.Move;
                        unit.ScriptedOrderLockUntilTick = Math.Max(unit.ScriptedOrderLockUntilTick, _simTick + 300);
                    }

                    EmitEvent("UnitMovePath", $"{unitId}|{path.Count}");
                }

                break;
            }
            case StorySequenceStepKind.SetUnitInvulnerable:
            {
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    UpdateOverride(unitId, sequenceId, current => current with { Invulnerable = step.Invulnerable });
                    if (unit is not null)
                    {
                        unit.StoryInvulnerable = step.Invulnerable;
                    }

                    EmitEvent("UnitInvulnerable", $"{unitId}|{step.Invulnerable.ToString().ToLowerInvariant()}");
                }

                break;
            }
            case StorySequenceStepKind.TransferOwnership:
            {
                var ownerId = ResolveOwnerId(step.Owner, match);
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    UpdateOverride(unitId, sequenceId, current => current with { TransferToOwnerId = ownerId });
                    if (ownerId is int targetOwner)
                    {
                        SetUnitOwner(unitId, targetOwner, match);
                        if (unit is not null && match is null)
                        {
                            unit.OwnerId = targetOwner;
                        }
                    }

                    EmitEvent("TransferOwnership", $"{unitId}|{ownerId?.ToString() ?? step.Owner ?? string.Empty}");
                }

                break;
            }
            case StorySequenceStepKind.SetAiPaused:
                ApplyAiPaused(step.Owner, step.Paused);
                break;
            case StorySequenceStepKind.ObjectiveAdd:
            {
                var objectiveId = step.ObjectiveId ?? step.TargetId ?? string.Empty;
                _objectiveTracker?.TryActivateObjective(objectiveId, _simTick);
                _localObjectiveStates[objectiveId] = StoryObjectiveState.Active;
                EmitEvent("ObjectiveAdded", objectiveId);
                break;
            }
            case StorySequenceStepKind.ObjectiveComplete:
            {
                var objectiveId = step.ObjectiveId ?? step.TargetId ?? string.Empty;
                _objectiveTracker?.CompleteObjective(objectiveId);
                _localObjectiveStates[objectiveId] = StoryObjectiveState.Completed;
                EmitEvent("ObjectiveCompleted", objectiveId);
                break;
            }
            case StorySequenceStepKind.ObjectiveFail:
            {
                var objectiveId = step.ObjectiveId ?? step.TargetId ?? string.Empty;
                _objectiveTracker?.FailObjective(objectiveId);
                _localObjectiveStates[objectiveId] = StoryObjectiveState.Failed;
                EmitEvent("ObjectiveFailed", objectiveId);
                break;
            }
            case StorySequenceStepKind.SetVariable:
            {
                var name = step.VariableName ?? string.Empty;
                ApplyVariable(name, step.Op, step.Value);
                break;
            }
            case StorySequenceStepKind.SetCampaignFlag:
            {
                var flag = step.FlagName ?? step.VariableName ?? string.Empty;
                SetCampaignFlagInternal(flag, step.Value);
                break;
            }
            case StorySequenceStepKind.UnlockRoster:
                ApplyRosterUnlockStep(step);
                break;
            case StorySequenceStepKind.ModifyTerrain:
            {
                var areaId = step.AreaId ?? step.TargetId ?? string.Empty;
                var to = step.TerrainKind ?? TerrainKind.Land;
                if (_dynamicWorld is not null && !string.IsNullOrWhiteSpace(areaId))
                {
                    _dynamicWorld.ApplyTerrainMutation(areaId, to, step.StrandedPolicy, _storyTick, match);
                }

                EmitEvent("TerrainMutated", $"{areaId}|{EnumParsing.ToSnake(to)}|{EnumParsing.ToSnake(step.StrandedPolicy)}");
                break;
            }
            case StorySequenceStepKind.SetQuietZone:
            {
                var zoneId = step.QuietZoneId ?? step.TargetId ?? string.Empty;
                var action = step.Action ?? "enable";
                _dynamicWorld?.SetQuietZone(zoneId, action, step.Value);
                EmitEvent("QuietZoneChanged", $"{zoneId}|{action}|{step.Value}");
                break;
            }
            case StorySequenceStepKind.Wait:
                break;
        }
    }

    private void ExecuteUnitFace(
        string sequenceId,
        StorySequenceStepDefinition step,
        MatchSimulation? match)
    {
        Vec2? lookAtPoint = step.LookAtPoint;
        if (lookAtPoint is null && !string.IsNullOrWhiteSpace(step.LookAtAreaId))
        {
            if (_areasById.TryGetValue(step.LookAtAreaId!, out var area))
            {
                lookAtPoint = area.TargetPoint;
            }
            else if (_dynamicWorld?.GetQuietZone(step.LookAtAreaId!) is { } zone)
            {
                lookAtPoint = zone.TargetPoint;
            }
        }

        foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
        {
            var delta = lookAtPoint is Vec2 point
                ? unit is not null ? point - unit.Body.Position : point
                : (Vec2?)null;
            if (delta is null)
            {
                continue;
            }

            var facing = ComputeYaw(delta.Value);
            UpdateOverride(unitId, sequenceId, current => current with { ForcedFacingDeg = facing });
            if (unit is not null)
            {
                unit.FacingDeg = facing;
            }

            EmitEvent("UnitFace", $"{unitId}|{facing.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}");
        }
    }

    private static float ComputeYaw(Vec2 delta)
    {
        if (MathF.Abs(delta.X) < 1e-6f && MathF.Abs(delta.Y) < 1e-6f)
        {
            return 0f;
        }

        var degrees = MathF.Atan2(delta.Y, delta.X) * (180f / MathF.PI);
        if (degrees < 0f)
        {
            degrees += 360f;
        }

        return degrees;
    }

    private void CommitUnitFaceForSkip(
        StorySequenceStepDefinition step,
        MatchSimulation? match)
    {
        Vec2? lookAtPoint = step.LookAtPoint;
        if (lookAtPoint is null && !string.IsNullOrWhiteSpace(step.LookAtAreaId))
        {
            if (_areasById.TryGetValue(step.LookAtAreaId!, out var area))
            {
                lookAtPoint = area.TargetPoint;
            }
            else if (_dynamicWorld?.GetQuietZone(step.LookAtAreaId!) is { } zone)
            {
                lookAtPoint = zone.TargetPoint;
            }
        }

        foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
        {
            var delta = lookAtPoint is Vec2 point
                ? unit is not null ? point - unit.Body.Position : point
                : (Vec2?)null;
            if (delta is null)
            {
                continue;
            }

            var facing = ComputeYaw(delta.Value);
            _committedFacing[unitId] = facing;
            if (unit is not null)
            {
                unit.FacingDeg = facing;
            }

            EmitEvent("UnitFace", $"{unitId}|{facing.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}");
        }
    }

    private List<(int UnitId, MatchUnit? Unit)> ResolveTargetUnits(
        StorySequenceStepDefinition step,
        MatchSimulation? match)
    {
        var effectiveMatch = match ?? _lastMatch;
        var results = new List<(int UnitId, MatchUnit? Unit)>();
        var seen = new HashSet<int>();
        var unitIdText = step.UnitId ?? (step.TargetTag is null && step.TargetId is not null ? step.TargetId : null);
        var tag = step.TargetTag ?? (step.UnitId is not null && !int.TryParse(step.UnitId, out _) ? step.UnitId : null);

        if (effectiveMatch is not null)
        {
            foreach (var unit in effectiveMatch.Units.OrderBy(candidate => candidate.Id))
            {
                if (!unit.IsAlive)
                {
                    continue;
                }

                var matches = false;
                if (!string.IsNullOrWhiteSpace(unitIdText))
                {
                    if (int.TryParse(unitIdText, out var numericId))
                    {
                        matches |= unit.Id == numericId;
                    }
                    else
                    {
                        matches |= string.Equals(unit.Id.ToString(), unitIdText, StringComparison.Ordinal) ||
                                   string.Equals(unit.Tag, unitIdText, StringComparison.Ordinal);
                    }
                }

                if (!string.IsNullOrWhiteSpace(tag))
                {
                    matches |= string.Equals(unit.Tag, tag, StringComparison.Ordinal);
                }

                if (matches && seen.Add(unit.Id))
                {
                    results.Add((unit.Id, unit));
                }
            }
        }

        if (results.Count == 0 && !string.IsNullOrWhiteSpace(unitIdText) &&
            int.TryParse(unitIdText, out var directId) && seen.Add(directId))
        {
            results.Add((directId, effectiveMatch?.Units.FirstOrDefault(unit => unit.Id == directId)));
        }

        return results;
    }

    private void UpdateOverride(
        int unitId,
        string sequenceId,
        Func<StoryActorOverride, StoryActorOverride> update)
    {
        var current = _actorOverrides.TryGetValue(unitId, out var existing)
            ? existing
            : new StoryActorOverride(unitId);
        _actorOverrides[unitId] = update(current);
        _overrideOwner[unitId] = sequenceId;
    }

    private void ClearOverridesForSequence(string sequenceId)
    {
        foreach (var pair in _overrideOwner.ToArray())
        {
            if (!string.Equals(pair.Value, sequenceId, StringComparison.Ordinal))
            {
                continue;
            }

            _overrideOwner.Remove(pair.Key);
            _actorOverrides.Remove(pair.Key);
        }
    }

    private void ApplyChoiceOption(StoryChoiceOption option, string sequenceId)
    {
        if (option.SetVariable is StoryVariableAssignment assignment)
        {
            ApplyVariable(assignment.VariableName, "set", assignment.Value);
        }

        if (option.SetCampaignFlag is StoryFlagAssignment flagAssignment)
        {
            SetCampaignFlagInternal(flagAssignment.FlagName, flagAssignment.Value);
        }

        _lastSelectedOptionId = option.Id;
        EmitEvent("ChoiceSelected", $"{sequenceId}:{option.Id}");
        if (!string.IsNullOrWhiteSpace(option.JumpToSequenceId))
        {
            StartSequence(option.JumpToSequenceId!);
        }
    }

    private string? _lastSelectedOptionId;

    public string? LastSelectedOptionId => _lastSelectedOptionId;

    private void ApplyVariable(string variableName, string? op, int value)
    {
        if (string.IsNullOrWhiteSpace(variableName))
        {
            return;
        }

        var current = _variables.TryGetValue(variableName, out var existing) ? existing : 0;
        var result = op?.Trim().ToLowerInvariant() switch
        {
            "add" or "+" => current + value,
            "sub" or "-" or "subtract" => current - value,
            _ => value
        };
        _variables[variableName] = result;
        _objectiveTracker?.SetVariable(variableName, result);
        EmitEvent("VariableSet", $"{variableName}={result}");
    }

    private void SetCampaignFlagInternal(string flagName, int value)
    {
        if (string.IsNullOrWhiteSpace(flagName))
        {
            return;
        }

        _ledgerFlags[flagName] = value;
        _ledgerWrites.Add(new StoryLedgerWrite(flagName, value, _storyTick));
        EmitEvent("CampaignFlagSet", $"{flagName}={value}");
    }

    private void ApplyAiPaused(string? owner, bool paused)
    {
        var normalizedOwner = string.IsNullOrWhiteSpace(owner) ? "all" : owner.Trim().ToLowerInvariant();
        var token = normalizedOwner is "any" or "*" ? "all" : normalizedOwner;
        if (paused)
        {
            _pausedAiOwners.Add(token);
        }
        else if (token is "all" or "*")
        {
            _pausedAiOwners.Clear();
        }
        else
        {
            _pausedAiOwners.Remove(token);
        }

        EmitEvent("setAiPaused", $"{token}:{paused.ToString().ToLowerInvariant()}");
    }

    private void ApplyRosterUnlockStep(StorySequenceStepDefinition step)
    {
        var kind = string.IsNullOrWhiteSpace(step.RosterKind) ? "units" : step.RosterKind!.Trim().ToLowerInvariant();
        var ids = step.RosterIds ?? step.OptionsIds ?? Array.Empty<string>();
        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            if (_rosterUnlockSet.Add(id))
            {
                _rosterUnlocks.Add(id);
            }

            _rosterUnlockEntries.Add(new StoryRosterUnlock(kind, id, step.Owner, _storyTick));
            EmitEvent("RosterUnlocked", $"{kind}|{id}|{step.Owner ?? string.Empty}");
        }
    }

    private int? ResolveOwnerId(string? owner, MatchSimulation? match)
    {
        if (string.IsNullOrWhiteSpace(owner))
        {
            return null;
        }

        var text = owner.Trim();
        if (text.StartsWith("slot:", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text.Substring(5), out var slot))
        {
            if (match is not null)
            {
                var player = match.Players.FirstOrDefault(candidate => candidate.StartSlot == slot);
                if (player is not null)
                {
                    return player.Id;
                }
            }

            return slot;
        }

        if (int.TryParse(text, out var numeric))
        {
            if (match is not null)
            {
                if (match.Players.Any(candidate => candidate.Id == numeric))
                {
                    return numeric;
                }

                var bySlot = match.Players.FirstOrDefault(candidate => candidate.StartSlot == numeric);
                if (bySlot is not null)
                {
                    return bySlot.Id;
                }
            }

            return numeric;
        }

        var normalized = text.ToLowerInvariant();
        if (match is null)
        {
            return normalized is "player" or "player0" or "ally" ? _humanPlayerId : null;
        }

        switch (normalized)
        {
            case "player":
            case "player0":
            case "human":
                return _humanPlayerId;
            case "ally":
            case "player1":
                return _alliedPlayerIds.Count > 1 ? _alliedPlayerIds[1] : _humanPlayerId;
            case "enemy":
            case "enemy1":
                return match.Players
                    .Where(player => player.Id != _humanPlayerId && match.ArePlayersHostile(_humanPlayerId, player.Id))
                    .OrderBy(player => player.Id)
                    .Select(player => (int?)player.Id)
                    .FirstOrDefault() ?? _humanPlayerId;
            case "enemy2":
                return match.Players
                    .Where(player => player.Id != _humanPlayerId && match.ArePlayersHostile(_humanPlayerId, player.Id))
                    .OrderBy(player => player.Id)
                    .Select(player => (int?)player.Id)
                    .Skip(1)
                    .FirstOrDefault() ?? _humanPlayerId;
            default:
                return null;
        }
    }

    private void EmitEvent(string kind, string? detail = null)
    {
        _events.Add(new StoryEvent(_storyTick, _simTick, kind, detail));
    }

    private void CommitStepForSkip(
        ActiveSequence sequence,
        StorySequenceStepDefinition step,
        int index,
        MatchSimulation? match,
        List<string> jumps)
    {
        var sequenceId = sequence.Definition.Id;
        switch (step.Kind)
        {
            case StorySequenceStepKind.Dialogue:
            case StorySequenceStepKind.CameraShot:
            case StorySequenceStepKind.EndCameraShot:
            case StorySequenceStepKind.Letterbox:
            case StorySequenceStepKind.Fade:
            case StorySequenceStepKind.Hud:
            case StorySequenceStepKind.Sfx:
            case StorySequenceStepKind.MusicMood:
            case StorySequenceStepKind.Atmosphere:
            case StorySequenceStepKind.VfxCue:
            case StorySequenceStepKind.Wait:
                break;
            case StorySequenceStepKind.Choice:
            {
                var options = step.Options ??
                              (step.OptionsIds is not null
                                  ? step.OptionsIds
                                      .Select(optionId => new StoryChoiceOption(optionId, optionId))
                                      .ToArray()
                                  : Array.Empty<StoryChoiceOption>());
                if (options.Count > 0)
                {
                    var option = options[0];
                    if (option.SetVariable is StoryVariableAssignment assignment)
                    {
                        ApplyVariable(assignment.VariableName, "set", assignment.Value);
                    }

                    if (option.SetCampaignFlag is StoryFlagAssignment flagAssignment)
                    {
                        SetCampaignFlagInternal(flagAssignment.FlagName, flagAssignment.Value);
                    }

                    _lastSelectedOptionId = option.Id;
                    EmitEvent("ChoiceSelected", $"{sequenceId}:{option.Id}");
                    if (!string.IsNullOrWhiteSpace(option.JumpToSequenceId))
                    {
                        jumps.Add(option.JumpToSequenceId!);
                    }
                }

                break;
            }
            case StorySequenceStepKind.UnitFace:
                CommitUnitFaceForSkip(step, match);
                break;
            case StorySequenceStepKind.UnitAnimate:
            {
                var clip = step.Clip ?? StoryAnimationClip.Idle;
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    if (unit is not null)
                    {
                        unit.ForcedClip = clip;
                        unit.ForcedClip = null;
                    }

                    EmitEvent("UnitAnimate", $"{unitId}|{EnumParsing.ToSnake(clip)}");
                }

                break;
            }
            case StorySequenceStepKind.UnitMovePath:
            {
                var path = step.Path ?? Array.Empty<Vec2>();
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    if (unit is not null && path.Count > 0)
                    {
                        unit.Body.Position = path[^1];
                        unit.Body.Stop();
                        unit.HasPathTarget = false;
                        unit.RepathTicks = 0;
                    }

                    EmitEvent("UnitMovePath", $"{unitId}|{path.Count}");
                }

                break;
            }
            case StorySequenceStepKind.SetUnitInvulnerable:
            {
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    _committedInvulnerability[unitId] = step.Invulnerable;
                    if (unit is not null)
                    {
                        unit.StoryInvulnerable = step.Invulnerable;
                    }

                    EmitEvent("UnitInvulnerable", $"{unitId}|{step.Invulnerable.ToString().ToLowerInvariant()}");
                }

                break;
            }
            case StorySequenceStepKind.TransferOwnership:
            {
                var ownerId = ResolveOwnerId(step.Owner, match);
                foreach (var (unitId, unit) in ResolveTargetUnits(step, match))
                {
                    if (ownerId is int targetOwner)
                    {
                        SetUnitOwner(unitId, targetOwner, match);
                        if (unit is not null && match is null)
                        {
                            unit.OwnerId = targetOwner;
                        }
                    }

                    EmitEvent("TransferOwnership", $"{unitId}|{ownerId?.ToString() ?? step.Owner ?? string.Empty}");
                }

                break;
            }
            case StorySequenceStepKind.SetAiPaused:
            {
                if (string.IsNullOrWhiteSpace(step.Owner) || step.Owner is "all" or "*")
                {
                    _pausedAiOwners.Clear();
                }
                else
                {
                    _pausedAiOwners.Remove(step.Owner.Trim().ToLowerInvariant());
                }

                EmitEvent("setAiPaused", "false");
                break;
            }
            case StorySequenceStepKind.ObjectiveAdd:
            case StorySequenceStepKind.ObjectiveComplete:
            case StorySequenceStepKind.ObjectiveFail:
            case StorySequenceStepKind.SetVariable:
            case StorySequenceStepKind.SetCampaignFlag:
            case StorySequenceStepKind.UnlockRoster:
            case StorySequenceStepKind.ModifyTerrain:
            case StorySequenceStepKind.SetQuietZone:
                ExecuteStep(sequence, step, index, match);
                break;
            default:
                break;
        }
    }

    public bool PlayBark(string barkId) =>
        _barksById.TryGetValue(barkId, out var bark) && TryPlayBarkDefinition(bark, null);

    public bool PlayBark(StoryBarkDefinition bark) => TryPlayBarkDefinition(bark, null);

    public bool TriggerBark(StoryBarkEventKind eventKind, string? targetFilter = null) =>
        TryPlayBark(eventKind, targetFilter);

    public bool TryPlayBark(StoryBarkEventKind eventKind, string? targetFilter = null)
    {
        if (_currentDialogue is not null || _activeChoice is not null)
        {
            return false;
        }

        foreach (var bark in _barks)
        {
            if (bark.EventKind != eventKind)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(targetFilter) &&
                !string.IsNullOrWhiteSpace(bark.TargetFilter) &&
                !string.Equals(bark.TargetFilter, targetFilter, StringComparison.Ordinal))
            {
                continue;
            }

            if (TryPlayBarkDefinition(bark, targetFilter))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryPlayBarkDefinition(StoryBarkDefinition bark, string? targetFilter)
    {
        _ = targetFilter;
        if (_currentDialogue is not null || _activeChoice is not null)
        {
            return false;
        }

        if ((long)_storyTick - _lastBarkStoryTick < BarkMinimumSpacingTicks)
        {
            return false;
        }

        if (bark.Condition is not null && !EvaluateCondition(bark.Condition, _lastMatch))
        {
            return false;
        }

        var played = _barkPlayCounts.TryGetValue(bark.Id, out var count) ? count : 0;
        if (bark.MaxPlays > 0 && played >= bark.MaxPlays)
        {
            return false;
        }

        if (_barkCooldownUntil.TryGetValue(bark.Id, out var cooldownUntil) &&
            _storyTick < cooldownUntil)
        {
            return false;
        }

        var duration = Math.Max(1, bark.DurationTicks);
        var state = new StoryBarkState(
            bark.Id,
            bark.Speaker,
            bark.PortraitOrFlipbookId,
            bark.Text,
            _storyTick,
            _storyTick + duration);
        _activeBarks.Add(new ActiveBark(state));
        _barkLog.Add(state);
        _barkPlayCounts[bark.Id] = played + 1;
        _barkCooldownUntil[bark.Id] = _storyTick + Math.Max(0, bark.CooldownTicks);
        _lastBarkStoryTick = _storyTick;
        EmitEvent("Bark", $"{bark.Id}|{bark.Speaker}: {bark.Text}");
        return true;
    }

    private void RemoveExpiredBarks()
    {
        _activeBarks.RemoveAll(bark => bark.State.ExpiresStoryTick <= _storyTick);
    }

    public void RegisterHero(
        int unitId,
        StoryRevivePolicy policy = StoryRevivePolicy.FailMission,
        string? displayName = null)
    {
        _heroRegistrations.Add(new HeroRegistration(unitId, null, policy, displayName));
        EnsureHeroRuntime(unitId, policy, displayName, null);
    }

    public void RegisterHeroByTag(
        string tag,
        StoryRevivePolicy policy = StoryRevivePolicy.FailMission,
        string? displayName = null)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        _heroRegistrations.Add(new HeroRegistration(null, tag, policy, displayName));
        if (_lastMatch is not null)
        {
            ResolveRegistrations(_lastMatch);
        }
    }

    public void RegisterBoss(
        int unitId,
        IReadOnlyList<BossPhaseDefinition> phases,
        string? displayName = null)
    {
        ArgumentNullException.ThrowIfNull(phases);
        _bossRegistrations.Add(new BossRegistration(unitId, null, phases, displayName));
        EnsureBossRuntime(unitId, phases, displayName);
    }

    public void RegisterBoss(
        int unitId,
        string displayName,
        IReadOnlyList<BossPhaseDefinition> phases) =>
        RegisterBoss(unitId, phases, displayName);

    public void RegisterBossByTag(
        string tag,
        IReadOnlyList<BossPhaseDefinition> phases,
        string? displayName = null)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(phases);
        _bossRegistrations.Add(new BossRegistration(null, tag, phases, displayName));
        if (_lastMatch is not null)
        {
            ResolveRegistrations(_lastMatch);
        }
    }

    private void ResolveRegistrations(MatchSimulation match)
    {
        foreach (var registration in _heroRegistrations)
        {
            if (registration.UnitId is int unitId)
            {
                EnsureHeroRuntime(unitId, registration.Policy, registration.DisplayName, registration.Tag);
            }

            if (!string.IsNullOrWhiteSpace(registration.Tag))
            {
                foreach (var unit in match.Units.OrderBy(candidate => candidate.Id))
                {
                    if (string.Equals(unit.Tag, registration.Tag, StringComparison.Ordinal))
                    {
                        EnsureHeroRuntime(unit.Id, registration.Policy, registration.DisplayName, registration.Tag);
                    }
                }
            }
        }

        foreach (var registration in _bossRegistrations)
        {
            if (registration.UnitId is int unitId)
            {
                EnsureBossRuntime(unitId, registration.Phases, registration.DisplayName);
            }

            if (!string.IsNullOrWhiteSpace(registration.Tag))
            {
                foreach (var unit in match.Units.OrderBy(candidate => candidate.Id))
                {
                    if (string.Equals(unit.Tag, registration.Tag, StringComparison.Ordinal))
                    {
                        EnsureBossRuntime(unit.Id, registration.Phases, registration.DisplayName);
                    }
                }
            }
        }
    }

    private HeroRuntime EnsureHeroRuntime(
        int unitId,
        StoryRevivePolicy policy,
        string? displayName,
        string? tag)
    {
        var existing = _heroRuntimes.FirstOrDefault(hero => hero.UnitId == unitId);
        if (existing is not null)
        {
            if (_forceHeroFailMission)
            {
                existing.Policy = StoryRevivePolicy.FailMission;
            }

            return existing;
        }

        var effectivePolicy = _forceHeroFailMission ? StoryRevivePolicy.FailMission : policy;
        var runtime = new HeroRuntime(unitId, effectivePolicy, displayName, tag);
        _heroRuntimes.Add(runtime);
        return runtime;
    }

    private BossRuntime EnsureBossRuntime(
        int unitId,
        IReadOnlyList<BossPhaseDefinition> phases,
        string? displayName)
    {
        var existing = _bossRuntimes.FirstOrDefault(boss => boss.UnitId == unitId);
        if (existing is not null)
        {
            return existing;
        }

        var runtime = new BossRuntime(unitId, displayName ?? $"Boss {unitId}", phases);
        _bossRuntimes.Add(runtime);
        return runtime;
    }

    private void ProcessHeroes(MatchSimulation? match)
    {
        foreach (var hero in _heroRuntimes.OrderBy(candidate => candidate.UnitId).ToArray())
        {
            if (match is not null)
            {
                var found = match.Units.FirstOrDefault(unit => unit.Id == hero.UnitId);
                if (found is not null)
                {
                    hero.Unit = found;
                }
            }

            var unit = hero.Unit;
            if (unit is not null)
            {
                if (unit.IsAlive)
                {
                    hero.SeenAlive = true;
                    hero.FallenPosition = unit.Body.Position;
                }
                else if (hero.SeenAlive && !hero.HasFallen)
                {
                    OnHeroFallen(hero);
                }
            }

            if (!hero.HasFallen)
            {
                continue;
            }

            if (hero.Policy == StoryRevivePolicy.BleedoutRescue &&
                match is not null &&
                IsHeroRescuable(hero, match))
            {
                ReviveHero(hero, 0.5f, match);
                continue;
            }

            if (hero.PendingReviveStoryTick >= 0 && _storyTick >= hero.PendingReviveStoryTick)
            {
                if (hero.Policy == StoryRevivePolicy.RetreatAndRecover)
                {
                    ReviveHero(hero, 1f, match);
                }
                else if (hero.Policy == StoryRevivePolicy.BleedoutRescue)
                {
                    FailMissionForHero(hero, "Hero bleedout expired");
                }
            }
        }
    }

    private void OnHeroFallen(HeroRuntime hero)
    {
        hero.HasFallen = true;
        hero.FallenStoryTick = _storyTick;
        if (hero.Unit is not null)
        {
            hero.FallenPosition = hero.Unit.Body.Position;
        }

        EmitEvent("HeroDown", $"{hero.UnitId}|{EnumParsing.ToSnake(hero.Policy)}");
        switch (hero.Policy)
        {
            case StoryRevivePolicy.FailMission:
                FailMissionForHero(hero, "Hero lost");
                break;
            case StoryRevivePolicy.RetreatAndRecover:
                hero.PendingReviveStoryTick = _storyTick + Math.Max(0, HeroReviveDelayTicks);
                break;
            case StoryRevivePolicy.BleedoutRescue:
                hero.PendingReviveStoryTick = _storyTick + Math.Max(0, BleedoutTicks);
                break;
        }
    }

    private bool IsHeroRescuable(HeroRuntime hero, MatchSimulation match)
    {
        var radiusSquared = RescueRadius * RescueRadius;
        foreach (var unit in match.Units)
        {
            if (!unit.IsAlive || unit.Id == hero.UnitId)
            {
                continue;
            }

            var allied = _alliedPlayerIds.Contains(unit.OwnerId) || unit.OwnerId == _humanPlayerId;
            if (!allied && match.Players.Any(player => player.Id == unit.OwnerId))
            {
                allied = match.GetAlliedPlayerIds(_humanPlayerId).Contains(unit.OwnerId);
            }

            if (allied && Vec2.DistanceSquared(unit.Body.Position, hero.FallenPosition) <= radiusSquared)
            {
                return true;
            }
        }

        return false;
    }

    private void ReviveHero(HeroRuntime hero, float hpFraction, MatchSimulation? match)
    {
        var unit = hero.Unit ?? match?.Units.FirstOrDefault(candidate => candidate.Id == hero.UnitId);
        if (unit is null)
        {
            hero.HasFallen = false;
            hero.PendingReviveStoryTick = -1;
            return;
        }

        hero.Unit = unit;
        unit.IsAlive = true;
        unit.Hp = Math.Max(1, (int)MathF.Round(unit.MaxHp * Math.Clamp(hpFraction, 0.05f, 1f)));
        if (hero.Policy == StoryRevivePolicy.RetreatAndRecover)
        {
            unit.Body.Position = FindRetreatPosition(unit, match);
        }
        else
        {
            unit.Body.Position = hero.FallenPosition;
        }

        unit.Body.Stop();
        unit.Order = UnitOrderKind.Idle;
        EnsureUnitRegistered(match, unit);
        hero.HasFallen = false;
        hero.PendingReviveStoryTick = -1;
        hero.RevivedCount++;
        hero.SeenAlive = true;
        EmitEvent("HeroRevived", $"{hero.UnitId}|{hero.RevivedCount}");
    }

    private static void EnsureUnitRegistered(MatchSimulation? match, MatchUnit unit)
    {
        if (match is null)
        {
            return;
        }

        if (match.Units.Any(candidate => candidate.Id == unit.Id))
        {
            return;
        }

        try
        {
            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var type = typeof(MatchSimulation);
            if (type.GetField("_units", flags)?.GetValue(match) is List<MatchUnit> units)
            {
                units.Add(unit);
            }

            if (type.GetField("_unitById", flags)?.GetValue(match) is Dictionary<int, MatchUnit> unitById)
            {
                unitById[unit.Id] = unit;
            }

            var playerById = type.GetField("_playerById", flags)?.GetValue(match) as Dictionary<int, MatchPlayer>;
            if (type.GetField("_unitsByTeam", flags)?.GetValue(match) is Dictionary<int, List<MatchUnit>> unitsByTeam &&
                playerById is not null &&
                playerById.TryGetValue(unit.OwnerId, out var owner))
            {
                if (!unitsByTeam.TryGetValue(owner.TeamId, out var teamUnits))
                {
                    teamUnits = new List<MatchUnit>();
                    unitsByTeam[owner.TeamId] = teamUnits;
                }

                if (!teamUnits.Contains(unit))
                {
                    teamUnits.Add(unit);
                }
            }
        }
        catch
        {
            // Best-effort re-registration; the runtime still owns the revived unit state.
        }
    }

    private Vec2 FindRetreatPosition(MatchUnit unit, MatchSimulation? match)
    {
        if (match is not null)
        {
            var hq = match.Buildings
                .Where(building =>
                    building.IsAlive &&
                    building.Definition.Role == BuildingRole.Headquarters &&
                    (building.OwnerId == unit.OwnerId ||
                     _alliedPlayerIds.Contains(building.OwnerId)))
                .OrderBy(building => building.Id)
                .FirstOrDefault();
            if (hq is not null)
            {
                return new Vec2(hq.Position.X + hq.Radius + 0.25f, hq.Position.Y);
            }

            var start = match.Scenario.Starts
                .Where(candidate => candidate.Slot == unit.OwnerId || _alliedPlayerIds.Contains(candidate.Slot))
                .OrderBy(candidate => candidate.Slot)
                .FirstOrDefault();
            if (start is not null)
            {
                return start.Center;
            }
        }

        return unit.Body.Position;
    }

    private void FailMissionForHero(HeroRuntime hero, string reason)
    {
        if (_defeat)
        {
            return;
        }

        _defeat = true;
        _defeatReason = reason;
        _objectiveTracker?.ForceDefeat();
        EmitEvent("HeroLost", hero.UnitId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        EmitEvent("MissionFailed", reason);
    }

    private void ProcessBosses(MatchSimulation? match)
    {
        foreach (var boss in _bossRuntimes.OrderBy(candidate => candidate.UnitId))
        {
            if (match is not null)
            {
                var found = match.Units.FirstOrDefault(unit => unit.Id == boss.UnitId);
                if (found is not null)
                {
                    boss.Unit = found;
                }
            }

            var unit = boss.Unit;
            if (unit is null)
            {
                continue;
            }

            if (!unit.IsAlive)
            {
                if (boss.Seen && !boss.Defeated)
                {
                    boss.Defeated = true;
                    boss.HealthPercent = 0f;
                    EmitEvent("BossDefeated", boss.DisplayName);
                }

                continue;
            }

            if (!boss.Seen)
            {
                boss.Seen = true;
                EmitEvent("BossSpotted", $"{boss.UnitId}|{boss.DisplayName}");
                TryPlayBark(StoryBarkEventKind.BossSpotted, boss.DisplayName);
            }

            var fraction = unit.MaxHp > 0 ? (float)unit.Hp / unit.MaxHp : 0f;
            boss.HealthPercent = Math.Clamp(fraction, 0f, 1f);
            if (boss.Phases.Count > 0)
            {
                var crossed = 0;
                foreach (var phase in boss.Phases)
                {
                    if (boss.HealthPercent <= phase.HealthPercentThreshold)
                    {
                        crossed++;
                    }
                }

                var nextIndex = Math.Clamp(crossed, 0, boss.Phases.Count - 1);
                if (nextIndex != boss.PhaseIndex || crossed != boss.LastCrossedCount)
                {
                    boss.PhaseIndex = nextIndex;
                    boss.LastCrossedCount = crossed;
                    EmitEvent("BossPhaseChanged", $"{boss.UnitId}|{boss.Phases[nextIndex].Name}|{boss.HealthPercent.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}");
                }
            }
        }
    }

    private BossPhaseState BuildBossState(BossRuntime boss)
    {
        var names = boss.Phases.Select(phase => phase.Name).ToArray();
        var index = names.Length == 0 ? 0 : Math.Clamp(boss.PhaseIndex, 0, names.Length - 1);
        var phaseName = names.Length == 0 ? (boss.Defeated ? "Defeated" : "Active") : names[index];
        return new BossPhaseState(
            boss.UnitId,
            boss.DisplayName,
            boss.Unit?.TypeId ?? string.Empty,
            phaseName,
            index,
            boss.HealthPercent,
            names);
    }

    private void ProcessAutoBarks(MatchSimulation? match)
    {
        if (match is not null)
        {
            if (match.Players.Any(player => player.UnitsTrained > 0) &&
                _autoEventTriggers.Add("first_unit_trained"))
            {
                TryPlayBark(StoryBarkEventKind.FirstUnitTrained);
            }

            if (match.Players.Any(player => player.BuildingsCompleted > 0) &&
                _autoEventTriggers.Add("first_building_built"))
            {
                TryPlayBark(StoryBarkEventKind.FirstBuildingBuilt);
            }

            foreach (var hero in _heroRuntimes.OrderBy(candidate => candidate.UnitId))
            {
                var unit = hero.Unit;
                if (unit is null || !unit.IsAlive || unit.MaxHp <= 0)
                {
                    continue;
                }

                if ((float)unit.Hp / unit.MaxHp < 0.35f &&
                    _autoEventTriggers.Add($"hero_low_hp:{unit.Id}"))
                {
                    TryPlayBark(StoryBarkEventKind.HeroLowHp, hero.Tag ?? hero.DisplayName);
                }
            }

            foreach (var unit in match.Units.OrderBy(candidate => candidate.Id))
            {
                if (!unit.IsAlive || unit.Hp >= unit.MaxHp)
                {
                    continue;
                }

                var allied = _alliedPlayerIds.Contains(unit.OwnerId) || unit.OwnerId == _humanPlayerId;
                if (allied && _autoEventTriggers.Add("ally_under_attack"))
                {
                    TryPlayBark(StoryBarkEventKind.AllyUnderAttack);
                    break;
                }
            }
        }

        if (_objectiveTracker is not null)
        {
            foreach (var objective in _objectiveTracker.Objectives)
            {
                if (objective.Goal <= 0 || objective.Completed)
                {
                    continue;
                }

                if (objective.Progress > 0 && objective.Progress * 2 >= objective.Goal &&
                    _autoEventTriggers.Add($"objective_halfway:{objective.Id}"))
                {
                    TryPlayBark(StoryBarkEventKind.ObjectiveHalfway, objective.Id);
                }
            }
        }

        if (_dynamicWorld is not null &&
            _dynamicWorld.QuietZones.Any(zone => zone.IsExpanding) &&
            _autoEventTriggers.Add("quiet_surge"))
        {
            TryPlayBark(StoryBarkEventKind.QuietSurge);
        }

        if (_storyTick >= 600 &&
            _activeSequences.Count == 0 &&
            _currentDialogue is null &&
            _autoEventTriggers.Add("idle_nudge"))
        {
            TryPlayBark(StoryBarkEventKind.IdleNudge);
        }
    }

    private void ProcessAutoEvents(MatchSimulation? match)
    {
        _ = match;
    }

    public StoryObservation BuildObservation(
        IReadOnlyList<StoryObjectiveProgress>? objectives = null,
        IReadOnlyList<QuietZoneState>? quietZones = null)
    {
        var objectiveSnapshot = objectives ?? _objectiveTracker?.Objectives ?? Array.Empty<StoryObjectiveProgress>();
        var zoneSnapshot = quietZones ?? _dynamicWorld?.QuietZones ??
            _quietZoneDefinitions
                .Select(definition => new QuietZoneState(
                    definition,
                    definition.EnabledInitially,
                    definition.Radius,
                    false,
                    definition.Severity,
                    false,
                    definition.Min,
                    definition.Max))
                .ToArray();
        return new StoryObservation(
            ActiveSequenceIds,
            _simTick,
            _storyTick,
            IsInputLocked,
            IsSimulationHeld,
            _currentDialogue,
            _activeChoice,
            ActiveBarks,
            objectiveSnapshot,
            zoneSnapshot,
            _musicMood,
            _rosterUnlocks.ToArray(),
            _events.ToArray(),
            Atmosphere,
            _activeCameraShotId,
            _letterbox,
            _hudVisible,
            BossStates,
            HeroStates,
            _dialogueHistory.ToArray(),
            _dialogueQueue.Count);
    }

    public StoryObservation Observe() => BuildObservation();

    public StoryObservation CreateObservation() => BuildObservation();

    public StoryObservation Snapshot() => BuildObservation();

    public string? ConditionalDeterminismHash() =>
        HasStoryFeatures ? DeterminismHash() : null;

    public string? DeterminismHashIfEnabled() => ConditionalDeterminismHash();

    /// <summary>Deterministic hash of all story runtime state.</summary>
    public string DeterminismHash()
    {
        var hasher = new StoryHashBuilder();
        hasher.AddInt(_storyTick);
        hasher.AddInt(_simTick);
        hasher.AddBool(_defeat);
        hasher.AddString(_defeatReason ?? string.Empty);
        hasher.AddInt((int)_difficulty);
        hasher.AddInt((int)_musicMood);
        hasher.AddString(_atmosphereBiome ?? string.Empty);
        hasher.AddFloat(_quietIntensity);
        hasher.AddInt(_atmosphereDurationTicks);
        hasher.AddBool(_letterbox);
        hasher.AddBool(_hudVisible);
        hasher.AddString(_activeCameraShotId ?? string.Empty);
        hasher.AddString(_currentDialogue?.Speaker ?? string.Empty);
        hasher.AddString(_currentDialogue?.Text ?? string.Empty);
        hasher.AddInt(_currentDialogueRemainingTicks);
        hasher.AddString(_currentDialogueSourceSequenceId ?? string.Empty);
        hasher.AddString(_activeChoice?.SequenceId ?? string.Empty);
        hasher.AddString(_activeChoice?.Prompt ?? string.Empty);
        hasher.AddInt(_activeChoice?.Options.Count ?? 0);
        if (_activeChoice is not null)
        {
            foreach (var option in _activeChoice.Options)
            {
                hasher.AddString(option.Id);
            }
        }

        hasher.AddString(_lastSelectedOptionId ?? string.Empty);
        hasher.AddInt(_lastBarkStoryTick);
        hasher.AddInt(_activeSequences.Count);
        foreach (var sequence in _activeSequences)
        {
            hasher.AddString(sequence.Definition.Id);
            hasher.AddInt(sequence.StartStoryTick);
            hasher.AddInt(sequence.Processed.Length);
            foreach (var processed in sequence.Processed)
            {
                hasher.AddBool(processed);
            }
        }

        hasher.AddInt(_dialogueQueue.Count);
        foreach (var queued in _dialogueQueue)
        {
            hasher.AddString(queued.SequenceId);
            hasher.AddString(queued.Line.Speaker);
            hasher.AddString(queued.Line.Text);
            hasher.AddInt(queued.Line.DurationTicks);
        }

        hasher.AddInt(_variables.Count);
        foreach (var pair in _variables.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddInt(pair.Value);
        }

        hasher.AddInt(_ledgerFlags.Count);
        foreach (var pair in _ledgerFlags.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddInt(pair.Value);
        }

        hasher.AddInt(_ledgerWrites.Count);
        foreach (var write in _ledgerWrites)
        {
            hasher.AddString(write.FlagName);
            hasher.AddInt(write.Value);
            hasher.AddInt(write.StoryTick);
        }

        hasher.AddInt(_rosterUnlocks.Count);
        foreach (var id in _rosterUnlocks)
        {
            hasher.AddString(id);
        }

        hasher.AddInt(_sequenceFinishedCounts.Count);
        foreach (var pair in _sequenceFinishedCounts.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddInt(pair.Value);
        }

        hasher.AddInt(_committedFacing.Count);
        foreach (var pair in _committedFacing.OrderBy(entry => entry.Key))
        {
            hasher.AddInt(pair.Key);
            hasher.AddFloat(pair.Value);
        }

        hasher.AddInt(_actorOverrides.Count);
        foreach (var pair in _actorOverrides.OrderBy(entry => entry.Key))
        {
            var entry = pair.Value;
            hasher.AddInt(entry.UnitId);
            hasher.AddBool(entry.ForcedFacingDeg.HasValue);
            hasher.AddFloat(entry.ForcedFacingDeg ?? 0f);
            hasher.AddInt(entry.ForcedClip.HasValue ? (int)entry.ForcedClip.Value : -1);
            hasher.AddInt(entry.Waypoints?.Count ?? 0);
            if (entry.Waypoints is not null)
            {
                foreach (var point in entry.Waypoints)
                {
                    hasher.AddFloat(point.X);
                    hasher.AddFloat(point.Y);
                }
            }

            hasher.AddBool(entry.Invulnerable);
            hasher.AddInt(entry.TransferToOwnerId ?? -1);
        }

        hasher.AddInt(_committedInvulnerability.Count);
        foreach (var pair in _committedInvulnerability.OrderBy(entry => entry.Key))
        {
            hasher.AddInt(pair.Key);
            hasher.AddBool(pair.Value);
        }

        hasher.AddInt(_pausedAiOwners.Count);
        foreach (var owner in _pausedAiOwners.OrderBy(value => value, StringComparer.Ordinal))
        {
            hasher.AddString(owner);
        }

        hasher.AddInt(_activeBarks.Count);
        foreach (var bark in _activeBarks.OrderBy(entry => entry.State.BarkId, StringComparer.Ordinal))
        {
            hasher.AddString(bark.State.BarkId);
            hasher.AddInt(bark.State.StartedStoryTick);
            hasher.AddInt(bark.State.ExpiresStoryTick);
        }

        hasher.AddInt(_barkPlayCounts.Count);
        foreach (var pair in _barkPlayCounts.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddInt(pair.Value);
        }

        hasher.AddInt(_heroRuntimes.Count);
        foreach (var hero in _heroRuntimes.OrderBy(entry => entry.UnitId))
        {
            hasher.AddInt(hero.UnitId);
            hasher.AddInt((int)hero.Policy);
            hasher.AddBool(hero.HasFallen);
            hasher.AddInt(hero.FallenStoryTick);
            hasher.AddInt(hero.PendingReviveStoryTick);
            hasher.AddInt(hero.RevivedCount);
            hasher.AddFloat(hero.FallenPosition.X);
            hasher.AddFloat(hero.FallenPosition.Y);
        }

        hasher.AddInt(_bossRuntimes.Count);
        foreach (var boss in _bossRuntimes.OrderBy(entry => entry.UnitId))
        {
            hasher.AddInt(boss.UnitId);
            hasher.AddBool(boss.Seen);
            hasher.AddBool(boss.Defeated);
            hasher.AddInt(boss.PhaseIndex);
            hasher.AddInt(boss.LastCrossedCount);
            hasher.AddFloat(boss.HealthPercent);
        }

        hasher.AddInt(_events.Count);
        foreach (var storyEvent in _events)
        {
            hasher.AddInt(storyEvent.StoryTick);
            hasher.AddInt(storyEvent.SimTick);
            hasher.AddString(storyEvent.Kind);
            hasher.AddString(storyEvent.Detail ?? string.Empty);
        }

        hasher.AddString(_objectiveTracker?.DeterminismHash() ?? string.Empty);
        hasher.AddString(_dynamicWorld?.DeterminismHash() ?? string.Empty);
        return hasher.Finish();
    }

    public string DeterministicHash() => DeterminismHash();

    private struct StoryHashBuilder
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private ulong _hash;

        private void Ensure()
        {
            if (_hash == 0)
            {
                _hash = Offset;
            }
        }

        public void AddInt(int value)
        {
            Ensure();
            _hash ^= (uint)value;
            _hash *= Prime;
            if (_hash == 0)
            {
                _hash = Offset;
            }
        }

        public void AddBool(bool value) => AddInt(value ? 1 : 0);

        public void AddFloat(float value) => AddInt(BitConverter.SingleToInt32Bits(value));

        public void AddString(string value)
        {
            Ensure();
            foreach (var character in value)
            {
                AddInt(character);
            }

            AddInt(-1);
        }

        public string Finish() => (_hash == 0 ? Offset : _hash).ToString("x16");
    }
}
