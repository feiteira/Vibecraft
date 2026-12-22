using System.Text.Json;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public enum CampaignObjectiveKind
{
    DestroyEnemyHeadquarters,
    DestroyAllEnemyBuildings,
    SurviveTicks,
    KillEnemyUnits,
    Escort,
    Capture,
    Boss,
    DestroyTaggedBuildings,
    DefendTaggedBuildings,
    ReachArea,
    ProtectTaggedUnits,
    ProduceEntity,
    CustomCounter
}

public sealed record CampaignObjectiveDefinition(
    string Id,
    string Description,
    CampaignObjectiveKind Kind,
    int TargetTicks,
    bool Primary,
    int TargetCount = 0,
    string? UnitTypeId = null,
    Vec2? RegionCenter = null,
    float RegionRadius = 0f,
    bool FailOnLoss = false,
    string? RequiresObjectiveId = null,
    bool RequireBothPlayers = false,
    int? AssignedPlayerSlot = null,
    string? TargetTag = null,
    string? AreaId = null,
    string? VariableName = null,
    string? CounterLabel = null,
    string? BuildingTypeId = null,
    string? UpgradeId = null)
{
    public bool HasRegion => RegionCenter is not null && RegionRadius > 0f;

    public CampaignRegionDefinition? Region => HasRegion
        ? new CampaignRegionDefinition(RegionCenter!.Value, RegionRadius)
        : null;
}

public sealed record CampaignDialogueLine(
    int Tick,
    string Speaker,
    string Text);

public sealed record CampaignOutcomeDefinition(
    string Id,
    string Name,
    string Description,
    IReadOnlyList<string> RequiresObjectiveIds,
    string? NextMissionId = null,
    IReadOnlyDictionary<string, int>? GrantLedgerFlags = null);

public enum CampaignTriggerKind
{
    SpawnWave,
    Dialogue,
    RegionEnter
}

public sealed record CampaignRegionDefinition(Vec2 Center, float Radius);

public sealed record CampaignTriggerAction(
    CampaignTriggerKind Kind,
    string? Owner = null,
    string? UnitTypeId = null,
    int Count = 0,
    string? Spawn = null,
    string? Speaker = null,
    string? Text = null,
    Vec2? SpawnPoint = null);

public sealed record CampaignTriggerDefinition(
    string Id,
    CampaignTriggerKind Kind,
    int AtTick,
    string? Owner = null,
    string? UnitTypeId = null,
    int Count = 0,
    string? Spawn = null,
    string? Speaker = null,
    string? Text = null,
    Vec2? SpawnPoint = null,
    CampaignTriggerAction? Action = null,
    CampaignRegionDefinition? Region = null);

public sealed record CampaignMissionDefinition(
    string Id,
    string RaceId,
    string Name,
    string ScenarioId,
    string EnemyRace,
    int EnemyAiCount,
    string AiDifficulty,
    string Briefing,
    IReadOnlyList<CampaignObjectiveDefinition> Objectives,
    IReadOnlyList<CampaignDialogueLine> Dialogue,
    int? PlayerStartingLoam = null,
    int? PlayerStartingLumen = null,
    IReadOnlyList<string>? PlayerStartingUnits = null,
    IReadOnlyList<string>? EnemyStartingUnits = null,
    IReadOnlyList<CampaignTriggerDefinition>? Triggers = null,
    bool FailOnHeadquartersLoss = false,
    string? GroupId = null,
    IReadOnlyList<string>? RequiresMissionIds = null,
    IReadOnlyList<CampaignOutcomeDefinition>? Outcomes = null,
    string? AllyRaceId = null,
    string? EnemyRace2 = null,
    int? AllyStartingLoam = null,
    int? AllyStartingLumen = null,
    IReadOnlyList<string>? AllyStartingUnits = null,
    IReadOnlyList<string>? Enemy2StartingUnits = null,
    bool AllowRaceChoice = false,
    string? ActLabel = null,
    string? StoryRecap = null,
    string? Commander1Role = null,
    string? Commander2Role = null,
    string? LevelKind = null,
    string? HingeEventId = null,
    IReadOnlyList<string>? AlliedAi = null,
    CampaignDifficultyScaling? DifficultyScaling = null,
    int? ParTicks = null,
    int? Order = null)
{
    public string EffectiveGroupId => string.IsNullOrWhiteSpace(GroupId) ? RaceId : GroupId!;

    public IReadOnlyList<string> RequiredMissionIds => RequiresMissionIds ?? Array.Empty<string>();

    public IReadOnlyList<CampaignOutcomeDefinition> MissionOutcomes => Outcomes ?? Array.Empty<CampaignOutcomeDefinition>();

    /// <summary>True when the mission is a two-human co-op chapter (partner race declared).</summary>
    public bool IsCoop => !string.IsNullOrWhiteSpace(AllyRaceId);

    public CampaignOutcomeDefinition? FindOutcome(string outcomeId) =>
        MissionOutcomes.FirstOrDefault(outcome =>
            string.Equals(outcome.Id, outcomeId, StringComparison.Ordinal));

    public PlayerSetup[] CreatePlayerSetups(MatchScenario scenario) =>
        CreatePlayerSetups(scenario, null, null);

    public PlayerSetup[] CreatePlayerSetups(MatchScenario scenario, string? p1RaceOverride, string? p2RaceOverride)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        if (!IsCoop)
        {
            return CreateSoloPlayerSetups(scenario);
        }

        var total = 2 + EnemyAiCount;
        var starts = ResolveStartSlots(scenario, total);
        var primaryRace = string.IsNullOrWhiteSpace(p1RaceOverride) ? RaceId : p1RaceOverride!;
        var partnerRace = string.IsNullOrWhiteSpace(p2RaceOverride) ? AllyRaceId! : p2RaceOverride!;
        var enemyRace2 = string.IsNullOrWhiteSpace(EnemyRace2) ? EnemyRace : EnemyRace2!;

        var setups = new PlayerSetup[total];
        setups[0] = new PlayerSetup(
            0,
            primaryRace,
            starts[0],
            0,
            ResolveCoopStartingUnits(primaryRace, RaceId, PlayerStartingUnits),
            PlayerStartingLoam,
            PlayerStartingLumen);
        setups[1] = new PlayerSetup(
            1,
            partnerRace,
            starts[1],
            0,
            ResolveCoopStartingUnits(partnerRace, AllyRaceId, AllyStartingUnits),
            AllyStartingLoam ?? PlayerStartingLoam,
            AllyStartingLumen ?? PlayerStartingLumen);
        for (var slot = 2; slot < total; slot++)
        {
            var isSecondEnemy = slot == 3 && !string.IsNullOrWhiteSpace(EnemyRace2);
            var race = isSecondEnemy ? enemyRace2 : EnemyRace;
            var units = isSecondEnemy && Enemy2StartingUnits is { Count: > 0 }
                ? Enemy2StartingUnits
                : EnemyStartingUnits;
            setups[slot] = new PlayerSetup(
                slot,
                race,
                starts[slot],
                1,
                (units ?? Array.Empty<string>()).ToArray());
        }

        return setups;
    }

    private static IReadOnlyList<string> ResolveCoopStartingUnits(
        string actualRace,
        string? declaredRace,
        IReadOnlyList<string>? declaredUnits)
    {
        if (string.Equals(actualRace, declaredRace, StringComparison.Ordinal))
        {
            return (declaredUnits ?? Array.Empty<string>()).ToArray();
        }

        return DefaultCoopFinaleStartingUnits(actualRace).ToArray();
    }

    /// <summary>
    /// Balanced ~7-unit coalition task force used when a commander picks any race in the
    /// finale (<c>coop.08</c>, <see cref="AllowRaceChoice"/>), so every race combination
    /// starts with a strong, valid army.
    /// </summary>
    public static IReadOnlyList<string> DefaultCoopFinaleStartingUnits(string raceId) => raceId switch
    {
        "earthans" => new[]
        {
            "earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow",
            "earthans.repeater_crossbow", "earthans.augur", "earthans.dragon_cannon", "earthans.artisan"
        },
        "choir" => new[]
        {
            "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.quillback",
            "choir.rootweaver", "choir.mammoth", "choir.forager"
        },
        "rorgh" => new[]
        {
            "rorgh.hymn", "rorgh.hymn", "rorgh.chanter", "rorgh.censer",
            "rorgh.shepherd", "rorgh.weaver", "rorgh.pilgrim"
        },
        "unwritten" => new[]
        {
            "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal",
            "unwritten.revisionist", "unwritten.draft_golem", "unwritten.surveyor", "unwritten.eraser"
        },
        _ => Array.Empty<string>()
    };

    private PlayerSetup[] CreateSoloPlayerSetups(MatchScenario scenario)
    {
        if (AlliedAi is { Count: > 0 } &&
            scenario.FormatVersion >= 3 &&
            scenario.PlayerSlots.Count > 0)
        {
            var configured = scenario.PlayerSlots.OrderBy(slot => slot.Slot).ToArray();
            var startSlots = scenario.Starts.Select(start => start.Slot).ToHashSet();
            var primaryStart = scenario.Starts.OrderBy(start => start.Slot)
                .Select(start => (int?)start.Slot).FirstOrDefault();
            var primarySlot = primaryStart is int primary && configured.Any(slot => slot.Slot == primary)
                ? primary
                : configured[0].Slot;
            var alliedSlots = configured
                .Where(slot => slot.Slot != primarySlot && (slot.TeamId ?? 0) == 0)
                .ToArray();
            var enemySlots = configured
                .Where(slot => slot.Slot != primarySlot && (slot.TeamId ?? 0) != 0)
                .ToArray();
            if (alliedSlots.Length == 0)
            {
                alliedSlots = configured.Where(slot => slot.Slot != primarySlot).Take(AlliedAi.Count).ToArray();
            }

            var alliedSetups = new List<PlayerSetup>
            {
                new(
                    0,
                    RaceId,
                    primarySlot,
                    0,
                    (PlayerStartingUnits ?? Array.Empty<string>()).ToArray(),
                    PlayerStartingLoam,
                    PlayerStartingLumen)
            };
            var nextId = 1;
            for (var index = 0; index < alliedSlots.Length; index++)
            {
                var allySlot = alliedSlots[index];
                var allyRace = allySlot.DefaultRace ??
                               (index < AlliedAi!.Count ? AlliedAi[index] : EnemyRace);
                alliedSetups.Add(new PlayerSetup(
                    nextId++,
                    allyRace,
                    allySlot.Slot,
                    0,
                    null,
                    null,
                    null,
                    SpawnDefaultHeadquarters: false));
            }

            if (enemySlots.Length == 0)
            {
                var fallbackStart = scenario.Starts
                    .Where(start => start.Slot != primarySlot)
                    .OrderBy(start => start.Slot)
                    .Select(start => (int?)start.Slot)
                    .FirstOrDefault() ?? ResolveStartSlots(scenario, 2)[1];
                alliedSetups.Add(new PlayerSetup(
                    nextId,
                    EnemyRace,
                    fallbackStart,
                    1,
                    (EnemyStartingUnits ?? Array.Empty<string>()).ToArray()));
            }
            else
            {
                foreach (var enemySlot in enemySlots)
                {
                    alliedSetups.Add(new PlayerSetup(
                        nextId++,
                        EnemyRace,
                        enemySlot.Slot,
                        1,
                        (EnemyStartingUnits ?? Array.Empty<string>()).ToArray(),
                        SpawnDefaultHeadquarters: startSlots.Contains(enemySlot.Slot) && enemySlot.SpawnDefaultHeadquarters));
                }
            }

            return alliedSetups.ToArray();
        }

        var total = EnemyAiCount + 1;
        var starts = ResolveStartSlots(scenario, total);
        var setups = new PlayerSetup[total];
        setups[0] = new PlayerSetup(
            0,
            RaceId,
            starts[0],
            0,
            (PlayerStartingUnits ?? Array.Empty<string>()).ToArray(),
            PlayerStartingLoam,
            PlayerStartingLumen);
        for (var slot = 1; slot < total; slot++)
        {
            setups[slot] = new PlayerSetup(
                slot,
                EnemyRace,
                starts[slot],
                1,
                (EnemyStartingUnits ?? Array.Empty<string>()).ToArray());
        }

        return setups;
    }

    private int[] ResolveStartSlots(MatchScenario scenario, int total)
    {
        var startSlots = scenario.Starts.OrderBy(start => start.Slot).Take(total).Select(start => start.Slot).ToArray();
        if (startSlots.Length >= total)
        {
            return startSlots;
        }

        if (scenario.FormatVersion >= 3 && scenario.PlayerSlots.Count >= total)
        {
            return scenario.PlayerSlots.OrderBy(slot => slot.Slot).Take(total).Select(slot => slot.Slot).ToArray();
        }

        throw new InvalidOperationException(
            $"Scenario '{scenario.Id}' has only {startSlots.Length} starts but mission '{Id}' needs {total}.");
    }
}

