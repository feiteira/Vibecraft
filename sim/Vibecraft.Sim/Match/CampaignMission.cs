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
    DefendTaggedBuildings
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
    string? TargetTag = null)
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
    string? NextMissionId = null);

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
    string? LevelKind = null)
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
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(total).ToArray();
        if (starts.Length < total)
        {
            throw new InvalidOperationException(
                $"Scenario '{scenario.Id}' has only {starts.Length} starts but mission '{Id}' needs {total}.");
        }

        var primaryRace = string.IsNullOrWhiteSpace(p1RaceOverride) ? RaceId : p1RaceOverride!;
        var partnerRace = string.IsNullOrWhiteSpace(p2RaceOverride) ? AllyRaceId! : p2RaceOverride!;
        var enemyRace2 = string.IsNullOrWhiteSpace(EnemyRace2) ? EnemyRace : EnemyRace2!;

        var setups = new PlayerSetup[total];
        setups[0] = new PlayerSetup(
            0,
            primaryRace,
            starts[0].Slot,
            0,
            ResolveCoopStartingUnits(primaryRace, RaceId, PlayerStartingUnits),
            PlayerStartingLoam,
            PlayerStartingLumen);
        setups[1] = new PlayerSetup(
            1,
            partnerRace,
            starts[1].Slot,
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
                starts[slot].Slot,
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
        var total = EnemyAiCount + 1;
        var starts = scenario.Starts.OrderBy(start => start.Slot).Take(total).ToArray();
        if (starts.Length < total)
        {
            throw new InvalidOperationException(
                $"Scenario '{scenario.Id}' has only {starts.Length} starts but mission '{Id}' needs {total}.");
        }

        var setups = new PlayerSetup[total];
        setups[0] = new PlayerSetup(
            0,
            RaceId,
            starts[0].Slot,
            0,
            (PlayerStartingUnits ?? Array.Empty<string>()).ToArray(),
            PlayerStartingLoam,
            PlayerStartingLumen);
        for (var slot = 1; slot < total; slot++)
        {
            setups[slot] = new PlayerSetup(
                slot,
                EnemyRace,
                starts[slot].Slot,
                1,
                (EnemyStartingUnits ?? Array.Empty<string>()).ToArray());
        }

        return setups;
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
    private CampaignCatalog(IReadOnlyList<CampaignMissionDefinition> missions)
    {
        Missions = missions;
    }

    /// <summary>
    /// Builds a catalog from an already-validated mission list (used by the co-op
    /// campaign loader, which reuses the shared campaign progress model).
    /// </summary>
    internal static CampaignCatalog FromMissions(IReadOnlyList<CampaignMissionDefinition> missions)
    {
        ArgumentNullException.ThrowIfNull(missions);
        return new CampaignCatalog(missions.ToArray());
    }

    public IReadOnlyList<CampaignMissionDefinition> Missions { get; }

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

        var missions = new List<CampaignMissionDefinition>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in missionsElement.EnumerateArray())
        {
            var id = ReadString(element, "id");
            if (!ids.Add(id))
            {
                throw new FormatException($"Duplicate campaign mission id '{id}'.");
            }

            var raceId = ReadString(element, "race");
            var enemyRace = ReadString(element, "enemyRace");
            var scenarioId = ReadString(element, "scenario");
            var groupId = raceId;
            if (element.TryGetProperty("group", out var groupElement))
            {
                if (groupElement.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(groupElement.GetString()))
                {
                    throw new FormatException($"Campaign mission '{id}' group must be a non-empty string.");
                }

                groupId = groupElement.GetString()!;
                if (!matchCatalog.Races.ContainsKey(groupId) &&
                    !string.Equals(groupId, "finale", StringComparison.Ordinal))
                {
                    throw new FormatException($"Campaign mission '{id}' references unknown group '{groupId}'.");
                }
            }
            if (!matchCatalog.Races.ContainsKey(raceId))
            {
                throw new FormatException($"Campaign mission '{id}' references unknown race '{raceId}'.");
            }

            if (!matchCatalog.Races.ContainsKey(enemyRace))
            {
                throw new FormatException($"Campaign mission '{id}' references unknown enemy race '{enemyRace}'.");
            }

            var scenario = matchLibrary.GetScenario(scenarioId);
            var enemyAiCount = ReadInt(element, "enemyAiCount");
            if (enemyAiCount < 1 || enemyAiCount + 1 > scenario.MaxPlayers)
            {
                throw new FormatException($"Campaign mission '{id}' enemyAiCount does not fit scenario '{scenarioId}'.");
            }

            var difficulty = ReadString(element, "aiDifficulty");
            if (difficulty is not ("easy" or "normal" or "hard"))
            {
                throw new FormatException($"Campaign mission '{id}' has invalid aiDifficulty '{difficulty}'.");
            }

            var objectives = new List<CampaignObjectiveDefinition>();
            var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
            if (!element.TryGetProperty("objectives", out var objectivesElement) ||
                objectivesElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException($"Campaign mission '{id}' is missing objectives.");
            }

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
                string? unitType = null;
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
                    TargetTag: targetTag));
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

            if (objectives.Count == 0 || objectives.All(objective => !objective.Primary))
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

                    outcomes.Add(new CampaignOutcomeDefinition(
                        outcomeId,
                        ReadString(outcomeElement, "name"),
                        ReadString(outcomeElement, "description"),
                        outcomeRequires.ToArray(),
                        nextMissionId));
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

            var failOnHqLoss = element.TryGetProperty("failOnHeadquartersLoss", out var failElement) &&
                               failElement.ValueKind == JsonValueKind.True;
            missions.Add(new CampaignMissionDefinition(
                id,
                raceId,
                ReadString(element, "name"),
                scenarioId,
                enemyRace,
                enemyAiCount,
                difficulty,
                ReadString(element, "briefing"),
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
                outcomes.Count == 0 ? null : outcomes.ToArray()));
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
            if (count < 2)
            {
                throw new FormatException($"Race '{race.Id}' needs at least two campaign missions.");
            }
        }

        return new CampaignCatalog(missions.ToArray());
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
        _objectives = mission.Objectives
            .Select(objective => new CampaignObjectiveProgress(objective, false))
            .ToList();
        match.RegisterPostTickHook(Update);
        Update();
    }

    public CampaignMissionDefinition Mission => _mission;

    public IReadOnlyList<CampaignObjectiveProgress> Objectives => _objectives;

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

        foreach (var trigger in triggers.OrderBy(trigger => trigger.AtTick).ThenBy(trigger => trigger.Id, StringComparer.Ordinal))
        {
            if (trigger.AtTick > _match.Tick || _processedTriggerIds.Contains(trigger.Id))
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
