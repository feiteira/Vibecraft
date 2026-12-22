using System.Text.Json;

namespace Vibecraft.Sim.Match;

/// <summary>
/// Loads <em>The Two-Voice Register</em> 2-player co-op campaign
/// (<c>data/campaign/coop_campaign.json</c> plus the bespoke
/// <c>data/campaign/coop_scenarios/*.json</c> battlefields) and exposes it as a
/// shared <see cref="CampaignCatalog"/> (so campaign progress reuse works
/// unchanged) alongside the dedicated scenario table.
/// </summary>
public sealed class CoopCampaignCatalog
{
    private readonly Dictionary<string, MatchScenario> _scenarios;

    private CoopCampaignCatalog(CampaignCatalog catalog, IReadOnlyDictionary<string, MatchScenario> scenarios)
    {
        Catalog = catalog;
        _scenarios = new Dictionary<string, MatchScenario>(scenarios, StringComparer.Ordinal);
    }

    public CampaignCatalog Catalog { get; }

    public IReadOnlyList<CampaignMissionDefinition> Missions => Catalog.Missions;

    public IReadOnlyDictionary<string, MatchScenario> Scenarios => _scenarios;

    /// <summary>Looks up a co-op scenario first, then falls back to the match library.</summary>
    public MatchScenario GetScenario(string id, MatchLibrary matchLibrary)
    {
        if (_scenarios.TryGetValue(id, out var scenario))
        {
            return scenario;
        }

        return matchLibrary.GetScenario(id);
    }

    public const string GroupId = "coop";

    public const string CampaignFile = "campaign/coop_campaign.json";

    public const string ScenarioDirectory = "campaign/coop_scenarios";

    public const int ExpectedMissionCount = 10;

    public static CoopCampaignCatalog LoadFromDataRoot(
        string dataRoot,
        MatchCatalog matchCatalog,
        MatchLibrary matchLibrary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        ArgumentNullException.ThrowIfNull(matchCatalog);
        ArgumentNullException.ThrowIfNull(matchLibrary);

        var table = Terrain.MovementTable.LoadFromFile(Path.Combine(dataRoot, "terrain", "movement_classes.json"));
        var scenarios = LoadScenarios(dataRoot, matchCatalog, table);

        var path = Path.Combine(dataRoot, "campaign", "coop_campaign.json");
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
            throw new FormatException("Co-op campaign file must contain a 'missions' array.");
        }

