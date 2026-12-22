using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>Snapshot of a unit removed from the live match list after death.</summary>
public sealed record DeadUnitRecord(
    int UnitId,
    int OwnerId,
    string TypeId,
    string? Tag,
    string? AuthoredId);

public sealed partial class MatchSimulation
{
    private StoryDirector _storyDirector = null!;
    private ObjectiveTracker? _objectiveTracker;
    private DynamicWorldRuntime _dynamicWorld = null!;
    private CampaignDoctrineModifierSet? _doctrineModifiers;
    private CuratorsTrialSet? _activeTrials;
    private CampaignDifficulty _campaignDifficulty = CampaignDifficulty.Standard;
    private IReadOnlyDictionary<string, int> _initialLedgerFlags = MapV3Schema.EmptyLedgerFlags;
    private readonly List<DeadUnitRecord> _deadUnitHistory = new();
    private int _humanPlayerId;

    private void InitializeStoryRuntime(
        CampaignDifficulty campaignDifficulty,
        CampaignDoctrineModifierSet? doctrineModifiers,
        IReadOnlyDictionary<string, int>? initialLedgerFlags,
        string? launchMode,
        CuratorsTrialSet? activeTrials = null)
    {
        _campaignDifficulty = campaignDifficulty;
        _doctrineModifiers = doctrineModifiers;
        _activeTrials = activeTrials is null || activeTrials.IsEmpty ? null : activeTrials;
        CuratorsTrialRuntime.EnsureIsolated(_activeTrials, launchMode, _scenario.Metadata?.Layout);
        var layout = _scenario.Metadata?.Layout;
        if (doctrineModifiers is not null)
        {
            if (CampaignDoctrineModifiers.IsSkirmishLayout(layout))
            {
                throw new InvalidOperationException(
                    $"Campaign doctrines cannot be injected into a skirmish/competitive scenario (layout '{layout}').");
            }

            if (!string.IsNullOrWhiteSpace(launchMode))
            {
                CampaignDoctrineModifiers.EnsureIsolated(doctrineModifiers, launchMode, layout);
            }
        }

        if (initialLedgerFlags is not null && initialLedgerFlags.Count > 0)
        {
            var sorted = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in initialLedgerFlags.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                sorted[pair.Key] = pair.Value;
            }

            _initialLedgerFlags = sorted;
        }

        _humanPlayerId = _players.Count == 0 ? 0 : _players.OrderBy(player => player.Id).First().Id;
        var humanTeam = _players.FirstOrDefault(player => player.Id == _humanPlayerId)?.TeamId ?? _humanPlayerId;
        var alliedPlayerIds = _players
            .Where(player => player.TeamId == humanTeam)
            .Select(player => player.Id)
            .OrderBy(id => id)
            .ToArray();

        _storyDirector = new StoryDirector(
            _scenario.Story,
            _scenario.StorySequences,
            _scenario.CameraShots,
            _scenario.StoryBarks,
            _scenario.QuietZones,
            _scenario.Props,
            _scenario.Areas,
            campaignDifficulty,
            initialVariables: null,
            ledgerFlags: initialLedgerFlags,
            humanPlayerId: _humanPlayerId,
            alliedPlayerIds: alliedPlayerIds);

        if (_scenario.Objectives.Count > 0 || _scenario.Story is not null)
        {
            _objectiveTracker = new ObjectiveTracker(
                _scenario.Objectives,
                _scenario.Story?.Outcomes,
                _scenario.Story?.Mastery,
                _scenario.Story?.ParTicks,
                _humanPlayerId,
                alliedPlayerIds);
        }

        _dynamicWorld = new DynamicWorldRuntime(_scenario, _scenario.QuietZones, _table);
        if (_activeTrials is not null && _activeTrials.IsOneDraft)
        {
            _storyDirector.ForceHeroFailMission = true;
        }