public sealed record CampaignObjectiveProgress(
    CampaignObjectiveDefinition Definition,
    bool Completed,
    int Progress = 0,
    int Goal = 0,
    string? Status = null);

public sealed class CampaignCatalog
{
    private CampaignCatalog(
        IReadOnlyList<CampaignMissionDefinition> missions,
        int schemaVersion = 1,
        string title = "",
        string author = "",
        string version = "1.0.0",
        string? description = null,
        string? coverArtId = null,
        IReadOnlyList<HingeEventDefinition>? hingeEvents = null,
        IReadOnlyList<CampaignDifficultyPreset>? difficulties = null,
        IReadOnlyList<CampaignDoctrineDefinition>? doctrines = null,
        IReadOnlyList<CampaignIntermissionDefinition>? intermissions = null,
        IReadOnlyList<CampaignTrialDefinition>? trials = null,
        IReadOnlyList<CampaignIntermissionConversation>? intermissionConversations = null)
    {
        Missions = missions;
        SchemaVersion = schemaVersion;
        Title = title;
        Author = author;
        Version = version;
        Description = description;
        CoverArtId = coverArtId;
        HingeEvents = hingeEvents ?? Array.Empty<HingeEventDefinition>();
        Difficulties = difficulties ?? Array.Empty<CampaignDifficultyPreset>();
        Doctrines = doctrines ?? Array.Empty<CampaignDoctrineDefinition>();
        Intermissions = intermissions ?? Array.Empty<CampaignIntermissionDefinition>();
        Trials = trials ?? Array.Empty<CampaignTrialDefinition>();
        IntermissionConversations = intermissionConversations ?? Array.Empty<CampaignIntermissionConversation>();
    }

    /// <summary>
    /// Builds a catalog from an already-validated mission list (used by the co-op
    /// campaign loader, which reuses the shared campaign progress model).
    /// </summary>
    public static CampaignCatalog FromMissions(
        IReadOnlyList<CampaignMissionDefinition> missions,
        IReadOnlyList<CampaignIntermissionConversation>? intermissionConversations = null)
    {
        ArgumentNullException.ThrowIfNull(missions);
        return new CampaignCatalog(
            missions.ToArray(),
            intermissionConversations: intermissionConversations);
    }

    public static CampaignCatalog Create(
        IReadOnlyList<CampaignMissionDefinition> missions,
        int schemaVersion = 2,
        string title = "",
        string author = "",
        string version = "1.0.0",
        string? description = null,
        string? coverArtId = null,
        IReadOnlyList<HingeEventDefinition>? hingeEvents = null,
        IReadOnlyList<CampaignDifficultyPreset>? difficulties = null,
        IReadOnlyList<CampaignDoctrineDefinition>? doctrines = null,
        IReadOnlyList<CampaignIntermissionDefinition>? intermissions = null,
        IReadOnlyList<CampaignTrialDefinition>? trials = null,
        IReadOnlyList<CampaignIntermissionConversation>? intermissionConversations = null) =>
        new(
            missions,
            schemaVersion,
            title,
            author,
            version,
            description,
            coverArtId,
            hingeEvents,
            difficulties,
            doctrines,
            intermissions,
            trials,
            intermissionConversations);

    public CampaignCatalog WithMissionsAndIntermissions(
        IReadOnlyList<CampaignMissionDefinition> missions,
        IReadOnlyList<CampaignIntermissionDefinition> intermissions) =>
        new(
            missions,
            SchemaVersion,
            Title,
            Author,
            Version,
            Description,
            CoverArtId,
            HingeEvents,
            Difficulties,
            Doctrines,
            intermissions,
            Trials,
            IntermissionConversations);

    public IReadOnlyList<CampaignMissionDefinition> Missions { get; }

    public int SchemaVersion { get; }

    public string Title { get; }

    public string Author { get; }

    public string Version { get; }

    public string? Description { get; }

    public string? CoverArtId { get; }

    public IReadOnlyList<HingeEventDefinition> HingeEvents { get; }

    public IReadOnlyList<CampaignDifficultyPreset> Difficulties { get; }

    public IReadOnlyList<CampaignDoctrineDefinition> Doctrines { get; }

    public IReadOnlyList<CampaignIntermissionDefinition> Intermissions { get; }

    public IReadOnlyList<CampaignTrialDefinition> Trials { get; }

    public IReadOnlyList<CampaignIntermissionConversation> IntermissionConversations { get; }

    public CampaignIntermissionConversation? FindConversation(string? conversationId)
    {
        if (string.IsNullOrWhiteSpace(conversationId))
        {
            return null;
        }

        return IntermissionConversations.FirstOrDefault(conversation =>
            string.Equals(conversation.Id, conversationId, StringComparison.Ordinal));
    }

    public CampaignMissionDefinition GetMission(string id) =>
        Missions.FirstOrDefault(mission => mission.Id == id) ??
        throw new KeyNotFoundException($"Unknown campaign mission '{id}'.");

    public IReadOnlyList<string> GroupIds =>
        Missions.Select(mission => mission.EffectiveGroupId).Distinct(StringComparer.Ordinal).ToArray();

    public IReadOnlyList<CampaignMissionDefinition> GetMissionsForRace(string raceId) =>
        GetMissionsForGroup(raceId);

    public IReadOnlyList<CampaignMissionDefinition> GetMissionsForGroup(string groupId) =>
        Missions.Where(mission => string.Equals(mission.EffectiveGroupId, groupId, StringComparison.Ordinal)).ToArray();

    public IReadOnlyList<(CampaignMissionDefinition Mission, CampaignOutcomeDefinition Outcome)> GetUnlockingOutcomes(string missionId)
    {
        var unlocks = new List<(CampaignMissionDefinition, CampaignOutcomeDefinition)>();
        foreach (var mission in Missions)
        {
            foreach (var outcome in mission.MissionOutcomes)
            {
                if (string.Equals(outcome.NextMissionId, missionId, StringComparison.Ordinal))
                {
                    unlocks.Add((mission, outcome));
                }
            }
        }

        return unlocks;
    }

    public static CampaignCatalog LoadFromDataRoot(
        string dataRoot,
        MatchCatalog matchCatalog,
        MatchLibrary matchLibrary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        ArgumentNullException.ThrowIfNull(matchCatalog);
        ArgumentNullException.ThrowIfNull(matchLibrary);

        var path = Path.Combine(dataRoot, "campaign", "poc_campaign.json");
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        if (!root.TryGetProperty("missions", out var missionsElement) ||
            missionsElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Campaign file must contain a 'missions' array.");
        }

        var schemaVersion = 1;
        if (root.TryGetProperty("schemaVersion", out var schemaVersionElement) &&
            schemaVersionElement.ValueKind == JsonValueKind.Number &&
            schemaVersionElement.TryGetInt32(out var parsedSchemaVersion))
        {
            schemaVersion = parsedSchemaVersion;
        }

        var missions = new List<CampaignMissionDefinition>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in missionsElement.EnumerateArray())
        {
            var id = ReadString(element, "id");
            if (!ids.Add(id))
            {
                throw new FormatException($"Duplicate campaign mission id '{id}'.");
            }

            var scenarioId = ReadOptionalString(element, "scenario") ?? ReadString(element, "mapId");
            var scenario = matchLibrary.GetScenario(scenarioId);
            var story = scenario.Story;
            var raceId = ReadOptionalString(element, "race") ?? story?.Race;
            if (string.IsNullOrWhiteSpace(raceId))
            {
                throw new FormatException($"Campaign mission '{id}' is missing race.");
            }

            var enemyRace = ReadOptionalString(element, "enemyRace") ?? story?.EnemyRace ?? raceId;
            var groupId = ReadOptionalString(element, "group") ?? raceId;
            if (!matchCatalog.Races.ContainsKey(groupId) &&
                !string.Equals(groupId, "finale", StringComparison.Ordinal) &&
                !string.Equals(groupId, CoopCampaignCatalog.GroupId, StringComparison.Ordinal))
            {
                throw new FormatException($"Campaign mission '{id}' references unknown group '{groupId}'.");
            }

            if (!matchCatalog.Races.ContainsKey(raceId))
            {
                throw new FormatException($"Campaign mission '{id}' references unknown race '{raceId}'.");
            }

            if (!matchCatalog.Races.ContainsKey(enemyRace))
            {
                throw new FormatException($"Campaign mission '{id}' references unknown enemy race '{enemyRace}'.");
            }

            var enemyAiCount = ReadOptionalInt(element, "enemyAiCount", story?.EnemyAiCount ?? 1);
            var hasStarts = scenario.Starts.Count > 0;
            if (enemyAiCount < 1 || (hasStarts && enemyAiCount + 1 > scenario.MaxPlayers))
            {
                throw new FormatException($"Campaign mission '{id}' enemyAiCount does not fit scenario '{scenarioId}'.");
            }

            var difficulty = ReadOptionalString(element, "aiDifficulty") ?? story?.AiDifficulty ?? "easy";
            if (difficulty is not ("easy" or "normal" or "hard"))
            {
                throw new FormatException($"Campaign mission '{id}' has invalid aiDifficulty '{difficulty}'.");
            }

            var objectives = new List<CampaignObjectiveDefinition>();
            var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
            if (element.TryGetProperty("objectives", out var objectivesElement) &&
                objectivesElement.ValueKind == JsonValueKind.Array)
            {
            foreach (var objectiveElement in objectivesElement.EnumerateArray())
            {
                var objectiveId = ReadString(objectiveElement, "id");
                if (!objectiveIds.Add(objectiveId))
                {
                    throw new FormatException($"Campaign mission '{id}' has duplicate objective '{objectiveId}'.");
                }

                var kindToken = ReadString(objectiveElement, "kind");
                var kind = kindToken switch
                {
                    "destroy_enemy_headquarters" => CampaignObjectiveKind.DestroyEnemyHeadquarters,
                    "destroy_all_enemy_buildings" => CampaignObjectiveKind.DestroyAllEnemyBuildings,
                    "survive_ticks" => CampaignObjectiveKind.SurviveTicks,
                    "kill_enemy_units" => CampaignObjectiveKind.KillEnemyUnits,
                    "escort" => CampaignObjectiveKind.Escort,
                    "capture" => CampaignObjectiveKind.Capture,
                    "boss" => CampaignObjectiveKind.Boss,
                    "destroy_tagged_buildings" => CampaignObjectiveKind.DestroyTaggedBuildings,
                    "defend_tagged_buildings" => CampaignObjectiveKind.DefendTaggedBuildings,
                    _ => throw new FormatException($"Unknown campaign objective kind '{kindToken}'.")
                };
                var targetTicks = ReadOptionalInt(objectiveElement, "targetTicks", 0);
                var targetCount = ReadOptionalInt(objectiveElement, "targetCount", 0);
                var targetTag = ReadOptionalString(objectiveElement, "targetTag");
                var areaId = ReadOptionalString(objectiveElement, "areaId");
                var variableName = ReadOptionalString(objectiveElement, "variableName");
                var counterLabel = ReadOptionalString(objectiveElement, "counterLabel");
                var buildingTypeId = ReadOptionalString(objectiveElement, "buildingType");
                var upgradeId = ReadOptionalString(objectiveElement, "upgradeId");
                string? unitType = ReadOptionalString(objectiveElement, "unitType");
                if (objectiveElement.TryGetProperty("unitType", out var explicitUnitType) &&
                    explicitUnitType.ValueKind == JsonValueKind.String)
                {
                    unitType = explicitUnitType.GetString();
                }


                Vec2? regionCenter = null;
                float regionRadius = 0f;
                if (objectiveElement.TryGetProperty("region", out _))
                {
                    var region = ReadRegion(
                        objectiveElement,
                        "region",
                        id,
                        $"objective '{objectiveId}'",
                        scenario);
                    regionCenter = region.Center;
                    regionRadius = region.Radius;
                }

                var failOnLoss = ReadOptionalBool(objectiveElement, "failOnLoss");
                string? requiresObjectiveId = null;
                if (objectiveElement.TryGetProperty("requires", out var requiresElement))
                {
                    if (requiresElement.ValueKind != JsonValueKind.String ||
                        string.IsNullOrWhiteSpace(requiresElement.GetString()))
                    {
                        throw new FormatException(
                            $"Campaign mission '{id}' objective '{objectiveId}' requires must be a non-empty objective id.");
                    }

                    requiresObjectiveId = requiresElement.GetString();
                }

                switch (kind)
                {
                    case CampaignObjectiveKind.SurviveTicks:
                        if (targetTicks <= 0)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' survive objective needs targetTicks > 0.");
                        }
                        break;
                    case CampaignObjectiveKind.KillEnemyUnits:
                        if (targetCount <= 0)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' kill objective needs targetCount > 0.");
                        }
                        break;
                    case CampaignObjectiveKind.Escort:
                        unitType = ReadString(objectiveElement, "unitType");
                        if (!matchCatalog.Units.TryGetValue(unitType, out var escortDefinition) ||
                            escortDefinition.RaceId != raceId)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' escort objective unit '{unitType}' does not belong to race '{raceId}'.");
                        }

                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }

