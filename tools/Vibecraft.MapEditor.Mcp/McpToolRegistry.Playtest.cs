using System.Text.Json;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;

namespace Vibecraft.MapEditor.Mcp;

public sealed partial class McpToolRegistry
{
    private sealed record PlaytestCommand(
        int Tick,
        int PlayerId,
        string Kind,
        string? UnitTag,
        string? SourceAreaId,
        int[]? UnitIds,
        Vec2 Target);

    // ---------------------------------------------------------------------
    // Deterministic headless playtest
    // ---------------------------------------------------------------------

    private object SimulatePlaytest(ToolArgs args)
    {
        var document = _session.Document;
        if (document.Starts.Count == 0)
        {
            throw new McpToolException(
                "simulate_playtest requires at least one start location; add one with upsert_start or stamp_base.");
        }

        if (document.Nodes.Count == 0)
        {
            throw new McpToolException(
                "simulate_playtest requires at least one resource node; add one with stamp_base or upsert_resource_node.");
        }

        var ticks = Math.Clamp(args.GetInt("ticks", 200), 1, 2000);
        var scenario = document.ToScenario(relaxEmptyStartNodeChecks: false);
        var players = BuildPlaytestPlayers(document, scenario);
        var commands = ParsePlaytestCommands(args, scenario, ticks);
        var settings = LoadMovementSettings();
        var match = new MatchSimulation(
            _catalog,
            scenario,
            players,
            _movementTable,
            settings);

        var executedCommands = 0;
        var skippedCommands = 0;
        var ordersSnapshot = new List<Dictionary<string, object?>>();
        var nextCommand = 0;
        for (var step = 0; step < ticks; step++)
        {
            if (match.Outcome != MatchOutcome.Ongoing)
            {
                break;
            }

            var currentTick = match.Tick;
            while (nextCommand < commands.Count && commands[nextCommand].Tick <= currentTick)
            {
                var command = commands[nextCommand++];
                if (command.Tick < currentTick)
                {
                    // Commands for ticks already simulated can no longer be delivered.
                    skippedCommands++;
                    continue;
                }

                var selected = ResolvePlaytestUnits(match, scenario, command);
                if (selected.Count == 0)
                {
                    skippedCommands++;
                    continue;
                }

                PlayerCommand request = command.Kind == "attack_move"
                    ? new AttackMoveCommand(command.PlayerId, selected, command.Target)
                    : new MoveUnitsCommand(command.PlayerId, selected, command.Target);
                match.Submit(request);
                ordersSnapshot.Add(new Dictionary<string, object?>
                {
                    ["tick"] = currentTick,
                    ["playerId"] = command.PlayerId,
                    ["kind"] = command.Kind,
                    ["unitIds"] = selected.ToArray(),
                    ["targetX"] = command.Target.X,
                    ["targetY"] = command.Target.Y
                });
                executedCommands++;
            }

            match.Step();
        }

        var triggerRuntime = match.TriggerRuntime;
        var executionLog = triggerRuntime?.ExecutionLog ??
                           (IReadOnlyList<MapTriggerExecutionRecord>)Array.Empty<MapTriggerExecutionRecord>();
        var messages = triggerRuntime?.Messages ??
                       (IReadOnlyList<MapTriggerMessage>)Array.Empty<MapTriggerMessage>();
        var pings = triggerRuntime?.Pings ??
                    (IReadOnlyList<MapTriggerPing>)Array.Empty<MapTriggerPing>();
        var variables = triggerRuntime?.Variables ?? new Dictionary<string, int>();

