using System.Globalization;
using System.Text.Json;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.MapEditor.Mcp;

public sealed partial class McpToolRegistry
{
    private sealed record StoryCommandRequest(
        int Tick,
        int PlayerId,
        string Kind,
        string? SequenceId,
        string? OptionId);

    private sealed class PlaytestCoreOptions
    {
        public int Ticks { get; set; } = 600;

        public CampaignDifficulty Difficulty { get; set; } = CampaignDifficulty.Standard;

        public IReadOnlyDictionary<string, int>? LedgerFlags { get; set; }

        public CampaignDoctrineModifierSet? Doctrines { get; set; }

        public List<PlaytestCommand> Commands { get; set; } = new();

        public List<StoryCommandRequest> StoryCommands { get; set; } = new();

        public IReadOnlyList<string>? ChoicePlan { get; set; }

        public bool CaptureTelemetry { get; set; }

        public MatchScenario? Scenario { get; set; }
    }

    private sealed record TimedDialogue(StoryLine Line, int SimTick, int StoryTick);

    private sealed record TimedBark(StoryBarkState Bark, int SimTick, int StoryTick);

    private sealed class InputLockWindow
    {
        public int StartSimTick { get; set; }

        public int StartStoryTick { get; set; }

        public int? EndSimTick { get; set; }

        public int? EndStoryTick { get; set; }

        public string Source { get; set; } = "sequence";
    }

    private sealed record PlaytestFrame(
        int SimTick,
        int StoryTick,
        int FriendlyAlive,
        int HostileAlive,
        int Damage,
        int Deaths,
        bool Engaged,
        bool SimulationHeld);

    private sealed class PlaytestCoreResult
    {
        public required MatchSimulation Match { get; init; }

        public required MatchScenario Scenario { get; init; }

        public required MapDocument Document { get; init; }

        public required PlaytestCoreOptions Options { get; init; }

        public int TicksRequested { get; set; }

        public int CommandsExecuted { get; set; }

        public int CommandsSkipped { get; set; }

        public int StoryCommandsExecuted { get; set; }

        public int StoryCommandsSkipped { get; set; }

        public List<Dictionary<string, object?>> CommandSubmissions { get; } = new();

        public List<StoryEvent> StoryEvents { get; } = new();

        public List<TimedDialogue> Dialogues { get; } = new();

        public List<TimedBark> Barks { get; } = new();

        public List<InputLockWindow> InputLockWindows { get; } = new();

        public List<PlaytestFrame> Frames { get; } = new();

        public Dictionary<string, int> UnitTypePeak { get; } = new(StringComparer.Ordinal);

        public HashSet<string> UnitTypesSeen { get; } = new(StringComparer.Ordinal);
    }

    // ---------------------------------------------------------------------
    // Story playtest argument parsing helpers
    // ---------------------------------------------------------------------

    private static CampaignDifficulty? ParseOptionalDifficulty(ToolArgs args, string name, CampaignDifficulty? fallback = null)
    {
        if (!args.HasProperty(name))
        {
            return fallback;
        }

        var raw = args.GetRaw(name);
        if (raw is null || raw.Value.ValueKind == JsonValueKind.Null)
        {
            return fallback;
        }

        var token = args.GetString(name);
        return string.IsNullOrWhiteSpace(token) ? fallback : ParseDifficultyToken(token!);
    }

    private static IReadOnlyDictionary<string, int>? ParseLedgerFlagsField(ToolArgs args, string name = "ledgerFlags")
    {
        var raw = args.GetRaw(name);
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException($"Argument '{name}' must be an object mapping flag names to integers.");
        }