                        if (regionCenter is null || regionRadius <= 0f)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' escort objective '{objectiveId}' needs a region.");
                        }
                        break;
                    case CampaignObjectiveKind.Capture:
                        if (targetTicks <= 0)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' capture objective '{objectiveId}' needs targetTicks > 0.");
                        }

                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }

                        if (regionCenter is null || regionRadius <= 0f)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' capture objective '{objectiveId}' needs a region.");
                        }
                        break;
                    case CampaignObjectiveKind.Boss:
                        unitType = ReadString(objectiveElement, "unitType");
                        if (!matchCatalog.Units.TryGetValue(unitType, out var bossDefinition) ||
                            bossDefinition.RaceId != enemyRace)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' boss objective unit '{unitType}' does not belong to race '{enemyRace}'.");
                        }

                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }
                        break;
                    case CampaignObjectiveKind.DestroyTaggedBuildings:
                        if (string.IsNullOrWhiteSpace(targetTag))
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' objective '{objectiveId}' needs targetTag.");
                        }

                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }
                        break;
                    case CampaignObjectiveKind.DefendTaggedBuildings:
                        if (string.IsNullOrWhiteSpace(targetTag))
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' objective '{objectiveId}' needs targetTag.");
                        }

                        if (targetTicks <= 0)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' defend objective '{objectiveId}' needs targetTicks > 0.");
                        }

                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }
                        break;
                    case CampaignObjectiveKind.ProtectTaggedUnits:
                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }
                        break;
                    case CampaignObjectiveKind.ProduceEntity:
                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }
                        break;
                    case CampaignObjectiveKind.CustomCounter:
                        if (targetCount <= 0)
                        {
                            targetCount = 1;
                        }
                        break;
                }

                objectives.Add(new CampaignObjectiveDefinition(
                    objectiveId,
                    ReadString(objectiveElement, "description"),
                    kind,
                    targetTicks,
                    !objectiveElement.TryGetProperty("primary", out var primaryElement) || primaryElement.GetBoolean(),
                    targetCount,
                    unitType,
                    regionCenter,
                    regionRadius,
                    failOnLoss,
                    requiresObjectiveId,
                    TargetTag: targetTag,
                    AreaId: areaId,
                    VariableName: variableName,
                    CounterLabel: counterLabel,
                    BuildingTypeId: buildingTypeId,
                    UpgradeId: upgradeId));
            }
            }
            else if (scenario.Objectives.Count > 0)
            {
                foreach (var storyObjective in scenario.Objectives)
                {
                    if (!Enum.TryParse<CampaignObjectiveKind>(storyObjective.Kind.ToString(), out var kind))
                    {
                        continue;
                    }

                    var generatedId = storyObjective.Id;
                    if (!objectiveIds.Add(generatedId))
                    {
                        continue;
                    }

                    objectives.Add(new CampaignObjectiveDefinition(
                        generatedId,
                        storyObjective.Description,
                        kind,
                        storyObjective.TargetTicks,
                        storyObjective.Primary,
                        storyObjective.TargetCount,
                        storyObjective.UnitTypeId,
                        storyObjective.RegionCenter,
                        storyObjective.RegionRadius,
                        storyObjective.FailOnLoss,
                        storyObjective.RequirementIds.FirstOrDefault(),
                        storyObjective.RequireBothPlayers,
                        storyObjective.AssignedPlayerSlot,
                        storyObjective.TargetTag,
                        storyObjective.AreaId,
                        storyObjective.VariableName,
                        storyObjective.CounterLabel,
                        storyObjective.BuildingTypeId,
                        storyObjective.UpgradeId));
                }
            }

            var objectiveIndexById = objectives
                .Select((objective, index) => (objective.Id, index))
                .ToDictionary(pair => pair.Id, pair => pair.index, StringComparer.Ordinal);
            for (var objectiveIndex = 0; objectiveIndex < objectives.Count; objectiveIndex++)
            {
                var requirement = objectives[objectiveIndex].RequiresObjectiveId;
                if (requirement is null)
                {
                    continue;
                }

                if (!objectiveIndexById.TryGetValue(requirement, out var requiredIndex) || requiredIndex >= objectiveIndex)
                {
                    throw new FormatException(
                        $"Campaign mission '{id}' objective '{objectives[objectiveIndex].Id}' requires '{requirement}', " +
                        "which must be an earlier objective in the same mission.");
                }
            }

            if ((objectives.Count == 0 || objectives.All(objective => !objective.Primary)) &&
                schemaVersion < 2 && scenario.Objectives.Count == 0)
            {
                throw new FormatException($"Campaign mission '{id}' needs at least one primary objective.");
            }

            var requiresMissionIds = new List<string>();
            if (element.TryGetProperty("requiresMissions", out var requiresMissionsElement))
            {
                if (requiresMissionsElement.ValueKind != JsonValueKind.Array)
                {
                    throw new FormatException($"Campaign mission '{id}' requiresMissions must be an array.");
                }

                var seenRequiresMissions = new HashSet<string>(StringComparer.Ordinal);
                foreach (var requiredMissionElement in requiresMissionsElement.EnumerateArray())
                {
                    if (requiredMissionElement.ValueKind != JsonValueKind.String ||
                        string.IsNullOrWhiteSpace(requiredMissionElement.GetString()))
                    {
                        throw new FormatException(
                            $"Campaign mission '{id}' requiresMissions entries must be non-empty strings.");
                    }

                    var requiredMissionId = requiredMissionElement.GetString()!;
                    if (!seenRequiresMissions.Add(requiredMissionId))
                    {
                        throw new FormatException(
                            $"Campaign mission '{id}' lists duplicate requiresMissions entry '{requiredMissionId}'.");
                    }

                    requiresMissionIds.Add(requiredMissionId);
                }
            }

            var outcomes = new List<CampaignOutcomeDefinition>();
            if (element.TryGetProperty("outcomes", out var outcomesElement))
            {
                if (outcomesElement.ValueKind != JsonValueKind.Array)
                {
                    throw new FormatException($"Campaign mission '{id}' outcomes must be an array.");
                }

                var outcomeIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var outcomeElement in outcomesElement.EnumerateArray())
                {
                    var outcomeId = ReadString(outcomeElement, "id");
                    if (!outcomeIds.Add(outcomeId))
                    {
                        throw new FormatException($"Campaign mission '{id}' has duplicate outcome '{outcomeId}'.");
                    }

                    var outcomeRequires = new List<string>();
                    if (outcomeElement.TryGetProperty("requiresObjectives", out var outcomeRequiresElement))
                    {
                        if (outcomeRequiresElement.ValueKind != JsonValueKind.Array)
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' outcome '{outcomeId}' requiresObjectives must be an array.");
                        }

                        var seenOutcomeRequires = new HashSet<string>(StringComparer.Ordinal);
                        foreach (var requiredObjectiveElement in outcomeRequiresElement.EnumerateArray())
                        {
                            if (requiredObjectiveElement.ValueKind != JsonValueKind.String ||
                                string.IsNullOrWhiteSpace(requiredObjectiveElement.GetString()))
                            {
                                throw new FormatException(
                                    $"Campaign mission '{id}' outcome '{outcomeId}' requiresObjectives entries must be non-empty strings.");
                            }

                            var requiredObjectiveId = requiredObjectiveElement.GetString()!;
                            if (!objectiveIds.Contains(requiredObjectiveId))
                            {
                                throw new FormatException(
                                    $"Campaign mission '{id}' outcome '{outcomeId}' requires unknown objective '{requiredObjectiveId}'.");
                            }

                            if (!seenOutcomeRequires.Add(requiredObjectiveId))
                            {
                                throw new FormatException(
                                    $"Campaign mission '{id}' outcome '{outcomeId}' lists duplicate objective '{requiredObjectiveId}'.");
                            }

                            outcomeRequires.Add(requiredObjectiveId);
                        }
                    }

                    string? nextMissionId = null;
                    if (outcomeElement.TryGetProperty("nextMission", out var nextMissionElement))
                    {
                        if (nextMissionElement.ValueKind != JsonValueKind.String ||
                            string.IsNullOrWhiteSpace(nextMissionElement.GetString()))
                        {
                            throw new FormatException(
                                $"Campaign mission '{id}' outcome '{outcomeId}' nextMission must be a non-empty mission id.");
                        }

                        nextMissionId = nextMissionElement.GetString()!;
                    }

                    IReadOnlyDictionary<string, int>? outcomeFlags = null;
                    if (outcomeElement.TryGetProperty("grantLedgerFlags", out var outcomeFlagsElement) &&
                        outcomeFlagsElement.ValueKind == JsonValueKind.Object)
                    {
                        var parsedFlags = new Dictionary<string, int>(StringComparer.Ordinal);
                        foreach (var flagProperty in outcomeFlagsElement.EnumerateObject())
                        {
                            if (flagProperty.Value.ValueKind == JsonValueKind.Number &&
                                flagProperty.Value.TryGetInt32(out var flagValue))
                            {
                                parsedFlags[flagProperty.Name] = flagValue;
                            }
                        }

                        if (parsedFlags.Count > 0)
                        {
                            outcomeFlags = parsedFlags;
                        }
                    }

                    outcomes.Add(new CampaignOutcomeDefinition(
                        outcomeId,
                        ReadString(outcomeElement, "name"),
                        ReadString(outcomeElement, "description"),
                        outcomeRequires.ToArray(),
                        nextMissionId,
                        outcomeFlags));
                }

                if (outcomes.Count > 0 && outcomes.All(outcome => outcome.RequiresObjectiveIds.Count > 0))
                {
                    throw new FormatException(
                        $"Campaign mission '{id}' outcomes need a fallback outcome with no requiresObjectives.");
                }
            }

            var dialogue = new List<CampaignDialogueLine>();
            if (element.TryGetProperty("dialogue", out var dialogueElement) &&
                dialogueElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var lineElement in dialogueElement.EnumerateArray())
                {
                    dialogue.Add(new CampaignDialogueLine(
                        ReadInt(lineElement, "tick"),
                        ReadString(lineElement, "speaker"),
                        ReadString(lineElement, "text")));
                }
            }

            int? playerStartingLoam = null;
            int? playerStartingLumen = null;
            if (element.TryGetProperty("startingResources", out var resourcesElement) &&
                resourcesElement.ValueKind == JsonValueKind.Object)
            {
                if (resourcesElement.TryGetProperty("loam", out var loamElement))
                {
                    playerStartingLoam = loamElement.GetInt32();
                }

                if (resourcesElement.TryGetProperty("lumen", out var lumenElement))
                {
                    playerStartingLumen = lumenElement.GetInt32();
                }

                if ((playerStartingLoam ?? 0) < 0 || (playerStartingLumen ?? 0) < 0)
                {
                    throw new FormatException($"Campaign mission '{id}' has negative starting resources.");
                }
            }

            var playerStartingUnits = ReadOptionalUnitList(
                element,
                "startingForces",
                "player",
                raceId,
                matchCatalog,
                id);
            var enemyStartingUnits = ReadOptionalUnitList(
                element,
                "startingForces",
                "enemy",
                enemyRace,
                matchCatalog,
                id);

            var triggers = new List<CampaignTriggerDefinition>();
            if (element.TryGetProperty("triggers", out var triggersElement) &&
                triggersElement.ValueKind == JsonValueKind.Array)
            {
                var triggerIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var triggerElement in triggersElement.EnumerateArray())
                {
                    var triggerId = ReadString(triggerElement, "id");
                    if (!triggerIds.Add(triggerId))
                    {
                        throw new FormatException($"Campaign mission '{id}' has duplicate trigger '{triggerId}'.");
                    }

                    var triggerKindToken = ReadString(triggerElement, "kind");
                    var atTick = ReadOptionalInt(triggerElement, "atTick", 0);
                    if (atTick < 0)
                    {
                        throw new FormatException($"Campaign trigger '{triggerId}' has negative atTick.");
                    }

                    if (triggerKindToken is "spawn_wave" or "dialogue")
                    {
                        var action = ReadTriggerAction(
                            triggerElement,
                            triggerId,
                            raceId,
                            enemyRace,
                            scenario,
                            matchCatalog);
                        triggers.Add(new CampaignTriggerDefinition(
                            triggerId,
                            action.Kind,
                            atTick,
                            Owner: action.Owner,
                            UnitTypeId: action.UnitTypeId,
                            Count: action.Count,
                            Spawn: action.Spawn,
                            Speaker: action.Speaker,
                            Text: action.Text,
                            SpawnPoint: action.SpawnPoint));
                    }
                    else if (triggerKindToken == "region_enter")
                    {
                        var watcher = ReadString(triggerElement, "owner");
                        if (watcher is not ("player" or "enemy"))
                        {
                            throw new FormatException(
                                $"Campaign trigger '{triggerId}' has invalid watcher owner '{watcher}'.");
                        }

                        var region = ReadRegion(
                            triggerElement,
                            "region",
                            id,
                            $"trigger '{triggerId}'",
                            scenario);
                        if (!triggerElement.TryGetProperty("action", out var actionElement) ||
                            actionElement.ValueKind != JsonValueKind.Object)
                        {
                            throw new FormatException(
                                $"Campaign region trigger '{triggerId}' is missing an action object.");
                        }

                        var action = ReadTriggerAction(
                            actionElement,
                            triggerId,
                            raceId,
                            enemyRace,
                            scenario,
                            matchCatalog);
                        triggers.Add(new CampaignTriggerDefinition(
                            triggerId,
                            CampaignTriggerKind.RegionEnter,
                            atTick,
                            Owner: watcher,
                            Action: action,
                            Region: region));
                    }
                    else
                    {
                        throw new FormatException($"Unknown campaign trigger kind '{triggerKindToken}'.");
                    }
                }
            }

            var failOnHqLoss = (element.TryGetProperty("failOnHeadquartersLoss", out var failElement) &&
                                failElement.ValueKind == JsonValueKind.True) ||
                               (story?.FailOnHeadquartersLoss ?? false);
            if (outcomes.Count == 0 && story is not null && story.OutcomeList.Count > 0)
            {
                foreach (var storyOutcome in story.OutcomeList)
                {
                    outcomes.Add(new CampaignOutcomeDefinition(
                        storyOutcome.Id,
                        storyOutcome.Name,
                        storyOutcome.Description,
                        storyOutcome.RequirementIds,
                        storyOutcome.NextMissionId,
                        storyOutcome.GrantLedgerFlags));
                    if (!string.IsNullOrWhiteSpace(storyOutcome.NextMissionId) &&
                        !requiresMissionIds.Contains(storyOutcome.NextMissionId!) &&
                        !string.Equals(storyOutcome.NextMissionId, id, StringComparison.Ordinal))
                    {
                        // Outcome chains carry their own next-mission edges.
                    }
                }
            }

            var alliedAi = MapV3Schema.ReadOptionalStringArray(element, "alliedAi") ??
                           (story?.AlliedAi is IReadOnlyList<string> storyAllies
                               ? storyAllies.ToList()
                               : null);
            CampaignDifficultyScaling? difficultyScaling = null;
            if (MapV3Schema.TryGetObject(element, "difficultyScaling", out var scalingElement))
            {
                difficultyScaling = MapV3Schema.ParseDifficultyScaling(scalingElement);
            }
            else
            {
                difficultyScaling = story?.DifficultyScaling;
            }

            var parTicks = MapV3Schema.ReadOptionalInt(element, "parTicks") ?? story?.ParTicks ??
                           story?.Mastery?.ParTicks;
            var order = MapV3Schema.ReadOptionalInt(element, "order") ?? story?.Order;
            missions.Add(new CampaignMissionDefinition(
                id,
                raceId,
                ReadOptionalString(element, "name") ?? story?.Title ?? id,
                scenarioId,
                enemyRace,
                enemyAiCount,
                difficulty,
                ReadOptionalString(element, "briefing") ?? story?.Briefing ?? string.Empty,
                objectives.ToArray(),
                dialogue.OrderBy(line => line.Tick).ToArray(),
                playerStartingLoam,
                playerStartingLumen,
                playerStartingUnits,
                enemyStartingUnits,
                triggers.OrderBy(trigger => trigger.AtTick).ToArray(),
                failOnHqLoss,
                groupId,
                requiresMissionIds.Count == 0 ? null : requiresMissionIds.ToArray(),
                outcomes.Count == 0 ? null : outcomes.ToArray(),
                AllyRaceId: ReadOptionalString(element, "allyRace") ?? story?.AllyRace,
                EnemyRace2: ReadOptionalString(element, "enemyRace2") ?? story?.EnemyRace2,
                AllowRaceChoice: ReadOptionalBool(element, "allowRaceChoice") || (story?.AllowRaceChoice ?? false),
                ActLabel: ReadOptionalString(element, "act") ?? story?.Act,
                StoryRecap: ReadOptionalString(element, "storyRecap") ?? story?.StoryRecap,
                Commander1Role: ReadOptionalString(element, "commander1Role"),
                Commander2Role: ReadOptionalString(element, "commander2Role"),
                LevelKind: ReadOptionalString(element, "levelKind") ?? story?.LevelKind,
                HingeEventId: ReadOptionalString(element, "hingeEventId") ?? story?.HingeEventId,
                AlliedAi: alliedAi,
                DifficultyScaling: difficultyScaling,
                ParTicks: parTicks,
                Order: order));
        }

        var missionIndexById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < missions.Count; i++)
        {
            missionIndexById[missions[i].Id] = i;
        }

        for (var i = 0; i < missions.Count; i++)
        {
            var mission = missions[i];
            foreach (var requiredMissionId in mission.RequiredMissionIds)
            {
                if (!missionIndexById.TryGetValue(requiredMissionId, out var requiredIndex) || requiredIndex >= i)
                {
                    throw new FormatException(
                        $"Campaign mission '{mission.Id}' requiresMissions entry '{requiredMissionId}' must reference an earlier mission.");
                }
            }

            foreach (var outcome in mission.MissionOutcomes)
            {
                if (outcome.NextMissionId is null)
                {
                    continue;
                }

                if (!missionIndexById.TryGetValue(outcome.NextMissionId, out var nextIndex) || nextIndex <= i)
                {
                    throw new FormatException(
                        $"Campaign mission '{mission.Id}' outcome '{outcome.Id}' nextMission '{outcome.NextMissionId}' must reference a later mission.");
                }
            }
        }

        foreach (var race in matchCatalog.Races.Values)
        {
            var count = missions.Count(mission => string.Equals(mission.EffectiveGroupId, race.Id, StringComparison.Ordinal));
            if (count < 2 && schemaVersion < 2)
            {
                throw new FormatException($"Race '{race.Id}' needs at least two campaign missions.");
            }
        }

        return new CampaignCatalog(
            missions.ToArray(),
            schemaVersion,
            ReadOptionalRootString(root, "title") ?? string.Empty,
            ReadOptionalRootString(root, "author") ?? string.Empty,
            ReadOptionalRootString(root, "version") ?? "1.0.0",
            ReadOptionalRootString(root, "description"),
            ReadOptionalRootString(root, "coverArtId"),
            ParseHingeEvents(root),
            ParseDifficultyPresets(root),
            ParseDoctrines(root),
            ParseIntermissions(root),
            ParseTrials(root),
            ParseIntermissionConversations(root));
    }

    private static string? ReadOptionalRootString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    private static IReadOnlyList<HingeEventDefinition>? ParseHingeEvents(JsonElement root)
    {
        if (!MapV3Schema.TryGetArray(root, "hingeEvents", out var array))
        {
            return null;
        }

        var list = new List<HingeEventDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            var perspectives = new List<HingeEventPerspective>();
            if (MapV3Schema.TryGetArray(element, "perspectives", out var perspectiveArray))
            {
                foreach (var perspective in perspectiveArray.EnumerateArray())
                {
                    perspectives.Add(new HingeEventPerspective(
                        ReadOptionalRootString(perspective, "missionId") ?? string.Empty,
                        ReadOptionalRootString(perspective, "race") ?? string.Empty,
                        ReadOptionalRootString(perspective, "label")));
                }
            }

            list.Add(new HingeEventDefinition(
                ReadOptionalRootString(element, "id") ?? string.Empty,
                ReadOptionalRootString(element, "name") ?? string.Empty,
                ReadOptionalRootString(element, "description"),
                perspectives.Count > 0 ? perspectives : null,
                MapV3Schema.ReadOptionalStringArray(element, "sharedAnchors")));
        }

        return list;
    }

    private static IReadOnlyList<CampaignDifficultyPreset>? ParseDifficultyPresets(JsonElement root)
    {
        if (!MapV3Schema.TryGetArray(root, "difficulties", out var array))
        {
            return null;
        }

        var list = new List<CampaignDifficultyPreset>();
        foreach (var element in array.EnumerateArray())
        {
            var token = ReadOptionalRootString(element, "id") ?? "standard";
            var difficulty = token.Replace("_", string.Empty).Trim().ToLowerInvariant() switch
            {
                "story" => CampaignDifficulty.Story,
                "veteran" => CampaignDifficulty.Veteran,
                "master" => CampaignDifficulty.Master,
                _ => CampaignDifficulty.Standard
            };
            list.Add(new CampaignDifficultyPreset(
                difficulty,
                ReadOptionalRootString(element, "name") ?? token,
                MapV3Schema.ReadOptionalFloat(element, "waveIntervalMultiplier") ?? 1f,
                MapV3Schema.ReadOptionalFloat(element, "enemyHpMultiplier") ?? 1f,
                MapV3Schema.ReadOptionalFloat(element, "enemyDamageMultiplier") ?? 1f,
                MapV3Schema.ReadOptionalFloat(element, "bonusTimerMultiplier") ?? 1f,
                MapV3Schema.ReadOptionalFloat(element, "heroDurabilityMultiplier") ?? 1f));
        }

        return list;
    }

    private static IReadOnlyList<CampaignDoctrineDefinition>? ParseDoctrines(JsonElement root)
    {
        if (!MapV3Schema.TryGetArray(root, "doctrines", out var array))
        {
            return null;
        }

        var list = new List<CampaignDoctrineDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            var options = new List<CampaignDoctrineOption>();
            if (MapV3Schema.TryGetArray(element, "options", out var optionArray))
            {
                foreach (var optionElement in optionArray.EnumerateArray())
                {
                    var modifiers = new Dictionary<string, float>(StringComparer.Ordinal);
                    if (MapV3Schema.TryGetObject(optionElement, "modifiers", out var modifierObject))
                    {
                        foreach (var property in modifierObject.EnumerateObject())
                        {
                            if (property.Value.ValueKind == JsonValueKind.Number &&
                                property.Value.TryGetSingle(out var value))
                            {
                                modifiers[property.Name] = value;
                            }
                        }
                    }

                    options.Add(new CampaignDoctrineOption(
                        ReadOptionalRootString(optionElement, "id") ?? string.Empty,
                        ReadOptionalRootString(optionElement, "name") ?? string.Empty,
                        ReadOptionalRootString(optionElement, "description") ?? string.Empty,
                        modifiers));
                }
            }

            list.Add(new CampaignDoctrineDefinition(
                ReadOptionalRootString(element, "id") ?? string.Empty,
                ReadOptionalRootString(element, "raceId") ?? ReadOptionalRootString(element, "race") ?? string.Empty,
                MapV3Schema.ReadOptionalInt(element, "tier") ?? 1,
                ReadOptionalRootString(element, "name") ?? string.Empty,
                ReadOptionalRootString(element, "description") ?? string.Empty,
                options,
                ReadOptionalRootString(element, "unlockCriteria")));
        }

        return list;
    }

    private static IReadOnlyList<CampaignIntermissionDefinition>? ParseIntermissions(JsonElement root)
    {
        if (!MapV3Schema.TryGetArray(root, "intermissions", out var array))
        {
            return null;
        }

        var list = new List<CampaignIntermissionDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            StoryStepCondition? condition = null;
            if (MapV3Schema.TryGetObject(element, "condition", out var conditionElement))
            {
                condition = MapV3Schema.ParseStepCondition(conditionElement);
            }

            list.Add(new CampaignIntermissionDefinition(
                ReadOptionalRootString(element, "id") ?? string.Empty,
                ReadOptionalRootString(element, "raceId") ?? string.Empty,
                ReadOptionalRootString(element, "title") ?? string.Empty,
                condition,
                MapV3Schema.ReadOptionalStringArray(element, "conversationIds")));
        }

        return list;
    }

    public static IReadOnlyList<CampaignIntermissionConversation> ParseIntermissionConversations(JsonElement root)
    {
        var list = new List<CampaignIntermissionConversation>();
        if (!MapV3Schema.TryGetObject(root, "intermissionConversations", out var conversations))
        {
            return list;
        }

        foreach (var property in conversations.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var title = ReadOptionalRootString(property.Value, "title") ?? property.Name;
            var lines = new List<CampaignConversationLine>();
            if (MapV3Schema.TryGetArray(property.Value, "lines", out var linesArray))
            {
                foreach (var lineElement in linesArray.EnumerateArray())
                {
                    if (lineElement.ValueKind == JsonValueKind.Array &&
                        lineElement.GetArrayLength() >= 2 &&
                        lineElement[0].ValueKind == JsonValueKind.String &&
                        lineElement[1].ValueKind == JsonValueKind.String)
                    {
                        lines.Add(new CampaignConversationLine(
                            lineElement[0].GetString() ?? string.Empty,
                            lineElement[1].GetString() ?? string.Empty));
                    }
                    else if (lineElement.ValueKind == JsonValueKind.Object)
                    {
                        var speaker = ReadOptionalRootString(lineElement, "speaker") ??
                                      ReadOptionalRootString(lineElement, "who") ??
                                      string.Empty;
                        var text = ReadOptionalRootString(lineElement, "text") ??
                                   ReadOptionalRootString(lineElement, "line") ??
                                   string.Empty;
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            lines.Add(new CampaignConversationLine(speaker, text));
                        }
                    }
                }
            }

            list.Add(new CampaignIntermissionConversation(
                property.Name,
                title,
                lines.ToArray()));
        }

        return list;
    }

    private static IReadOnlyList<CampaignTrialDefinition>? ParseTrials(JsonElement root)
    {
        if (!MapV3Schema.TryGetArray(root, "trials", out var array))
        {
            return null;
        }

        var list = new List<CampaignTrialDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            var mutators = new List<CampaignTrialMutator>();
            if (MapV3Schema.TryGetArray(element, "mutators", out var mutatorArray))
            {
                foreach (var mutator in mutatorArray.EnumerateArray())
                {
                    mutators.Add(new CampaignTrialMutator(
                        ReadOptionalRootString(mutator, "kind") ?? string.Empty,
                        MapV3Schema.ReadOptionalFloat(mutator, "amount") ?? 0f));
                }
            }

            list.Add(new CampaignTrialDefinition(
                ReadOptionalRootString(element, "id") ?? string.Empty,
                ReadOptionalRootString(element, "name") ?? string.Empty,
                ReadOptionalRootString(element, "description") ?? string.Empty,
                ReadOptionalRootString(element, "unlockRequirement"),
                mutators.Count > 0 ? mutators : null));
        }

        return list;
    }

    private static CampaignTriggerAction ReadTriggerAction(
        JsonElement element,
        string triggerId,
        string raceId,
        string enemyRace,
        MatchScenario scenario,
        MatchCatalog matchCatalog)
    {
        var actionKindToken = ReadString(element, "kind");
        if (actionKindToken == "spawn_wave")
        {
            var owner = ReadString(element, "owner");
            if (owner is not ("player" or "enemy"))
            {
                throw new FormatException($"Campaign trigger '{triggerId}' has invalid owner '{owner}'.");
            }

            var unitType = ReadString(element, "unitType");
            var expectedRace = owner == "player" ? raceId : enemyRace;
            if (!matchCatalog.Units.TryGetValue(unitType, out var definition) ||
                definition.RaceId != expectedRace)
            {
                throw new FormatException(
                    $"Campaign trigger '{triggerId}' unit '{unitType}' does not belong to race '{expectedRace}'.");
            }

            var count = ReadInt(element, "count");
            if (count <= 0 || count > 20)
            {
                throw new FormatException($"Campaign trigger '{triggerId}' has invalid count {count}.");
            }

            ReadSpawn(element, triggerId, scenario, out var spawn, out var spawnPoint);
            return new CampaignTriggerAction(
                CampaignTriggerKind.SpawnWave,
                Owner: owner,
                UnitTypeId: unitType,
                Count: count,
                Spawn: spawn,
                SpawnPoint: spawnPoint);
        }

        if (actionKindToken == "dialogue")
        {
            return new CampaignTriggerAction(
                CampaignTriggerKind.Dialogue,
                Speaker: ReadString(element, "speaker"),
                Text: ReadString(element, "text"));
        }

        throw new FormatException(
            $"Campaign trigger '{triggerId}' has unknown action kind '{actionKindToken}'.");
    }

    private static void ReadSpawn(
        JsonElement element,
        string triggerId,
        MatchScenario scenario,
        out string? spawn,
        out Vec2? spawnPoint)
    {
        spawn = null;
        spawnPoint = null;
        if (!element.TryGetProperty("spawn", out var spawnElement))
        {
            return;
        }

        if (spawnElement.ValueKind == JsonValueKind.String)
        {
            spawn = spawnElement.GetString();
            if (spawn is not ("player_base" or "enemy_base" or "center"))
            {
                throw new FormatException($"Campaign trigger '{triggerId}' has invalid spawn '{spawn}'.");
            }

            return;
        }

        if (spawnElement.ValueKind == JsonValueKind.Array && spawnElement.GetArrayLength() == 2 &&
            spawnElement[0].ValueKind == JsonValueKind.Number &&
            spawnElement[1].ValueKind == JsonValueKind.Number)
        {
            var point = new Vec2(spawnElement[0].GetSingle(), spawnElement[1].GetSingle());
            if (!float.IsFinite(point.X) ||
                !float.IsFinite(point.Y) ||
                !scenario.Grid.InBounds(GridGeometry.CellOf(point)))
            {
                throw new FormatException($"Campaign trigger '{triggerId}' spawn point is off-map.");
            }

            spawnPoint = point;
            return;
        }

        throw new FormatException($"Campaign trigger '{triggerId}' has invalid spawn.");
    }

    private static CampaignRegionDefinition ReadRegion(
        JsonElement container,
        string propertyName,
        string missionId,
        string context,
        MatchScenario scenario)
    {
        if (!container.TryGetProperty(propertyName, out var regionElement) ||
            regionElement.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"Campaign mission '{missionId}' {context} needs a region object.");
        }

        if (!regionElement.TryGetProperty("center", out var centerElement) ||
            centerElement.ValueKind != JsonValueKind.Array ||
            centerElement.GetArrayLength() != 2 ||
            centerElement[0].ValueKind != JsonValueKind.Number ||
            centerElement[1].ValueKind != JsonValueKind.Number)
        {
            throw new FormatException(
                $"Campaign mission '{missionId}' {context} region center must be an [x, y] point.");
        }

        if (!regionElement.TryGetProperty("radius", out var radiusElement) ||
            radiusElement.ValueKind != JsonValueKind.Number)
        {
            throw new FormatException(
                $"Campaign mission '{missionId}' {context} region needs a numeric radius.");
        }

        var center = new Vec2(centerElement[0].GetSingle(), centerElement[1].GetSingle());
        var radius = radiusElement.GetSingle();
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) || !float.IsFinite(radius) || radius <= 0f)
        {
            throw new FormatException(
                $"Campaign mission '{missionId}' {context} region must have finite coordinates and positive radius.");
        }

        if (!scenario.Grid.InBounds(GridGeometry.CellOf(center)))
        {
            throw new FormatException($"Campaign mission '{missionId}' {context} region center is off-map.");
        }

        return new CampaignRegionDefinition(center, radius);
    }

    private static int ReadOptionalInt(JsonElement element, string name, int defaultValue)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return defaultValue;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Campaign property '{name}' must be an integer.");
        }

        return result;
    }

    private static bool ReadOptionalBool(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return false;
        }

        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new FormatException($"Campaign property '{name}' must be a boolean.");
        }

        return value.GetBoolean();
    }

    private static string? ReadOptionalString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new FormatException($"Campaign property '{name}' must be a non-empty string.");
        }

        return value.GetString();
    }

    private static string[] ReadOptionalUnitList(
        JsonElement missionElement,
        string containerName,
        string listName,
        string raceId,
        MatchCatalog matchCatalog,
        string missionId)
    {
        if (!missionElement.TryGetProperty(containerName, out var container) ||
            container.ValueKind != JsonValueKind.Object ||
            !container.TryGetProperty(listName, out var listElement))
        {
            return Array.Empty<string>();
        }

        if (listElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException($"Campaign mission '{missionId}' startingForces.{listName} must be an array.");
        }

        var units = new List<string>();
        foreach (var unitElement in listElement.EnumerateArray())
        {
            if (unitElement.ValueKind != JsonValueKind.String)
            {
                throw new FormatException($"Campaign mission '{missionId}' has a non-string starting unit.");
            }

            var unitType = unitElement.GetString() ?? string.Empty;
            if (!matchCatalog.Units.TryGetValue(unitType, out var definition) || definition.RaceId != raceId)
            {
                throw new FormatException(
                    $"Campaign mission '{missionId}' starting unit '{unitType}' does not belong to race '{raceId}'.");
            }

            units.Add(unitType);
        }

        if (units.Count > 20)
        {
            throw new FormatException($"Campaign mission '{missionId}' has too many starting units.");
        }

        return units.ToArray();
    }

    private static string ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new FormatException($"Campaign property '{name}' must be a non-empty string.");
        }

        return value.GetString()!;
    }

    private static int ReadInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Campaign property '{name}' must be an integer.");
        }

        return result;
    }
}

