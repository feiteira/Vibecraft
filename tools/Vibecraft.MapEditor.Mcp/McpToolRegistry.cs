using System.Text.Json;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.MapEditor.Mcp;

public sealed record McpToolDefinition(string Name, string Description, object InputSchema);

public sealed record McpResourceDefinition(
    string Uri,
    string Name,
    string Description,
    string MimeType = "application/json");

public sealed record McpPromptArgument(string Name, string Description, bool Required = false);

public sealed record McpPromptDefinition(string Name, string Description, IReadOnlyList<McpPromptArgument> Arguments);

/// <summary>
/// Complete MCP tool, resource and prompt surface for the headless Vibecraft
/// map editor. All editing operations delegate to <see cref="MapEditorSession"/>
/// so undo/redo, symmetry and validation match the in-game editor exactly.
/// </summary>
public sealed partial class McpToolRegistry
{
    private readonly MapEditorSession _session;
    private readonly string _dataRoot;
    private readonly string _customMapsDir;
    private readonly MatchCatalog _catalog;
    private readonly MovementTable _movementTable;
    private readonly BridgeClient _bridge;
    private readonly HashSet<string> _toolNames;
    private readonly List<McpToolDefinition> _toolDefinitions;
    private readonly List<McpResourceDefinition> _resourceDefinitions;
    private readonly List<McpPromptDefinition> _promptDefinitions;

    public McpToolRegistry(
        string dataRoot,
        string? customMapsDir = null,
        BridgeClient? bridge = null,
        MapEditorSession? session = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        _dataRoot = Path.GetFullPath(dataRoot);
        _customMapsDir = ResolveCustomMapsDir(_dataRoot, customMapsDir);
        _session = session ?? new MapEditorSession();
        _bridge = bridge ?? new BridgeClient();
        _catalog = MatchCatalog.LoadFromDataRoot(_dataRoot);
        _movementTable = MovementTable.LoadFromFile(Path.Combine(_dataRoot, "terrain", "movement_classes.json"));
        _toolDefinitions = BuildToolDefinitions();
        _toolNames = _toolDefinitions.Select(tool => tool.Name).ToHashSet(StringComparer.Ordinal);
        _resourceDefinitions = BuildResourceDefinitions();
        _promptDefinitions = BuildPromptDefinitions();
    }

    public MapEditorSession Session => _session;

    public string DataRoot => _dataRoot;

    public string CustomMapsDir => _customMapsDir;

    public BridgeClient Bridge => _bridge;

    public IReadOnlyList<McpToolDefinition> ToolDefinitions => _toolDefinitions;

    public IReadOnlyList<McpResourceDefinition> ResourceDefinitions => _resourceDefinitions;

    public IReadOnlyList<McpPromptDefinition> PromptDefinitions => _promptDefinitions;

    public McpToolCallResult CallTool(string name, JsonElement? arguments)
    {
        if (!_toolNames.Contains(name))
        {
            throw new JsonRpcException(-32602, $"Unknown tool '{name}'.");
        }

        try
        {
            if (string.Equals(name, "bridge_control", StringComparison.Ordinal))
            {
                return Ok(HandleBridgeControl(new ToolArgs(arguments)));
            }

            if (string.Equals(name, "capture_shot_preview", StringComparison.Ordinal))
            {
                return Ok(HandleCaptureShotPreview(new ToolArgs(arguments)));
            }

            if (_bridge.IsConnected)
            {
                var forwarded = _bridge.ForwardToolCall(name, arguments);
                if (forwarded is not null)
                {
                    return forwarded;
                }
            }

            return Ok(ExecuteLocalTool(name, new ToolArgs(arguments)));
        }
        catch (JsonRpcException)
        {
            throw;
        }
        catch (McpToolException exception)
        {
            return Error(exception.Message);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException
                                              or InvalidOperationException or KeyNotFoundException
                                              or IOException or JsonException or NotImplementedException)
        {
            return Error(exception.Message);
        }
    }

