using System.Globalization;
using System.Text;
using System.Text.Json;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.MapEditor.Mcp;

public sealed partial class McpToolRegistry
{
    private object ExecuteLocalTool(string name, ToolArgs args) => name switch
    {
        "list_maps" => ListMaps(args),
        "new_map" => NewMap(args),
        "open_map" => OpenMap(args),
        "save_map" => SaveMap(args),
        "get_map_summary" => GetMapSummary(args),
        "undo" => UndoRedo(args, undo: true),
        "redo" => UndoRedo(args, undo: false),
        "get_terrain_region" => GetTerrainRegion(args),
        "paint_terrain" => PaintTerrain(args),
        "paint_elevation" => PaintElevation(args),
        "set_biome_and_metadata" => SetBiomeAndMetadata(args),
        "upsert_start" => UpsertStart(args),
        "remove_start" => RemoveStart(args),
        "upsert_resource_node" => UpsertResourceNode(args),
        "remove_resource_node" => RemoveResourceNode(args),
        "stamp_base" => StampBase(args),
        "upsert_watchtower" => UpsertWatchtower(args),
        "remove_watchtower" => RemoveWatchtower(args),
        "upsert_destructible" => UpsertDestructible(args),
        "remove_destructible" => RemoveDestructible(args),
        "place_unit" => PlaceUnit(args),
        "remove_unit" => RemoveUnit(args),
        "place_building" => PlaceBuilding(args),
        "remove_building" => RemoveBuilding(args),
        "configure_players" => ConfigurePlayers(args),
        "upsert_area" => UpsertArea(args),
        "remove_area" => RemoveArea(args),
        "upsert_trigger" => UpsertTrigger(args),
        "remove_trigger" => RemoveTrigger(args),
        "list_catalog" => BuildCatalogSummary(),
        "validate_map" => BuildValidationPayload(_session.Validate(_catalog, _movementTable)),
        "simulate_playtest" => SimulatePlaytest(args),
        "bridge_control" => HandleBridgeControl(args),
        "get_story" => GetStory(args),
        "set_mission_story" => SetMissionStory(args),
        "get_player_roster" => GetPlayerRoster(args),
        "set_player_roster" => SetPlayerRoster(args),
        "upsert_objective" => UpsertObjective(args),
        "remove_objective" => RemoveObjective(args),
        "list_objectives" => ListObjectives(args),
        "upsert_camera_shot" => UpsertCameraShot(args),
        "remove_camera_shot" => RemoveCameraShot(args),
        "list_camera_shots" => ListCameraShots(args),
        "upsert_story_sequence" => UpsertStorySequence(args),
        "remove_story_sequence" => RemoveStorySequence(args),
        "list_story_sequences" => ListStorySequences(args),
        "upsert_story_bark" => UpsertStoryBark(args),
        "remove_story_bark" => RemoveStoryBark(args),
        "list_story_barks" => ListStoryBarks(args),
        "upsert_narrative_prop" => UpsertNarrativeProp(args),
        "remove_narrative_prop" => RemoveNarrativeProp(args),
        "upsert_quiet_zone" => UpsertQuietZone(args),
        "remove_quiet_zone" => RemoveQuietZone(args),
        "upsert_campaign_manifest" => UpsertCampaignManifest(args),
        "upsert_intermission" => UpsertIntermission(args),
        "upsert_doctrine" => UpsertDoctrine(args),
        "validate_campaign" => ValidateCampaign(args),
        "export_campaign_pack" => ExportCampaignPack(args),
        "import_campaign_pack" => ImportCampaignPack(args),
        "capture_shot_preview" => HandleCaptureShotPreview(args),
        "simulate_branch_matrix" => SimulateBranchMatrix(args),
        "analyze_mission_pacing" => AnalyzeMissionPacing(args),
        "audit_campaign_continuity" => AuditCampaignContinuity(args),
        "generate_storyboard_report" => GenerateStoryboardReport(args),
        _ => throw new McpToolException($"Unknown tool '{name}'.")
    };

    private Dictionary<string, object?> BaseResponse() => new()
    {
        ["ok"] = true,
        ["dirty"] = _session.IsDirty,
        ["undoDepth"] = _session.UndoDepth,
        ["redoDepth"] = _session.RedoDepth
    };

    // ---------------------------------------------------------------------
    // Lifecycle
    // ---------------------------------------------------------------------

    private object ListMaps(ToolArgs args) => ListMapsPayload(args.GetString("category"));

    private object ListMapsPayload(string? category)
    {
        var all = MapCatalogDiscovery.Discover(_dataRoot, _customMapsDir);
        var filtered = string.IsNullOrWhiteSpace(category)
            ? all
            : MapCatalogDiscovery.FilterByCategory(all, category);
        return new Dictionary<string, object?>
        {
            ["count"] = filtered.Count,
            ["totalCount"] = all.Count,
            ["maps"] = filtered.Select(entry => new Dictionary<string, object?>
            {
                ["id"] = entry.Id,
                ["name"] = entry.Name,
                ["category"] = entry.CategoryToken,
                ["path"] = entry.FilePath,
                ["width"] = entry.Width,
                ["height"] = entry.Height,
                ["biome"] = entry.Biome,
                ["maxPlayers"] = entry.MaxPlayers,
                ["starts"] = entry.MaxPlayers,
                ["triggers"] = entry.TriggerCount,
                ["triggerCount"] = entry.TriggerCount,
                ["isReadOnly"] = entry.IsReadOnly
            }).ToArray()
        };
    }

    private object NewMap(ToolArgs args)
    {
        var id = args.RequireString("id");
        var name = args.GetString("name") ?? id;
        var width = args.RequireInt("width");
        var height = args.RequireInt("height");
        var biome = args.GetString("biome") ?? "hearthline_meadow";
        var symmetry = args.Has("symmetry")
            ? ParseSymmetryMode(args.GetString("symmetry"))
            : MapSymmetryMode.None;
        _session.NewMap(id, name, width, height, biome, symmetry);
        var response = BaseResponse();
        response["map"] = BuildMapSummary(includeAscii: false);
        response["symmetry"] = MapSymmetry.ToToken(symmetry);
        return response;
    }

    private object OpenMap(ToolArgs args)
    {
        var path = args.GetString("path");
        var id = args.GetString("id");
        string resolved;
        if (!string.IsNullOrWhiteSpace(path))
        {
            resolved = ResolveExistingPath(path!);
        }
        else if (!string.IsNullOrWhiteSpace(id))
        {
            if (File.Exists(id))
            {
                resolved = Path.GetFullPath(id!);
            }
            else
            {
                var entries = MapCatalogDiscovery.Discover(_dataRoot, _customMapsDir);
                var entry = entries.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase));
                if (entry is null)
                {
                    throw new McpToolException(
                        $"Map '{id}' was not found in the catalog or as a file path.");
                }