/// <summary>
/// Evaluates campaign objectives, victory/defeat, scripted triggers, and dialogue against a live match.
/// Missions reuse the normal skirmish simulation; script triggers spawn normal simulation units.
/// </summary>
public sealed class CampaignMissionState
{
    private sealed class EscortTracking
    {
        public HashSet<int> AssignedIds { get; } = new();
    }

    private sealed class BossTracking
    {
        public HashSet<int> SeenIds { get; } = new();
        public HashSet<int> AliveIds { get; } = new();
        public int Killed { get; set; }
    }

    private sealed class TaggedBuildingTracking
    {
        public HashSet<int> SeenIds { get; } = new();
        public HashSet<int> AliveIds { get; } = new();
        public int Destroyed { get; set; }
    }

    private readonly CampaignMissionDefinition _mission;
    private readonly MatchSimulation _match;
    private readonly ObjectiveTracker _objectiveTracker;
    private readonly ObjectiveTracker? _sharedTracker;
    private readonly List<CampaignObjectiveProgress> _objectives;
    private readonly HashSet<string> _processedTriggerIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _captureProgress = new(StringComparer.Ordinal);
    private readonly Dictionary<string, EscortTracking> _escortTracking = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BossTracking> _bossTracking = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TaggedBuildingTracking> _taggedBuildingTracking = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _defendProgress = new(StringComparer.Ordinal);
    private readonly List<CampaignDialogueLine> _dialogueHistory = new();
    private readonly int _humanPlayerId;
    private readonly IReadOnlyList<int> _alliedPlayerIds;
    private int _lastDialogueIndex = -1;

