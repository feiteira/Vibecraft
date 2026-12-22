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

        var ticks = Math.Clamp(args.GetInt("ticks", 200), 1, 4000);
        var scenario = document.ToScenario(relaxEmptyStartNodeChecks: false);
        var options = new PlaytestCoreOptions
        {
            Ticks = ticks,
            Difficulty = ParseOptionalDifficulty(args, "difficulty", CampaignDifficulty.Standard) ?? CampaignDifficulty.Standard,
            LedgerFlags = ParseLedgerFlagsField(args),
            Doctrines = ParseDoctrinesField(args, _session.CampaignManifest),
            Commands = ParsePlaytestCommands(args, scenario, ticks),
            StoryCommands = ParseStoryCommands(args),
            ChoicePlan = ParseChoicePlan(args, "choices", "choicePlan", "storyChoices"),
            CaptureTelemetry = args.GetBool("telemetry", false),
            Scenario = scenario
        };
        var result = RunPlaytestCore(document, options);
        return BuildPlaytestPayload(result);
    }

    private MovementSettings LoadMovementSettings()
    {
        var path = Path.Combine(_dataRoot, "movement", "crowd_settings.json");
        return File.Exists(path) ? MovementSettings.LoadFromFile(path) : new MovementSettings();
    }

    private List<PlayerSetup> BuildPlaytestPlayers(
        MapDocument document,
        MatchScenario scenario,
        bool noStarts)
    {
        var setups = new List<PlayerSetup>();
        var slotDefinitions = document.PlayerSlots
            .GroupBy(slot => slot.Slot)
            .ToDictionary(group => group.Key, group => group.First());
        var slotIds = new List<int>();
        if (scenario.Starts.Count > 0)
        {
            slotIds.AddRange(scenario.Starts.OrderBy(start => start.Slot).Select(start => start.Slot));
        }
        else
        {
            var discovered = new HashSet<int>();
            foreach (var slot in document.PlayerSlots)
            {
                discovered.Add(slot.Slot);
            }

            foreach (var unit in document.PreplacedUnits)
            {
                discovered.Add(unit.OwnerSlot);
            }

            foreach (var building in document.PreplacedBuildings)
            {
                discovered.Add(building.OwnerSlot);
            }

            if (discovered.Count == 0)
            {
                discovered.Add(0);
            }

            slotIds.AddRange(discovered.OrderBy(slot => slot));
        }

        var storyResources = document.Story?.StartingResources;
        foreach (var slot in slotIds)
        {
            slotDefinitions.TryGetValue(slot, out var slotDefinition);
            var race = ResolvePlaytestRace(document, slot, slotDefinition);
            if (!_catalog.Races.ContainsKey(race))
            {
                throw new McpToolException(
                    $"Start slot {slot} uses unknown race '{race}'. Configure a valid defaultRace with configure_players.");
            }

            var hasStart = scenario.Starts.Any(start => start.Slot == slot);
            var startingLoam = slotDefinition?.StartingLoam;
            var startingLumen = slotDefinition?.StartingLumen;
            if (storyResources is not null)
            {
                if (startingLoam is null && slotDefinition is null)
                {
                    startingLoam = storyResources.Loam;
                }
                else if (startingLoam is null && slot == 0)
                {
                    startingLoam = storyResources.Loam;
                }

                if (startingLumen is null && slotDefinition is null)
                {
                    startingLumen = storyResources.Lumen;
                }
                else if (startingLumen is null && slot == 0)
                {
                    startingLumen = storyResources.Lumen;
                }
            }

            var spawnHq = slotDefinition?.SpawnDefaultHeadquarters ?? true;
            if (!hasStart || noStarts)
            {
                spawnHq = false;
            }

            setups.Add(new PlayerSetup(
                PlayerId: slot,
                RaceId: race,
                StartSlot: slot,
                TeamId: slotDefinition?.TeamId ?? slot,
                StartingUnits: null,
                StartingLoam: startingLoam,
                StartingLumen: startingLumen,
                SpawnDefaultHeadquarters: spawnHq));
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