        var result = new Dictionary<string, object?>
        {
            ["mapId"] = document.Id,
            ["ticksRequested"] = ticks,
            ["ticksSimulated"] = match.Tick,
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
            ["variables"] = variables
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value),
            ["unitSummaries"] = match.Units.Select(unit => new Dictionary<string, object?>
            {
                ["id"] = unit.Id,
                ["ownerId"] = unit.OwnerId,
                ["typeId"] = unit.TypeId,
                ["tag"] = unit.Tag,
                ["x"] = unit.Body.Position.X,
                ["y"] = unit.Body.Position.Y,
                ["hp"] = unit.Hp,
                ["maxHp"] = unit.MaxHp,
                ["alive"] = unit.IsAlive,
                ["order"] = OrderToken(unit.Order),
                ["scriptedOrderLockUntilTick"] = unit.ScriptedOrderLockUntilTick
            }).ToArray(),
            ["commandsExecuted"] = executedCommands,
            ["commandsSkipped"] = skippedCommands,
            ["commandsSubmitted"] = ordersSnapshot.ToArray()
        };

        if (triggerRuntime is not null)
        {
            result["triggerStates"] = triggerRuntime.States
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

        return result;
    }

    private MovementSettings LoadMovementSettings()
    {
        var path = Path.Combine(_dataRoot, "movement", "crowd_settings.json");
        return File.Exists(path) ? MovementSettings.LoadFromFile(path) : new MovementSettings();
    }

    private List<PlayerSetup> BuildPlaytestPlayers(MapDocument document, MatchScenario scenario)
    {
        var setups = new List<PlayerSetup>();
        var slotDefinitions = document.PlayerSlots
            .GroupBy(slot => slot.Slot)
            .ToDictionary(group => group.Key, group => group.First());
        foreach (var start in scenario.Starts.OrderBy(start => start.Slot))
        {
            slotDefinitions.TryGetValue(start.Slot, out var slotDefinition);
            var race = ResolvePlaytestRace(document, start.Slot, slotDefinition);
            if (!_catalog.Races.ContainsKey(race))
            {
                throw new McpToolException(
                    $"Start slot {start.Slot} uses unknown race '{race}'. Configure a valid defaultRace with configure_players.");
            }

            setups.Add(new PlayerSetup(
                PlayerId: start.Slot,
                RaceId: race,
                StartSlot: start.Slot,
                TeamId: slotDefinition?.TeamId ?? start.Slot,
                StartingUnits: null,
                StartingLoam: slotDefinition?.StartingLoam,
                StartingLumen: slotDefinition?.StartingLumen,
                SpawnDefaultHeadquarters: slotDefinition?.SpawnDefaultHeadquarters ?? true));
        }

        return setups;
    }

    private string ResolvePlaytestRace(
        MapDocument document,
        int slot,
        ScenarioPlayerSlotDefinition? slotDefinition)
    {
        if (!string.IsNullOrWhiteSpace(slotDefinition?.DefaultRace))
        {
            return slotDefinition!.DefaultRace!;
        }

        foreach (var unit in document.PreplacedUnits)
        {
            if (unit.OwnerSlot == slot && _catalog.Units.TryGetValue(unit.UnitTypeId, out var definition))
            {
                return definition.RaceId;
            }
        }

        foreach (var building in document.PreplacedBuildings)
        {
            if (building.OwnerSlot == slot && _catalog.Buildings.TryGetValue(building.BuildingTypeId, out var definition))
            {
                return definition.RaceId;
            }
        }

        return "earthans";
    }

    private static List<PlaytestCommand> ParsePlaytestCommands(
        ToolArgs args,
        MatchScenario scenario,
        int ticks)
    {
        var commands = new List<PlaytestCommand>();
        var elements = args.GetOptionalArray("commands");
        if (elements is null)
        {
            return commands;
        }

        var areasById = scenario.Areas.ToDictionary(area => area.Id, StringComparer.Ordinal);
        var index = 0;
        foreach (var element in elements)
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException($"commands[{index}] must be a JSON object.");
            }

            var commandArgs = new ToolArgs(element);
            var tick = commandArgs.GetInt("tick", 0);
            if (tick < 0)
            {
                throw new McpToolException($"commands[{index}].tick must be non-negative.");
            }

            var playerId = commandArgs.GetInt("playerId", 0);
            if (playerId < 0)
            {
                throw new McpToolException($"commands[{index}].playerId must be non-negative.");
            }