    public CampaignMissionState(
        CampaignMissionDefinition mission,
        MatchSimulation match,
        int humanPlayerId = 0,
        IReadOnlyList<int>? alliedPlayerIds = null)
    {
        _mission = mission ?? throw new ArgumentNullException(nameof(mission));
        _match = match ?? throw new ArgumentNullException(nameof(match));
        _humanPlayerId = humanPlayerId;
        _alliedPlayerIds = alliedPlayerIds is { Count: > 0 }
            ? alliedPlayerIds.ToArray()
            : new[] { humanPlayerId };
        var scenario = match.Scenario;
        var useSharedStoryTracker = scenario.FormatVersion >= 3 &&
                                    match.ObjectiveTracker is not null &&
                                    (scenario.Objectives.Count > 0 || scenario.Story is not null);
        if (useSharedStoryTracker)
        {
            _sharedTracker = match.ObjectiveTracker;
            _objectiveTracker = match.ObjectiveTracker!;
            _objectives = new List<CampaignObjectiveProgress>();
        }
        else
        {
            _objectives = mission.Objectives
                .Select(objective => new CampaignObjectiveProgress(objective, false))
                .ToList();
            _objectiveTracker = ObjectiveTracker.FromCampaignMission(mission, humanPlayerId, _alliedPlayerIds);
        }

        match.RegisterPostTickHook(Update);
        Update();
    }