        if (_activeTrials is not null && _activeTrials.IsAcceleratingQuiet)
        {
            var expandMultiplier = _activeTrials.GetModifier("quiet_expand_multiplier", 1f);
            var severityMultiplier = _activeTrials.GetModifier("quiet_severity_multiplier", 1f);
            _dynamicWorld.ApplyTrialModifiers(expandMultiplier, severityMultiplier);
            var width = _grid.Width;
            var height = _grid.Height;
            var maxRadius = MathF.Max(2f, MathF.Min(width, height) * 0.42f);
            _dynamicWorld.AddQuietZone(new QuietZoneDefinition(
                "trial_quiet_rift_west",
                "Trial Quiet Rift — West",
                MapAreaShape.Circle,
                new Vec2(width * 0.33f, height * 0.5f),
                Vec2.Zero,
                Vec2.Zero,
                1.2f,
                EnabledInitially: true,
                Effect: QuietZoneEffect.SlowAndMute,
                Severity: 0.35f,
                ExpandPerTick: 0.02f,
                MaxRadius: maxRadius));
            _dynamicWorld.AddQuietZone(new QuietZoneDefinition(
                "trial_quiet_rift_east",
                "Trial Quiet Rift — East",
                MapAreaShape.Circle,
                new Vec2(width * 0.67f, height * 0.5f),
                Vec2.Zero,
                Vec2.Zero,
                1.2f,
                EnabledInitially: true,
                Effect: QuietZoneEffect.UnhappeningDot,
                Severity: 0.25f,
                ExpandPerTick: 0.018f,
                MaxRadius: maxRadius));
        }