    public (string MimeType, string Text) ReadResource(string uri)
    {
        if (_bridge.IsConnected && uri is "vibecraft://map/current" or "vibecraft://map/validation")
        {
            var toolName = uri == "vibecraft://map/current" ? "get_map_summary" : "validate_map";
            var forwarded = _bridge.ForwardToolCall(toolName, null);
            if (forwarded is not null)
            {
                return ("application/json", forwarded.Text);
            }
        }

        object payload;
        switch (uri)
        {
            case "vibecraft://catalog/summary":
                payload = BuildCatalogSummary();
                break;
            case "vibecraft://maps/list":
                payload = ListMapsPayload(null);
                break;
            case "vibecraft://map/current":
                payload = BuildMapSummary(includeAscii: false);
                break;
            case "vibecraft://map/validation":
                payload = BuildValidationPayload(_session.Validate(_catalog, _movementTable));
                break;
            default:
                throw new McpToolException($"Unknown resource URI '{uri}'.");
        }

        return ("application/json", JsonSerializer.Serialize(payload, McpJson.Options));
    }

    public object GetPrompt(string name, JsonElement? arguments)
    {
        var args = new ToolArgs(arguments);
        switch (name)
        {
            case "create_competitive_map":
                return BuildCompetitiveMapPrompt(args);
            case "create_trigger_ambush_scenario":
                return BuildAmbushPrompt(args);
            default:
                throw new JsonRpcException(-32602, $"Unknown prompt '{name}'.");
        }
    }

    private static McpToolCallResult Ok(object? result) =>
        new(false, JsonSerializer.Serialize(result ?? new Dictionary<string, object?>(), McpJson.Options));

    private static McpToolCallResult Error(string message) =>
        new(true, JsonSerializer.Serialize(
            new Dictionary<string, object?> { ["ok"] = false, ["error"] = message },
            McpJson.Options));

    private static string ResolveCustomMapsDir(string dataRoot, string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var env = Environment.GetEnvironmentVariable("VIBECRAFT_CUSTOM_MAPS_DIR");
        if (!string.IsNullOrWhiteSpace(env))
        {
            return Path.GetFullPath(env);
        }

        return Path.GetFullPath(Path.Combine(dataRoot, "maps", "custom"));
    }

    private List<McpResourceDefinition> BuildResourceDefinitions() => new()
    {
        new McpResourceDefinition(
            "vibecraft://catalog/summary",
            "Catalog Summary",
            "Races, unit and building ids, biomes, condition/task kinds and owner tokens."),
        new McpResourceDefinition(
            "vibecraft://maps/list",
            "Map List",
            "All discovered skirmish, campaign, co-op and custom maps."),
        new McpResourceDefinition(
            "vibecraft://map/current",
            "Current Map",
            "Summary of the map currently loaded in the MCP editor session."),
        new McpResourceDefinition(
            "vibecraft://map/validation",
            "Current Map Validation",
            "Structured validation report for the current map.")
    };

    private List<McpPromptDefinition> BuildPromptDefinitions() => new()
    {
        new McpPromptDefinition(
            "create_competitive_map",
            "Guided recipe for authoring and validating a symmetric competitive skirmish map.",
            new[]
            {
                new McpPromptArgument("mapId", "Map id to create (default: new_arena)."),
                new McpPromptArgument("biome", "Biome id (default: hearthline_meadow)."),
                new McpPromptArgument("width", "Map width in cells (default: 48)."),
                new McpPromptArgument("height", "Map height in cells (default: 48).")
            }),
        new McpPromptDefinition(
            "create_trigger_ambush_scenario",
            "Guided recipe for a pre-placed ambush scenario: a unit enters Area X and enemy units in Area Y attack-move to Area Z.",
            new[]
            {
                new McpPromptArgument("mapId", "Map id to create (default: ambush_crossing)."),
                new McpPromptArgument("ticks", "Playtest duration in ticks (default: 600).")
            })
    };