                resolved = entry.FilePath;
            }
        }
        else
        {
            throw new McpToolException("open_map requires 'id' or 'path'.");
        }

        if (!File.Exists(resolved))
        {
            throw new McpToolException($"Map file '{resolved}' does not exist.");
        }

        _session.LoadFromFile(resolved, _dataRoot);
        var response = BaseResponse();
        response["sourcePath"] = _session.SourcePath;
        response["map"] = BuildMapSummary(includeAscii: false);
        response["validation"] = BuildValidationPayload(_session.Validate(_catalog, _movementTable));
        return response;
    }

    private string ResolveExistingPath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }

        var fromCwd = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
        if (File.Exists(fromCwd))
        {
            return fromCwd;
        }

        var fromData = Path.GetFullPath(Path.Combine(_dataRoot, path));
        return File.Exists(fromData) ? fromData : fromCwd;
    }

    private object SaveMap(ToolArgs args)
    {
        var path = args.GetString("path");
        var asCustomId = args.GetString("asCustomId");
        var overwrite = args.GetBool("overwrite", false);
        string target;
        var changesId = false;
        if (!string.IsNullOrWhiteSpace(path))
        {
            target = Path.IsPathRooted(path)
                ? Path.GetFullPath(path)
                : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
        }
        else if (!string.IsNullOrWhiteSpace(asCustomId))
        {
            var id = asCustomId!.Trim();
            if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                id.Contains(Path.DirectorySeparatorChar) ||
                id.Contains(Path.AltDirectorySeparatorChar))
            {
                throw new McpToolException($"Invalid custom map id '{id}'.");
            }

            Directory.CreateDirectory(_customMapsDir);
            target = Path.Combine(_customMapsDir, $"{id}.vcmap.json");
            changesId = true;
        }
        else if (!string.IsNullOrWhiteSpace(_session.SourcePath))
        {
            target = _session.SourcePath!;
        }
        else
        {
            throw new McpToolException(
                "save_map requires 'path' or 'asCustomId' for a map that has not been saved yet.");
        }

        if (File.Exists(target) && !overwrite && !PathsEqual(target, _session.SourcePath))
        {
            throw new McpToolException(
                $"File '{target}' already exists; pass overwrite=true to replace it.");
        }

        if (changesId)
        {
            _session.Document.Id = asCustomId!.Trim();
        }

        var saved = _session.Save(target);
        var response = BaseResponse();
        response["path"] = saved;
        response["savedPath"] = saved;
        response["map"] = BuildMapSummary(includeAscii: false);
        response["validation"] = BuildValidationPayload(_session.Validate(_catalog, _movementTable));
        return response;
    }

    private static bool PathsEqual(string left, string? right)
    {
        if (string.IsNullOrWhiteSpace(right))
        {
            return false;
        }

        return string.Equals(
            Path.GetFullPath(left),
            Path.GetFullPath(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private object GetMapSummary(ToolArgs args) => BuildMapSummary(args.GetBool("includeAscii", false));

    private object UndoRedo(ToolArgs args, bool undo)
    {
        var steps = Math.Clamp(args.GetInt("steps", 1), 1, 1000);
        var changed = 0;
        for (var i = 0; i < steps; i++)
        {
            var result = undo ? _session.Undo() : _session.Redo();
            if (!result)
            {
                break;
            }

            changed++;
        }

        var response = BaseResponse();
        response[undo ? "undone" : "redone"] = changed;
        response["canUndo"] = _session.CanUndo;
        response["canRedo"] = _session.CanRedo;
        return response;
    }

    // ---------------------------------------------------------------------
    // Terrain & metadata
    // ---------------------------------------------------------------------

    private object GetTerrainRegion(ToolArgs args)
    {
        var x = args.RequireInt("x");
        var y = args.RequireInt("y");
        var width = args.RequireInt("width");
        var height = args.RequireInt("height");
        if (width <= 0 || height <= 0)
        {
            throw new McpToolException("Region width and height must be positive.");
        }

        var document = _session.Document;
        return new Dictionary<string, object?>
        {
            ["x"] = x,
            ["y"] = y,
            ["width"] = width,
            ["height"] = height,
            ["terrain"] = document.RenderAsciiRegion(x, y, width, height),
            ["elevation"] = RenderElevationRegion(document, x, y, width, height)
        };
    }

    private static string RenderElevationRegion(MapDocument document, int x, int y, int width, int height)
    {
        var startX = Math.Clamp(x, 0, document.Width);
        var startY = Math.Clamp(y, 0, document.Height);
        var endX = Math.Clamp(x + Math.Max(0, width), 0, document.Width);
        var endY = Math.Clamp(y + Math.Max(0, height), 0, document.Height);
        if (endX <= startX || endY <= startY)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (var row = startY; row < endY; row++)
        {
            if (row > startY)
            {
                builder.Append('\n');
            }

            for (var column = startX; column < endX; column++)
            {
                var index = row * document.Width + column;
                if (document.Ramps[index])
                {
                    builder.Append('r');
                    continue;
                }

                builder.Append(document.Elevation[index] switch
                {
                    1 => '^',
                    2 => '2',
                    3 => '3',
                    _ => '.'
                });
            }
        }

        return builder.ToString();
    }

    private object PaintTerrain(ToolArgs args)
    {
        var kind = ParseTerrainKind(args.RequireString("kind"));
        var symmetry = args.GetBool("symmetry", true);
        var shape = (args.GetString("shape") ?? InferShape(args)).Trim().ToLowerInvariant();
        switch (shape)
        {
            case "cells":
            {
                var cells = ParseCells(args.RequireArray("cells"));
                _session.PaintTerrainCells(cells, kind, symmetry);
                break;
            }
            case "rect":
            {
                var min = new GridPos(args.RequireInt("minX"), args.RequireInt("minY"));
                var max = new GridPos(args.RequireInt("maxX"), args.RequireInt("maxY"));
                _session.PaintTerrainRect(min, max, kind, symmetry);
                break;
            }
            case "circle":
            {
                var center = new GridPos(args.RequireInt("cx"), args.RequireInt("cy"));
                var radius = Math.Max(0, args.GetInt("radius", 1));
                _session.PaintTerrainBrush(center, radius, kind, symmetry);
                break;
            }
            case "line":
            {
                var points = ParseLinePoints(args);
                var brushRadius = Math.Max(0, args.GetInt("brushRadius", args.GetInt("radius", 0)));
                _session.BeginStroke();
                try
                {
                    for (var i = 0; i < points.Count - 1; i++)
                    {
                        _session.PaintTerrainLine(points[i], points[i + 1], brushRadius, kind, symmetry);
                    }
                }
                finally
                {
                    _session.EndStroke();
                }

                break;
            }
            default:
                throw new McpToolException($"Unknown paint_terrain shape '{shape}'.");
        }

        var response = BaseResponse();
        response["kind"] = TerrainKindToken(kind);
        return response;
    }

    private object PaintElevation(ToolArgs args)
    {
        var op = ParseElevationOp(args.RequireString("op"));
        var tier = (byte)Math.Clamp(args.GetInt("tier", 0), 0, 3);
        var symmetry = args.GetBool("symmetry", true);
        var shape = (args.GetString("shape") ?? InferShape(args)).Trim().ToLowerInvariant();
        IReadOnlyList<GridPos> cells;
        switch (shape)
        {
            case "cells":
                cells = ParseCells(args.RequireArray("cells"));
                break;
            case "rect":
            {
                var minX = args.RequireInt("minX");
                var minY = args.RequireInt("minY");
                var maxX = args.RequireInt("maxX");
                var maxY = args.RequireInt("maxY");
                var list = new List<GridPos>();
                for (var y = Math.Min(minY, maxY); y <= Math.Max(minY, maxY); y++)
                {
                    for (var x = Math.Min(minX, maxX); x <= Math.Max(minX, maxX); x++)
                    {
                        list.Add(new GridPos(x, y));
                    }
                }

                cells = list;
                break;
            }
            case "circle":
            {
                var center = new GridPos(args.RequireInt("cx"), args.RequireInt("cy"));
                var radius = Math.Max(0, args.GetInt("radius", 1));
                cells = CircleCells(center, radius);
                break;
            }
            default:
                throw new McpToolException($"Unknown paint_elevation shape '{shape}'.");
        }

        _session.PaintElevation(cells, op, tier, symmetry);
        var response = BaseResponse();
        response["op"] = ElevationOpToken(op);
        response["hasElevation"] = _session.Document.HasElevation ||
                                  _session.Document.Elevation.Any(level => level != 0) ||
                                  _session.Document.Ramps.Any(ramp => ramp);
        return response;
    }

    private object SetBiomeAndMetadata(ToolArgs args)
    {
        MapSymmetryMode? symmetry = null;
        if (args.Has("symmetry"))
        {
            symmetry = ParseSymmetryMode(args.GetString("symmetry"));
        }

        _session.SetMetadata(
            id: args.GetString("id"),
            name: args.GetString("name"),
            biome: args.GetString("biome"),
            layout: args.GetString("layout"),
            symmetry: symmetry.HasValue ? MapSymmetry.ToToken(symmetry.Value) : null,
            author: args.GetString("author"),
            description: args.GetString("description"),
            basesPerPlayer: args.GetNullableInt("basesPerPlayer"),
            loamPerPlayer: args.GetNullableInt("loamPerPlayer"),
            lumenPerPlayer: args.GetNullableInt("lumenPerPlayer"),
            pathingTiles: args.GetNullableInt("pathingTiles"),
            waterRoutes: args.GetNullableInt("waterRoutes"));
        var response = BaseResponse();
        response["map"] = BuildMapSummary(includeAscii: false);
        return response;
    }

    // ---------------------------------------------------------------------
    // Starts & resource nodes
    // ---------------------------------------------------------------------

    private object UpsertStart(ToolArgs args)
    {
        var slot = args.RequireInt("slot");
        var x = args.RequireFloat("x");
        var y = args.RequireFloat("y");
        _session.UpsertStart(slot, new Vec2(x, y));
        var response = BaseResponse();
        response["starts"] = SerializeStarts(_session.Document);
        return response;
    }

    private object RemoveStart(ToolArgs args)
    {
        var slot = args.RequireInt("slot");
        _session.RemoveStart(slot);
        var response = BaseResponse();
        response["starts"] = SerializeStarts(_session.Document);
        return response;
    }

    private object UpsertResourceNode(ToolArgs args)
    {
        var kind = ParseResourceKind(args.RequireString("kind"));
        var position = args.RequireXY("x", "y");
        var amount = args.GetInt("amount", 900);
        if (amount <= 0)
        {
            throw new McpToolException("Resource node amount must be positive.");
        }

        var index = args.GetNullableInt("index");
        var symmetry = args.GetBool("symmetry", false);
        _session.UpsertResourceNode(index, kind, position, amount, symmetry);
        var response = BaseResponse();
        response["nodes"] = SerializeNodes(_session.Document);
        response["nodeCount"] = _session.Document.Nodes.Count;
        return response;
    }

    private object RemoveResourceNode(ToolArgs args)
    {
        var index = args.RequireInt("index");
        _session.RemoveResourceNode(index);
        var response = BaseResponse();
        response["nodes"] = SerializeNodes(_session.Document);
        response["nodeCount"] = _session.Document.Nodes.Count;
        return response;
    }

    private object StampBase(ToolArgs args)
    {
        var x = args.RequireFloat("x");
        var y = args.RequireFloat("y");
        var isMainBase = args.GetBool("isMainBase", true);
        var arcAngle = args.GetFloat("arcAngleDeg", 0f);
        var loamCount = args.GetInt("loamCount", 8);
        var lumenCount = args.GetInt("lumenCount", 2);
        var addStartSlot = args.GetBool("addStartSlot", false);
        var symmetry = args.GetBool("symmetry", true);
        _session.StampBase(
            new Vec2(x, y),
            isMainBase,
            arcAngle,
            loamCount,
            lumenCount,
            addStartSlot,
            symmetry);
        var response = BaseResponse();
        response["baseSites"] = _session.Document.BaseSites.Select(VecPayload).ToArray();
        response["starts"] = SerializeStarts(_session.Document);
        response["nodes"] = SerializeNodes(_session.Document);
        return response;
    }

    // ---------------------------------------------------------------------
    // Objects
    // ---------------------------------------------------------------------

    private object UpsertWatchtower(ToolArgs args)
    {
        var id = args.RequireString("id");
        var position = args.RequireXY("x", "y");
        var vision = args.GetDouble("vision", 10.0);
        var captureRadius = args.GetFloat("captureRadius", 3.0f);
        var symmetry = args.GetBool("symmetry", false);
        _session.UpsertWatchtower(id, position, vision, captureRadius, symmetry);
        var response = BaseResponse();
        response["watchtowers"] = SerializeWatchtowers(_session.Document);
        return response;
    }

    private object RemoveWatchtower(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveWatchtower(id);
        var response = BaseResponse();
        response["watchtowers"] = SerializeWatchtowers(_session.Document);
        return response;
    }

    private object UpsertDestructible(ToolArgs args)
    {
        var id = args.RequireString("id");
        var position = args.RequireXY("x", "y");
        var radius = args.GetFloat("radius", 0.55f);
        var hp = args.GetInt("hp", 240);
        var symmetry = args.GetBool("symmetry", false);
        _session.UpsertDestructible(id, position, radius, hp, symmetry);
        var response = BaseResponse();
        response["destructibles"] = SerializeDestructibles(_session.Document);
        return response;
    }

    private object RemoveDestructible(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveDestructible(id);
        var response = BaseResponse();
        response["destructibles"] = SerializeDestructibles(_session.Document);
        return response;
    }

    private object PlaceUnit(ToolArgs args)
    {
        var id = args.RequireString("id");
        var ownerSlot = args.RequireInt("ownerSlot");
        var unitType = args.RequireString("unitType");
        var position = args.RequireXY("x", "y");
        var tag = args.GetString("tag");
        var initialOrder = args.GetString("initialOrder") ?? "idle";
        var displayName = args.GetString("displayName");
        var storyRole = args.Has("storyRole")
            ? (StoryUnitRole?)ParseStoryUnitRole(args.GetString("storyRole") ?? string.Empty)
            : null;
        var invulnerable = args.GetBool("invulnerable", false);
        var revivePolicy = args.Has("revivePolicy")
            ? (StoryRevivePolicy?)ParseStoryRevivePolicy(args.GetString("revivePolicy") ?? string.Empty)
            : null;
        var hpMultiplier = args.GetFloat("hpMultiplier", 1f);
        var damageMultiplier = args.GetFloat("damageMultiplier", 1f);
        var facingDeg = args.GetFloat("facingDeg", 0f);
        var bossPhases = ParseBossPhases(args);
        _session.UpsertPreplacedUnit(
            id,
            ownerSlot,
            unitType,
            position,
            tag,
            initialOrder,
            displayName,
            storyRole,
            invulnerable,
            revivePolicy,
            hpMultiplier,
            damageMultiplier,
            facingDeg,
            bossPhases);
        var response = BaseResponse();
        response["units"] = SerializePreplacedUnits(_session.Document);
        return response;
    }

    private object RemoveUnit(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemovePreplacedUnit(id);
        var response = BaseResponse();
        response["units"] = SerializePreplacedUnits(_session.Document);
        return response;
    }

    private object PlaceBuilding(ToolArgs args)
    {
        var id = args.RequireString("id");
        var ownerSlot = args.RequireInt("ownerSlot");
        var buildingType = args.RequireString("buildingType");
        var position = args.RequireXY("x", "y");
        var isComplete = args.GetBool("isComplete", true);
        var tag = args.GetString("tag");
        _session.UpsertPreplacedBuilding(id, ownerSlot, buildingType, position, isComplete, tag);
        var response = BaseResponse();
        response["buildings"] = SerializePreplacedBuildings(_session.Document);
        return response;
    }

    private object RemoveBuilding(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemovePreplacedBuilding(id);
        var response = BaseResponse();
        response["buildings"] = SerializePreplacedBuildings(_session.Document);
        return response;
    }

    private object ConfigurePlayers(ToolArgs args)
    {
        var players = args.RequireArray("players");
        foreach (var element in players)
        {
            _session.ConfigurePlayerSlot(ParsePlayerSlot(element));
        }

        var response = BaseResponse();
        response["playerSlots"] = _session.Document.PlayerSlots
            .OrderBy(slot => slot.Slot)
            .Select(SerializePlayerSlot)
            .ToArray();
        return response;
    }

    // ---------------------------------------------------------------------
    // Areas & triggers
    // ---------------------------------------------------------------------

    private object UpsertArea(ToolArgs args)
    {
        var area = ParseArea(args);
        _session.UpsertArea(area);
        var response = BaseResponse();
        response["area"] = SerializeArea(area);
        response["areas"] = _session.Document.Areas.Select(SerializeArea).ToArray();
        return response;
    }

    private object RemoveArea(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveArea(id);
        var response = BaseResponse();
        response["areas"] = _session.Document.Areas.Select(SerializeArea).ToArray();
        response["areaCount"] = _session.Document.Areas.Count;
        return response;
    }

    private object UpsertTrigger(ToolArgs args)
    {
        var trigger = ParseTrigger(args);
        _session.UpsertTrigger(trigger);
        var response = BaseResponse();
        response["trigger"] = SerializeTrigger(trigger);
        response["triggerCount"] = _session.Document.Triggers.Count;
        return response;
    }

    private object RemoveTrigger(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveTrigger(id);
        var response = BaseResponse();
        response["triggerCount"] = _session.Document.Triggers.Count;
        response["triggers"] = _session.Document.Triggers.Select(SerializeTrigger).ToArray();
        return response;
    }

    private MapTriggerDefinition ParseTrigger(ToolArgs args)
    {
        var id = args.RequireString("id");
        var name = args.GetString("name") ?? id;
        var enabled = args.GetBool("enabled", true);
        var repeatable = args.GetBool("repeatable", false);
        var cooldownTicks = args.GetInt("cooldownTicks", 0);
        var maxExecutions = args.GetInt("maxExecutions", 0);
        var logicToken = args.GetString("conditionLogic") ?? "all";
        var conditionLogic = NormalizeToken(logicToken) switch
        {
            "all" or "and" => TriggerConditionLogic.All,
            "any" or "or" => TriggerConditionLogic.Any,
            _ => throw new McpToolException($"Unknown conditionLogic '{logicToken}'.")
        };
        var conditions = new List<TriggerConditionDefinition>();
        var conditionElements = args.GetOptionalArray("conditions");
        if (conditionElements is not null)
        {
            foreach (var element in conditionElements)
            {
                conditions.Add(ParseCondition(element));
            }
        }

        var tasks = new List<TriggerTaskDefinition>();
        var taskElements = args.GetOptionalArray("tasks");
        if (taskElements is not null)
        {
            foreach (var element in taskElements)
            {
                tasks.Add(ParseTask(element));
            }
        }

        return new MapTriggerDefinition(
            id,
            name,
            enabled,
            repeatable,
            cooldownTicks,
            maxExecutions,
            conditionLogic,
            conditions,
            tasks);
    }

    private static TriggerConditionDefinition ParseCondition(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Each trigger condition must be a JSON object.");
        }

        var args = new ToolArgs(element);
        var kind = ParseConditionKind(args.RequireString("kind"));
        var operatorToken = args.GetString("operator");
        var comparison = string.IsNullOrWhiteSpace(operatorToken)
            ? ComparisonOperator.GreaterOrEqual
            : ParseComparisonOperator(operatorToken!);
        return new TriggerConditionDefinition(
            kind,
            args.GetString("owner") ?? "any",
            args.GetString("areaId") ?? args.GetString("area"),
            args.GetString("unitTypeId") ?? args.GetString("unitType"),
            args.GetString("buildingTypeId") ?? args.GetString("buildingType"),
            args.GetString("tag"),
            comparison,
            args.GetInt("count", 1),
            args.GetInt("ticks", 0),
            args.GetString("resourceKind"),
            args.GetInt("amount", 0),
            args.GetString("targetId") ?? args.GetString("targetTriggerId") ?? args.GetString("sequenceId")
                ?? args.GetString("objectiveId") ?? args.GetString("quietZoneId"),
            args.GetString("variableName") ?? args.GetString("flagName"),
            args.GetInt("value", 1),
            args.GetBool("negate", false),
            args.GetBool("excludeEchoes", true),
            args.GetBool("onlyIdle", false),
            args.GetString("state") ?? args.GetString("stateToken")
                ?? args.GetString("objectiveState") ?? args.GetString("difficulty"));
    }

    private static TriggerTaskDefinition ParseTask(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Each trigger task must be a JSON object.");
        }

        var args = new ToolArgs(element);
        var kind = ParseTaskKind(args.RequireString("kind"));
        var targetId = args.GetString("targetId") ?? args.GetString("targetTriggerId")
            ?? args.GetString("sequenceId") ?? args.GetString("shotId") ?? args.GetString("barkId")
            ?? args.GetString("objectiveId") ?? args.GetString("quietZoneId");
        var stateToken = args.GetString("state") ?? args.GetString("stateToken")
            ?? args.GetString("rosterKind") ?? args.GetString("action") ?? args.GetString("mood")
            ?? args.GetString("biome") ?? args.GetString("vfxKind") ?? args.GetString("terrainKind");
        var text = args.GetString("text") ?? args.GetString("color") ?? args.GetString("assetId")
            ?? args.GetString("audioId") ?? args.GetString("sfxId");
        var options = ParseChoiceOptionsArray(args.GetRaw("options"));
        var ids = ParseStringListRaw(args.GetRaw("ids") ?? args.GetRaw("rosterIds"));
        var storyRole = args.Has("storyRole") ? (StoryUnitRole?)ParseStoryUnitRole(args.GetString("storyRole") ?? string.Empty) : null;
        var revivePolicy = args.Has("revivePolicy") ? (StoryRevivePolicy?)ParseStoryRevivePolicy(args.GetString("revivePolicy") ?? string.Empty) : null;
        return new TriggerTaskDefinition(
            kind,
            args.GetString("owner") ?? "any",
            args.GetString("sourceAreaId") ?? args.GetString("sourceArea"),
            args.GetString("targetAreaId") ?? args.GetString("targetArea") ?? args.GetString("areaId"),
            args.GetPosition("targetPosition"),
            args.GetString("unitTypeId") ?? args.GetString("unitType"),
            args.GetString("buildingTypeId") ?? args.GetString("buildingType"),
            args.GetString("tag"),
            args.GetInt("count", 1),
            args.GetInt("lockTicks", 300),
            args.GetString("postSpawnOrder"),
            args.GetString("orderTargetAreaId") ?? args.GetString("orderTargetArea"),
            args.GetPosition("orderTargetPosition"),
            args.GetString("killMode") ?? args.GetString("strandedPolicy"),
            args.GetInt("loam", 0),
            args.GetInt("lumen", 0),
            args.GetString("speaker"),
            text,
            args.GetInt("durationTicks", 0),
            args.GetString("pingKind"),
            args.GetFloat("radius", 0f),
            args.GetString("variableName") ?? args.GetString("flagName"),
            args.GetString("op") ?? args.GetString("variableOp"),
            args.GetInt("value", 0),
            args.GetString("targetTriggerId") ?? targetId,
            args.HasProperty("enabledValue")
                ? args.GetBool("enabledValue", true)
                : args.Has("paused") ? args.GetBool("paused", true) : args.GetBool("enabled", true),
            args.GetBool("excludeEchoes", true),
            args.GetBool("onlyIdle", false),
            targetId,
            args.GetString("portraitOrFlipbookId") ?? args.GetString("flipbookId") ?? args.GetString("portraitId"),
            stateToken,
            args.GetFloat("intensity", args.GetFloat("quietIntensity", args.GetFloat("amount", 0f))),
            options,
            ids,
            args.GetString("displayName"),
            storyRole,
            args.GetFloat("facingDeg", 0f),
            revivePolicy);
    }

    private static MapAreaDefinition ParseArea(ToolArgs args)
    {
        var id = args.RequireString("id");
        var name = args.GetString("name") ?? id;
        var shapeToken = args.GetString("shape");
        MapAreaShape shape;
        if (!string.IsNullOrWhiteSpace(shapeToken))
        {
            shape = ParseAreaShape(shapeToken!);
        }
        else if (args.Has("min") || args.Has("max") || args.Has("minX") || args.Has("maxX"))
        {
            shape = MapAreaShape.Rect;
        }
        else
        {
            shape = MapAreaShape.Circle;
        }

        Vec2 min = Vec2.Zero;
        Vec2 max = Vec2.Zero;
        Vec2 center = Vec2.Zero;
        float radius = 0f;
        if (shape == MapAreaShape.Rect)
        {
            min = args.GetPosition("min") ??
                  (args.Has("minX")
                      ? new Vec2(args.RequireFloat("minX"), args.RequireFloat("minY"))
                      : throw new McpToolException("Rect area requires 'min' and 'max'."));
            max = args.GetPosition("max") ??
                  (args.Has("maxX")
                      ? new Vec2(args.RequireFloat("maxX"), args.RequireFloat("maxY"))
                      : throw new McpToolException("Rect area requires 'min' and 'max'."));
        }
        else
        {
            center = args.GetPosition("center") ??
                     (args.Has("cx")
                         ? new Vec2(args.RequireFloat("cx"), args.RequireFloat("cy"))
                         : throw new McpToolException("Circle area requires 'center' and 'radius'."));
            radius = args.RequireFloat("radius");
        }

        var color = args.GetString("color") ?? "#55d6ff";
        return new MapAreaDefinition(id, name, shape, min, max, center, radius, color);
    }

    private ScenarioPlayerSlotDefinition ParsePlayerSlot(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Each player configuration must be a JSON object.");
        }

        var args = new ToolArgs(element);
        var slot = args.RequireInt("slot");
        var defaultRace = args.GetString("defaultRace") ?? args.GetString("race");
        if (!string.IsNullOrWhiteSpace(defaultRace) && !_catalog.Races.ContainsKey(defaultRace!))
        {
            throw new McpToolException($"Unknown race '{defaultRace}'.");
        }

        var teamId = args.GetNullableInt("team") ?? args.GetNullableInt("teamId");
        var controller = ParseController(args.GetString("controller") ?? "default");
        var startingLoam = args.GetNullableInt("startingLoam");
        var startingLumen = args.GetNullableInt("startingLumen");
        var spawnHq = args.GetBool("spawnDefaultHeadquarters", true);
        ScenarioRosterRestriction? roster = null;
        if (args.HasProperty("roster"))
        {
            var raw = args.GetRaw("roster");
            roster = raw is null || raw.Value.ValueKind == JsonValueKind.Null
                ? null
                : ParseRosterRestriction(raw.Value);
        }

        return new ScenarioPlayerSlotDefinition(
            slot,
            string.IsNullOrWhiteSpace(defaultRace) ? null : defaultRace,
            teamId,
            controller,
            startingLoam,
            startingLumen,
            spawnHq,
            roster);
    }

    // ---------------------------------------------------------------------
    // Bridge control
    // ---------------------------------------------------------------------

    private object HandleBridgeControl(ToolArgs args)
    {
        var action = args.RequireString("action").Trim().ToLowerInvariant();
        switch (action)
        {
            case "status":
                return BridgeStatusResponse();
            case "connect":
            {
                var host = args.GetString("host");
                var port = args.GetNullableInt("port");
                var token = args.GetString("token");
                var discovery = BridgeClient.TryReadDiscovery(
                    _customMapsDir,
                    _dataRoot,
                    Directory.GetCurrentDirectory());
                if (discovery is not null)
                {
                    if (string.IsNullOrWhiteSpace(host) && port is null)
                    {
                        host = discovery.Host;
                        port = discovery.Port;
                    }

                    if (string.IsNullOrWhiteSpace(token) &&
                        string.Equals(host, discovery.Host, StringComparison.OrdinalIgnoreCase) &&
                        (port is null || port == discovery.Port))
                    {
                        token = discovery.Token;
                    }
                }

                host ??= "127.0.0.1";
                port ??= 47710;
                _bridge.Configure(host, port.Value, token);
                _bridge.Connect();
                return BridgeStatusResponse();
            }
            case "disconnect":
                _bridge.Disconnect();
                return BridgeStatusResponse();
            case "focus_camera":
            case "start_playtest":
            case "stop_playtest":
            case "preview_camera_shot":
            case "preview_unit_pov":
            case "play_selected_sequence":
            case "scrub_sequence_tick":
            case "stop_preview":
            case "preview_atmosphere":
            case "capture_shot_preview":
            {
                var extras = new Dictionary<string, object?>();
                foreach (var name in new[]
                         {
                             "x", "y", "zoom", "shotId", "sampleT", "outputPath", "sequenceId",
                             "tick", "unitId", "biome", "quietIntensity", "atmosphere", "durationTicks"
                         })
                {
                    var raw = args.GetRaw(name);
                    if (raw is not null && raw.Value.ValueKind != JsonValueKind.Null)
                    {
                        extras[name] = JsonValueFromElement(raw.Value);
                    }
                }

                var result = _bridge.SendControl(action, extras);
                return new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["action"] = action,
                    ["bridge"] = _bridge.Describe(),
                    ["result"] = result
                };
            }
            default:
                throw new McpToolException($"Unknown bridge_control action '{action}'.");
        }
    }

    private Dictionary<string, object?> BridgeStatusResponse() => new()
    {
        ["ok"] = true,
        ["connected"] = _bridge.IsConnected,
        ["host"] = string.IsNullOrWhiteSpace(_bridge.Host) ? null : _bridge.Host,
        ["port"] = _bridge.Port > 0 ? _bridge.Port : null,
        ["bridge"] = _bridge.Describe()
    };

    // ---------------------------------------------------------------------
    // Catalog summary
    // ---------------------------------------------------------------------

    private Dictionary<string, object?> BuildCatalogSummary() => new()
    {
        ["races"] = _catalog.Races.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray(),
        ["units"] = _catalog.Units.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray(),
        ["buildings"] = _catalog.Buildings.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray(),
        ["unitsByRace"] = _catalog.Races.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToDictionary(
                race => race,
                race => _catalog.Units.Values
                    .Where(unit => unit.RaceId == race)
                    .Select(unit => unit.Id)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray()),
        ["buildingsByRace"] = _catalog.Races.Keys
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToDictionary(
                race => race,
                race => _catalog.Buildings.Values
                    .Where(building => building.RaceId == race)
                    .Select(building => building.Id)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToArray()),
        ["biomes"] = MapValidator.KnownBiomes.OrderBy(biome => biome, StringComparer.Ordinal).ToArray(),
        ["conditionKinds"] = Enum.GetValues<TriggerConditionKind>().Select(ConditionKindToken).ToArray(),
        ["taskKinds"] = Enum.GetValues<TriggerTaskKind>().Select(TaskKindToken).ToArray(),
        ["ownerTokens"] = new[] { "any", "player", "ally", "enemy", "slot:N", "team:N" },
        ["areaShapes"] = new[] { "rect", "circle" },
        ["terrainKinds"] = new[] { "land", "shallow_water", "deep_water", "bridge", "cliff" },
        ["symmetryModes"] = new[] { "none", "rotational_180", "rotational_90", "mirror_x", "mirror_y" },
        ["controllers"] = new[] { "default", "human", "ai", "scripted" },
        ["operators"] = new[] { ">=", ">", "==", "!=", "<=", "<" },
        ["elevationOps"] = new[] { "set_tier", "raise", "lower", "set_ramp", "clear_ramp" }
    };

    // ---------------------------------------------------------------------
    // Map summary & serializers
    // ---------------------------------------------------------------------

    private Dictionary<string, object?> BuildMapSummary(bool includeAscii)
    {
        var document = _session.Document;
        var summary = new Dictionary<string, object?>
        {
            ["id"] = document.Id,
            ["name"] = document.Name,
            ["biome"] = document.Biome,
            ["width"] = document.Width,
            ["height"] = document.Height,
            ["hasElevation"] = document.HasElevation ||
                               document.Elevation.Any(level => level != 0) ||
                               document.Ramps.Any(ramp => ramp),
            ["symmetry"] = MapSymmetry.ToToken(_session.Symmetry),
            ["sourcePath"] = _session.SourcePath,
            ["dirty"] = _session.IsDirty,
            ["undoDepth"] = _session.UndoDepth,
            ["redoDepth"] = _session.RedoDepth,
            ["metadata"] = SerializeMetadata(document.Metadata),
            ["counts"] = new Dictionary<string, object?>
            {
                ["starts"] = document.Starts.Count,
                ["baseSites"] = document.BaseSites.Count,
                ["nodes"] = document.Nodes.Count,
                ["watchtowers"] = document.Watchtowers.Count,
                ["destructibles"] = document.Destructibles.Count,
                ["preplacedUnits"] = document.PreplacedUnits.Count,
                ["preplacedBuildings"] = document.PreplacedBuildings.Count,
                ["areas"] = document.Areas.Count,
                ["triggers"] = document.Triggers.Count,
                ["playerSlots"] = document.PlayerSlots.Count,
                ["props"] = document.Props.Count,
                ["quietZones"] = document.QuietZones.Count,
                ["objectives"] = document.Objectives.Count,
                ["cameraShots"] = document.CameraShots.Count,
                ["storySequences"] = document.StorySequences.Count,
                ["storyBarks"] = document.StoryBarks.Count,
                ["rosterRestrictedSlots"] = document.PlayerSlots.Count(slot => slot.Roster is not null),
                ["story"] = document.Story is null ? 0 : 1,
                ["hasStory"] = document.Story is not null,
                ["hasV3Content"] = document.HasV3Content
            },
            ["formatVersion"] = document.EffectiveFormatVersion,
            ["hasV3Content"] = document.HasV3Content,
            ["story"] = document.Story is null ? null : SerializeStory(document.Story),
            ["props"] = document.Props.Select(SerializeProp).ToArray(),
            ["quietZones"] = document.QuietZones.Select(SerializeQuietZone).ToArray(),
            ["objectives"] = document.Objectives.Select(SerializeObjective).ToArray(),
            ["cameraShots"] = document.CameraShots.Select(SerializeCameraShot).ToArray(),
            ["storySequences"] = document.StorySequences.Select(SerializeStorySequence).ToArray(),
            ["storyBarks"] = document.StoryBarks.Select(SerializeStoryBark).ToArray(),
            ["playerSlots"] = document.PlayerSlots
                .OrderBy(slot => slot.Slot)
                .Select(SerializePlayerSlot)
                .ToArray(),
            ["starts"] = SerializeStarts(document),
            ["baseSites"] = document.BaseSites.Select(VecPayload).ToArray(),
            ["nodes"] = SerializeNodes(document),
            ["watchtowers"] = SerializeWatchtowers(document),
            ["destructibles"] = SerializeDestructibles(document),
            ["preplacedUnits"] = SerializePreplacedUnits(document),
            ["preplacedBuildings"] = SerializePreplacedBuildings(document),
            ["areas"] = document.Areas.Select(SerializeArea).ToArray(),
            ["triggers"] = document.Triggers.Select(SerializeTrigger).ToArray()
        };
        if (includeAscii)
        {
            summary["terrainAscii"] = document.RenderAsciiTerrain();
            summary["elevationAscii"] = document.RenderAsciiElevation();
        }

        if (MapSymmetry.GetWarning(document.Width, document.Height, _session.Symmetry) is string warning)
        {
            summary["symmetryWarning"] = warning;
        }

        return summary;
    }

    private Dictionary<string, object?> BuildValidationPayload(MapValidationReport report)
    {
        var errors = report.Errors.Select(SerializeIssue).ToArray();
        var warnings = report.Warnings.Select(SerializeIssue).ToArray();
        return new Dictionary<string, object?>
        {
            ["mapId"] = _session.Document.Id,
            ["ok"] = report.Ok,
            ["errorCount"] = errors.Length,
            ["warningCount"] = warnings.Length,
            ["errors"] = errors,
            ["warnings"] = warnings
        };
    }

    private static Dictionary<string, object?> SerializeIssue(MapValidationIssue issue)
    {
        var data = new Dictionary<string, object?>
        {
            ["severity"] = issue.Severity == MapValidationSeverity.Error ? "error" : "warning",
            ["code"] = issue.Code,
            ["message"] = issue.Message
        };
        if (issue.FocusPoint is Vec2 focus)
        {
            data["focus"] = VecPayload(focus);
        }

        return data;
    }

    private static Dictionary<string, object?> SerializeMetadata(MapMetadata? metadata)
    {
        var data = new Dictionary<string, object?>();
        if (metadata is null)
        {
            return data;
        }

        AddIfNotNull(data, "layout", metadata.Layout);
        AddIfNotNull(data, "symmetry", metadata.Symmetry);
        AddIfNotNull(data, "author", metadata.Author);
        AddIfNotNull(data, "description", metadata.Description);
        if (metadata.BasesPerPlayer is int bases) data["basesPerPlayer"] = bases;
        if (metadata.LoamPerPlayer is int loam) data["loamPerPlayer"] = loam;
        if (metadata.LumenPerPlayer is int lumen) data["lumenPerPlayer"] = lumen;
        if (metadata.PathingTiles is int pathing) data["pathingTiles"] = pathing;
        if (metadata.WaterRoutes is int water) data["waterRoutes"] = water;
        return data;
    }

    private static Dictionary<string, object?> SerializePlayerSlot(ScenarioPlayerSlotDefinition slot)
    {
        var data = new Dictionary<string, object?>
        {
            ["slot"] = slot.Slot,
            ["controller"] = ControllerToken(slot.Controller),
            ["spawnDefaultHeadquarters"] = slot.SpawnDefaultHeadquarters
        };
        AddIfNotNull(data, "defaultRace", slot.DefaultRace);
        if (slot.TeamId is int team) data["team"] = team;
        if (slot.StartingLoam is int loam) data["startingLoam"] = loam;
        if (slot.StartingLumen is int lumen) data["startingLumen"] = lumen;
        if (slot.Roster is not null)
        {
            data["roster"] = SerializeRoster(slot.Roster);
        }

        return data;
    }

    private static Dictionary<string, object?>[] SerializeStarts(MapDocument document) =>
        document.Starts
            .OrderBy(start => start.Slot)
            .Select(start => new Dictionary<string, object?>
            {
                ["slot"] = start.Slot,
                ["x"] = start.Center.X,
                ["y"] = start.Center.Y
            })
            .ToArray();

    private static Dictionary<string, object?>[] SerializeNodes(MapDocument document) =>
        document.Nodes
            .Select((node, index) => new Dictionary<string, object?>
            {
                ["index"] = index,
                ["kind"] = node.Kind == ResourceKind.Loam ? "loam" : "lumen",
                ["x"] = node.Position.X,
                ["y"] = node.Position.Y,
                ["amount"] = node.Amount
            })
            .ToArray();

    private static Dictionary<string, object?>[] SerializeWatchtowers(MapDocument document) =>
        document.Watchtowers
            .Select(tower => new Dictionary<string, object?>
            {
                ["id"] = tower.Id,
                ["x"] = tower.Position.X,
                ["y"] = tower.Position.Y,
                ["vision"] = tower.Vision,
                ["captureRadius"] = tower.CaptureRadius
            })
            .ToArray();

    private static Dictionary<string, object?>[] SerializeDestructibles(MapDocument document) =>
        document.Destructibles
            .Select(item => new Dictionary<string, object?>
            {
                ["id"] = item.Id,
                ["x"] = item.Position.X,
                ["y"] = item.Position.Y,
                ["radius"] = item.Radius,
                ["hp"] = item.MaxHp
            })
            .ToArray();

    private static Dictionary<string, object?>[] SerializePreplacedUnits(MapDocument document) =>
        document.PreplacedUnits
            .Select(unit =>
            {
                var data = new Dictionary<string, object?>
                {
                    ["id"] = unit.Id,
                    ["ownerSlot"] = unit.OwnerSlot,
                    ["unitType"] = unit.UnitTypeId,
                    ["x"] = unit.Position.X,
                    ["y"] = unit.Position.Y,
                    ["initialOrder"] = unit.InitialOrder
                };
                AddIfNotNull(data, "tag", unit.Tag);
                AddIfNotNull(data, "displayName", unit.DisplayName);
                if (unit.StoryRole is StoryUnitRole role) data["storyRole"] = StoryUnitRoleToken(role);
                if (unit.Invulnerable) data["invulnerable"] = true;
                if (unit.RevivePolicy is StoryRevivePolicy revive) data["revivePolicy"] = StoryRevivePolicyToken(revive);
                if (MathF.Abs(unit.HpMultiplier - 1f) > 1e-6f) data["hpMultiplier"] = unit.HpMultiplier;
                if (MathF.Abs(unit.DamageMultiplier - 1f) > 1e-6f) data["damageMultiplier"] = unit.DamageMultiplier;
                if (MathF.Abs(unit.FacingDeg) > 1e-6f) data["facingDeg"] = unit.FacingDeg;
                if (unit.BossPhases is { Count: > 0 } phases)
                {
                    data["bossPhases"] = phases.Select(phase => new Dictionary<string, object?>
                    {
                        ["name"] = phase.Name,
                        ["healthPercentThreshold"] = phase.HealthPercentThreshold
                    }).ToArray();
                }

                return data;
            })
            .ToArray();

    private static Dictionary<string, object?>[] SerializePreplacedBuildings(MapDocument document) =>
        document.PreplacedBuildings
            .Select(building =>
            {
                var data = new Dictionary<string, object?>
                {
                    ["id"] = building.Id,
                    ["ownerSlot"] = building.OwnerSlot,
                    ["buildingType"] = building.BuildingTypeId,
                    ["x"] = building.Position.X,
                    ["y"] = building.Position.Y,
                    ["isComplete"] = building.IsComplete
                };
                AddIfNotNull(data, "tag", building.Tag);
                return data;
            })
            .ToArray();

    private static Dictionary<string, object?> SerializeArea(MapAreaDefinition area)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = area.Id,
            ["name"] = area.Name,
            ["shape"] = area.Shape == MapAreaShape.Rect ? "rect" : "circle",
            ["color"] = area.Color
        };
        if (area.Shape == MapAreaShape.Rect)
        {
            data["min"] = PointArray(area.Min);
            data["max"] = PointArray(area.Max);
        }
        else
        {
            data["center"] = PointArray(area.Center);
            data["radius"] = area.Radius;
        }

        return data;
    }

    private static Dictionary<string, object?> SerializeTrigger(MapTriggerDefinition trigger) => new()
    {
        ["id"] = trigger.Id,
        ["name"] = trigger.Name,
        ["enabled"] = trigger.Enabled,
        ["repeatable"] = trigger.Repeatable,
        ["cooldownTicks"] = trigger.CooldownTicks,
        ["maxExecutions"] = trigger.MaxExecutions,
        ["conditionLogic"] = trigger.ConditionLogic == TriggerConditionLogic.Any ? "any" : "all",
        ["conditions"] = trigger.ConditionList.Select(SerializeCondition).ToArray(),
        ["tasks"] = trigger.TaskList.Select(SerializeTask).ToArray()
    };

    private static Dictionary<string, object?> SerializeCondition(TriggerConditionDefinition condition)
    {
        var data = new Dictionary<string, object?>
        {
            ["kind"] = ConditionKindToken(condition.Kind),
            ["owner"] = condition.Owner,
            ["operator"] = OperatorToken(condition.Operator),
            ["count"] = condition.Count,
            ["ticks"] = condition.Ticks,
            ["amount"] = condition.Amount,
            ["value"] = condition.Value,
            ["negate"] = condition.Negate,
            ["excludeEchoes"] = condition.ExcludeEchoes,
            ["onlyIdle"] = condition.OnlyIdle
        };
        AddIfNotNull(data, "areaId", condition.AreaId);
        AddIfNotNull(data, "unitTypeId", condition.UnitTypeId);
        AddIfNotNull(data, "buildingTypeId", condition.BuildingTypeId);
        AddIfNotNull(data, "tag", condition.Tag);
        AddIfNotNull(data, "resourceKind", condition.ResourceKind);
        AddIfNotNull(data, "targetId", condition.TargetId);
        AddIfNotNull(data, "variableName", condition.VariableName);
        AddIfNotNull(data, "state", condition.StateToken);
        return data;
    }

    private static Dictionary<string, object?> SerializeTask(TriggerTaskDefinition task)
    {
        var data = new Dictionary<string, object?>
        {
            ["kind"] = TaskKindToken(task.Kind),
            ["owner"] = task.Owner,
            ["count"] = task.Count,
            ["lockTicks"] = task.LockTicks,
            ["loam"] = task.Loam,
            ["lumen"] = task.Lumen,
            ["durationTicks"] = task.DurationTicks,
            ["radius"] = task.Radius,
            ["value"] = task.Value,
            ["enabledValue"] = task.EnabledValue,
            ["excludeEchoes"] = task.ExcludeEchoes,
            ["onlyIdle"] = task.OnlyIdle
        };
        AddIfNotNull(data, "sourceAreaId", task.SourceAreaId);
        AddIfNotNull(data, "targetAreaId", task.TargetAreaId);
        if (task.TargetPosition is Vec2 target) data["targetPosition"] = PointArray(target);
        AddIfNotNull(data, "unitTypeId", task.UnitTypeId);
        AddIfNotNull(data, "buildingTypeId", task.BuildingTypeId);
        AddIfNotNull(data, "tag", task.Tag);
        AddIfNotNull(data, "postSpawnOrder", task.PostSpawnOrder);
        AddIfNotNull(data, "orderTargetAreaId", task.OrderTargetAreaId);
        if (task.OrderTargetPosition is Vec2 orderTarget) data["orderTargetPosition"] = PointArray(orderTarget);
        AddIfNotNull(data, "killMode", task.KillMode);
        AddIfNotNull(data, "speaker", task.Speaker);
        AddIfNotNull(data, "text", task.Text);
        AddIfNotNull(data, "pingKind", task.PingKind);
        AddIfNotNull(data, "variableName", task.VariableName);
        AddIfNotNull(data, "op", task.VariableOp);
        AddIfNotNull(data, "targetTriggerId", task.TargetTriggerId);
        AddIfNotNull(data, "targetId", task.TargetId);
        AddIfNotNull(data, "portraitOrFlipbookId", task.PortraitOrFlipbookId);
        AddIfNotNull(data, "state", task.StateToken);
        if (MathF.Abs(task.Intensity) > 1e-6f) data["intensity"] = task.Intensity;
        if (task.Options is { Count: > 0 } options)
        {
            data["options"] = options.Select(SerializeChoiceOption).ToArray();
        }
        if (task.Ids is { Count: > 0 } ids) data["ids"] = ids.ToArray();
        AddIfNotNull(data, "displayName", task.DisplayName);
        if (task.StoryRole is StoryUnitRole role) data["storyRole"] = StoryUnitRoleToken(role);
        if (MathF.Abs(task.FacingDeg) > 1e-6f) data["facingDeg"] = task.FacingDeg;
        if (task.RevivePolicy is StoryRevivePolicy revive) data["revivePolicy"] = StoryRevivePolicyToken(revive);
        return data;
    }

    private static Dictionary<string, object?> VecPayload(Vec2 value) => new()
    {
        ["x"] = value.X,
        ["y"] = value.Y
    };

    private static float[] PointArray(Vec2 value) => new[] { value.X, value.Y };

    private static void AddIfNotNull(Dictionary<string, object?> data, string key, object? value)
    {
        if (value is not null)
        {
            data[key] = value;
        }
    }

    // ---------------------------------------------------------------------
    // Terrain, grid & token helpers
    // ---------------------------------------------------------------------

    private static string InferShape(ToolArgs args)
    {
        if (args.Has("cells")) return "cells";
        if (args.Has("minX") || args.Has("minY") || args.Has("maxX") || args.Has("maxY")) return "rect";
        if (args.Has("cx") || args.Has("cy")) return "circle";
        if (args.Has("points") || args.Has("from")) return "line";
        return "cells";
    }

    private static IReadOnlyList<GridPos> ParseCells(IReadOnlyList<JsonElement> elements)
    {
        var cells = new List<GridPos>(elements.Count);
        foreach (var element in elements)
        {
            var position = ToolArgs.ParsePosition(element, "cells");
            cells.Add(new GridPos((int)MathF.Round(position.X), (int)MathF.Round(position.Y)));
        }

        return cells;
    }

    private static IReadOnlyList<GridPos> ParseLinePoints(ToolArgs args)
    {
        var points = new List<GridPos>();
        if (args.Has("points"))
        {
            foreach (var element in args.RequireArray("points"))
            {
                var position = ToolArgs.ParsePosition(element, "points");
                points.Add(new GridPos((int)MathF.Round(position.X), (int)MathF.Round(position.Y)));
            }
        }
        else if (args.GetPosition("from") is Vec2 from && args.GetPosition("to") is Vec2 to)
        {
            points.Add(new GridPos((int)MathF.Round(from.X), (int)MathF.Round(from.Y)));
            points.Add(new GridPos((int)MathF.Round(to.X), (int)MathF.Round(to.Y)));
        }
        else
        {
            throw new McpToolException("Line shape requires 'points' or both 'from' and 'to'.");
        }

        if (points.Count < 2)
        {
            throw new McpToolException("Line shape requires at least two points.");
        }

        return points;
    }

    private static IReadOnlyList<GridPos> CircleCells(GridPos center, int radius)
    {
        var cells = new List<GridPos>();
        for (var y = center.Y - radius; y <= center.Y + radius; y++)
        {
            for (var x = center.X - radius; x <= center.X + radius; x++)
            {
                var dx = x - center.X;
                var dy = y - center.Y;
                if (radius == 0 || dx * dx + dy * dy <= radius * radius)
                {
                    cells.Add(new GridPos(x, y));
                }
            }
        }

        return cells;
    }

    private static TerrainKind ParseTerrainKind(string token) => token.Trim().ToLowerInvariant() switch
    {
        "land" or "." or "tier" => TerrainKind.Land,
        "shallow_water" or "shallow" or "water" or "s" => TerrainKind.ShallowWater,
        "deep_water" or "deep" or "d" => TerrainKind.DeepWater,
        "bridge" or "b" => TerrainKind.Bridge,
        "cliff" or "#" => TerrainKind.Cliff,
        _ => throw new McpToolException($"Unknown terrain kind '{token}'.")
    };

    private static string TerrainKindToken(TerrainKind kind) => kind switch
    {
        TerrainKind.Land => "land",
        TerrainKind.ShallowWater => "shallow_water",
        TerrainKind.DeepWater => "deep_water",
        TerrainKind.Bridge => "bridge",
        TerrainKind.Cliff => "cliff",
        _ => "land"
    };

    private static ElevationEditOp ParseElevationOp(string token) => NormalizeToken(token.Trim()) switch
    {
        "set_tier" or "settier" or "set" or "tier" => ElevationEditOp.SetTier,
        "raise" or "raise_1" or "raise1" => ElevationEditOp.Raise,
        "lower" or "lower_1" or "lower1" => ElevationEditOp.Lower,
        "set_ramp" or "setramp" or "ramp" => ElevationEditOp.SetRamp,
        "clear_ramp" or "clearramp" => ElevationEditOp.ClearRamp,
        _ => throw new McpToolException($"Unknown elevation operation '{token}'.")
    };

    private static string ElevationOpToken(ElevationEditOp op) => op switch
    {
        ElevationEditOp.SetTier => "set_tier",
        ElevationEditOp.Raise => "raise",
        ElevationEditOp.Lower => "lower",
        ElevationEditOp.SetRamp => "set_ramp",
        ElevationEditOp.ClearRamp => "clear_ramp",
        _ => "set_tier"
    };

    private static ResourceKind ParseResourceKind(string token) => token.Trim().ToLowerInvariant() switch
    {
        "loam" => ResourceKind.Loam,
        "lumen" => ResourceKind.Lumen,
        _ => throw new McpToolException($"Unknown resource kind '{token}'.")
    };

    private static MapAreaShape ParseAreaShape(string token) => token.Trim().ToLowerInvariant() switch
    {
        "rect" or "rectangle" => MapAreaShape.Rect,
        "circle" => MapAreaShape.Circle,
        _ => throw new McpToolException($"Unknown area shape '{token}'.")
    };

    private static MapSymmetryMode ParseSymmetryMode(string? token) => token?.Trim().ToLowerInvariant() switch
    {
        null or "" or "none" or "off" => MapSymmetryMode.None,
        "rotational_180" or "rotational180" or "180" or "rot180" => MapSymmetryMode.Rotational180,
        "rotational_90" or "rotational90" or "90" or "rot90" => MapSymmetryMode.Rotational90,
        "mirror_x" or "mirrorx" or "mirror-x" => MapSymmetryMode.MirrorX,
        "mirror_y" or "mirrory" or "mirror-y" => MapSymmetryMode.MirrorY,
        _ => throw new McpToolException($"Unknown symmetry mode '{token}'.")
    };

    private static ScenarioSlotController ParseController(string token) => NormalizeToken(token.Trim()) switch
    {
        "default" or "" => ScenarioSlotController.Default,
        "human" or "local" or "player" => ScenarioSlotController.Human,
        "ai" or "economy_ai" or "economy" or "bot" => ScenarioSlotController.Ai,
        "scripted" or "trigger" => ScenarioSlotController.Scripted,
        _ => throw new McpToolException($"Unknown player controller '{token}'.")
    };

    private static string ControllerToken(ScenarioSlotController controller) => controller switch
    {
        ScenarioSlotController.Human => "human",
        ScenarioSlotController.Ai => "ai",
        ScenarioSlotController.Scripted => "scripted",
        _ => "default"
    };

    private static TriggerConditionKind ParseConditionKind(string token) => NormalizeToken(token.Trim()) switch
    {
        "unit_in_area" or "unitinarea" => TriggerConditionKind.UnitInArea,
        "building_in_area" or "buildinginarea" => TriggerConditionKind.BuildingInArea,
        "elapsed_ticks" or "elapsedticks" or "elapsed" => TriggerConditionKind.ElapsedTicks,
        "unit_count" or "unitcount" => TriggerConditionKind.UnitCount,
        "building_count" or "buildingcount" => TriggerConditionKind.BuildingCount,
        "player_resources" or "playerresources" or "resources" => TriggerConditionKind.PlayerResources,
        "watchtower_controlled" or "watchtowercontrolled" => TriggerConditionKind.WatchtowerControlled,
        "destructible_destroyed" or "destructibledestroyed" => TriggerConditionKind.DestructibleDestroyed,
        "variable_compare" or "variablecompare" => TriggerConditionKind.VariableCompare,
        "trigger_fired" or "triggerfired" => TriggerConditionKind.TriggerFired,
        "objective_state" or "objectivestate" => TriggerConditionKind.ObjectiveState,
        "story_sequence_finished" or "storysequencefinished" => TriggerConditionKind.StorySequenceFinished,
        "unit_health_percent_below" or "unithealthpercentbelow" => TriggerConditionKind.UnitHealthPercentBelow,
        "unit_dead" or "unitdead" => TriggerConditionKind.UnitDead,
        "story_choice_selected" or "storychoiceselected" => TriggerConditionKind.StoryChoiceSelected,
        "campaign_flag_compare" or "campaignflagcompare" => TriggerConditionKind.CampaignFlagCompare,
        "difficulty_compare" or "difficultycompare" => TriggerConditionKind.DifficultyCompare,
        "quiet_zone_state" or "quietzonestate" => TriggerConditionKind.QuietZoneState,
        _ => throw new McpToolException($"Unknown trigger condition kind '{token}'.")
    };

    private static string ConditionKindToken(TriggerConditionKind kind) => kind switch
    {
        TriggerConditionKind.UnitInArea => "unit_in_area",
        TriggerConditionKind.BuildingInArea => "building_in_area",
        TriggerConditionKind.ElapsedTicks => "elapsed_ticks",
        TriggerConditionKind.UnitCount => "unit_count",
        TriggerConditionKind.BuildingCount => "building_count",
        TriggerConditionKind.PlayerResources => "player_resources",
        TriggerConditionKind.WatchtowerControlled => "watchtower_controlled",
        TriggerConditionKind.DestructibleDestroyed => "destructible_destroyed",
        TriggerConditionKind.VariableCompare => "variable_compare",
        TriggerConditionKind.TriggerFired => "trigger_fired",
        TriggerConditionKind.ObjectiveState => "objective_state",
        TriggerConditionKind.StorySequenceFinished => "story_sequence_finished",
        TriggerConditionKind.UnitHealthPercentBelow => "unit_health_percent_below",
        TriggerConditionKind.UnitDead => "unit_dead",
        TriggerConditionKind.StoryChoiceSelected => "story_choice_selected",
        TriggerConditionKind.CampaignFlagCompare => "campaign_flag_compare",
        TriggerConditionKind.DifficultyCompare => "difficulty_compare",
        TriggerConditionKind.QuietZoneState => "quiet_zone_state",
        _ => "unit_in_area"
    };

    private static TriggerTaskKind ParseTaskKind(string token) => NormalizeToken(token.Trim()) switch
    {
        "order_units_attack_move" or "orderunitsattackmove" or "attack_move" => TriggerTaskKind.OrderUnitsAttackMove,
        "order_units_move" or "orderunitsmove" or "move_units" => TriggerTaskKind.OrderUnitsMove,
        "order_units_patrol" or "orderunitspatrol" or "patrol_units" => TriggerTaskKind.OrderUnitsPatrol,
        "order_units_hold" or "orderunitshold" or "hold_units" => TriggerTaskKind.OrderUnitsHold,
        "order_units_stop" or "orderunitsstop" or "stop_units" => TriggerTaskKind.OrderUnitsStop,
        "spawn_units" or "spawnunits" => TriggerTaskKind.SpawnUnits,
        "spawn_building" or "spawnbuilding" => TriggerTaskKind.SpawnBuilding,
        "remove_units" or "removeunits" => TriggerTaskKind.RemoveUnits,
        "grant_resources" or "grantresources" => TriggerTaskKind.GrantResources,
        "show_message" or "showmessage" or "message" => TriggerTaskKind.ShowMessage,
        "ping_minimap" or "pingminimap" or "ping" => TriggerTaskKind.PingMinimap,
        "reveal_area" or "revealarea" => TriggerTaskKind.RevealArea,
        "set_variable" or "setvariable" => TriggerTaskKind.SetVariable,
        "set_trigger_enabled" or "settriggerenabled" or "toggle_trigger" => TriggerTaskKind.SetTriggerEnabled,
        "end_match" or "endmatch" => TriggerTaskKind.EndMatch,
        "play_story_sequence" or "playstorysequence" or "start_sequence" => TriggerTaskKind.PlayStorySequence,
        "show_dialogue" or "showdialogue" or "dialogue" => TriggerTaskKind.ShowDialogue,
        "show_story_choice" or "showstorychoice" or "story_choice" => TriggerTaskKind.ShowStoryChoice,
        "play_bark" or "playbark" or "bark" => TriggerTaskKind.PlayBark,
        "camera_shot" or "camerashot" => TriggerTaskKind.CameraShot,
        "end_camera_shot" or "endcamerashot" => TriggerTaskKind.EndCameraShot,
        "letterbox" => TriggerTaskKind.Letterbox,
        "fade_screen" or "fadescreen" or "fade" => TriggerTaskKind.FadeScreen,
        "set_hud_visible" or "sethudvisible" or "hud" => TriggerTaskKind.SetHudVisible,
        "play_audio" or "playaudio" or "audio" => TriggerTaskKind.PlayAudio,
        "set_music_mood" or "setmusicmood" or "music_mood" => TriggerTaskKind.SetMusicMood,
        "set_atmosphere" or "setatmosphere" or "atmosphere" => TriggerTaskKind.SetAtmosphere,
        "spawn_vfx_cue" or "spawnvfxcue" or "vfx_cue" => TriggerTaskKind.SpawnVfxCue,
        "lock_input" or "lockinput" => TriggerTaskKind.LockInput,
        "unlock_input" or "unlockinput" => TriggerTaskKind.UnlockInput,
        "add_objective" or "addobjective" => TriggerTaskKind.AddObjective,
        "complete_objective" or "completeobjective" => TriggerTaskKind.CompleteObjective,
        "fail_objective" or "failobjective" => TriggerTaskKind.FailObjective,
        "update_objective_counter" or "updateobjectivecounter" => TriggerTaskKind.UpdateObjectiveCounter,
        "choreograph_units" or "choreographunits" or "choreograph" => TriggerTaskKind.ChoreographUnits,
        "set_ai_paused" or "setaipaused" or "pause_ai" => TriggerTaskKind.SetAiPaused,
        "unlock_roster" or "unlockroster" => TriggerTaskKind.UnlockRoster,
        "set_campaign_flag" or "setcampaignflag" or "campaign_flag" => TriggerTaskKind.SetCampaignFlag,
        "modify_terrain" or "modifyterrain" => TriggerTaskKind.ModifyTerrain,
        "set_quiet_zone" or "setquietzone" => TriggerTaskKind.SetQuietZone,
        _ => throw new McpToolException($"Unknown trigger task kind '{token}'.")
    };

    private static string TaskKindToken(TriggerTaskKind kind) => kind switch
    {
        TriggerTaskKind.OrderUnitsAttackMove => "order_units_attack_move",
        TriggerTaskKind.OrderUnitsMove => "order_units_move",
        TriggerTaskKind.OrderUnitsPatrol => "order_units_patrol",
        TriggerTaskKind.OrderUnitsHold => "order_units_hold",
        TriggerTaskKind.OrderUnitsStop => "order_units_stop",
        TriggerTaskKind.SpawnUnits => "spawn_units",
        TriggerTaskKind.SpawnBuilding => "spawn_building",
        TriggerTaskKind.RemoveUnits => "remove_units",
        TriggerTaskKind.GrantResources => "grant_resources",
        TriggerTaskKind.ShowMessage => "show_message",
        TriggerTaskKind.PingMinimap => "ping_minimap",
        TriggerTaskKind.RevealArea => "reveal_area",
        TriggerTaskKind.SetVariable => "set_variable",
        TriggerTaskKind.SetTriggerEnabled => "set_trigger_enabled",
        TriggerTaskKind.EndMatch => "end_match",
        TriggerTaskKind.PlayStorySequence => "play_story_sequence",
        TriggerTaskKind.ShowDialogue => "show_dialogue",
        TriggerTaskKind.ShowStoryChoice => "show_story_choice",
        TriggerTaskKind.PlayBark => "play_bark",
        TriggerTaskKind.CameraShot => "camera_shot",
        TriggerTaskKind.EndCameraShot => "end_camera_shot",
        TriggerTaskKind.Letterbox => "letterbox",
        TriggerTaskKind.FadeScreen => "fade_screen",
        TriggerTaskKind.SetHudVisible => "set_hud_visible",
        TriggerTaskKind.PlayAudio => "play_audio",
        TriggerTaskKind.SetMusicMood => "set_music_mood",
        TriggerTaskKind.SetAtmosphere => "set_atmosphere",
        TriggerTaskKind.SpawnVfxCue => "spawn_vfx_cue",
        TriggerTaskKind.LockInput => "lock_input",
        TriggerTaskKind.UnlockInput => "unlock_input",
        TriggerTaskKind.AddObjective => "add_objective",
        TriggerTaskKind.CompleteObjective => "complete_objective",
        TriggerTaskKind.FailObjective => "fail_objective",
        TriggerTaskKind.UpdateObjectiveCounter => "update_objective_counter",
        TriggerTaskKind.ChoreographUnits => "choreograph_units",
        TriggerTaskKind.SetAiPaused => "set_ai_paused",
        TriggerTaskKind.UnlockRoster => "unlock_roster",
        TriggerTaskKind.SetCampaignFlag => "set_campaign_flag",
        TriggerTaskKind.ModifyTerrain => "modify_terrain",
        TriggerTaskKind.SetQuietZone => "set_quiet_zone",
        _ => "show_message"
    };

    private static ComparisonOperator ParseComparisonOperator(string token)
    {
        var trimmed = token.Trim();
        return trimmed switch
        {
            ">=" or "greater_or_equal" or "gte" => ComparisonOperator.GreaterOrEqual,
            ">" or "greater" or "gt" => ComparisonOperator.Greater,
            "==" or "=" or "equal" or "eq" => ComparisonOperator.Equal,
            "!=" or "not_equal" or "ne" => ComparisonOperator.NotEqual,
            "<=" or "less_or_equal" or "lte" => ComparisonOperator.LessOrEqual,
            "<" or "less" or "lt" => ComparisonOperator.Less,
            _ => ParseComparisonOperatorNormalized(NormalizeToken(trimmed))
        };
    }

    private static ComparisonOperator ParseComparisonOperatorNormalized(string token) => token switch
    {
        "greater_or_equal" or "greaterorequal" => ComparisonOperator.GreaterOrEqual,
        "greater" => ComparisonOperator.Greater,
        "equal" => ComparisonOperator.Equal,
        "not_equal" or "notequal" => ComparisonOperator.NotEqual,
        "less_or_equal" or "lessorequal" => ComparisonOperator.LessOrEqual,
        "less" => ComparisonOperator.Less,
        _ => throw new McpToolException($"Unknown comparison operator '{token}'.")
    };

    private static string OperatorToken(ComparisonOperator op) => op switch
    {
        ComparisonOperator.GreaterOrEqual => ">=",
        ComparisonOperator.Greater => ">",
        ComparisonOperator.Equal => "==",
        ComparisonOperator.NotEqual => "!=",
        ComparisonOperator.LessOrEqual => "<=",
        ComparisonOperator.Less => "<",
        _ => ">="
    };

    private static string NormalizeToken(string token)
    {
        var builder = new StringBuilder(token.Length + 4);
        for (var i = 0; i < token.Length; i++)
        {
            var ch = token[i];
            if (char.IsUpper(ch))
            {
                if (builder.Length > 0 && builder[^1] != '_')
                {
                    builder.Append('_');
                }

                builder.Append(char.ToLowerInvariant(ch));
            }
            else if (ch == '-' || char.IsWhiteSpace(ch))
            {
                builder.Append('_');
            }
            else
            {
                builder.Append(ch);
            }
        }

        return builder.ToString();
    }
}