            var kindToken = (commandArgs.GetString("kind") ?? "move").Trim().ToLowerInvariant();
            var kind = kindToken switch
            {
                "move" or "move_units" or "moveunits" => "move",
                "attack_move" or "attackmove" or "attack-move" => "attack_move",
                _ => throw new McpToolException(
                    $"commands[{index}].kind must be 'move' or 'attack_move', got '{kindToken}'.")
            };

            var unitTag = commandArgs.GetString("unitTag");
            var sourceAreaId = commandArgs.GetString("sourceAreaId");
            if (!string.IsNullOrWhiteSpace(sourceAreaId) && !areasById.ContainsKey(sourceAreaId!))
            {
                throw new McpToolException(
                    $"commands[{index}].sourceAreaId references unknown area '{sourceAreaId}'.");
            }

            int[]? unitIds = null;
            var idElements = commandArgs.GetOptionalArray("unitIds");
            if (idElements is not null)
            {
                unitIds = idElements
                    .Select(id => ParseUnitId(id, index))
                    .ToArray();
            }

            Vec2 target;
            var targetAreaId = commandArgs.GetString("targetAreaId");
            if (!string.IsNullOrWhiteSpace(targetAreaId))
            {
                if (!areasById.TryGetValue(targetAreaId!, out var area))
                {
                    throw new McpToolException(
                        $"commands[{index}].targetAreaId references unknown area '{targetAreaId}'.");
                }

                target = area.TargetPoint;
            }
            else if (commandArgs.GetPosition("target") is Vec2 positionTarget)
            {
                target = positionTarget;
            }
            else
            {
                target = commandArgs.RequireXY("targetX", "targetY");
            }

            commands.Add(new PlaytestCommand(
                tick,
                playerId,
                kind,
                unitTag,
                sourceAreaId,
                unitIds,
                target));
            index++;
        }

        return commands
            .OrderBy(command => command.Tick)
            .ToList();
    }

    private static int ParseUnitId(JsonElement element, int commandIndex)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var id) && id >= 0)
        {
            return id;
        }

        throw new McpToolException($"commands[{commandIndex}].unitIds must contain non-negative integers.");
    }

    private static List<int> ResolvePlaytestUnits(
        MatchSimulation match,
        MatchScenario scenario,
        PlaytestCommand command)
    {
        MapAreaDefinition? sourceArea = null;
        if (!string.IsNullOrWhiteSpace(command.SourceAreaId))
        {
            sourceArea = scenario.Areas.First(area => area.Id == command.SourceAreaId);
        }

        var explicitIds = command.UnitIds is null
            ? null
            : command.UnitIds.ToHashSet();

        var selected = new List<int>();
        foreach (var unit in match.Units)
        {
            if (!unit.IsAlive || unit.OwnerId != command.PlayerId)
            {
                continue;
            }

            if (explicitIds is not null && !explicitIds.Contains(unit.Id))
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(command.UnitTag) &&
                !string.Equals(unit.Tag, command.UnitTag, StringComparison.Ordinal))
            {
                continue;
            }

            if (sourceArea is not null && !sourceArea.Contains(unit.Body.Position))
            {
                continue;
            }

            selected.Add(unit.Id);
        }

        return selected;
    }

    private static string OutcomeToken(MatchOutcome outcome) => outcome switch
    {
        MatchOutcome.Winner => "winner",
        MatchOutcome.Draw => "draw",
        _ => "ongoing"
    };

    private static string OrderToken(UnitOrderKind order) => order switch
    {
        UnitOrderKind.Idle => "idle",
        UnitOrderKind.Move => "move",
        UnitOrderKind.Gather => "gather",
        UnitOrderKind.Build => "build",
        UnitOrderKind.Attack => "attack",
        UnitOrderKind.AttackMove => "attack_move",
        UnitOrderKind.Hold => "hold",
        UnitOrderKind.Patrol => "patrol",
        UnitOrderKind.Morph => "morph",
        UnitOrderKind.Integrate => "integrate",
        UnitOrderKind.Channel => "channel",
        _ => "idle"
    };
}