        _storyDirector.AttachObjectiveTracker(_objectiveTracker);
        _storyDirector.AttachDynamicWorld(_dynamicWorld);
    }

    public StoryDirector StoryDirector => _storyDirector;

    public StoryDirector Story => _storyDirector;

    public ObjectiveTracker? ObjectiveTracker => _objectiveTracker;

    public DynamicWorldRuntime DynamicWorld => _dynamicWorld;

    public CampaignDoctrineModifierSet? DoctrineModifiers => _doctrineModifiers;

    public CuratorsTrialSet? ActiveTrials => _activeTrials;

    public IReadOnlyList<string> ActiveTrialIds =>
        _activeTrials?.ActiveTrialIds ?? Array.Empty<string>();

    public bool HasActiveTrials => _activeTrials is not null && !_activeTrials.IsEmpty;

    public bool IsTrialActive(string trialId) => _activeTrials?.Contains(trialId) == true;

    public float GetTrialModifier(string key, float fallback = 1f) =>
        _activeTrials is null ? fallback : _activeTrials.GetModifier(key, fallback);

    public CampaignDifficulty Difficulty => _campaignDifficulty;

    public IReadOnlyDictionary<string, int> InitialLedgerFlags => _initialLedgerFlags;

    public IReadOnlyDictionary<string, int> LedgerFlags
    {
        get
        {
            var merged = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in _storyDirector.LedgerFlags)
            {
                merged[pair.Key] = pair.Value;
            }

            if (_objectiveTracker is not null)
            {
                foreach (var pair in _objectiveTracker.LedgerFlags)
                {
                    merged[pair.Key] = pair.Value;
                }
            }

            return merged;
        }
    }

    public int SimTick => Tick;

    public int StoryTick => _storyDirector.StoryTick;

    public StoryObservation StoryObservation => BuildStoryObservation();

    public StoryObservation ObserveStory() => BuildStoryObservation();

    private StoryObservation BuildStoryObservation() =>
        _storyDirector.BuildObservation(_objectiveTracker?.Objectives, _dynamicWorld.QuietZones);

    public IReadOnlyList<DeadUnitRecord> DeadUnits => _deadUnitHistory;

    public float GetDoctrineModifier(string key, float fallback = 1f) =>
        _doctrineModifiers is null ? fallback : _doctrineModifiers.GetModifier(key, fallback);

    internal bool IsDoctrineBeneficiary(int playerId)
    {
        var hasDoctrines = _doctrineModifiers is not null && !_doctrineModifiers.IsEmpty;
        var hasTrials = _activeTrials is not null && !_activeTrials.IsEmpty;
        if (!hasDoctrines && !hasTrials)
        {
            return false;
        }

        var human = _players.FirstOrDefault(player => player.Id == _humanPlayerId);
        if (!_playerById.TryGetValue(playerId, out var player) || human is null)
        {
            return false;
        }

        return player.TeamId == human.TeamId;
    }

    internal CampaignDifficultyTierScaling? CurrentDifficultyScaling =>
        _scenario.Story?.DifficultyScaling?.ForDifficulty(_campaignDifficulty);

    public CampaignDifficultyTierScaling? DifficultyScaling => CurrentDifficultyScaling;

    internal float EnemyHpMultiplier
    {
        get
        {
            var scaling = CurrentDifficultyScaling;
            return scaling is null ? 1f : MathF.Max(0.1f, scaling.EnemyHpMultiplier);
        }
    }

    internal float EnemyDamageMultiplier
    {
        get
        {
            var scaling = CurrentDifficultyScaling;
            return scaling is null ? 1f : MathF.Max(0.1f, scaling.EnemyDamageMultiplier);
        }
    }

    internal float HeroDurabilityMultiplier
    {
        get
        {
            var scaling = CurrentDifficultyScaling;
            return scaling is null ? 1f : MathF.Max(0.1f, scaling.HeroDurabilityMultiplier);
        }
    }

    internal float BonusTimerMultiplier
    {
        get
        {
            var scaling = CurrentDifficultyScaling;
            return scaling is null ? 1f : MathF.Max(0.1f, scaling.BonusTimerMultiplier);
        }
    }

    internal bool IsHostileToHuman(int ownerId) =>
        ownerId != _humanPlayerId && ArePlayersHostile(_humanPlayerId, ownerId);

    internal int ScaleOutgoingDamage(MatchUnit attacker, int raw)
    {
        if (raw <= 0)
        {
            return raw;
        }

        var scaled = raw * MathF.Max(0.01f, attacker.DamageMultiplier);
        if (IsDoctrineBeneficiary(attacker.OwnerId))
        {
            scaled *= GetDoctrineModifier("attack_damage_multiplier", 1f);
        }

        if (_scenario.Story is not null && IsHostileToHuman(attacker.OwnerId))
        {
            scaled *= EnemyDamageMultiplier;
        }

        return Math.Max(1, (int)MathF.Round(scaled));
    }

    internal int ScaleAbilityDamage(MatchUnit? caster, int amount)
    {
        if (amount <= 0 || caster is null)
        {
            return amount;
        }

        var scaled = amount * 1f;
        if (IsDoctrineBeneficiary(caster.OwnerId))
        {
            scaled *= GetDoctrineModifier("ability_damage_multiplier", 1f);
        }

        if (_scenario.Story is not null && IsHostileToHuman(caster.OwnerId))
        {
            scaled *= EnemyDamageMultiplier;
        }

        return Math.Max(1, (int)MathF.Round(scaled));
    }

    public ScenarioRosterRestriction? GetRosterRestriction(int playerId)
    {
        if (!_playerById.TryGetValue(playerId, out var player))
        {
            return null;
        }

        var slot = _scenario.PlayerSlots.FirstOrDefault(candidate => candidate.Slot == player.StartSlot);
        if (slot?.Roster is not null &&
            _activeTrials is { IsInvertedRegister: true } &&
            !string.Equals(player.RaceId, slot.DefaultRace, StringComparison.OrdinalIgnoreCase))
        {
            // An inverted Register borrows another faction's full army; the original
            // mission's race-specific allowlist must not lock the borrowed roster out.
            return null;
        }

        return slot?.Roster;
    }

    public IReadOnlyList<string>? GetAllowedUnits(int playerId) => GetAllowedRosterIds(playerId, "units");
    public IReadOnlyList<string>? GetAllowedBuildings(int playerId) => GetAllowedRosterIds(playerId, "buildings");
    public IReadOnlyList<string>? GetAllowedUpgrades(int playerId) => GetAllowedRosterIds(playerId, "upgrades");
    public IReadOnlyList<string>? GetAllowedAddons(int playerId) => GetAllowedRosterIds(playerId, "addons");

    private IReadOnlyList<string>? GetAllowedRosterIds(int playerId, string kind)
    {
        var roster = GetRosterRestriction(playerId);
        if (roster is null)
        {
            return null;
        }

        var baseIds = kind switch
        {
            "units" => roster.Units,
            "buildings" => roster.Buildings,
            "upgrades" => roster.Upgrades,
            "addons" => roster.Addons,
            _ => null
        };
        if (baseIds is null)
        {
            return null;
        }

        var result = new List<string>(baseIds);
        var seen = new HashSet<string>(baseIds, StringComparer.Ordinal);
        if (_storyDirector is not null)
        {
            foreach (var unlock in _storyDirector.RosterUnlockEntries)
            {
                if (!string.Equals(unlock.Kind, kind, StringComparison.OrdinalIgnoreCase) ||
                    !RosterOwnerMatches(unlock.Owner, playerId))
                {
                    continue;
                }

                if (seen.Add(unlock.Id))
                {
                    result.Add(unlock.Id);
                }
            }
        }

        return result.ToArray();
    }

    private bool RosterOwnerMatches(string? owner, int playerId)
    {
        if (string.IsNullOrWhiteSpace(owner) || owner is "all" or "*" or "any")
        {
            return true;
        }

        if (!_playerById.TryGetValue(playerId, out var player))
        {
            return false;
        }

        var text = owner.Trim();
        if (text.StartsWith("slot:", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text.AsSpan(5), out var slot))
        {
            return player.StartSlot == slot;
        }

        if (text.StartsWith("team:", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text.AsSpan(5), out var team))
        {
            return player.TeamId == team;
        }

        if (int.TryParse(text, out var numeric))
        {
            return player.StartSlot == numeric || player.Id == numeric;
        }

        return text.ToLowerInvariant() switch
        {
            "player" or "player0" or "human" => player.Id == _humanPlayerId,
            "ally" or "player1" => _playerById.TryGetValue(_humanPlayerId, out var human) &&
                                   player.TeamId == human.TeamId && player.Id != _humanPlayerId,
            "enemy" or "enemy1" or "enemy2" => player.TeamId != _playerById[_humanPlayerId].TeamId,
            _ => false
        };
    }

    public bool IsRosterAllowed(int playerId, string kind, string id)
    {
        var allowed = GetAllowedRosterIds(playerId, kind);
        return allowed is null || allowed.Contains(id, StringComparer.Ordinal);
    }

    public bool IsUnitRosterAllowed(int playerId, string unitTypeId) =>
        IsRosterAllowed(playerId, "units", unitTypeId);

    public bool IsBuildingRosterAllowed(int playerId, string buildingTypeId) =>
        IsRosterAllowed(playerId, "buildings", buildingTypeId);

    public bool IsUpgradeRosterAllowed(int playerId, string upgradeId) =>
        IsRosterAllowed(playerId, "upgrades", upgradeId);

    public bool IsAddonRosterAllowed(int playerId, string addonId) =>
        IsRosterAllowed(playerId, "addons", addonId);

    public bool IsMorphRosterAllowed(int playerId, MorphDefinition morph)
    {
        if (morph is null)
        {
            return false;
        }

        var units = GetAllowedUnits(playerId);
        var upgrades = GetAllowedUpgrades(playerId);
        var addons = GetAllowedAddons(playerId);
        var unitAllowed = units is null || units.Contains(morph.ToUnitId, StringComparer.Ordinal);
        if (unitAllowed)
        {
            return true;
        }

        return (upgrades is not null && upgrades.Contains(morph.Id, StringComparer.Ordinal)) ||
               (addons is not null && addons.Contains(morph.Id, StringComparer.Ordinal));
    }

    public bool IsAiPausedForPlayer(int playerId)
    {
        if (_playerById.TryGetValue(playerId, out var player))
        {
            if (_storyDirector.IsAiPaused("slot:" + player.StartSlot) ||
                _storyDirector.IsAiPaused(playerId.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            {
                return true;
            }

            if (ArePlayersHostile(_humanPlayerId, playerId) && _storyDirector.IsAiPaused("enemy"))
            {
                return true;
            }
        }

        return _storyDirector.IsAiPaused("all") || _storyDirector.IsAiPaused("player");
    }

    public bool IsUnitInvulnerable(MatchUnit unit) =>
        unit.PreplacedInvulnerable || unit.StoryInvulnerable || _storyDirector.IsUnitInvulnerable(unit.Id);

    public void SetUnitOwner(int unitId, int ownerId)
    {
        if (!_unitById.TryGetValue(unitId, out var unit) ||
            !_playerById.ContainsKey(ownerId) ||
            unit.OwnerId == ownerId)
        {
            return;
        }

        RemoveUnitFromTeamList(unit);
        unit.OwnerId = ownerId;
        AddUnitToTeamList(unit);
        if (unit.IsEcho &&
            _unitById.TryGetValue(unit.EchoOfUnitId ?? -1, out var actual))
        {
            RemoveUnitFromTeamList(actual);
            actual.OwnerId = ownerId;
            AddUnitToTeamList(actual);
        }
    }

    internal void RecordDeadUnit(MatchUnit unit)
    {
        _deadUnitHistory.Add(new DeadUnitRecord(unit.Id, unit.OwnerId, unit.TypeId, unit.Tag, unit.AuthoredId));
    }

    internal void ApplyStoryOverrides()
    {
        foreach (var unit in _units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var overrideEntry = _storyDirector.GetActorOverride(unit.Id);
            var facing = _storyDirector.GetForcedFacing(unit.Id);
            if (facing is float forcedFacing)
            {
                unit.FacingDeg = forcedFacing;
            }

            if (overrideEntry?.ForcedClip is StoryAnimationClip clip)
            {
                unit.ForcedClip = clip;
            }
            else if (_storyDirector.GetActorOverride(unit.Id) is null)
            {
                unit.ForcedClip = null;
            }

            unit.StoryInvulnerable = _storyDirector.IsUnitInvulnerable(unit.Id);
            if (overrideEntry?.TransferToOwnerId is int ownerId && ownerId != unit.OwnerId)
            {
                SetUnitOwner(unit.Id, ownerId);
            }
        }
    }

    internal int? ResolveOwnerToken(string? owner)
    {
        if (string.IsNullOrWhiteSpace(owner))
        {
            return null;
        }

        var text = owner.Trim();
        if (text.StartsWith("slot:", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text.AsSpan(5), out var slot))
        {
            return _players.FirstOrDefault(player => player.StartSlot == slot)?.Id ?? slot;
        }

        if (text.StartsWith("team:", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(text.AsSpan(5), out var team))
        {
            return _players.Where(player => player.TeamId == team).OrderBy(player => player.Id)
                .Select(player => (int?)player.Id).FirstOrDefault();
        }

        if (int.TryParse(text, out var numeric))
        {
            if (_playerById.ContainsKey(numeric))
            {
                return numeric;
            }

            return _players.FirstOrDefault(player => player.StartSlot == numeric)?.Id ?? numeric;
        }

        return text.ToLowerInvariant() switch
        {
            "player" or "player0" or "human" => _humanPlayerId,
            "ally" or "player1" => _players
                .Where(player => player.Id != _humanPlayerId &&
                                 player.TeamId == (_playerById.TryGetValue(_humanPlayerId, out var h) ? h.TeamId : _humanPlayerId))
                .OrderBy(player => player.Id).Select(player => (int?)player.Id).FirstOrDefault() ?? _humanPlayerId,
            "any" => _humanPlayerId,
            "enemy" or "enemy1" => _players
                .Where(player => IsHostileToHuman(player.Id))
                .OrderBy(player => player.Id).Select(player => (int?)player.Id).FirstOrDefault() ?? _humanPlayerId,
            "enemy2" => _players
                .Where(player => IsHostileToHuman(player.Id))
                .OrderBy(player => player.Id).Select(player => (int?)player.Id).Skip(1).FirstOrDefault() ?? _humanPlayerId,
            _ => null
        };
    }

    internal void ConfigureStoryUnitFromPreplaced(MatchUnit unit, PreplacedUnitDefinition definition)
    {
        unit.AuthoredId = definition.Id;
        unit.DisplayName = definition.DisplayName;
        unit.StoryRole = definition.StoryRole;
        unit.RevivePolicy = definition.RevivePolicy;
        unit.PreplacedInvulnerable = definition.Invulnerable;
        unit.DamageMultiplier = MathF.Max(0.01f, definition.DamageMultiplier);
        unit.FacingDeg = definition.FacingDeg;
        unit.BossPhases = definition.BossPhases;
        if (definition.HpMultiplier != 1f && definition.HpMultiplier > 0f)
        {
            unit.MaxHp = Math.Max(1, (int)MathF.Round(unit.MaxHp * definition.HpMultiplier));
            unit.Hp = unit.MaxHp;
        }

        ApplyHeroDurability(unit);
        RegisterStoryUnitMetadata(unit);
    }

    private void ApplyHeroDurability(MatchUnit unit)
    {
        if (unit.StoryRole is not (StoryUnitRole.Hero or StoryUnitRole.Guest))
        {
            return;
        }

        var multiplier = 1f;
        if (IsDoctrineBeneficiary(unit.OwnerId))
        {
            multiplier *= GetDoctrineModifier("hero_durability_multiplier", 1f);
        }

        if (!IsHostileToHuman(unit.OwnerId))
        {
            multiplier *= HeroDurabilityMultiplier;
        }

        if (MathF.Abs(multiplier - 1f) > 1e-5f && multiplier > 0f)
        {
            unit.MaxHp = Math.Max(1, (int)MathF.Round(unit.MaxHp * multiplier));
            unit.Hp = Math.Max(1, Math.Min(unit.MaxHp, (int)MathF.Round(unit.Hp * multiplier)));
        }
    }

    internal void ConfigureStoryUnitFromTrigger(
        MatchUnit unit,
        string? displayName,
        StoryUnitRole? storyRole,
        float facingDeg,
        StoryRevivePolicy? revivePolicy)
    {
        if (displayName is not null)
        {
            unit.DisplayName = displayName;
        }

        if (storyRole is not null)
        {
            unit.StoryRole = storyRole;
        }

        if (facingDeg != 0f)
        {
            unit.FacingDeg = facingDeg;
        }

        if (revivePolicy is not null)
        {
            unit.RevivePolicy = revivePolicy;
        }

        ApplyHeroDurability(unit);
        RegisterStoryUnitMetadata(unit);
    }

    internal void RegisterStoryUnitMetadata(MatchUnit unit)
    {
        if (unit.StoryRole == StoryUnitRole.Hero || unit.RevivePolicy is not null)
        {
            _storyDirector.RegisterHero(
                unit.Id,
                unit.RevivePolicy ?? StoryRevivePolicy.FailMission,
                unit.DisplayName ?? unit.Tag);
        }

        if (unit.StoryRole == StoryUnitRole.Boss && unit.BossPhases is { Count: > 0 } phases)
        {
            _storyDirector.RegisterBoss(unit.Id, unit.DisplayName ?? unit.Tag ?? $"Boss {unit.Id}", phases);
        }
    }

    public bool HasV3StoryFeatures =>
        _scenario.Story is not null ||
        _scenario.Objectives.Count > 0 ||
        _scenario.Props.Count > 0 ||
        _scenario.QuietZones.Count > 0 ||
        _scenario.CameraShots.Count > 0 ||
        _scenario.StorySequences.Count > 0 ||
        _scenario.StoryBarks.Count > 0 ||
        _scenario.PlayerSlots.Any(slot => slot.Roster is not null) ||
        _scenario.PreplacedUnits.Any(unit =>
            unit.DisplayName is not null ||
            unit.StoryRole is not null ||
            unit.Invulnerable ||
            unit.RevivePolicy is not null ||
            unit.HpMultiplier != 1f ||
            unit.DamageMultiplier != 1f ||
            unit.FacingDeg != 0f ||
            (unit.BossPhases is { Count: > 0 })) ||
        _scenario.Triggers.Any(trigger =>
            trigger.ConditionList.Any(MatchScenario.IsV3Condition) ||
            trigger.TaskList.Any(MatchScenario.IsV3Task));

    internal bool HasActiveStoryOrWorldState =>
        HasV3StoryFeatures ||
        _storyDirector.HasStoryFeatures ||
        _dynamicWorld.TerrainMutations.Count > 0 ||
        _dynamicWorld.QuietZones.Count > 0 ||
        (_doctrineModifiers is not null && !_doctrineModifiers.IsEmpty) ||
        (_activeTrials is not null && !_activeTrials.IsEmpty) ||
        _campaignDifficulty != CampaignDifficulty.Standard;

    internal void CollectStoryObjectivesForTracker(out IReadOnlyList<StoryObjectiveProgress> objectives)
    {
        objectives = _objectiveTracker?.Objectives ?? Array.Empty<StoryObjectiveProgress>();
    }
}