    public CampaignMissionDefinition Mission => _mission;

    public IReadOnlyList<CampaignObjectiveProgress> Objectives => _objectives;

    public ObjectiveTracker ObjectiveTracker => _objectiveTracker;

    public bool UsesSharedStoryTracker => _sharedTracker is not null;

    public MissionMasteryRecord? Mastery => _sharedTracker?.Mastery;

    public IReadOnlyDictionary<string, int> GrantedLedgerFlags =>
        _sharedTracker?.GrantedLedgerFlags ?? (IReadOnlyDictionary<string, int>)new Dictionary<string, int>();

    public ObjectiveTracker Tracker => _objectiveTracker;

    public IReadOnlyList<StoryObjectiveProgress> StoryObjectives => _objectiveTracker.Objectives;

    public IReadOnlyList<StoryObjectiveProgress> TrackerObjectives => _objectiveTracker.Objectives;

    /// <summary>
    /// Every timed and triggered dialogue line surfaced so far, oldest first, so
    /// players can review story transmissions in the in-battle log drawer.
    /// </summary>
    public IReadOnlyList<CampaignDialogueLine> DialogueHistory => _dialogueHistory;

    /// <summary>The player ids treated as the shared allied command (1 for solo, 2 for co-op).</summary>
    public IReadOnlyList<int> AlliedPlayerIds => _alliedPlayerIds;

    public IReadOnlyCollection<string> ProcessedTriggerIds => _processedTriggerIds;

    public bool IsVictory { get; private set; }

    public bool IsDefeat { get; private set; }

    public CampaignOutcomeDefinition? ResolvedOutcome { get; private set; }

    public bool IsDecided => IsVictory || IsDefeat;

    public CampaignDialogueLine? CurrentDialogue { get; private set; }

    public int DialogueStartedTick { get; private set; }

    /// <summary>Returns the unit ids currently assigned to an escort objective (empty when unknown).</summary>
    public IReadOnlyCollection<int> GetEscortUnitIds(string objectiveId) =>
        _escortTracking.TryGetValue(objectiveId, out var tracking)
            ? tracking.AssignedIds
            : Array.Empty<int>();

    public void Update()
    {
        if (_sharedTracker is not null)
        {
            UpdateSharedStoryState();
            return;
        }

        _objectiveTracker.Update(_match);
        UpdateDialogue();
        if (!IsDecided)
        {
            ProcessTriggers();
        }

        if (IsDecided)
        {
            return;
        }

        if (AllAlliedPlayersEliminated())
        {
            IsDefeat = true;
            return;
        }

        if (_mission.FailOnHeadquartersLoss && !AnyAlliedHeadquartersAlive())
        {
            IsDefeat = true;
            return;
        }

        var failedByObjective = UpdateObjectives();
        if (failedByObjective)
        {
            IsDefeat = true;
            return;
        }

        if (_objectives.Where(progress => progress.Definition.Primary).All(progress => progress.Completed))
        {
            IsVictory = true;
            ResolvedOutcome = ResolveOutcome();
        }
    }


    private void UpdateSharedStoryState()
    {
        UpdateDialogue();
        SyncSharedObjectives();
        var trackerVictory = _sharedTracker!.IsVictory;
        var trackerDefeat = _sharedTracker.IsDefeat;
        if (!trackerVictory && !trackerDefeat)
        {
            if (AllAlliedPlayersEliminated() ||
                (_mission.FailOnHeadquartersLoss && !AnyAlliedHeadquartersAlive()))
            {
                trackerDefeat = true;
            }
        }

        IsDefeat = trackerDefeat;
        IsVictory = trackerVictory && !IsDefeat;
        if (IsVictory)
        {
            var outcome = _sharedTracker.ResolvedOutcome;
            ResolvedOutcome = outcome is null
                ? null
                : new CampaignOutcomeDefinition(
                    outcome.Id,
                    outcome.Name,
                    outcome.Description,
                    outcome.RequirementIds,
                    outcome.NextMissionId,
                    outcome.GrantLedgerFlags);
            if (ResolvedOutcome is not null && _mission.FindOutcome(ResolvedOutcome.Id) is { } defined)
            {
                ResolvedOutcome = defined;
            }
        }
    }