    private Dictionary<string, object?> BuildCompetitiveMapPrompt(ToolArgs args)
    {
        var mapId = args.GetString("mapId") ?? "new_arena";
        var biome = args.GetString("biome") ?? "hearthline_meadow";
        var width = args.GetInt("width", 48);
        var height = args.GetInt("height", 48);
        var text =
            $"Create a symmetric competitive skirmish map '{mapId}' ({width}x{height}, biome '{biome}').\n" +
            "1. Call new_map with symmetry='rotational_180' (square maps) or 'mirror_x'.\n" +
            "2. Shape terrain with paint_terrain (shapes: cells, rect, circle, line) and paint_elevation; " +
            "keep the two halves mirrored so symmetry validation passes.\n" +
            "3. Call stamp_base twice at mirrored positions with isMainBase=true, symmetric arc angles " +
            "(for example 0 and 180 degrees), addStartSlot=true, and symmetry=true.\n" +
            "4. Call set_biome_and_metadata with layout='competitive' over metadata.symmetry.\n" +
            "5. Call validate_map and fix every error before simulate_playtest and save_map.";
        return PromptPayload("Create a symmetric competitive skirmish map", text);
    }

    private Dictionary<string, object?> BuildAmbushPrompt(ToolArgs args)
    {
        var mapId = args.GetString("mapId") ?? "ambush_crossing";
        var ticks = Math.Clamp(args.GetInt("ticks", 600), 1, 2000);
        var text =
            $"Create and verify a trigger-driven ambush scenario '{mapId}'.\n" +
            "1. Call new_map { id: \"" + mapId + "\", name: \"Ambush Crossing\", width: 40, height: 20, " +
            "biome: \"hearthline_meadow\" }.\n" +
            "2. Call stamp_base twice (for example at x=6,y=10 and x=33,y=10 with arcAngleDeg 0 and 180, " +
            "isMainBase=true, addStartSlot=true) to create two valid bases and start slots.\n" +
            "3. Call configure_players with slot 0 controller='human' and slot 1 controller='scripted' " +
            "(defaultRace='earthans', spawnDefaultHeadquarters=false for pure ambush scenarios).\n" +
            "4. Call upsert_area for area_x (circle at 7,10 r=1.5), area_y (circle at 16,4 r=2.5) and " +
            "area_z (circle at 16,16 r=2.5).\n" +
            "5. Call place_unit for player 0 scout ('earthans.artisan', x=3, y=10, tag='scout') and two enemy " +
            "ambush units ('earthans.banner_guard', ownerSlot=1, tag='ridge_ambush', initialOrder='hold') in area_y.\n" +
            "6. Call upsert_trigger with condition unit_in_area owner='player' areaId='area_x' count>=1, " +
            "and tasks show_message, ping_minimap (area_y) and order_units_attack_move owner='enemy' " +
            "sourceAreaId='area_y' targetAreaId='area_z' lockTicks=300.\n" +
            $"7. Call validate_map, then simulate_playtest with ticks={ticks} and a move command at tick 0 " +
            "for the scout into area_x; assert the trigger fires and the ridge_ambush units approach area_z.\n" +
            "8. Call save_map with asCustomId or path.";
        return PromptPayload("Create a trigger-driven ambush scenario", text);
    }

    private static Dictionary<string, object?> PromptPayload(string description, string text) => new()
    {
        ["description"] = description,
        ["messages"] = new[]
        {
            new Dictionary<string, object?>
            {
                ["role"] = "user",
                ["content"] = new Dictionary<string, object?>
                {
                    ["type"] = "text",
                    ["text"] = text
                }
            }
        }
    };

    // ---------------------------------------------------------------------
    // Tool definitions (64 named tools: 33 legacy + 26 Tier 1 Story Architect
    // CRUD/campaign tools + 5 Tier 2 AI-native diagnostics)
    // ---------------------------------------------------------------------

    private static Dictionary<string, object?> Schema(Dictionary<string, object?> properties, params string[] required)
    {
        var schema = new Dictionary<string, object?>
        {
            ["type"] = "object",
            ["properties"] = properties
        };
        if (required.Length > 0)
        {
            schema["required"] = required;
        }

        return schema;
    }