/// <summary>Typed access to one tool call's JSON arguments with clear validation errors.</summary>
internal sealed class ToolArgs
{
    private readonly JsonElement? _root;

    public ToolArgs(JsonElement? root)
    {
        if (root.HasValue && root.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Tool arguments must be a JSON object.");
        }

        _root = root;
    }

    private bool TryGet(string name, out JsonElement value)
    {
        if (_root.HasValue && _root.Value.TryGetProperty(name, out value))
        {
            return true;
        }

        value = default;
        return false;
    }

    public bool Has(string name) => TryGet(name, out var value) && value.ValueKind != JsonValueKind.Null;

    public bool HasProperty(string name) => TryGet(name, out _);

    public JsonElement? GetRaw(string name) => TryGet(name, out var value) ? value.Clone() : null;

    public string? GetString(string name)
    {
        if (!TryGet(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new McpToolException($"Argument '{name}' must be a string.");
        }

        return value.GetString();
    }

    public string RequireString(string name)
    {
        var value = GetString(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new McpToolException($"Argument '{name}' is required.");
        }

        return value;
    }

    public int? GetNullableInt(string name)
    {
        if (!TryGet(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number)
        {
            if (value.TryGetInt32(out var integer))
            {
                return integer;
            }

            if (value.TryGetDouble(out var real) &&
                double.IsFinite(real) &&
                real == Math.Floor(real) &&
                real >= int.MinValue &&
                real <= int.MaxValue)
            {
                return (int)real;
            }
        }

        if (value.ValueKind == JsonValueKind.String &&
            int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }

        throw new McpToolException($"Argument '{name}' must be an integer.");
    }

    public int GetInt(string name, int defaultValue) => GetNullableInt(name) ?? defaultValue;

    public int RequireInt(string name) =>
        GetNullableInt(name) ?? throw new McpToolException($"Argument '{name}' is required.");

    public double? GetNullableDouble(string name)
    {
        if (!TryGet(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number)
        {
            if (value.TryGetDouble(out var number) && double.IsFinite(number))
            {
                return number;
            }
        }

        if (value.ValueKind == JsonValueKind.String &&
            double.TryParse(
                value.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsed) &&
            double.IsFinite(parsed))
        {
            return parsed;
        }

        throw new McpToolException($"Argument '{name}' must be a number.");
    }

    public double GetDouble(string name, double defaultValue) =>
        GetNullableDouble(name) ?? defaultValue;

    public float GetFloat(string name, float defaultValue) =>
        (float)(GetNullableDouble(name) ?? defaultValue);

    public float RequireFloat(string name) =>
        (float)(GetNullableDouble(name) ?? throw new McpToolException($"Argument '{name}' is required."));

    public bool GetBool(string name, bool defaultValue) =>
        GetNullableBool(name) ?? defaultValue;

    public bool? GetNullableBool(string name)
    {
        if (!TryGet(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new McpToolException($"Argument '{name}' must be a boolean.")
        };
    }

    public IReadOnlyList<JsonElement> RequireArray(string name) =>
        GetOptionalArray(name) ?? throw new McpToolException($"Argument '{name}' is required.");

    public IReadOnlyList<JsonElement>? GetOptionalArray(string name)
    {
        if (!TryGet(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException($"Argument '{name}' must be an array.");
        }

        return value.EnumerateArray().Select(element => element.Clone()).ToArray();
    }

    public Vec2? GetPosition(string name) =>
        TryGet(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? ParsePosition(value, name)
            : null;

    public Vec2 RequirePosition(string name) =>
        GetPosition(name) ?? throw new McpToolException($"Argument '{name}' is required.");

    public Vec2 RequireXY(string xName, string yName) =>
        new(RequireFloat(xName), RequireFloat(yName));

    public static Vec2 ParsePosition(JsonElement value, string label)
    {
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 2)
        {
            return new Vec2(
                ReadNumber(value[0], label),
                ReadNumber(value[1], label));
        }

        if (value.ValueKind == JsonValueKind.Object &&
            value.TryGetProperty("x", out var xValue) &&
            value.TryGetProperty("y", out var yValue))
        {
            return new Vec2(ReadNumber(xValue, label), ReadNumber(yValue, label));
        }

        throw new McpToolException(
            $"Argument '{label}' must be an [x,y] array or an object with x and y.");
    }

    private static float ReadNumber(JsonElement value, string label)
    {
        if (value.ValueKind == JsonValueKind.Number &&
            value.TryGetDouble(out var number) &&
            double.IsFinite(number))
        {
            return (float)number;
        }

        throw new McpToolException($"Argument '{label}' must contain numeric coordinates.");
    }
}