    private void SyncSharedObjectives()
    {
        var snapshots = _sharedTracker!.Objectives;
        if (_objectives.Count == snapshots.Count)
        {
            var same = true;
            for (var i = 0; i < snapshots.Count; i++)
            {
                if (!string.Equals(_objectives[i].Definition.Id, snapshots[i].Definition.Id, StringComparison.Ordinal))
                {
                    same = false;
                    break;
                }
            }

            if (same)
            {
                for (var i = 0; i < snapshots.Count; i++)
                {
                    var snapshot = snapshots[i];
                    _objectives[i] = new CampaignObjectiveProgress(
                        _objectives[i].Definition,
                        snapshot.Completed,
                        snapshot.Progress,
                        snapshot.Goal,
                        snapshot.Status);
                }

                return;
            }
        }

        _objectives.Clear();
        foreach (var snapshot in snapshots)
        {
            var definition = snapshot.Definition;
            var kind = Enum.TryParse<CampaignObjectiveKind>(definition.Kind.ToString(), out var parsed)
                ? parsed
                : CampaignObjectiveKind.DestroyEnemyHeadquarters;
            _objectives.Add(new CampaignObjectiveProgress(
                new CampaignObjectiveDefinition(
                    definition.Id,
                    definition.Description,
                    kind,
                    definition.TargetTicks,
                    definition.Primary,
                    definition.TargetCount,
                    definition.UnitTypeId,
                    definition.RegionCenter,
                    definition.RegionRadius,
                    definition.FailOnLoss,
                    definition.RequirementIds.FirstOrDefault(),
                    definition.RequireBothPlayers,
                    definition.AssignedPlayerSlot,
                    definition.TargetTag,
                    definition.AreaId,
                    definition.VariableName,
                    definition.CounterLabel,
                    definition.BuildingTypeId,
                    definition.UpgradeId),
                snapshot.Completed,
                snapshot.Progress,
                snapshot.Goal,
                snapshot.Status));
        }
    }

    private bool AllAlliedPlayersEliminated()
    {
        var foundAny = false;
        foreach (var playerId in _alliedPlayerIds)
        {
            var player = _match.Players.FirstOrDefault(candidate => candidate.Id == playerId);
            if (player is null)
            {
                continue;
            }

            foundAny = true;
            if (!player.IsEliminated)
            {
                return false;
            }
        }

        return foundAny;
    }

    private bool AnyAlliedHeadquartersAlive() =>
        _match.Buildings.Any(building =>
            building.IsAlive &&
            _alliedPlayerIds.Contains(building.OwnerId) &&
            building.Definition.Role == BuildingRole.Headquarters);

    private bool IsAlliedPlayerId(int playerId) => _alliedPlayerIds.Contains(playerId);

    private CampaignOutcomeDefinition? ResolveOutcome()
    {
        foreach (var outcome in _mission.MissionOutcomes)
        {
            var satisfied = true;
            foreach (var requiredObjectiveId in outcome.RequiresObjectiveIds)
            {
                if (!_objectives.Any(progress =>
                        string.Equals(progress.Definition.Id, requiredObjectiveId, StringComparison.Ordinal) &&
                        progress.Completed))
                {
                    satisfied = false;
                    break;
                }
            }

            if (satisfied)
            {
                return outcome;
            }
        }

        return null;
    }

    private bool UpdateObjectives()
    {
        var failed = false;
        for (var i = 0; i < _objectives.Count; i++)
        {
            var progress = _objectives[i];
            var definition = progress.Definition;
            if (progress.Completed)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(definition.RequiresObjectiveId))
            {
                var prerequisite = _objectives.FirstOrDefault(candidate =>
                    string.Equals(candidate.Definition.Id, definition.RequiresObjectiveId, StringComparison.Ordinal));
                if (prerequisite is not null && !prerequisite.Completed)
                {
                    var lockedGoal = definition.TargetTicks > 0 ? definition.TargetTicks : Math.Max(0, definition.TargetCount);
                    SetObjective(
                        i,
                        definition,
                        false,
                        0,
                        lockedGoal,
                        $"Locked - complete '{prerequisite.Definition.Description}' first");
                    continue;
                }
            }

            switch (definition.Kind)
            {
                case CampaignObjectiveKind.DestroyEnemyHeadquarters:
                {
                    var completed = !_match.Buildings.Any(building =>
                        building.IsAlive &&
                        _match.ArePlayersHostile(_humanPlayerId, building.OwnerId) &&
                        building.Definition.Role == BuildingRole.Headquarters);
                    SetObjective(i, definition, completed, 0, 0, null);
                    break;
                }
                case CampaignObjectiveKind.DestroyAllEnemyBuildings:
                {
                    var completed = !_match.Buildings.Any(building =>
                        building.IsAlive && _match.ArePlayersHostile(_humanPlayerId, building.OwnerId));
                    SetObjective(i, definition, completed, 0, 0, null);
                    break;
                }
                case CampaignObjectiveKind.SurviveTicks:
                {
                    var shown = Math.Min(_match.Tick, definition.TargetTicks);
                    SetObjective(
                        i,
                        definition,
                        _match.Tick >= definition.TargetTicks,
                        shown,
                        definition.TargetTicks,
                        $"{shown}/{definition.TargetTicks} ticks");
                    break;
                }
                case CampaignObjectiveKind.KillEnemyUnits:
                {
                    var kills = HostileUnitLosses();
                    var shown = Math.Min(kills, definition.TargetCount);
                    SetObjective(
                        i,
                        definition,
                        kills >= definition.TargetCount,
                        shown,
                        definition.TargetCount,
                        $"{shown}/{definition.TargetCount} kills");
                    break;
                }
                case CampaignObjectiveKind.Escort:
                    UpdateEscortObjective(i, definition, ref failed);
                    break;
                case CampaignObjectiveKind.Capture:
                    UpdateCaptureObjective(i, definition);
                    break;
                case CampaignObjectiveKind.Boss:
                    UpdateBossObjective(i, definition);
                    break;
                case CampaignObjectiveKind.DestroyTaggedBuildings:
                    UpdateDestroyTaggedBuildingsObjective(i, definition);
                    break;
                case CampaignObjectiveKind.DefendTaggedBuildings:
                    UpdateDefendTaggedBuildingsObjective(i, definition, ref failed);
                    break;
            }
        }