    private static Dictionary<string, object?> Str(string description) =>
        new() { ["type"] = "string", ["description"] = description };

    private static Dictionary<string, object?> Int(string description) =>
        new() { ["type"] = "integer", ["description"] = description };

    private static Dictionary<string, object?> Num(string description) =>
        new() { ["type"] = "number", ["description"] = description };

    private static Dictionary<string, object?> Bool(string description) =>
        new() { ["type"] = "boolean", ["description"] = description };

    private static Dictionary<string, object?> EnumSchema(string description, params string[] values) =>
        new() { ["type"] = "string", ["description"] = description, ["enum"] = values };

    private static Dictionary<string, object?> Arr(string description, Dictionary<string, object?> items) =>
        new() { ["type"] = "array", ["description"] = description, ["items"] = items };

    private static Dictionary<string, object?> Obj(
        string description,
        Dictionary<string, object?> properties,
        params string[] required) =>
        Schema(new Dictionary<string, object?> { ["_description"] = description }
            .Concat(properties.ToDictionary(kv => kv.Key, kv => kv.Value))
            .Where(kv => kv.Key != "_description")
            .ToDictionary(kv => kv.Key, kv => kv.Value), required);

    private static Dictionary<string, object?> Position(string description) => new()
    {
        ["description"] = description,
        ["oneOf"] = new object[]
        {
            new Dictionary<string, object?>
            {
                ["type"] = "array",
                ["items"] = new Dictionary<string, object?> { ["type"] = "number" },
                ["minItems"] = 2,
                ["maxItems"] = 2
            },
            new Dictionary<string, object?>
            {
                ["type"] = "object",
                ["properties"] = new Dictionary<string, object?>
                {
                    ["x"] = Num("X coordinate in world units"),
                    ["y"] = Num("Y coordinate in world units")
                },
                ["required"] = new[] { "x", "y" }
            }
        }
    };