        var missions = new List<CampaignMissionDefinition>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in missionsElement.EnumerateArray())
        {
            var mission = ParseMission(element, matchCatalog, scenarios, ids);
            missions.Add(mission);
        }

        if (missions.Count == 0)
        {
            throw new FormatException("Co-op campaign file contains no missions.");
        }

        ValidateGraph(missions);
        return new CoopCampaignCatalog(CampaignCatalog.FromMissions(missions), scenarios);
    }

    private static Dictionary<string, MatchScenario> LoadScenarios(
        string dataRoot,
        MatchCatalog matchCatalog,
        Terrain.MovementTable table)
    {
        var directory = Path.Combine(dataRoot, "campaign", "coop_scenarios");
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Co-op scenario directory '{directory}' was not found.");
        }

        var files = Directory.GetFiles(directory, "*.json")
            .OrderBy(entry => Path.GetFileName(entry), StringComparer.Ordinal)
            .ToArray();
        if (files.Length == 0)
        {
            throw new FormatException("No co-op scenarios were found.");
        }

        var scenarios = new Dictionary<string, MatchScenario>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            var scenario = MatchScenario.LoadFromFile(file, dataRoot);
            if (!scenarios.TryAdd(scenario.Id, scenario))
            {
                throw new FormatException($"Duplicate co-op scenario id '{scenario.Id}'.");
            }

            scenario.ValidateTerrestrialConnectivity(table);
        }

        return scenarios;
    }

    private static CampaignMissionDefinition ParseMission(
        JsonElement element,
        MatchCatalog matchCatalog,
        IReadOnlyDictionary<string, MatchScenario> scenarios,
        HashSet<string> ids)
    {
        var id = ReadString(element, "id");
        if (!ids.Add(id))
        {
            throw new FormatException($"Duplicate co-op mission id '{id}'.");
        }

        var raceId = ReadString(element, "race");
        var allyRace = ReadString(element, "allyRace");
        var enemyRace = ReadString(element, "enemyRace");
        var enemyRace2 = ReadOptionalString(element, "enemyRace2") ?? enemyRace;
        var scenarioId = ReadString(element, "scenario");

        foreach (var (race, label) in new[]
                 {
                     (raceId, "race"), (allyRace, "allyRace"), (enemyRace, "enemyRace"), (enemyRace2, "enemyRace2")
                 })
        {
            if (!matchCatalog.Races.ContainsKey(race))
            {
                throw new FormatException($"Co-op mission '{id}' {label} '{race}' is unknown.");
            }
        }

        if (!scenarios.TryGetValue(scenarioId, out var scenario))
        {
            throw new FormatException($"Co-op mission '{id}' references unknown scenario '{scenarioId}'.");
        }

        var enemyAiCount = ReadInt(element, "enemyAiCount");
        if (enemyAiCount < 1 || enemyAiCount + 2 > scenario.MaxPlayers)
        {
            throw new FormatException($"Co-op mission '{id}' enemyAiCount does not fit scenario '{scenarioId}'.");
        }

        var difficulty = ReadString(element, "aiDifficulty");
        if (difficulty is not ("easy" or "normal" or "hard"))
        {
            throw new FormatException($"Co-op mission '{id}' has invalid aiDifficulty '{difficulty}'.");
        }

        var objectives = ParseObjectives(element, id, raceId, allyRace, enemyRace, enemyRace2, scenario, matchCatalog);

        int? playerStartingLoam = null;
        int? playerStartingLumen = null;
        int? allyStartingLoam = null;
        int? allyStartingLumen = null;
        if (element.TryGetProperty("startingResources", out var resourcesElement) &&
            resourcesElement.ValueKind == JsonValueKind.Object)
        {
            playerStartingLoam = ReadOptionalIntElement(resourcesElement, "loam");
            playerStartingLumen = ReadOptionalIntElement(resourcesElement, "lumen");
            allyStartingLoam = ReadOptionalIntElement(resourcesElement, "allyLoam");
            allyStartingLumen = ReadOptionalIntElement(resourcesElement, "allyLumen");
        }

        var playerStartingUnits = ReadOptionalUnitList(element, "startingForces", "player", raceId, matchCatalog, id);
        var allyStartingUnits = ReadOptionalUnitList(element, "startingForces", "ally", allyRace, matchCatalog, id);
        var enemyStartingUnits = ReadOptionalUnitList(element, "startingForces", "enemy", enemyRace, matchCatalog, id);
        var enemy2StartingUnits = ReadOptionalUnitList(element, "startingForces", "enemy2", enemyRace2, matchCatalog, id);

        var triggers = ParseTriggers(element, id, raceId, allyRace, enemyRace, enemyRace2, scenario, matchCatalog);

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

        var outcomes = ParseOutcomes(element, id, objectives);

        var failOnHqLoss = element.TryGetProperty("failOnHeadquartersLoss", out var failElement) &&
                           failElement.ValueKind == JsonValueKind.True;
        var alliedAi = MapV3Schema.ReadOptionalStringArray(element, "alliedAi");
        CampaignDifficultyScaling? difficultyScaling = null;
        if (MapV3Schema.TryGetObject(element, "difficultyScaling", out var scalingElement))
        {
            difficultyScaling = MapV3Schema.ParseDifficultyScaling(scalingElement);
        }

        var parTicks = MapV3Schema.ReadOptionalInt(element, "parTicks");

        return new CampaignMissionDefinition(
            id,
            raceId,
            ReadString(element, "name"),
            scenarioId,
            enemyRace,
            enemyAiCount,
            difficulty,
            ReadString(element, "briefing"),
            objectives,
            dialogue.OrderBy(line => line.Tick).ToArray(),
            playerStartingLoam,
            playerStartingLumen,
            playerStartingUnits,
            enemyStartingUnits,
            triggers,
            failOnHqLoss,
            GroupId,
            null,
            outcomes,
            AllyRaceId: allyRace,
            EnemyRace2: enemyRace2,
            AllyStartingLoam: allyStartingLoam,
            AllyStartingLumen: allyStartingLumen,
            AllyStartingUnits: allyStartingUnits,
            Enemy2StartingUnits: enemy2StartingUnits,
            AllowRaceChoice: ReadOptionalBool(element, "allowRaceChoice"),
            ActLabel: ReadOptionalString(element, "act"),
            StoryRecap: ReadOptionalString(element, "storyRecap"),
            Commander1Role: ReadOptionalString(element, "commander1Role"),
            Commander2Role: ReadOptionalString(element, "commander2Role"),
            LevelKind: ReadOptionalString(element, "levelKind"),
            HingeEventId: ReadOptionalString(element, "hingeEventId"),
            AlliedAi: alliedAi,
            DifficultyScaling: difficultyScaling,
            ParTicks: parTicks);
    }

    private static CampaignObjectiveDefinition[] ParseObjectives(
        JsonElement element,
        string id,
        string raceId,
        string allyRace,
        string enemyRace,
        string enemyRace2,
        MatchScenario scenario,
        MatchCatalog matchCatalog)
    {
        if (!element.TryGetProperty("objectives", out var objectivesElement) ||
            objectivesElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException($"Co-op mission '{id}' is missing objectives.");
        }

        var objectives = new List<CampaignObjectiveDefinition>();
        var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var objectiveElement in objectivesElement.EnumerateArray())
        {
            var objectiveId = ReadString(objectiveElement, "id");
            if (!objectiveIds.Add(objectiveId))
            {
                throw new FormatException($"Co-op mission '{id}' has duplicate objective '{objectiveId}'.");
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
                _ => throw new FormatException($"Unknown co-op campaign objective kind '{kindToken}'.")
            };
            var targetTicks = ReadOptionalInt(objectiveElement, "targetTicks", 0);
            var targetCount = ReadOptionalInt(objectiveElement, "targetCount", 0);
            var targetTag = ReadOptionalString(objectiveElement, "targetTag");
            string? unitType = null;
            Vec2? regionCenter = null;
            float regionRadius = 0f;
            if (objectiveElement.TryGetProperty("region", out _))
            {
                var region = ReadRegion(objectiveElement, "region", id, $"objective '{objectiveId}'", scenario);
                regionCenter = region.Center;
                regionRadius = region.Radius;
            }

            var failOnLoss = ReadOptionalBool(objectiveElement, "failOnLoss");
            var requireBothPlayers = ReadOptionalBool(objectiveElement, "requireBothPlayers");
            int? assignedPlayerSlot = null;
            if (objectiveElement.TryGetProperty("assignedPlayerSlot", out var slotElement))
            {
                if (slotElement.ValueKind != JsonValueKind.Number || !slotElement.TryGetInt32(out var slotValue) ||
                    slotValue is < 0 or > 1)
                {
                    throw new FormatException(
                        $"Co-op mission '{id}' objective '{objectiveId}' assignedPlayerSlot must be 0 or 1.");
                }

                assignedPlayerSlot = slotValue;
            }

            string? requiresObjectiveId = null;
            if (objectiveElement.TryGetProperty("requires", out var requiresElement))
            {
                if (requiresElement.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(requiresElement.GetString()))
                {
                    throw new FormatException(
                        $"Co-op mission '{id}' objective '{objectiveId}' requires must be a non-empty objective id.");
                }

                requiresObjectiveId = requiresElement.GetString();
            }

            switch (kind)
            {
                case CampaignObjectiveKind.SurviveTicks:
                    if (targetTicks <= 0)
                    {
                        throw new FormatException($"Co-op mission '{id}' survive objective needs targetTicks > 0.");
                    }
                    break;
                case CampaignObjectiveKind.KillEnemyUnits:
                    if (targetCount <= 0)
                    {
                        throw new FormatException($"Co-op mission '{id}' kill objective needs targetCount > 0.");
                    }
                    break;
                case CampaignObjectiveKind.Escort:
                {
                    unitType = ReadString(objectiveElement, "unitType");
                    if (!matchCatalog.Units.TryGetValue(unitType, out var escortDefinition))
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' escort objective unit '{unitType}' is unknown.");
                    }

                    var expectedEscortRace = assignedPlayerSlot switch
                    {
                        0 => raceId,
                        1 => allyRace,
                        _ => null
                    };
                    if (expectedEscortRace is not null)
                    {
                        if (escortDefinition.RaceId != expectedEscortRace)
                        {
                            throw new FormatException(
                                $"Co-op mission '{id}' escort objective unit '{unitType}' does not belong to " +
                                $"the commander in slot {assignedPlayerSlot} (race '{expectedEscortRace}').");
                        }
                    }
                    else if (escortDefinition.RaceId != raceId && escortDefinition.RaceId != allyRace)
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' escort objective unit '{unitType}' must belong to race " +
                            $"'{raceId}' or '{allyRace}'.");
                    }

                    if (targetCount <= 0)
                    {
                        targetCount = 1;
                    }

                    if (regionCenter is null || regionRadius <= 0f)
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' escort objective '{objectiveId}' needs a region.");
                    }
                    break;
                }
                case CampaignObjectiveKind.Capture:
                    if (targetTicks <= 0)
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' capture objective '{objectiveId}' needs targetTicks > 0.");
                    }

                    if (targetCount <= 0)
                    {
                        targetCount = 1;
                    }

                    if (regionCenter is null || regionRadius <= 0f)
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' capture objective '{objectiveId}' needs a region.");
                    }
                    break;
                case CampaignObjectiveKind.Boss:
                {
                    unitType = ReadString(objectiveElement, "unitType");
                    if (!matchCatalog.Units.TryGetValue(unitType, out var bossDefinition) ||
                        (bossDefinition.RaceId != enemyRace && bossDefinition.RaceId != enemyRace2))
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' boss objective unit '{unitType}' must belong to race " +
                            $"'{enemyRace}' or '{enemyRace2}'.");
                    }

                    if (targetCount <= 0)
                    {
                        targetCount = 1;
                    }
                    break;
                }
                case CampaignObjectiveKind.DestroyTaggedBuildings:
                {
                    if (string.IsNullOrWhiteSpace(targetTag))
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' objective '{objectiveId}' needs targetTag.");
                    }

                    if (targetCount <= 0)
                    {
                        targetCount = 1;
                    }

                    var tagged = scenario.PreplacedBuildings.Count(building =>
                        string.Equals(building.Tag, targetTag, StringComparison.Ordinal) &&
                        IsHostileOwnerSlot(scenario, building.OwnerSlot));
                    if (tagged < targetCount)
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' objective '{objectiveId}' needs {targetCount} hostile preplaced " +
                            $"building(s) tagged '{targetTag}', found {tagged}.");
                    }
                    break;
                }
                case CampaignObjectiveKind.DefendTaggedBuildings:
                {
                    if (string.IsNullOrWhiteSpace(targetTag))
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' objective '{objectiveId}' needs targetTag.");
                    }

                    if (targetTicks <= 0)
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' defend objective '{objectiveId}' needs targetTicks > 0.");
                    }

                    if (targetCount <= 0)
                    {
                        targetCount = 1;
                    }

                    var tagged = scenario.PreplacedBuildings.Count(building =>
                        string.Equals(building.Tag, targetTag, StringComparison.Ordinal) &&
                        IsAlliedOwnerSlot(scenario, building.OwnerSlot));
                    if (tagged < targetCount)
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' objective '{objectiveId}' needs {targetCount} allied preplaced " +
                            $"building(s) tagged '{targetTag}', found {tagged}.");
                    }
                    break;
                }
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
                requireBothPlayers,
                assignedPlayerSlot,
                targetTag));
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
                    $"Co-op mission '{id}' objective '{objectives[objectiveIndex].Id}' requires '{requirement}', " +
                    "which must be an earlier objective in the same mission.");
            }
        }

        if (objectives.Count == 0 || objectives.All(objective => !objective.Primary))
        {
            throw new FormatException($"Co-op mission '{id}' needs at least one primary objective.");
        }

        return objectives.ToArray();
    }

    private static CampaignTriggerDefinition[] ParseTriggers(
        JsonElement element,
        string id,
        string raceId,
        string allyRace,
        string enemyRace,
        string enemyRace2,
        MatchScenario scenario,
        MatchCatalog matchCatalog)
    {
        var triggers = new List<CampaignTriggerDefinition>();
        if (!element.TryGetProperty("triggers", out var triggersElement) ||
            triggersElement.ValueKind != JsonValueKind.Array)
        {
            return triggers.ToArray();
        }

        var triggerIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var triggerElement in triggersElement.EnumerateArray())
        {
            var triggerId = ReadString(triggerElement, "id");
            if (!triggerIds.Add(triggerId))
            {
                throw new FormatException($"Co-op mission '{id}' has duplicate trigger '{triggerId}'.");
            }

            var triggerKindToken = ReadString(triggerElement, "kind");
            var atTick = ReadOptionalInt(triggerElement, "atTick", 0);
            if (atTick < 0)
            {
                throw new FormatException($"Co-op trigger '{triggerId}' has negative atTick.");
            }

            if (triggerKindToken is "spawn_wave" or "dialogue")
            {
                var action = ReadTriggerAction(triggerElement, triggerId, raceId, allyRace, enemyRace, enemyRace2, scenario, matchCatalog);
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
                if (watcher is not ("player" or "player0" or "player1" or "ally" or "enemy" or "enemy2"))
                {
                    throw new FormatException($"Co-op trigger '{triggerId}' has invalid watcher owner '{watcher}'.");
                }

                var region = ReadRegion(triggerElement, "region", id, $"trigger '{triggerId}'", scenario);
                if (!triggerElement.TryGetProperty("action", out var actionElement) ||
                    actionElement.ValueKind != JsonValueKind.Object)
                {
                    throw new FormatException($"Co-op region trigger '{triggerId}' is missing an action object.");
                }

                var action = ReadTriggerAction(actionElement, triggerId, raceId, allyRace, enemyRace, enemyRace2, scenario, matchCatalog);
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
                throw new FormatException($"Unknown co-op campaign trigger kind '{triggerKindToken}'.");
            }
        }

        return triggers.OrderBy(trigger => trigger.AtTick).ToArray();
    }

    private static CampaignTriggerAction ReadTriggerAction(
        JsonElement element,
        string triggerId,
        string raceId,
        string allyRace,
        string enemyRace,
        string enemyRace2,
        MatchScenario scenario,
        MatchCatalog matchCatalog)
    {
        var actionKindToken = ReadString(element, "kind");
        if (actionKindToken == "spawn_wave")
        {
            var owner = ReadString(element, "owner");
            var expectedRace = owner switch
            {
                "player" or "player0" => raceId,
                "player1" or "ally" => allyRace,
                "enemy" => enemyRace,
                "enemy2" => enemyRace2,
                _ => throw new FormatException($"Co-op trigger '{triggerId}' has invalid owner '{owner}'.")
            };

            var unitType = ReadString(element, "unitType");
            if (!matchCatalog.Units.TryGetValue(unitType, out var definition) || definition.RaceId != expectedRace)
            {
                throw new FormatException(
                    $"Co-op trigger '{triggerId}' unit '{unitType}' does not belong to race '{expectedRace}'.");
            }

            var count = ReadInt(element, "count");
            if (count <= 0 || count > 20)
            {
                throw new FormatException($"Co-op trigger '{triggerId}' has invalid count {count}.");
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

        throw new FormatException($"Co-op campaign trigger '{triggerId}' has unknown action kind '{actionKindToken}'.");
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
            if (spawn is not ("player_base" or "ally_base" or "enemy_base" or "enemy2_base" or "center"))
            {
                throw new FormatException($"Co-op trigger '{triggerId}' has invalid spawn '{spawn}'.");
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
                !scenario.Grid.InBounds(Terrain.GridGeometry.CellOf(point)))
            {
                throw new FormatException($"Co-op trigger '{triggerId}' spawn point is off-map.");
            }

            spawnPoint = point;
            return;
        }

        throw new FormatException($"Co-op trigger '{triggerId}' has invalid spawn.");
    }

    private static CampaignOutcomeDefinition[] ParseOutcomes(
        JsonElement element,
        string id,
        IReadOnlyList<CampaignObjectiveDefinition> objectives)
    {
        var outcomes = new List<CampaignOutcomeDefinition>();
        if (!element.TryGetProperty("outcomes", out var outcomesElement))
        {
            return outcomes.ToArray();
        }

        if (outcomesElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException($"Co-op mission '{id}' outcomes must be an array.");
        }

        var outcomeIds = new HashSet<string>(StringComparer.Ordinal);
        var objectiveIds = objectives.Select(objective => objective.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var outcomeElement in outcomesElement.EnumerateArray())
        {
            var outcomeId = ReadString(outcomeElement, "id");
            if (!outcomeIds.Add(outcomeId))
            {
                throw new FormatException($"Co-op mission '{id}' has duplicate outcome '{outcomeId}'.");
            }

            var outcomeRequires = new List<string>();
            if (outcomeElement.TryGetProperty("requiresObjectives", out var requiresElement))
            {
                if (requiresElement.ValueKind != JsonValueKind.Array)
                {
                    throw new FormatException(
                        $"Co-op mission '{id}' outcome '{outcomeId}' requiresObjectives must be an array.");
                }

                foreach (var requiredObjectiveElement in requiresElement.EnumerateArray())
                {
                    if (requiredObjectiveElement.ValueKind != JsonValueKind.String ||
                        string.IsNullOrWhiteSpace(requiredObjectiveElement.GetString()))
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' outcome '{outcomeId}' requiresObjectives entries must be strings.");
                    }

                    var requiredObjectiveId = requiredObjectiveElement.GetString()!;
                    if (!objectiveIds.Contains(requiredObjectiveId))
                    {
                        throw new FormatException(
                            $"Co-op mission '{id}' outcome '{outcomeId}' requires unknown objective '{requiredObjectiveId}'.");
                    }

                    outcomeRequires.Add(requiredObjectiveId);
                }
            }

            outcomes.Add(new CampaignOutcomeDefinition(
                outcomeId,
                ReadString(outcomeElement, "name"),
                ReadString(outcomeElement, "description"),
                outcomeRequires.ToArray(),
                ReadOptionalString(outcomeElement, "nextMission")));
        }

        if (outcomes.Count > 1 && outcomes.All(outcome => outcome.RequiresObjectiveIds.Count > 0))
        {
            throw new FormatException(
                $"Co-op mission '{id}' outcomes need a fallback outcome with no requiresObjectives.");
        }

        return outcomes.ToArray();
    }

    private static void ValidateGraph(IReadOnlyList<CampaignMissionDefinition> missions)
    {
        var indexById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < missions.Count; i++)
        {
            indexById[missions[i].Id] = i;
        }

        for (var i = 0; i < missions.Count; i++)
        {
            var mission = missions[i];
            foreach (var outcome in mission.MissionOutcomes)
            {
                if (outcome.NextMissionId is null)
                {
                    continue;
                }

                if (!indexById.TryGetValue(outcome.NextMissionId, out var nextIndex) || nextIndex <= i)
                {
                    throw new FormatException(
                        $"Co-op mission '{mission.Id}' outcome '{outcome.Id}' nextMission '{outcome.NextMissionId}' " +
                        "must reference a later mission.");
                }
            }
        }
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
            throw new FormatException($"Co-op mission '{missionId}' {context} needs a region object.");
        }

        if (!regionElement.TryGetProperty("center", out var centerElement) ||
            centerElement.ValueKind != JsonValueKind.Array ||
            centerElement.GetArrayLength() != 2 ||
            centerElement[0].ValueKind != JsonValueKind.Number ||
            centerElement[1].ValueKind != JsonValueKind.Number)
        {
            throw new FormatException(
                $"Co-op mission '{missionId}' {context} region center must be an [x, y] point.");
        }

        if (!regionElement.TryGetProperty("radius", out var radiusElement) ||
            radiusElement.ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Co-op mission '{missionId}' {context} region needs a numeric radius.");
        }

        var center = new Vec2(centerElement[0].GetSingle(), centerElement[1].GetSingle());
        var radius = radiusElement.GetSingle();
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) || !float.IsFinite(radius) || radius <= 0f)
        {
            throw new FormatException(
                $"Co-op mission '{missionId}' {context} region must have finite coordinates and positive radius.");
        }

        if (!scenario.Grid.InBounds(Terrain.GridGeometry.CellOf(center)))
        {
            throw new FormatException($"Co-op mission '{missionId}' {context} region center is off-map.");
        }

        return new CampaignRegionDefinition(center, radius);
    }

    private static bool IsHostileOwnerSlot(MatchScenario scenario, int ownerSlot)
    {
        var team = scenario.PlayerSlots.FirstOrDefault(slot => slot.Slot == ownerSlot)?.TeamId;
        return team.HasValue ? team.Value != 0 : ownerSlot >= 2;
    }

    private static bool IsAlliedOwnerSlot(MatchScenario scenario, int ownerSlot)
    {
        var team = scenario.PlayerSlots.FirstOrDefault(slot => slot.Slot == ownerSlot)?.TeamId;
        return team.HasValue ? team.Value == 0 : ownerSlot < 2;
    }

    private static int ReadInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Co-op campaign property '{name}' must be an integer.");
        }

        return result;
    }

    private static int ReadOptionalInt(JsonElement element, string name, int defaultValue)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return defaultValue;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Co-op campaign property '{name}' must be an integer.");
        }

        return result;
    }

    private static int? ReadOptionalIntElement(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result) || result < 0)
        {
            throw new FormatException($"Co-op campaign property '{name}' must be a non-negative integer.");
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
            throw new FormatException($"Co-op campaign property '{name}' must be a boolean.");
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
            throw new FormatException($"Co-op campaign property '{name}' must be a non-empty string.");
        }

        return value.GetString();
    }

    private static string ReadString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new FormatException($"Co-op campaign property '{name}' must be a non-empty string.");
        }

        return value.GetString()!;
    }

    private static IReadOnlyList<string> ReadOptionalUnitList(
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
            throw new FormatException($"Co-op mission '{missionId}' startingForces.{listName} must be an array.");
        }

        var units = new List<string>();
        foreach (var unitElement in listElement.EnumerateArray())
        {
            if (unitElement.ValueKind != JsonValueKind.String)
            {
                throw new FormatException($"Co-op mission '{missionId}' has a non-string starting unit.");
            }

            var unitType = unitElement.GetString() ?? string.Empty;
            if (!matchCatalog.Units.TryGetValue(unitType, out var definition) || definition.RaceId != raceId)
            {
                throw new FormatException(
                    $"Co-op mission '{missionId}' starting unit '{unitType}' does not belong to race '{raceId}'.");
            }

            units.Add(unitType);
        }

        if (units.Count > 20)
        {
            throw new FormatException($"Co-op mission '{missionId}' has too many starting units.");
        }

        return units.ToArray();
    }
}