        return failed;
    }

    private void UpdateEscortObjective(int index, CampaignObjectiveDefinition definition, ref bool failed)
    {
        if (!_escortTracking.TryGetValue(definition.Id, out var tracking))
        {
            tracking = new EscortTracking();
            _escortTracking[definition.Id] = tracking;
        }

        var targetCount = Math.Max(1, definition.TargetCount);
        if (string.IsNullOrWhiteSpace(definition.UnitTypeId) || definition.Region is not CampaignRegionDefinition region)
        {
            SetObjective(index, definition, false, 0, targetCount, "Invalid escort setup");
            return;
        }

        if (tracking.AssignedIds.Count < targetCount)
        {
            var candidates = _match.Units
                .Where(unit =>
                    unit.IsAlive &&
                    IsEscortCandidate(definition, unit) &&
                    !unit.IsEcho &&
                    unit.TypeId == definition.UnitTypeId &&
                    !tracking.AssignedIds.Contains(unit.Id))
                .OrderBy(unit => unit.Id)
                .Take(targetCount - tracking.AssignedIds.Count)
                .ToArray();
            foreach (var candidate in candidates)
            {
                tracking.AssignedIds.Add(candidate.Id);
            }
        }

        var aliveAssigned = tracking.AssignedIds.Where(IsUnitAlive).ToArray();
        var arrived = aliveAssigned.Count(unitId => IsUnitInRegion(unitId, region));
        var aliveCount = aliveAssigned.Length;
        if (tracking.AssignedIds.Count > 0 && aliveCount == 0 && definition.FailOnLoss)
        {
            failed = true;
        }

        var status = tracking.AssignedIds.Count == 0
            ? "Awaiting escort unit"
            : aliveCount == 0
                ? "Escort lost"
                : $"Escort {aliveCount}/{tracking.AssignedIds.Count} alive - {arrived}/{targetCount} at zone";
        SetObjective(
            index,
            definition,
            arrived >= targetCount,
            Math.Min(arrived, targetCount),
            targetCount,
            status);
    }

    private void UpdateCaptureObjective(int index, CampaignObjectiveDefinition definition)
    {
        if (definition.Region is not CampaignRegionDefinition region)
        {
            SetObjective(index, definition, false, 0, definition.TargetTicks, "Invalid capture setup");
            return;
        }

        var current = _captureProgress.GetValueOrDefault(definition.Id);
        var requiredUnits = Math.Max(1, definition.TargetCount);
        var alliedUnits = _match.Units.Count(unit =>
            unit.IsAlive &&
            IsAlliedPlayerId(unit.OwnerId) &&
            !unit.IsEcho &&
            IsInRegion(unit, region));
        var hostileUnits = _match.Units.Count(unit =>
            unit.IsAlive &&
            IsHostileToHuman(unit.OwnerId) &&
            !unit.IsEcho &&
            IsInRegion(unit, region));

        var requireBoth = definition.RequireBothPlayers && _alliedPlayerIds.Count >= 2;
        var alliesPresent = requireBoth
            ? _alliedPlayerIds.Select(playerId => _match.Units.Any(unit =>
                    unit.IsAlive &&
                    unit.OwnerId == playerId &&
                    !unit.IsEcho &&
                    IsInRegion(unit, region)))
                .ToArray()
            : Array.Empty<bool>();
        var allPresent = requireBoth && alliesPresent.All(present => present);

        if (hostileUnits > 0)
        {
            current = Math.Max(0, current - 1);
        }
        else if (requireBoth ? allPresent : alliedUnits >= requiredUnits)
        {
            current = Math.Min(definition.TargetTicks, current + 1);
        }

        _captureProgress[definition.Id] = current;
        var completed = current >= definition.TargetTicks;
        string status;
        if (completed)
        {
            status = "Secured";
        }
        else if (hostileUnits > 0)
        {
            status = $"Contested ({current}/{definition.TargetTicks})";
        }
        else if (requireBoth)
        {
            status = allPresent
                ? $"Both commanders holding ({current}/{definition.TargetTicks})"
                : $"Need both commanders (P1 {Marker(alliesPresent[0])}, P2 {Marker(alliesPresent[1])})";
        }
        else if (alliedUnits >= requiredUnits)
        {
            status = $"Holding ({current}/{definition.TargetTicks})";
        }
        else
        {
            status = $"Awaiting forces ({current}/{definition.TargetTicks})";
        }

        SetObjective(index, definition, completed, current, definition.TargetTicks, status);
    }

    private static string Marker(bool present) => present ? "✓" : "—";

    private void UpdateBossObjective(int index, CampaignObjectiveDefinition definition)
    {
        if (!_bossTracking.TryGetValue(definition.Id, out var tracking))
        {
            tracking = new BossTracking();
            _bossTracking[definition.Id] = tracking;
        }

        var targetCount = Math.Max(1, definition.TargetCount);
        if (string.IsNullOrWhiteSpace(definition.UnitTypeId))
        {
            SetObjective(index, definition, false, 0, targetCount, "Invalid boss objective");
            return;
        }

        var aliveIdsNow = new HashSet<int>();
        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive ||
                unit.TypeId != definition.UnitTypeId ||
                !IsHostileToHuman(unit.OwnerId))
            {
                continue;
            }

            aliveIdsNow.Add(unit.Id);
            if (tracking.SeenIds.Add(unit.Id))
            {
                tracking.AliveIds.Add(unit.Id);
            }
        }

        foreach (var trackedAliveId in tracking.AliveIds.ToArray())
        {
            if (!aliveIdsNow.Contains(trackedAliveId))
            {
                tracking.AliveIds.Remove(trackedAliveId);
                tracking.Killed++;
            }
        }

        var shown = Math.Min(tracking.Killed, targetCount);
        SetObjective(
            index,
            definition,
            tracking.Killed >= targetCount,
            shown,
            targetCount,
            $"Boss defeated {shown}/{targetCount}");
    }

    private void UpdateDestroyTaggedBuildingsObjective(int index, CampaignObjectiveDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definition.TargetTag))
        {
            SetObjective(index, definition, false, 0, Math.Max(1, definition.TargetCount), "Invalid target tag");
            return;
        }

        if (!_taggedBuildingTracking.TryGetValue(definition.Id, out var tracking))
        {
            tracking = new TaggedBuildingTracking();
            _taggedBuildingTracking[definition.Id] = tracking;
        }

        var aliveNow = new HashSet<int>();
        foreach (var building in _match.Buildings)
        {
            if (!building.IsAlive ||
                !IsHostileToHuman(building.OwnerId) ||
                !string.Equals(building.Tag, definition.TargetTag, StringComparison.Ordinal))
            {
                continue;
            }

            aliveNow.Add(building.Id);
            if (tracking.SeenIds.Add(building.Id))
            {
                tracking.AliveIds.Add(building.Id);
            }
        }

        foreach (var trackedAliveId in tracking.AliveIds.ToArray())
        {
            if (!aliveNow.Contains(trackedAliveId))
            {
                tracking.AliveIds.Remove(trackedAliveId);
                tracking.Destroyed++;
            }
        }

        var targetCount = Math.Max(1, definition.TargetCount);
        var shown = Math.Min(tracking.Destroyed, targetCount);
        SetObjective(
            index,
            definition,
            tracking.Destroyed >= targetCount,
            shown,
            targetCount,
            $"Targets destroyed {shown}/{targetCount}");
    }

    private void UpdateDefendTaggedBuildingsObjective(
        int index,
        CampaignObjectiveDefinition definition,
        ref bool failed)
    {
        if (string.IsNullOrWhiteSpace(definition.TargetTag) || definition.TargetTicks <= 0)
        {
            SetObjective(index, definition, false, 0, Math.Max(1, definition.TargetTicks), "Invalid defend setup");
            return;
        }

        var targetCount = Math.Max(1, definition.TargetCount);
        var alive = _match.Buildings.Count(building =>
            building.IsAlive &&
            IsAlliedPlayerId(building.OwnerId) &&
            string.Equals(building.Tag, definition.TargetTag, StringComparison.Ordinal));
        var current = _defendProgress.GetValueOrDefault(definition.Id);
        if (alive < targetCount)
        {
            if (definition.FailOnLoss)
            {
                failed = true;
            }

            SetObjective(
                index,
                definition,
                false,
                current,
                definition.TargetTicks,
                $"Structures lost ({alive}/{targetCount})");
            return;
        }

        if (current < definition.TargetTicks)
        {
            current++;
            _defendProgress[definition.Id] = current;
        }

        SetObjective(
            index,
            definition,
            current >= definition.TargetTicks,
            current,
            definition.TargetTicks,
            $"{current}/{definition.TargetTicks} ticks · {alive}/{targetCount} held");
    }

    private void SetObjective(
        int index,
        CampaignObjectiveDefinition definition,
        bool completed,
        int progress,
        int goal,
        string? status)
    {
        _objectives[index] = new CampaignObjectiveProgress(definition, completed, progress, goal, status);
    }

    private bool IsEscortCandidate(CampaignObjectiveDefinition definition, MatchUnit unit)
    {
        if (definition.AssignedPlayerSlot is int slot && slot >= 0 && slot < _alliedPlayerIds.Count)
        {
            return unit.OwnerId == _alliedPlayerIds[slot];
        }

        return IsAlliedPlayerId(unit.OwnerId);
    }

    private bool IsHostileToHuman(int ownerId) =>
        ownerId != _humanPlayerId && _match.ArePlayersHostile(_humanPlayerId, ownerId);

    private bool IsUnitAlive(int unitId) =>
        _match.Units.Any(unit => unit.Id == unitId && unit.IsAlive);

    private bool IsUnitInRegion(int unitId, CampaignRegionDefinition region) =>
        _match.Units.Any(unit => unit.Id == unitId && unit.IsAlive && IsInRegion(unit, region));

    private static bool IsInRegion(MatchUnit unit, CampaignRegionDefinition region) =>
        Vec2.DistanceSquared(unit.Body.Position, region.Center) <= region.Radius * region.Radius;

    private bool RegionHasWatcherUnit(CampaignRegionDefinition region, string watcher)
    {
        var radiusSquared = region.Radius * region.Radius;
        foreach (var unit in _match.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            if (MatchesWatcher(watcher, unit.OwnerId) &&
                Vec2.DistanceSquared(unit.Body.Position, region.Center) <= radiusSquared)
            {
                return true;
            }
        }

        return false;
    }

    private bool MatchesWatcher(string watcher, int ownerId) => watcher switch
    {
        "player" or "player0" => ownerId == _alliedPlayerIds[0],
        "player1" or "ally" => ownerId == _alliedPlayerIds[Math.Min(1, _alliedPlayerIds.Count - 1)],
        "enemy" => IsHostileToHuman(ownerId),
        "enemy2" => ownerId == SecondHostilePlayerId(),
        _ => false
    };

    private int? SecondHostilePlayerId()
    {
        var hostiles = _match.Players
            .Where(player => IsHostileToHuman(player.Id))
            .OrderBy(player => player.Id)
            .Select(player => player.Id)
            .ToArray();
        if (hostiles.Length == 0)
        {
            return null;
        }

        return hostiles.Length >= 2 ? hostiles[1] : hostiles[0];
    }

    private int HostileUnitLosses()
    {
        var total = 0;
        foreach (var player in _match.Players)
        {
            if (player.Id != _humanPlayerId && _match.ArePlayersHostile(_humanPlayerId, player.Id))
            {
                total += player.UnitsLost;
            }
        }

        return total;
    }

    private void ProcessTriggers()
    {
        var triggers = _mission.Triggers;
        if (triggers is null || triggers.Count == 0)
        {
            return;
        }

        var waveIntervalMultiplier = Math.Clamp(
            _match.GetTrialModifier("wave_interval_multiplier", 1f),
            0.1f,
            4f);
        foreach (var trigger in triggers.OrderBy(trigger => trigger.AtTick).ThenBy(trigger => trigger.Id, StringComparer.Ordinal))
        {
            var effectiveTick = trigger.AtTick;
            if (waveIntervalMultiplier < 1f &&
                trigger.Kind == CampaignTriggerKind.SpawnWave &&
                (trigger.Owner is "enemy" or "enemy1" or "enemy2"))
            {
                effectiveTick = Math.Max(0, (int)MathF.Floor(effectiveTick * waveIntervalMultiplier));
            }

            if (effectiveTick > _match.Tick || _processedTriggerIds.Contains(trigger.Id))
            {
                continue;
            }

            CampaignTriggerAction action;
            if (trigger.Kind == CampaignTriggerKind.RegionEnter)
            {
                if (trigger.Region is null ||
                    trigger.Action is null ||
                    string.IsNullOrWhiteSpace(trigger.Owner) ||
                    !RegionHasWatcherUnit(trigger.Region, trigger.Owner))
                {
                    continue;
                }

                _processedTriggerIds.Add(trigger.Id);
                action = trigger.Action;
            }
            else
            {
                _processedTriggerIds.Add(trigger.Id);
                action = new CampaignTriggerAction(
                    trigger.Kind,
                    trigger.Owner,
                    trigger.UnitTypeId,
                    trigger.Count,
                    trigger.Spawn,
                    trigger.Speaker,
                    trigger.Text,
                    trigger.SpawnPoint);
            }

            ExecuteTriggerAction(action);
        }
    }

    private void ExecuteTriggerAction(CampaignTriggerAction action)
    {
        if (action.Kind == CampaignTriggerKind.Dialogue)
        {
            var triggered = new CampaignDialogueLine(
                _match.Tick,
                action.Speaker ?? "Campaign",
                action.Text ?? string.Empty);
            CurrentDialogue = triggered;
            DialogueStartedTick = _match.Tick;
            _dialogueHistory.Add(triggered);
            return;
        }

        if (action.Kind != CampaignTriggerKind.SpawnWave || action.UnitTypeId is null)
        {
            return;
        }

        var ownerId = ResolveActionOwnerId(action.Owner);
        if (ownerId is null)
        {
            return;
        }

        var spawn = ResolveSpawnPoint(action.Spawn, action.SpawnPoint, action.Owner, ownerId.Value);
        _match.SpawnScriptedUnits(ownerId.Value, action.UnitTypeId, action.Count, spawn);
    }

    private int? ResolveActionOwnerId(string? owner)
    {
        switch (owner)
        {
            case "player":
            case "player0":
                return _alliedPlayerIds[0];
            case "player1":
            case "ally":
                return _alliedPlayerIds[Math.Min(1, _alliedPlayerIds.Count - 1)];
        }

        var hostiles = _match.Players
            .Where(player => IsHostileToHuman(player.Id))
            .OrderBy(player => player.Id)
            .Select(player => player.Id)
            .ToArray();
        if (hostiles.Length == 0)
        {
            return null;
        }

        if (owner == "enemy2")
        {
            return hostiles.Length >= 2 ? hostiles[1] : hostiles[0];
        }

        return hostiles[0];
    }

    private Vec2 ResolveSpawnPoint(string? spawn, Vec2? explicitPoint, string? actionOwner, int ownerId)
    {
        if (explicitPoint is Vec2 point)
        {
            return point;
        }

        if (spawn == "center")
        {
            return new Vec2(_match.Grid.Width / 2f, _match.Grid.Height / 2f);
        }

        int preferredOwner;
        switch (spawn)
        {
            case "player_base":
                preferredOwner = _alliedPlayerIds[0];
                break;
            case "ally_base":
                preferredOwner = _alliedPlayerIds[Math.Min(1, _alliedPlayerIds.Count - 1)];
                break;
            case "enemy_base":
                preferredOwner = ResolveActionOwnerId("enemy") ?? ownerId;
                break;
            case "enemy2_base":
                preferredOwner = ResolveActionOwnerId("enemy2") ?? ownerId;
                break;
            default:
                preferredOwner = actionOwner is "player" or "player0" ? _alliedPlayerIds[0] : ownerId;
                break;
        }

        var hq = _match.Buildings
            .Where(building =>
                building.IsAlive &&
                building.OwnerId == preferredOwner &&
                building.Definition.Role == BuildingRole.Headquarters)
            .OrderBy(building => building.Id)
            .FirstOrDefault();
        if (hq is not null)
        {
            return hq.Position;
        }

        var fallbackStart = _match.Scenario.GetStart(_match.Players.First(player => player.Id == ownerId).StartSlot);
        return fallbackStart.Center;
    }

    private void UpdateDialogue()
    {
        var lines = _mission.Dialogue;
        for (var i = _lastDialogueIndex + 1; i < lines.Count; i++)
        {
            if (lines[i].Tick > _match.Tick)
            {
                break;
            }

            CurrentDialogue = lines[i];
            DialogueStartedTick = _match.Tick;
            _lastDialogueIndex = i;
            _dialogueHistory.Add(lines[i]);
        }
    }
}