    private static List<McpToolDefinition> BuildToolDefinitions()
    {
        var terrainKinds = new[] { "land", "shallow_water", "deep_water", "bridge", "cliff" };
        var elevOps = new[] { "set_tier", "raise", "lower", "set_ramp", "clear_ramp" };
        var shapes = new[] { "cells", "rect", "circle", "line" };
        var symmetries = new[] { "none", "rotational_180", "rotational_90", "mirror_x", "mirror_y" };

        var tools = new List<McpToolDefinition>
        {
            new(
                "list_maps",
                "List discovered skirmish, campaign, co-op and custom maps, optionally filtered by category.",
                Schema(new Dictionary<string, object?>
                {
                    ["category"] = EnumSchema("Map category filter.", "all", "skirmish", "campaign", "coop", "custom")
                })),
            new(
                "new_map",
                "Create a new blank editable map and reset the editor session history.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique map id."),
                    ["name"] = Str("Display name."),
                    ["width"] = Int("Map width in cells."),
                    ["height"] = Int("Map height in cells."),
                    ["biome"] = Str("Biome id; defaults to hearthline_meadow."),
                    ["symmetry"] = EnumSchema("Brush symmetry mode.", symmetries)
                }, "id", "name", "width", "height")),
            new(
                "open_map",
                "Open an existing built-in or custom map by catalog id or file path (supports v2 and legacy v1).",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Catalog map id, for example hearthline_crossing."),
                    ["path"] = Str("Direct path to a v2 or legacy v1 map JSON file.")
                })),
            new(
                "save_map",
                "Save the current map to a path or into the custom maps directory, returning the validation summary.",
                Schema(new Dictionary<string, object?>
                {
                    ["path"] = Str("Destination file path for save-as."),
                    ["asCustomId"] = Str("Save into the custom maps directory as <asCustomId>.vcmap.json."),
                    ["overwrite"] = Bool("Allow overwriting an existing file other than the current source path.")
                })),
            new(
                "get_map_summary",
                "Return map metadata, counts, players, starts, nodes, areas and triggers with optional ASCII grids.",
                Schema(new Dictionary<string, object?>
                {
                    ["includeAscii"] = Bool("Include full ASCII terrain and elevation grids.")
                })),
            new(
                "undo",
                "Undo one or more editor mutations.",
                Schema(new Dictionary<string, object?>
                {
                    ["steps"] = Int("Number of undo steps (default 1).")
                })),
            new(
                "redo",
                "Redo one or more previously undone editor mutations.",
                Schema(new Dictionary<string, object?>
                {
                    ["steps"] = Int("Number of redo steps (default 1).")
                })),
            new(
                "get_terrain_region",
                "Read an ASCII terrain and elevation slice for a rectangular sub-region of the map.",
                Schema(new Dictionary<string, object?>
                {
                    ["x"] = Int("Left cell column."),
                    ["y"] = Int("Top cell row."),
                    ["width"] = Int("Region width in cells."),
                    ["height"] = Int("Region height in cells.")
                }, "x", "y", "width", "height")),
            new(
                "paint_terrain",
                "Paint terrain cells via cells, rect, circle (brush) or line stroke with optional symmetry.",
                Schema(new Dictionary<string, object?>
                {
                    ["kind"] = EnumSchema("Terrain kind to paint.", terrainKinds),
                    ["shape"] = EnumSchema("Shape selector: cells, rect, circle or line.", shapes),
                    ["cells"] = Arr("Cell coordinates for shape=cells.", Position("Cell [x,y]")),
                    ["minX"] = Int("Rect min X."),
                    ["minY"] = Int("Rect min Y."),
                    ["maxX"] = Int("Rect max X."),
                    ["maxY"] = Int("Rect max Y."),
                    ["cx"] = Int("Circle/brush center cell X."),
                    ["cy"] = Int("Circle/brush center cell Y."),
                    ["radius"] = Int("Circle/brush radius in cells."),
                    ["points"] = Arr("Polyline cell points for shape=line.", Position("Point [x,y]")),
                    ["from"] = Position("Line start cell (alternative to points)."),
                    ["to"] = Position("Line end cell (alternative to points)."),
                    ["brushRadius"] = Int("Line stroke brush radius (default 0)."),
                    ["symmetry"] = Bool("Apply the active map symmetry mode (default true).")
                }, "kind")),
            new(
                "paint_elevation",
                "Edit elevation tiers and ramps on land cells with optional symmetry.",
                Schema(new Dictionary<string, object?>
                {
                    ["op"] = EnumSchema("Elevation operation.", elevOps),
                    ["tier"] = Int("Target tier 0..3 for set_tier."),
                    ["shape"] = EnumSchema("Shape selector: cells, rect or circle.", "cells", "rect", "circle"),
                    ["cells"] = Arr("Cell coordinates for shape=cells.", Position("Cell [x,y]")),
                    ["minX"] = Int("Rect min X."),
                    ["minY"] = Int("Rect min Y."),
                    ["maxX"] = Int("Rect max X."),
                    ["maxY"] = Int("Rect max Y."),
                    ["cx"] = Int("Circle/brush center cell X."),
                    ["cy"] = Int("Circle/brush center cell Y."),
                    ["radius"] = Int("Circle/brush radius in cells."),
                    ["symmetry"] = Bool("Apply the active map symmetry mode (default true).")
                }, "op")),
            new(
                "set_biome_and_metadata",
                "Update map id, name, biome, symmetry and authoring metadata.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Map id."),
                    ["name"] = Str("Display name."),
                    ["biome"] = Str("Biome id."),
                    ["symmetry"] = EnumSchema("Symmetry metadata token.", symmetries),
                    ["author"] = Str("Author attribution."),
                    ["description"] = Str("Map description."),
                    ["layout"] = Str("Metadata layout such as competitive, pve_4p or custom."),
                    ["basesPerPlayer"] = Int("Authoring hint: bases per player."),
                    ["loamPerPlayer"] = Int("Authoring hint: total loam per player."),
                    ["lumenPerPlayer"] = Int("Authoring hint: total lumen per player."),
                    ["pathingTiles"] = Int("Authoring hint: pathing tile count."),
                    ["waterRoutes"] = Int("Authoring hint: water route count.")
                })),
            new(
                "upsert_start",
                "Add or move a start location for a player slot.",
                Schema(new Dictionary<string, object?>
                {
                    ["slot"] = Int("Player start slot."),
                    ["x"] = Num("Start center X in world units."),
                    ["y"] = Num("Start center Y in world units.")
                }, "slot", "x", "y")),
            new(
                "remove_start",
                "Remove a start location by slot.",
                Schema(new Dictionary<string, object?> { ["slot"] = Int("Player start slot.") }, "slot")),
            new(
                "upsert_resource_node",
                "Add or update a Loam/Lumen resource node.",
                Schema(new Dictionary<string, object?>
                {
                    ["kind"] = EnumSchema("Resource kind.", "loam", "lumen"),
                    ["x"] = Num("Node X in world units."),
                    ["y"] = Num("Node Y in world units."),
                    ["amount"] = Int("Resource amount (default 900)."),
                    ["index"] = Int("Existing node index to update."),
                    ["symmetry"] = Bool("Also place mirrored nodes (default false).")
                }, "kind", "x", "y")),
            new(
                "remove_resource_node",
                "Remove a resource node by its zero-based index.",
                Schema(new Dictionary<string, object?> { ["index"] = Int("Node index.") }, "index")),
            new(
                "stamp_base",
                "Flatten a valid base pad, place a Loam arc plus Lumen Hearthwell(s), record base sites and optionally add a start.",
                Schema(new Dictionary<string, object?>
                {
                    ["x"] = Num("Base center X in world units."),
                    ["y"] = Num("Base center Y in world units."),
                    ["isMainBase"] = Bool("True for a main base pad (r=5.4), false for an expansion (r=2.7). Default true."),
                    ["arcAngleDeg"] = Num("Facing direction of the Loam arc in degrees."),
                    ["loamCount"] = Int("Number of Loam nodes: 8 or 12 (default 8; must pair 8/2 or 12/3)."),
                    ["lumenCount"] = Int("Number of Lumen Hearthwells: 2 or 3 (default 2; proportional 4:1 with Loam)."),
                    ["addStartSlot"] = Bool("Add a start location at the main building position (default false)."),
                    ["symmetry"] = Bool("Apply the active map symmetry mode (default true).")
                }, "x", "y")),
            new(
                "upsert_watchtower",
                "Add or update a capture watchtower on land.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique watchtower id."),
                    ["x"] = Num("Watchtower X in world units."),
                    ["y"] = Num("Watchtower Y in world units."),
                    ["vision"] = Num("Vision radius in cells (default 10)."),
                    ["captureRadius"] = Num("Capture radius in cells (default 3)."),
                    ["symmetry"] = Bool("Also mirror the tower (default false).")
                }, "id", "x", "y")),
            new(
                "remove_watchtower",
                "Remove a watchtower by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Watchtower id.") }, "id")),
            new(
                "upsert_destructible",
                "Add or update a destructible rock on land.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique destructible id."),
                    ["x"] = Num("Rock X in world units."),
                    ["y"] = Num("Rock Y in world units."),
                    ["radius"] = Num("Collision radius in cells (default 0.55)."),
                    ["hp"] = Int("Maximum hit points (default 240)."),
                    ["symmetry"] = Bool("Also mirror the destructible (default false).")
                }, "id", "x", "y")),
            new(
                "remove_destructible",
                "Remove a destructible by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Destructible id.") }, "id")),
            new(
                "place_unit",
                "Pre-place a unit on the map with optional tag and initial hold/idle order.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique pre-placed unit id."),
                    ["ownerSlot"] = Int("Owner player start slot."),
                    ["unitType"] = Str("Unit definition id, for example earthans.artisan."),
                    ["x"] = Num("Unit X in world units."),
                    ["y"] = Num("Unit Y in world units."),
                    ["tag"] = Str("Optional trigger selector tag."),
                    ["initialOrder"] = EnumSchema("Initial order.", "idle", "hold"),
                    ["displayName"] = Str("Story display name shown in dialogue/HUD."),
                    ["storyRole"] = EnumSchema("Story role.", "hero", "guest", "boss", "escort", "quiet_anomaly"),
                    ["invulnerable"] = Bool("Whether the unit starts invulnerable."),
                    ["revivePolicy"] = EnumSchema("Hero revive policy.", "fail_mission", "retreat_and_recover", "bleedout_rescue"),
                    ["hpMultiplier"] = Num("Max HP multiplier (default 1)."),
                    ["damageMultiplier"] = Num("Outgoing damage multiplier (default 1)."),
                    ["facingDeg"] = Num("Initial facing angle in degrees."),
                    ["bossPhases"] = Arr("Boss phase definitions.", Obj("Boss phase", new Dictionary<string, object?>
                    {
                        ["name"] = Str("Phase name."),
                        ["healthPercentThreshold"] = Num("Health percent threshold 0..1.")
                    }, "name", "healthPercentThreshold"))
                }, "id", "ownerSlot", "unitType", "x", "y")),
            new(
                "remove_unit",
                "Remove a pre-placed unit by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Pre-placed unit id.") }, "id")),
            new(
                "place_building",
                "Pre-place a building on the map with optional tag and completion state.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique pre-placed building id."),
                    ["ownerSlot"] = Int("Owner player start slot."),
                    ["buildingType"] = Str("Building definition id."),
                    ["x"] = Num("Building X in world units."),
                    ["y"] = Num("Building Y in world units."),
                    ["isComplete"] = Bool("Whether the building starts complete (default true)."),
                    ["tag"] = Str("Optional trigger selector tag.")
                }, "id", "ownerSlot", "buildingType", "x", "y")),
            new(
                "remove_building",
                "Remove a pre-placed building by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Pre-placed building id.") }, "id")),
            new(
                "configure_players",
                "Configure scenario player slots with race, team, controller, starting resources and HQ toggle.",
                Schema(new Dictionary<string, object?>
                {
                    ["players"] = Arr("Player slot configurations.", Schema(new Dictionary<string, object?>
                    {
                        ["slot"] = Int("Player/start slot."),
                        ["defaultRace"] = Str("Default race id."),
                        ["team"] = Int("Team id."),
                        ["controller"] = EnumSchema("Slot controller.", "default", "human", "ai", "scripted"),
                        ["startingLoam"] = Int("Starting loam override."),
                        ["startingLumen"] = Int("Starting lumen override."),
                        ["spawnDefaultHeadquarters"] = Bool("Spawn a default HQ and starting workers (default true)."),
                        ["roster"] = Obj("Optional per-slot mission roster allowlist (null/omitted = unrestricted).", new Dictionary<string, object?>
                        {
                            ["units"] = Arr("Allowed unit ids.", Str("Unit id.")),
                            ["buildings"] = Arr("Allowed building ids.", Str("Building id.")),
                            ["upgrades"] = Arr("Allowed upgrade ids.", Str("Upgrade id.")),
                            ["addons"] = Arr("Allowed addon ids.", Str("Addon id."))
                        })
                    }, "slot"))
                }, "players")),
            new(
                "upsert_area",
                "Create or update a named rectangular or circular trigger area.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique area id, for example area_x."),
                    ["name"] = Str("Display name."),
                    ["shape"] = EnumSchema("Area shape.", "rect", "circle"),
                    ["min"] = Position("Rect minimum corner [x,y]."),
                    ["max"] = Position("Rect maximum corner [x,y]."),
                    ["center"] = Position("Circle center [x,y]."),
                    ["radius"] = Num("Circle radius."),
                    ["color"] = Str("Hex color such as #55d6ff.")
                }, "id")),
            new(
                "remove_area",
                "Remove a named area by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Area id.") }, "id")),
            new(
                "upsert_trigger",
                "Create or update a Condition-to-Task trigger definition.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique trigger id."),
                    ["name"] = Str("Display name."),
                    ["enabled"] = Bool("Whether the trigger starts enabled (default true)."),
                    ["repeatable"] = Bool("Whether the trigger may fire more than once."),
                    ["cooldownTicks"] = Int("Ticks before the trigger can fire again."),
                    ["maxExecutions"] = Int("Maximum executions for repeatable triggers (0 = unlimited)."),
                    ["conditionLogic"] = EnumSchema("Condition logic.", "all", "any"),
                    ["conditions"] = Arr("Condition definitions.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["tasks"] = Arr("Task definitions.", new Dictionary<string, object?> { ["type"] = "object" })
                }, "id", "name")),
            new(
                "remove_trigger",
                "Remove a trigger by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Trigger id.") }, "id")),
            new(
                "list_catalog",
                "Return valid races, unit ids, building ids, biomes, condition kinds, task kinds and owner tokens.",
                Schema(new Dictionary<string, object?>())),
            new(
                "validate_map",
                "Validate the current map and return structured errors and warnings with focus coordinates.",
                Schema(new Dictionary<string, object?>())),
            new(
                "simulate_playtest",
                "Run a deterministic headless match simulation on the current map, returning trigger events, messages, pings, variables and unit summaries.",
                Schema(new Dictionary<string, object?>
                {
                    ["ticks"] = Int("Ticks to simulate, default 200, max 2000."),
                    ["commands"] = Arr("Synthetic player commands.", Schema(new Dictionary<string, object?>
                    {
                        ["tick"] = Int("Tick at which to submit the command."),
                        ["playerId"] = Int("Issuing player id (default 0)."),
                        ["kind"] = EnumSchema("Command kind.", "move", "attack_move"),
                        ["unitTag"] = Str("Select units with this authoring tag."),
                        ["sourceAreaId"] = Str("Select units currently inside this area."),
                        ["unitIds"] = Arr("Explicit unit ids.", Int("Unit id.")),
                        ["targetX"] = Num("Target X in world units."),
                        ["targetY"] = Num("Target Y in world units."),
                        ["targetAreaId"] = Str("Alternative target area id.")
                    })),
                    ["difficulty"] = EnumSchema("Campaign difficulty tier.", "story", "standard", "veteran", "master"),
                    ["ledgerFlags"] = Obj("Simulated initial Hearthline Ledger flags.", new Dictionary<string, object?>()),
                    ["doctrines"] = new Dictionary<string, object?>
                    {
                        ["description"] = "Simulated campaign Register Doctrine selections (doctrineId -> optionId map or array)."
                    },
                    ["storyCommands"] = Arr("Synthetic story commands.", Schema(new Dictionary<string, object?>
                    {
                        ["tick"] = Int("Tick at which to submit the command."),
                        ["playerId"] = Int("Issuing player id (default 0)."),
                        ["kind"] = EnumSchema("Story command kind.", "advance_story", "skip_sequence", "choose_option"),
                        ["sequenceId"] = Str("Sequence id for skip_sequence."),
                        ["optionId"] = Str("Choice option id for choose_option.")
                    }, "kind"))
                })),
            new(
                "bridge_control",
                "Inspect or control an optional live in-game Godot editor bridge over loopback TCP.",
                Schema(new Dictionary<string, object?>
                {
                    ["action"] = EnumSchema("Bridge action.", "status", "connect", "disconnect", "focus_camera", "start_playtest", "stop_playtest", "preview_camera_shot", "preview_unit_pov", "play_selected_sequence", "scrub_sequence_tick", "stop_preview", "preview_atmosphere", "capture_shot_preview"),
                    ["host"] = Str("Bridge host (default 127.0.0.1)."),
                    ["port"] = Int("Bridge port (default discovery file or 47710)."),
                    ["token"] = Str("Bridge session token."),
                    ["x"] = Num("Camera focus X for focus_camera."),
                    ["y"] = Num("Camera focus Y for focus_camera."),
                    ["zoom"] = Num("Camera zoom for focus_camera.")
                }, "action"))
        };
        tools.AddRange(BuildStoryToolDefinitions());
        return tools;
    }
}