        return ParseLedgerFlagsObject(raw.Value);
    }

    private static SortedDictionary<string, int> ParseLedgerFlagsObject(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Ledger flags must be an object mapping flag names to integers.");
        }

        var flags = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var value = property.Value.ValueKind switch
            {
                JsonValueKind.Number when property.Value.TryGetInt32(out var integer) => integer,
                JsonValueKind.True => 1,
                JsonValueKind.False => 0,
                _ => throw new McpToolException($"Ledger flag '{property.Name}' must be an integer.")
            };
            flags[property.Name] = value;
        }

        return flags;
    }

    private static CampaignDoctrineModifierSet? ParseDoctrinesField(
        ToolArgs args,
        CampaignManifestDefinition? manifest,
        string name = "doctrines")
    {
        var raw = args.GetRaw(name);
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        var definitions = new List<CampaignDoctrineDefinition>(CampaignDoctrineModifiers.BuiltInDoctrines);
        if (manifest?.Doctrines is not null)
        {
            definitions.AddRange(manifest.Doctrines);
        }

        var selections = new Dictionary<string, string>(StringComparer.Ordinal);
        if (raw.Value.ValueKind == JsonValueKind.Object)
        {
            if (raw.Value.TryGetProperty("selections", out var nested) && nested.ValueKind == JsonValueKind.Object)
            {
                raw = nested;
            }

            foreach (var property in raw.Value.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                {
                    var optionId = property.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(optionId))
                    {
                        selections[property.Name] = optionId!;
                    }
                }
                else if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    var optionArgs = new ToolArgs(property.Value);
                    var optionId = optionArgs.GetString("optionId") ?? optionArgs.GetString("option")
                        ?? optionArgs.GetString("selected");
                    if (!string.IsNullOrWhiteSpace(optionId))
                    {
                        selections[property.Name] = optionId!;
                    }
                }
                else if (property.Value.ValueKind == JsonValueKind.True)
                {
                    selections[ResolveDoctrineForOption(definitions, property.Name)] = property.Name;
                }
            }
        }
        else if (raw.Value.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in raw.Value.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String)
                {
                    var optionId = entry.GetString() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(optionId))
                    {
                        continue;
                    }

                    selections[ResolveDoctrineForOption(definitions, optionId)] = optionId;
                }
                else if (entry.ValueKind == JsonValueKind.Object)
                {
                    var entryArgs = new ToolArgs(entry);
                    var optionId = entryArgs.GetString("optionId") ?? entryArgs.GetString("option")
                        ?? entryArgs.GetString("selected") ?? entryArgs.GetString("id");
                    var doctrineId = entryArgs.GetString("doctrineId") ?? entryArgs.GetString("doctrine");
                    if (string.IsNullOrWhiteSpace(optionId))
                    {
                        continue;
                    }

                    doctrineId ??= ResolveDoctrineForOption(definitions, optionId!);
                    selections[doctrineId] = optionId!;
                }
                else
                {
                    throw new McpToolException("Doctrine selections must be strings or objects.");
                }
            }
        }
        else
        {
            throw new McpToolException("Argument 'doctrines' must be an object or array.");
        }

        if (selections.Count == 0)
        {
            return null;
        }

        return CampaignDoctrineModifiers.Build(definitions, selections);
    }

    private static string ResolveDoctrineForOption(
        IEnumerable<CampaignDoctrineDefinition> definitions,
        string optionId)
    {
        foreach (var doctrine in definitions)
        {
            if (doctrine.FindOption(optionId) is not null)
            {
                return doctrine.Id;
            }
        }

        return optionId;
    }

    private static List<StoryCommandRequest> ParseStoryCommands(ToolArgs args, string name = "storyCommands")
    {
        var commands = new List<StoryCommandRequest>();
        var elements = args.GetOptionalArray(name);
        if (elements is null)
        {
            return commands;
        }

        var index = 0;
        foreach (var element in elements)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException($"{name}[{index}] must be a JSON object.");
            }

            var commandArgs = new ToolArgs(element);
            var tick = commandArgs.GetInt("tick", 0);
            if (tick < 0)
            {
                throw new McpToolException($"{name}[{index}].tick must be non-negative.");
            }

            var playerId = commandArgs.GetInt("playerId", 0);
            if (playerId < 0)
            {
                throw new McpToolException($"{name}[{index}].playerId must be non-negative.");
            }

            var kindToken = NormalizeStoryToken(commandArgs.GetString("kind") ?? "advance_story");
            var kind = kindToken switch
            {
                "advance_story" or "advance" or "advance_dialogue" => "advance_story",
                "skip_sequence" or "skip" or "skip_cutscene" => "skip_sequence",
                "choose_option" or "choose" or "choice" or "select_option" => "choose_option",
                _ => throw new McpToolException(
                    $"{name}[{index}].kind must be advance_story, skip_sequence or choose_option, got '{kindToken}'.")
            };

            commands.Add(new StoryCommandRequest(
                tick,
                playerId,
                kind,
                commandArgs.GetString("sequenceId") ?? commandArgs.GetString("sequence"),
                commandArgs.GetString("optionId") ?? commandArgs.GetString("option")
                    ?? commandArgs.GetString("choice")));
            index++;
        }

        return commands.OrderBy(command => command.Tick).ToList();
    }

    private static IReadOnlyList<string>? ParseChoicePlan(ToolArgs args, params string[] names)
    {
        foreach (var name in names)
        {
            var raw = args.GetRaw(name);
            if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                continue;
            }

            if (raw.Value.ValueKind != JsonValueKind.Array)
            {
                throw new McpToolException($"Argument '{name}' must be an array of option ids.");
            }

            var plan = new List<string>();
            foreach (var entry in raw.Value.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String)
                {
                    var id = entry.GetString();
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        plan.Add(id!);
                    }
                }
                else if (entry.ValueKind == JsonValueKind.Object)
                {
                    var entryArgs = new ToolArgs(entry);
                    var id = entryArgs.GetString("optionId") ?? entryArgs.GetString("option")
                        ?? entryArgs.GetString("id");
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        plan.Add(id!);
                    }
                }
                else
                {
                    throw new McpToolException($"Argument '{name}' entries must be strings or objects.");
                }
            }

            return plan;
        }

        return null;
    }

    // ---------------------------------------------------------------------
    // Core deterministic headless story playtest engine
    // ---------------------------------------------------------------------

    private PlaytestCoreResult RunPlaytestCore(MapDocument document, PlaytestCoreOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        var noEconomyStoryMap = document.EffectiveFormatVersion >= 3 &&
                                document.PlayerSlots.Count > 0 &&
                                document.PlayerSlots.All(slot => !slot.SpawnDefaultHeadquarters) &&
                                document.PreplacedUnits.Count > 0 &&
                                document.Objectives.Count > 0;
        if (document.Starts.Count == 0 && !noEconomyStoryMap)
        {
            throw new McpToolException(
                "simulate_playtest requires at least one start location; add one with upsert_start or stamp_base.");
        }

        if (document.Nodes.Count == 0 && !noEconomyStoryMap)
        {
            throw new McpToolException(
                "simulate_playtest requires at least one resource node; add one with stamp_base or upsert_resource_node.");
        }

        var scenario = options.Scenario ?? document.ToScenario(relaxEmptyStartNodeChecks: false);
        var players = BuildPlaytestPlayers(document, scenario, document.Starts.Count == 0);
        var settings = LoadMovementSettings();
        var match = new MatchSimulation(
            _catalog,
            scenario,
            players,
            _movementTable,
            settings,
            sandbox: false,
            campaignDifficulty: options.Difficulty,
            doctrines: options.Doctrines,
            initialLedgerFlags: options.LedgerFlags,
            launchMode: "campaign");
        var result = new PlaytestCoreResult
        {
            Match = match,
            Scenario = scenario,
            Document = document,
            Options = options,
            TicksRequested = options.Ticks
        };

        var regularCommands = options.Commands.OrderBy(command => command.Tick).ToList();
        var storyCommands = options.StoryCommands.OrderBy(command => command.Tick).ToList();
        var nextRegular = 0;
        var nextStory = 0;
        var dialogueCount = 0;
        var barkCount = 0;
        var deadCount = 0;
        var wasInputLocked = false;
        InputLockWindow? activeLock = null;
        var choicePlan = options.ChoicePlan;
        var choicePlanIndex = 0;
        object? lastAutoChoice = null;
        Dictionary<int, int>? previousHp = null;
        var ticks = Math.Max(1, options.Ticks);
        for (var step = 0; step < ticks; step++)
        {
            if (match.Outcome != MatchOutcome.Ongoing)
            {
                break;
            }

            var currentSimTick = match.Tick;
            var currentStoryTick = match.StoryTick;
            while (nextRegular < regularCommands.Count && regularCommands[nextRegular].Tick <= currentSimTick)
            {
                var command = regularCommands[nextRegular++];
                if (command.Tick < currentSimTick)
                {
                    result.CommandsSkipped++;
                    continue;
                }

                var selected = ResolvePlaytestUnits(match, scenario, command);
                if (selected.Count == 0)
                {
                    result.CommandsSkipped++;
                    continue;
                }

                PlayerCommand request = command.Kind == "attack_move"
                    ? new AttackMoveCommand(command.PlayerId, selected, command.Target)
                    : new MoveUnitsCommand(command.PlayerId, selected, command.Target);
                match.Submit(request);
                result.CommandSubmissions.Add(new Dictionary<string, object?>
                {
                    ["tick"] = currentSimTick,
                    ["playerId"] = command.PlayerId,
                    ["kind"] = command.Kind,
                    ["unitIds"] = selected.ToArray(),
                    ["targetX"] = command.Target.X,
                    ["targetY"] = command.Target.Y
                });
                result.CommandsExecuted++;
            }

            var storyDueTick = Math.Max(match.Tick, match.StoryTick);
            while (nextStory < storyCommands.Count && storyCommands[nextStory].Tick <= storyDueTick)
            {
                var command = storyCommands[nextStory++];
                if (command.Tick < 0)
                {
                    result.StoryCommandsSkipped++;
                    continue;
                }

                PlayerCommand? request = command.Kind switch
                {
                    "advance_story" => new AdvanceStoryCommand(command.PlayerId),
                    "skip_sequence" => new SkipStorySequenceCommand(
                        command.PlayerId,
                        command.SequenceId ?? match.StoryDirector.ActiveSequenceIds.FirstOrDefault() ?? string.Empty),
                    "choose_option" => new ChooseStoryOptionCommand(command.PlayerId, command.OptionId ?? string.Empty),
                    _ => null
                };
                if (request is null)
                {
                    result.StoryCommandsSkipped++;
                    continue;
                }

                match.Submit(request);
                result.CommandSubmissions.Add(new Dictionary<string, object?>
                {
                    ["tick"] = currentSimTick,
                    ["storyTick"] = currentStoryTick,
                    ["playerId"] = command.PlayerId,
                    ["kind"] = command.Kind,
                    ["sequenceId"] = command.SequenceId,
                    ["optionId"] = command.OptionId,
                    ["storyCommand"] = true
                });
                result.StoryCommandsExecuted++;
            }

            if (choicePlan is not null &&
                choicePlanIndex < choicePlan.Count &&
                match.StoryDirector.ActiveChoice is StoryChoice activeChoice &&
                !ReferenceEquals(lastAutoChoice, activeChoice))
            {
                var desired = choicePlan[choicePlanIndex];
                if (activeChoice.Options.Any(option => string.Equals(option.Id, desired, StringComparison.Ordinal)))
                {
                    match.Submit(new ChooseStoryOptionCommand(
                        match.StoryDirector.HumanPlayerId,
                        desired));
                    result.CommandSubmissions.Add(new Dictionary<string, object?>
                    {
                        ["tick"] = currentSimTick,
                        ["storyTick"] = currentStoryTick,
                        ["playerId"] = match.StoryDirector.HumanPlayerId,
                        ["kind"] = "choose_option",
                        ["optionId"] = desired,
                        ["autoChoice"] = true
                    });
                    lastAutoChoice = activeChoice;
                    choicePlanIndex++;
                }
            }

            if (options.CaptureTelemetry)
            {
                previousHp = SnapshotHitPoints(match);
            }

            match.Step();

            var events = match.StoryDirector.EventsSinceLastTick.ToArray();
            result.StoryEvents.AddRange(events);
            var dialogueHistory = match.StoryDirector.DialogueHistory;
            for (; dialogueCount < dialogueHistory.Count; dialogueCount++)
            {
                result.Dialogues.Add(new TimedDialogue(dialogueHistory[dialogueCount], match.Tick, match.StoryTick));
            }

            var barkLog = match.StoryDirector.BarkLog;
            for (; barkCount < barkLog.Count; barkCount++)
            {
                result.Barks.Add(new TimedBark(barkLog[barkCount], match.Tick, match.StoryTick));
            }

            var lockedNow = match.StoryDirector.IsInputLocked;
            if (!wasInputLocked && lockedNow)
            {
                var source = events.LastOrDefault(entry => entry.Kind == "InputLocked")?.Detail ?? "sequence";
                activeLock = new InputLockWindow
                {
                    StartSimTick = match.Tick,
                    StartStoryTick = match.StoryTick,
                    Source = source
                };
                result.InputLockWindows.Add(activeLock);
            }
            else if (wasInputLocked && !lockedNow && activeLock is not null)
            {
                activeLock.EndSimTick = match.Tick;
                activeLock.EndStoryTick = match.StoryTick;
                activeLock = null;
            }

            wasInputLocked = lockedNow;

            if (options.CaptureTelemetry)
            {
                var afterHp = SnapshotHitPoints(match);
                var damage = 0;
                if (previousHp is not null)
                {
                    foreach (var pair in previousHp)
                    {
                        var remaining = afterHp.TryGetValue(pair.Key, out var hp) ? hp : 0;
                        if (remaining < pair.Value)
                        {
                            damage += pair.Value - remaining;
                        }
                    }
                }

                var deaths = match.DeadUnits.Count - deadCount;
                deadCount = match.DeadUnits.Count;
                var human = match.StoryDirector.HumanPlayerId;
                var friendlyAlive = 0;
                var hostileAlive = 0;
                var engaged = damage > 0 || deaths > 0;
                foreach (var unit in match.Units)
                {
                    if (!unit.IsAlive)
                    {
                        continue;
                    }

                    if (match.ArePlayersHostile(human, unit.OwnerId))
                    {
                        hostileAlive++;
                    }
                    else
                    {
                        friendlyAlive++;
                    }

                    if (unit.Order is UnitOrderKind.Attack or UnitOrderKind.AttackMove)
                    {
                        engaged = true;
                    }
                }

                var typeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var unit in match.Units.Where(unit => unit.IsAlive))
                {
                    result.UnitTypesSeen.Add(unit.TypeId);
                    typeCounts[unit.TypeId] = typeCounts.TryGetValue(unit.TypeId, out var count) ? count + 1 : 1;
                }

                foreach (var pair in typeCounts)
                {
                    if (!result.UnitTypePeak.TryGetValue(pair.Key, out var peak) || pair.Value > peak)
                    {
                        result.UnitTypePeak[pair.Key] = pair.Value;
                    }
                }

                result.Frames.Add(new PlaytestFrame(
                    match.Tick,
                    match.StoryTick,
                    friendlyAlive,
                    hostileAlive,
                    damage,
                    deaths,
                    engaged,
                    match.StoryDirector.IsSimulationHeld));
            }
        }

        if (activeLock is not null)
        {
            activeLock.EndSimTick = null;
            activeLock.EndStoryTick = null;
        }

        result.StoryCommandsSkipped += Math.Max(0, storyCommands.Count - nextStory);
        return result;
    }

    private static Dictionary<int, int> SnapshotHitPoints(MatchSimulation match)
    {
        var snapshot = new Dictionary<int, int>();
        foreach (var unit in match.Units)
        {
            if (unit.IsAlive)
            {
                snapshot[unit.Id] = unit.Hp;
            }
        }

        foreach (var building in match.Buildings)
        {
            if (building.IsAlive)
            {
                snapshot[building.Id] = building.Hp;
            }
        }

        return snapshot;
    }

    // ---------------------------------------------------------------------
    // Shared playtest payload serialization
    // ---------------------------------------------------------------------

    private Dictionary<string, object?> BuildPlaytestPayload(PlaytestCoreResult result)
    {
        var match = result.Match;
        var document = result.Document;
        var tracker = match.ObjectiveTracker;
        var triggerRuntime = match.TriggerRuntime;
        var executionLog = triggerRuntime?.ExecutionLog ??
                           (IReadOnlyList<MapTriggerExecutionRecord>)Array.Empty<MapTriggerExecutionRecord>();
        var messages = triggerRuntime?.Messages ??
                       (IReadOnlyList<MapTriggerMessage>)Array.Empty<MapTriggerMessage>();
        var pings = triggerRuntime?.Pings ??
                    (IReadOnlyList<MapTriggerPing>)Array.Empty<MapTriggerPing>();
        var variables = MergeVariables(match);
        var observation = match.StoryObservation;
        var resolvedOutcome = tracker?.ResolvedOutcome;

        var payload = new Dictionary<string, object?>
        {
            ["mapId"] = document.Id,
            ["ticksRequested"] = result.TicksRequested,
            ["ticksSimulated"] = match.Tick,
            ["storyTicks"] = match.StoryTick,
            ["difficulty"] = DifficultyToken(result.Options.Difficulty),
            ["outcome"] = OutcomeToken(match.Outcome),
            ["winnerId"] = match.WinnerId,
            ["winnerTeamId"] = match.WinnerTeamId,
            ["triggerOutcomeReason"] = match.TriggerOutcomeReason,
            ["determinismHash"] = match.DeterminismHash(),
            ["players"] = match.Players.Select(player => new Dictionary<string, object?>
            {
                ["id"] = player.Id,
                ["raceId"] = player.RaceId,
                ["startSlot"] = player.StartSlot,
                ["teamId"] = player.TeamId,
                ["loam"] = player.Loam,
                ["lumen"] = player.Lumen
            }).ToArray(),
            ["triggerEvents"] = executionLog.Select(entry => new Dictionary<string, object?>
            {
                ["tick"] = entry.Tick,
                ["triggerId"] = entry.TriggerId,
                ["tasksExecuted"] = entry.TasksExecuted.ToArray()
            }).ToArray(),
            ["messages"] = messages.Select(message => new Dictionary<string, object?>
            {
                ["tick"] = message.Tick,
                ["speaker"] = message.Speaker,
                ["text"] = message.Text,
                ["durationTicks"] = message.DurationTicks
            }).ToArray(),
            ["pings"] = pings.Select(ping => new Dictionary<string, object?>
            {
                ["tick"] = ping.Tick,
                ["x"] = ping.Position.X,
                ["y"] = ping.Position.Y,
                ["pingKind"] = ping.PingKind
            }).ToArray(),
            ["variables"] = variables,
            ["unitSummaries"] = match.Units.Select(unit => new Dictionary<string, object?>
            {
                ["id"] = unit.Id,
                ["ownerId"] = unit.OwnerId,
                ["typeId"] = unit.TypeId,
                ["tag"] = unit.Tag,
                ["displayName"] = unit.DisplayName,
                ["storyRole"] = unit.StoryRole is StoryUnitRole role ? StoryUnitRoleToken(role) : null,
                ["x"] = unit.Body.Position.X,
                ["y"] = unit.Body.Position.Y,
                ["hp"] = unit.Hp,
                ["maxHp"] = unit.MaxHp,
                ["alive"] = unit.IsAlive,
                ["order"] = OrderToken(unit.Order),
                ["scriptedOrderLockUntilTick"] = unit.ScriptedOrderLockUntilTick
            }).ToArray(),
            ["commandsExecuted"] = result.CommandsExecuted,
            ["commandsSkipped"] = result.CommandsSkipped,
            ["commandsSubmitted"] = result.CommandSubmissions.ToArray(),
            ["storyCommandsExecuted"] = result.StoryCommandsExecuted,
            ["storyCommandsSkipped"] = result.StoryCommandsSkipped,
            ["commandsRejected"] = match.RejectedCommands,
            ["acceptedCommands"] = match.AcceptedCommands,
            ["storyEvents"] = result.StoryEvents.Select(SerializeStoryEvent).ToArray(),
            ["dialogueTranscript"] = result.Dialogues.Select(entry => new Dictionary<string, object?>
            {
                ["tick"] = entry.SimTick,
                ["storyTick"] = entry.StoryTick,
                ["speaker"] = entry.Line.Speaker,
                ["portraitOrFlipbookId"] = entry.Line.PortraitOrFlipbookId,
                ["text"] = entry.Line.Text,
                ["durationTicks"] = entry.Line.DurationTicks,
                ["priority"] = entry.Line.Priority
            }).ToArray(),
            ["barkLog"] = result.Barks.Select(entry => new Dictionary<string, object?>
            {
                ["tick"] = entry.SimTick,
                ["storyTick"] = entry.StoryTick,
                ["barkId"] = entry.Bark.BarkId,
                ["speaker"] = entry.Bark.Speaker,
                ["portraitOrFlipbookId"] = entry.Bark.PortraitOrFlipbookId,
                ["text"] = entry.Bark.Text,
                ["startedStoryTick"] = entry.Bark.StartedStoryTick,
                ["expiresStoryTick"] = entry.Bark.ExpiresStoryTick
            }).ToArray(),
            ["objectives"] = tracker is null
                ? Array.Empty<Dictionary<string, object?>>()
                : tracker.Objectives.Select(SerializeObjectiveProgress).ToArray(),
            ["masteryStatus"] = SerializeMasteryStatus(tracker),
            ["activeSequences"] = match.StoryDirector.ActiveSequenceIds.ToArray(),
            ["activeSequenceIds"] = match.StoryDirector.ActiveSequenceIds.ToArray(),
            ["cameraShots"] = BuildCameraShotLog(result.StoryEvents, match),
            ["cameraShotIds"] = BuildCameraShotLog(result.StoryEvents, match)
                .Select(entry => entry is Dictionary<string, object?> record
                    ? record.GetValueOrDefault("shotId")?.ToString()
                    : null)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray(),
            ["choreographyLog"] = result.StoryEvents
                .Where(entry => ChoreographyEventKinds.Contains(entry.Kind))
                .Select(SerializeStoryEvent)
                .ToArray(),
            ["actorOverrides"] = match.StoryDirector.ActorOverrides.Select(overrideEntry => new Dictionary<string, object?>
            {
                ["unitId"] = overrideEntry.UnitId,
                ["forcedFacingDeg"] = overrideEntry.ForcedFacingDeg,
                ["forcedClip"] = overrideEntry.ForcedClip is StoryAnimationClip clip ? AnimationClipToken(clip) : null,
                ["waypointCount"] = overrideEntry.Waypoints?.Count ?? 0,
                ["invulnerable"] = overrideEntry.Invulnerable,
                ["transferToOwnerId"] = overrideEntry.TransferToOwnerId
            }).ToArray(),
            ["terrainMutations"] = match.DynamicWorld.TerrainMutations.Select(mutation => new Dictionary<string, object?>
            {
                ["storyTick"] = mutation.StoryTick,
                ["areaId"] = mutation.AreaId,
                ["to"] = TerrainKindToken(mutation.To),
                ["strandedPolicy"] = StrandedPolicyToken(mutation.StrandedPolicy)
            }).ToArray(),
            ["quietZoneStates"] = observation.QuietZones.Select(SerializeQuietZoneState).ToArray(),
            ["inputLockWindows"] = result.InputLockWindows.Select(window => new Dictionary<string, object?>
            {
                ["startSimTick"] = window.StartSimTick,
                ["startStoryTick"] = window.StartStoryTick,
                ["endSimTick"] = window.EndSimTick,
                ["endStoryTick"] = window.EndStoryTick,
                ["source"] = window.Source,
                ["durationTicks"] = window.EndStoryTick is int endTick
                    ? Math.Max(0, endTick - window.StartStoryTick)
                    : (int?)null
            }).ToArray(),
            ["rosterUnlocks"] = match.StoryDirector.RosterUnlocks.ToArray(),
            ["rosterUnlockIds"] = match.StoryDirector.RosterUnlocks.ToArray(),
            ["rosterUnlockEntries"] = match.StoryDirector.RosterUnlockEntries.Select(entry => new Dictionary<string, object?>
            {
                ["kind"] = entry.Kind,
                ["id"] = entry.Id,
                ["owner"] = entry.Owner,
                ["storyTick"] = entry.StoryTick
            }).ToArray(),
            ["ledgerWrites"] = CollectLedgerWrites(match).Select(write => new Dictionary<string, object?>
            {
                ["flagName"] = write.FlagName,
                ["value"] = write.Value,
                ["storyTick"] = write.StoryTick
            }).ToArray(),
            ["ledgerFlags"] = MergeLedgerFlags(match),
            ["outcomeId"] = resolvedOutcome?.Id,
            ["outcomeName"] = resolvedOutcome?.Name,
            ["resolvedOutcome"] = resolvedOutcome is null ? null : SerializeOutcome(resolvedOutcome)
        };

        if (result.Options.Doctrines is not null)
        {
            payload["doctrines"] = new Dictionary<string, object?>
            {
                ["selected"] = result.Options.Doctrines.SelectedOptionIds?
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .ToDictionary(pair => pair.Key, pair => pair.Value)
                    ?? new Dictionary<string, string>(),
                ["hash"] = CampaignDoctrineModifiers.DeterministicHash(result.Options.Doctrines)
            };
        }

        if (triggerRuntime is not null)
        {
            payload["triggerStates"] = triggerRuntime.States
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new Dictionary<string, object?>
                {
                    ["id"] = pair.Key,
                    ["enabled"] = pair.Value.Enabled,
                    ["executionCount"] = pair.Value.ExecutionCount,
                    ["lastExecutedTick"] = pair.Value.LastExecutedTick,
                    ["cooldownUntilTick"] = pair.Value.CooldownUntilTick
                })
                .ToArray();
        }

        return payload;
    }

    private static readonly HashSet<string> ChoreographyEventKinds = new(StringComparer.Ordinal)
    {
        "UnitFace", "UnitAnimate", "UnitMovePath", "UnitInvulnerable",
        "TransferOwnership", "setAiPaused", "SequenceSkipped"
    };

    private static Dictionary<string, object?> SerializeStoryEvent(StoryEvent storyEvent) => new()
    {
        ["kind"] = storyEvent.Kind,
        ["detail"] = storyEvent.Detail,
        ["storyTick"] = storyEvent.StoryTick,
        ["simTick"] = storyEvent.SimTick,
        ["tick"] = storyEvent.SimTick
    };

    private static Dictionary<string, object?> SerializeObjectiveProgress(StoryObjectiveProgress progress) => new()
    {
        ["id"] = progress.Id,
        ["description"] = progress.Definition.Description,
        ["kind"] = ObjectiveKindToken(progress.Definition.Kind),
        ["primary"] = progress.Definition.Primary,
        ["state"] = ObjectiveStateToken(progress.State),
        ["completed"] = progress.Completed,
        ["failed"] = progress.Failed,
        ["active"] = progress.Active,
        ["locked"] = progress.Locked,
        ["progress"] = progress.Progress,
        ["goal"] = progress.Goal,
        ["status"] = progress.Status,
        ["completedTick"] = progress.CompletedTick,
        ["failedTick"] = progress.FailedTick
    };

    private static Dictionary<string, object?> SerializeMasteryStatus(ObjectiveTracker? tracker)
    {
        if (tracker is null)
        {
            return new Dictionary<string, object?>
            {
                ["ideal"] = false,
                ["unbroken"] = false,
                ["swiftDraft"] = false,
                ["bestTicks"] = null,
                ["parTicks"] = null,
                ["completionTick"] = null
            };
        }

        var mastery = tracker.MasteryStatus;
        return new Dictionary<string, object?>
        {
            ["ideal"] = mastery.Ideal,
            ["unbroken"] = mastery.Unbroken,
            ["swiftDraft"] = mastery.SwiftDraft,
            ["bestTicks"] = mastery.BestTicks,
            ["parTicks"] = tracker.ParTicks,
            ["completionTick"] = tracker.CompletionTick
        };
    }

    private static Dictionary<string, object?> SerializeQuietZoneState(QuietZoneState zone) => new()
    {
        ["id"] = zone.ZoneId,
        ["zoneId"] = zone.ZoneId,
        ["name"] = zone.Definition.Name,
        ["shape"] = zone.Shape == MapAreaShape.Rect ? "rect" : "circle",
        ["enabled"] = zone.Enabled,
        ["currentRadius"] = zone.CurrentRadius,
        ["anchored"] = zone.Anchored,
        ["severity"] = zone.Severity,
        ["isExpanding"] = zone.IsExpanding,
        ["effect"] = QuietZoneEffectToken(zone.Effect),
        ["center"] = PointArray(zone.Center),
        ["min"] = PointArray(zone.Min),
        ["max"] = PointArray(zone.Max),
        ["targetPoint"] = PointArray(zone.TargetPoint)
    };

    private static object[] BuildCameraShotLog(IReadOnlyList<StoryEvent> events, MatchSimulation match)
    {
        var log = new List<Dictionary<string, object?>>();
        var active = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var entry in events)
        {
            if (entry.Kind == "CameraShotStarted")
            {
                var shotId = entry.Detail ?? string.Empty;
                active[shotId] = log.Count;
                log.Add(new Dictionary<string, object?>
                {
                    ["shotId"] = shotId,
                    ["event"] = "started",
                    ["tick"] = entry.SimTick,
                    ["storyTick"] = entry.StoryTick,
                    ["startedSimTick"] = entry.SimTick,
                    ["startedStoryTick"] = entry.StoryTick,
                    ["endedSimTick"] = null,
                    ["endedStoryTick"] = null
                });
            }
            else if (entry.Kind == "CameraShotEnded")
            {
                var shotId = entry.Detail ?? string.Empty;
                if (shotId.Length > 0 && active.TryGetValue(shotId, out var index))
                {
                    var record = log[index];
                    record["endedSimTick"] = entry.SimTick;
                    record["endedStoryTick"] = entry.StoryTick;
                    record["durationTicks"] = entry.StoryTick - (int)record["startedStoryTick"]!;
                    active.Remove(shotId);
                }
                else
                {
                    log.Add(new Dictionary<string, object?>
                    {
                        ["shotId"] = shotId,
                        ["event"] = "ended",
                        ["tick"] = entry.SimTick,
                        ["storyTick"] = entry.StoryTick,
                        ["startedSimTick"] = null,
                        ["startedStoryTick"] = null,
                        ["endedSimTick"] = entry.SimTick,
                        ["endedStoryTick"] = entry.StoryTick
                    });
                }
            }
        }

        if (match.StoryDirector.ActiveCameraShotId is string currentId && !string.IsNullOrWhiteSpace(currentId))
        {
            if (!active.ContainsKey(currentId))
            {
                log.Add(new Dictionary<string, object?>
                {
                    ["shotId"] = currentId,
                    ["event"] = "active",
                    ["tick"] = match.Tick,
                    ["storyTick"] = match.StoryTick,
                    ["startedSimTick"] = null,
                    ["startedStoryTick"] = null,
                    ["active"] = true
                });
            }
        }

        return log.Cast<object>().ToArray();
    }

    private static IReadOnlyList<StoryLedgerWrite> CollectLedgerWrites(MatchSimulation match)
    {
        var writes = new List<StoryLedgerWrite>();
        writes.AddRange(match.StoryDirector.LedgerWrites);
        if (match.ObjectiveTracker is not null)
        {
            writes.AddRange(match.ObjectiveTracker.LedgerWrites);
        }

        return writes
            .OrderBy(write => write.StoryTick)
            .ThenBy(write => write.FlagName, StringComparer.Ordinal)
            .ToArray();
    }

    private static Dictionary<string, int> MergeVariables(MatchSimulation match)
    {
        var merged = new SortedDictionary<string, int>(StringComparer.Ordinal);
        if (match.TriggerRuntime?.Variables is { } triggerVariables)
        {
            foreach (var pair in triggerVariables)
            {
                merged[pair.Key] = pair.Value;
            }
        }

        foreach (var pair in match.StoryDirector.Variables)
        {
            merged[pair.Key] = pair.Value;
        }

        if (match.ObjectiveTracker is not null)
        {
            foreach (var pair in match.ObjectiveTracker.Variables)
            {
                merged[pair.Key] = pair.Value;
            }
        }

        return new Dictionary<string, int>(merged, StringComparer.Ordinal);
    }

    private static Dictionary<string, int> MergeLedgerFlags(MatchSimulation match)
    {
        var merged = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var pair in match.LedgerFlags)
        {
            merged[pair.Key] = pair.Value;
        }

        return new Dictionary<string, int>(merged, StringComparer.Ordinal);
    }
}
