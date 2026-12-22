using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Vibecraft.Sim.Tests;

public class MapEditorMcpTests
{
    private static readonly string[] ExpectedTools =
    {
        "list_maps", "new_map", "open_map", "save_map", "get_map_summary", "undo", "redo",
        "get_terrain_region", "paint_terrain", "paint_elevation", "set_biome_and_metadata",
        "upsert_start", "remove_start", "upsert_resource_node", "remove_resource_node",
        "stamp_base", "upsert_watchtower", "remove_watchtower", "upsert_destructible",
        "remove_destructible", "place_unit", "remove_unit", "place_building", "remove_building",
        "configure_players", "upsert_area", "remove_area", "upsert_trigger", "remove_trigger",
        "list_catalog", "validate_map", "simulate_playtest", "bridge_control",
        "get_story", "set_mission_story", "get_player_roster", "set_player_roster",
        "upsert_objective", "remove_objective", "list_objectives",
        "upsert_camera_shot", "remove_camera_shot", "list_camera_shots",
        "upsert_story_sequence", "remove_story_sequence", "list_story_sequences",
        "upsert_story_bark", "remove_story_bark", "list_story_barks",
        "upsert_narrative_prop", "remove_narrative_prop", "upsert_quiet_zone", "remove_quiet_zone",
        "upsert_campaign_manifest", "upsert_intermission", "upsert_doctrine",
        "validate_campaign", "export_campaign_pack", "import_campaign_pack",
        "capture_shot_preview", "simulate_branch_matrix", "analyze_mission_pacing",
        "audit_campaign_continuity", "generate_storyboard_report"
    };

    [Fact]
    public void Protocol_Initialize_ListsAllToolsResourcesAndPrompts()
    {
        using var client = McpTestClient.Start();

        var init = client.Call("initialize", new JsonObject
        {
            ["protocolVersion"] = "2024-11-05",
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "mcp-tests", ["version"] = "1.0" }
        })!.AsObject();
        Assert.Equal("2024-11-05", init["protocolVersion"]!.GetValue<string>());
        Assert.Equal("vibecraft-map-editor", init["serverInfo"]!["name"]!.GetValue<string>());
        Assert.NotNull(init["capabilities"]!["tools"]);
        Assert.NotNull(init["capabilities"]!["resources"]);
        Assert.NotNull(init["capabilities"]!["prompts"]);

        var requestedVersion = client.Call("initialize", new JsonObject
        {
            ["protocolVersion"] = "2025-03-26",
            ["capabilities"] = new JsonObject()
        })!.AsObject();
        Assert.Equal("2025-03-26", requestedVersion["protocolVersion"]!.GetValue<string>());

        client.Notify("notifications/initialized");

        var pong = client.Call("ping")!.AsObject();
        Assert.Empty(pong);

        var tools = client.Call("tools/list")!.AsObject()["tools"]!.AsArray();
        Assert.Equal(64, tools.Count);
        var names = tools.Select(tool => tool!["name"]!.GetValue<string>()).ToHashSet();
        Assert.Equal(ExpectedTools.ToHashSet(), names);
        foreach (var tool in tools)
        {
            Assert.False(string.IsNullOrWhiteSpace(tool!["description"]!.GetValue<string>()));
            Assert.Equal("object", tool["inputSchema"]!["type"]!.GetValue<string>());
        }

        var resources = client.Call("resources/list")!.AsObject()["resources"]!.AsArray();
        Assert.Equal(
            new[]
            {
                "vibecraft://catalog/summary",
                "vibecraft://maps/list",
                "vibecraft://map/current",
                "vibecraft://map/validation"
            }.ToHashSet(),
            resources.Select(resource => resource!["uri"]!.GetValue<string>()).ToHashSet());

        foreach (var resource in resources)
        {
            var uri = resource!["uri"]!.GetValue<string>();
            var read = client.Call("resources/read", new JsonObject { ["uri"] = uri })!.AsObject();
            var contents = read["contents"]!.AsArray();
            Assert.Single(contents);
            Assert.Equal(uri, contents[0]!["uri"]!.GetValue<string>());
            Assert.Equal("application/json", contents[0]!["mimeType"]!.GetValue<string>());
            var payload = JsonNode.Parse(contents[0]!["text"]!.GetValue<string>());
            Assert.NotNull(payload);
            if (uri == "vibecraft://catalog/summary")
            {
                var catalog = payload!.AsObject();
                Assert.True(catalog["races"]!.AsArray().Count >= 3);
                Assert.Equal(18, catalog["conditionKinds"]!.AsArray().Count);
                Assert.Equal(40, catalog["taskKinds"]!.AsArray().Count);
                Assert.Contains("unit_in_area", catalog["conditionKinds"]!.AsArray().Select(node => node!.GetValue<string>()));
                Assert.Contains(
                    "order_units_attack_move",
                    catalog["taskKinds"]!.AsArray().Select(node => node!.GetValue<string>()));
            }
            else if (uri == "vibecraft://maps/list")
            {
                var count = payload!.AsObject()["count"]!.GetValue<int>();
                Assert.True(count >= 54, $"Expected at least 54 discovered maps, got {count}.");
            }
        }

        var prompts = client.Call("prompts/list")!.AsObject()["prompts"]!.AsArray();
        Assert.Equal(
            new[] { "create_competitive_map", "create_trigger_ambush_scenario" }.ToHashSet(),
            prompts.Select(prompt => prompt!["name"]!.GetValue<string>()).ToHashSet());
        foreach (var promptName in new[] { "create_competitive_map", "create_trigger_ambush_scenario" })
        {
            var prompt = client.Call("prompts/get", new JsonObject
            {
                ["name"] = promptName,
                ["arguments"] = new JsonObject { ["mapId"] = "prompt_test" }
            })!.AsObject();
            var text = prompt["messages"]![0]!["content"]!["text"]!.GetValue<string>();
            Assert.Contains(promptName == "create_competitive_map" ? "new_map" : "upsert_trigger", text);
        }

        var unknownMethod = client.CallExpectError("does/not/exist");
        Assert.Equal(-32601, unknownMethod["code"]!.GetValue<int>());
        var unknownTool = client.CallExpectError("tools/call", new JsonObject
        {
            ["name"] = "no_such_tool",
            ["arguments"] = new JsonObject()
        });
        Assert.Equal(-32602, unknownTool["code"]!.GetValue<int>());
        var unknownResource = client.CallExpectError("resources/read", new JsonObject
        {
            ["uri"] = "vibecraft://missing"
        });
        Assert.Equal(-32002, unknownResource["code"]!.GetValue<int>());
    }

    [Fact]
    public void AmbushScenario_EndToEnd_AuthorValidatePlaytestAndSave()
    {
        using var client = McpTestClient.Start();

        var opened = client.CallTool("open_map", new JsonObject { ["id"] = "hearthline_crossing" });
        Assert.Equal("hearthline_crossing", opened["map"]!["id"]!.GetValue<string>());
        Assert.EndsWith("hearthline_crossing.json", opened["sourcePath"]!.GetValue<string>());
        Assert.True(opened["validation"]!["ok"]!.GetValue<bool>());
        Assert.Equal(0, opened["validation"]!["errorCount"]!.GetValue<int>());

        var created = client.CallTool("new_map", new JsonObject
        {
            ["id"] = "ambush_crossing",
            ["name"] = "Ambush Crossing",
            ["width"] = 40,
            ["height"] = 20,
            ["biome"] = "hearthline_meadow"
        });
        Assert.Equal("ambush_crossing", created["map"]!["id"]!.GetValue<string>());
        Assert.Equal(40, created["map"]!["width"]!.GetValue<int>());
        Assert.Equal(20, created["map"]!["height"]!.GetValue<int>());

        var baseOne = client.CallTool("stamp_base", new JsonObject
        {
            ["x"] = 6,
            ["y"] = 10,
            ["isMainBase"] = true,
            ["arcAngleDeg"] = 0,
            ["addStartSlot"] = true
        });
        Assert.Single(baseOne["starts"]!.AsArray());
        Assert.Equal(10, baseOne["nodes"]!.AsArray().Count);
        Assert.Single(baseOne["baseSites"]!.AsArray());

        var baseTwo = client.CallTool("stamp_base", new JsonObject
        {
            ["x"] = 33,
            ["y"] = 10,
            ["isMainBase"] = true,
            ["arcAngleDeg"] = 180,
            ["addStartSlot"] = true
        });
        var starts = baseTwo["starts"]!.AsArray();
        Assert.Equal(2, starts.Count);
        Assert.Equal(0, starts[0]!["slot"]!.GetValue<int>());
        Assert.Equal(1, starts[1]!["slot"]!.GetValue<int>());
        Assert.Equal(20, baseTwo["nodes"]!.AsArray().Count);

        var configured = client.CallTool("configure_players", new JsonObject
        {
            ["players"] = new JsonArray
            {
                new JsonObject
                {
                    ["slot"] = 0,
                    ["defaultRace"] = "earthans",
                    ["controller"] = "human",
                    ["spawnDefaultHeadquarters"] = false
                },
                new JsonObject
                {
                    ["slot"] = 1,
                    ["defaultRace"] = "earthans",
                    ["controller"] = "scripted",
                    ["spawnDefaultHeadquarters"] = false
                }
            }
        });
        var playerSlots = configured["playerSlots"]!.AsArray();
        Assert.Equal(2, playerSlots.Count);
        Assert.Equal("human", playerSlots[0]!["controller"]!.GetValue<string>());
        Assert.False(playerSlots[0]!["spawnDefaultHeadquarters"]!.GetValue<bool>());

        void UpsertCircleArea(string id, string name, double x, double y, double radius)
        {
            var response = client.CallTool("upsert_area", new JsonObject
            {
                ["id"] = id,
                ["name"] = name,
                ["shape"] = "circle",
                ["center"] = new JsonArray(x, y),
                ["radius"] = radius
            });
            Assert.Equal(id, response["area"]!["id"]!.GetValue<string>());
            Assert.Equal("circle", response["area"]!["shape"]!.GetValue<string>());
            Assert.Equal(radius, response["area"]!["radius"]!.GetValue<double>(), 4);
        }

        UpsertCircleArea("area_x", "Area X", 7, 10, 1.5);
        UpsertCircleArea("area_y", "Area Y", 16, 4, 2.5);
        UpsertCircleArea("area_z", "Area Z", 16, 16, 2.5);

        var scout = client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "scout",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.artisan",
            ["x"] = 3,
            ["y"] = 10,
            ["tag"] = "scout"
        });
        Assert.Single(scout["units"]!.AsArray());
        Assert.Equal("scout", scout["units"]![0]!["tag"]!.GetValue<string>());
        Assert.Equal("idle", scout["units"]![0]!["initialOrder"]!.GetValue<string>());

        foreach (var (unitId, x, y) in new[] { ("ambush_1", 16.0, 4.0), ("ambush_2", 16.5, 4.5) })
        {
            client.CallTool("place_unit", new JsonObject
            {
                ["id"] = unitId,
                ["ownerSlot"] = 1,
                ["unitType"] = "earthans.banner_guard",
                ["x"] = x,
                ["y"] = y,
                ["tag"] = "ridge_ambush",
                ["initialOrder"] = "hold"
            });
        }

        var triggerResponse = client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "trig_bridge_ambush",
            ["name"] = "Bridge Ambush Counterattack",
            ["conditions"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "unit_in_area",
                    ["owner"] = "player",
                    ["areaId"] = "area_x",
                    ["operator"] = ">=",
                    ["count"] = 1
                }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "show_message",
                    ["speaker"] = "Scout Report",
                    ["text"] = "Enemy flankers spotted on the northern ridge!"
                },
                new JsonObject
                {
                    ["kind"] = "ping_minimap",
                    ["targetAreaId"] = "area_y",
                    ["pingKind"] = "attack"
                },
                new JsonObject
                {
                    ["kind"] = "order_units_attack_move",
                    ["owner"] = "enemy",
                    ["sourceAreaId"] = "area_y",
                    ["targetAreaId"] = "area_z",
                    ["lockTicks"] = 300
                }
            }
        });
        var trigger = triggerResponse["trigger"]!;
        Assert.Equal("trig_bridge_ambush", trigger["id"]!.GetValue<string>());
        Assert.Equal("all", trigger["conditionLogic"]!.GetValue<string>());
        Assert.Equal("unit_in_area", trigger["conditions"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal("area_x", trigger["conditions"]![0]!["areaId"]!.GetValue<string>());
        Assert.Equal("order_units_attack_move", trigger["tasks"]![2]!["kind"]!.GetValue<string>());
        Assert.Equal("area_y", trigger["tasks"]![2]!["sourceAreaId"]!.GetValue<string>());
        Assert.Equal("area_z", trigger["tasks"]![2]!["targetAreaId"]!.GetValue<string>());

        var validation = client.CallTool("validate_map");
        Assert.True(validation["ok"]!.GetValue<bool>(), validation.ToJsonString());
        Assert.Equal(0, validation["errorCount"]!.GetValue<int>());
        Assert.Equal(0, validation["warningCount"]!.GetValue<int>());

        var currentResource = client.Call("resources/read", new JsonObject
        {
            ["uri"] = "vibecraft://map/current"
        });
        var currentSummary = JsonNode.Parse(
            currentResource!["contents"]![0]!["text"]!.GetValue<string>())!.AsObject();
        Assert.Equal("ambush_crossing", currentSummary["id"]!.GetValue<string>());
        Assert.Equal(3, currentSummary["counts"]!["areas"]!.GetValue<int>());
        Assert.Equal(1, currentSummary["counts"]!["triggers"]!.GetValue<int>());
        var validationResource = client.Call("resources/read", new JsonObject
        {
            ["uri"] = "vibecraft://map/validation"
        });
        var validationPayload = JsonNode.Parse(
            validationResource!["contents"]![0]!["text"]!.GetValue<string>())!.AsObject();
        Assert.True(validationPayload["ok"]!.GetValue<bool>());

        var playtestArgs = new JsonObject
        {
            ["ticks"] = 150,
            ["commands"] = new JsonArray
            {
                new JsonObject
                {
                    ["tick"] = 0,
                    ["playerId"] = 0,
                    ["kind"] = "move",
                    ["unitTag"] = "scout",
                    ["targetAreaId"] = "area_x"
                }
            }
        };
        var playtest = client.CallTool("simulate_playtest", playtestArgs);
        Assert.Equal("ongoing", playtest["outcome"]!.GetValue<string>());
        Assert.Equal(1, playtest["commandsExecuted"]!.GetValue<int>());
        Assert.Equal(0, playtest["commandsSkipped"]!.GetValue<int>());
        Assert.Equal(150, playtest["ticksSimulated"]!.GetValue<int>());
        Assert.False(string.IsNullOrWhiteSpace(playtest["determinismHash"]!.GetValue<string>()));

        var events = playtest["triggerEvents"]!.AsArray();
        Assert.Single(events);
        Assert.Equal("trig_bridge_ambush", events[0]!["triggerId"]!.GetValue<string>());
        Assert.True(events[0]!["tick"]!.GetValue<int>() > 1, "Trigger must wait for the scout to enter Area X.");
        var tasksExecuted = events[0]!["tasksExecuted"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
        Assert.Contains("ShowMessage", tasksExecuted);
        Assert.Contains("PingMinimap", tasksExecuted);
        Assert.Contains("OrderUnitsAttackMove", tasksExecuted);

        var messages = playtest["messages"]!.AsArray();
        Assert.Single(messages);
        Assert.Equal("Scout Report", messages[0]!["speaker"]!.GetValue<string>());
        Assert.Equal("Enemy flankers spotted on the northern ridge!", messages[0]!["text"]!.GetValue<string>());
        var pings = playtest["pings"]!.AsArray();
        Assert.Single(pings);
        Assert.Equal("attack", pings[0]!["pingKind"]!.GetValue<string>());
        Assert.Equal(16, pings[0]!["x"]!.GetValue<float>(), 3);
        Assert.Equal(4, pings[0]!["y"]!.GetValue<float>(), 3);
        Assert.NotNull(playtest["variables"]);

        var units = playtest["unitSummaries"]!.AsArray();
        var scoutSummary = units.Single(unit => unit!["tag"]?.GetValue<string>() == "scout")!;
        var scoutDistanceToAreaX = Distance(scoutSummary, 7, 10);
        Assert.True(scoutDistanceToAreaX <= 1.6, $"Scout should have entered Area X (distance {scoutDistanceToAreaX}).");

        var ambushUnits = units.Where(unit => unit!["tag"]?.GetValue<string>() == "ridge_ambush").ToArray();
        Assert.Equal(2, ambushUnits.Length);
        foreach (var ambushUnit in ambushUnits)
        {
            Assert.True(ambushUnit!["alive"]!.GetValue<bool>());
            var distanceToAreaZ = Distance(ambushUnit, 16, 16);
            Assert.True(
                distanceToAreaZ < 3.0,
                $"Ambush unit should have marched to Area Z; distance was {distanceToAreaZ:0.00}.");
            Assert.True(ambushUnit["y"]!.GetValue<float>() > 12f, "Ambush unit should have moved south toward Area Z.");
        }

        var repeatPlaytest = client.CallTool("simulate_playtest", playtestArgs.DeepClone().AsObject());
        Assert.Equal(
            playtest["determinismHash"]!.GetValue<string>(),
            repeatPlaytest["determinismHash"]!.GetValue<string>());
        Assert.Equal(
            events[0]!["tick"]!.GetValue<int>(),
            repeatPlaytest["triggerEvents"]![0]!["tick"]!.GetValue<int>());

        var saved = client.CallTool("save_map", new JsonObject { ["asCustomId"] = "ambush_crossing" });
        var savedPath = saved["savedPath"]!.GetValue<string>();
        Assert.True(File.Exists(savedPath), $"Saved map file was not found at {savedPath}.");
        Assert.Equal(client.CustomMapsDir, Path.GetDirectoryName(savedPath));
        Assert.EndsWith("ambush_crossing.vcmap.json", savedPath);
        Assert.True(saved["validation"]!["ok"]!.GetValue<bool>());

        var listed = client.CallTool("list_maps", new JsonObject { ["category"] = "custom" });
        Assert.Equal(1, listed["count"]!.GetValue<int>());
        Assert.Equal("ambush_crossing", listed["maps"]![0]!["id"]!.GetValue<string>());
        Assert.Equal(1, listed["maps"]![0]!["triggerCount"]!.GetValue<int>());
        Assert.Equal(1, listed["maps"]![0]!["triggers"]!.GetValue<int>());

        var reopened = client.CallTool("open_map", new JsonObject { ["id"] = "ambush_crossing" });
        Assert.Equal("ambush_crossing", reopened["map"]!["id"]!.GetValue<string>());
        Assert.Equal(savedPath, reopened["sourcePath"]!.GetValue<string>());
        Assert.True(reopened["validation"]!["ok"]!.GetValue<bool>());
        Assert.Equal(1, reopened["map"]!["counts"]!["triggers"]!.GetValue<int>());
        Assert.Equal(3, reopened["map"]!["counts"]!["areas"]!.GetValue<int>());
        Assert.Equal(3, reopened["map"]!["counts"]!["preplacedUnits"]!.GetValue<int>());

        var allMaps = client.CallTool("list_maps");
        Assert.Equal(63, allMaps["count"]!.GetValue<int>());
    }

    [Fact]
    public void ToolSurface_TerrainMetadataObjectsUndoRedoCatalogAndErrors()
    {
        using var client = McpTestClient.Start();

        Assert.Equal(62, client.CallTool("list_maps")["count"]!.GetValue<int>());
        Assert.Equal(8, client.CallTool("list_maps", new JsonObject { ["category"] = "skirmish" })["count"]!.GetValue<int>());
        Assert.Equal(44, client.CallTool("list_maps", new JsonObject { ["category"] = "campaign" })["count"]!.GetValue<int>());
        Assert.Equal(10, client.CallTool("list_maps", new JsonObject { ["category"] = "coop" })["count"]!.GetValue<int>());
        Assert.Equal(0, client.CallTool("list_maps", new JsonObject { ["category"] = "custom" })["count"]!.GetValue<int>());

        var catalog = client.CallTool("list_catalog");
        Assert.Contains("earthans", catalog["races"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Contains("earthans.artisan", catalog["units"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.Contains("earthans.artisan", catalog["unitsByRace"]!["earthans"]!.AsArray().Select(node => node!.GetValue<string>()));
        var firstEarthansBuilding = catalog["buildingsByRace"]!["earthans"]!.AsArray()[0]!.GetValue<string>();
        Assert.Equal(18, catalog["conditionKinds"]!.AsArray().Count);
        Assert.Equal(40, catalog["taskKinds"]!.AsArray().Count);
        Assert.Equal(5, catalog["terrainKinds"]!.AsArray().Count);

        var created = client.CallTool("new_map", new JsonObject
        {
            ["id"] = "sandbox",
            ["name"] = "Sandbox",
            ["width"] = 32,
            ["height"] = 32,
            ["biome"] = "hearthline_meadow",
            ["symmetry"] = "rotational_180"
        });
        Assert.Equal("rotational_180", created["symmetry"]!.GetValue<string>());
        Assert.Equal("rotational_180", created["map"]!["symmetry"]!.GetValue<string>());

        var invalidReport = client.CallTool("validate_map");
        Assert.False(invalidReport["ok"]!.GetValue<bool>());
        var invalidErrors = invalidReport["errors"]!.AsArray();
        Assert.True(invalidErrors.Count >= 2);
        foreach (var error in invalidErrors)
        {
            Assert.Equal("error", error!["severity"]!.GetValue<string>());
            Assert.False(string.IsNullOrWhiteSpace(error["code"]!.GetValue<string>()));
            Assert.False(string.IsNullOrWhiteSpace(error["message"]!.GetValue<string>()));
        }

        client.CallTool("paint_terrain", new JsonObject
        {
            ["kind"] = "shallow_water",
            ["shape"] = "rect",
            ["minX"] = 2,
            ["minY"] = 2,
            ["maxX"] = 4,
            ["maxY"] = 4,
            ["symmetry"] = false
        });
        var waterRegion = client.CallTool("get_terrain_region", new JsonObject
        {
            ["x"] = 2,
            ["y"] = 2,
            ["width"] = 3,
            ["height"] = 3
        });
        Assert.Equal("sss\nsss\nsss", waterRegion["terrain"]!.GetValue<string>());

        client.CallTool("paint_terrain", new JsonObject
        {
            ["kind"] = "land",
            ["shape"] = "cells",
            ["cells"] = new JsonArray { new JsonArray(3, 3) },
            ["symmetry"] = false
        });
        Assert.Equal(
            "sss\ns.s\nsss",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 2,
                ["y"] = 2,
                ["width"] = 3,
                ["height"] = 3
            })["terrain"]!.GetValue<string>());

        client.CallTool("paint_terrain", new JsonObject
        {
            ["kind"] = "deep_water",
            ["shape"] = "circle",
            ["cx"] = 20,
            ["cy"] = 20,
            ["radius"] = 1,
            ["symmetry"] = false
        });
        Assert.Equal(
            ".....\n..d..\n.ddd.\n..d..\n.....",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 18,
                ["y"] = 18,
                ["width"] = 5,
                ["height"] = 5
            })["terrain"]!.GetValue<string>());

        client.CallTool("paint_terrain", new JsonObject
        {
            ["kind"] = "bridge",
            ["shape"] = "line",
            ["points"] = new JsonArray(new JsonArray(6, 6), new JsonArray(10, 6)),
            ["brushRadius"] = 0,
            ["symmetry"] = false
        });
        Assert.Equal(
            "bbbbb",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 6,
                ["y"] = 6,
                ["width"] = 5,
                ["height"] = 1
            })["terrain"]!.GetValue<string>());

        var elevationEdit = client.CallTool("paint_elevation", new JsonObject
        {
            ["op"] = "set_tier",
            ["tier"] = 2,
            ["shape"] = "rect",
            ["minX"] = 10,
            ["minY"] = 10,
            ["maxX"] = 12,
            ["maxY"] = 12,
            ["symmetry"] = false
        });
        Assert.True(elevationEdit["hasElevation"]!.GetValue<bool>());
        Assert.Equal(
            "222\n222\n222",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 10,
                ["y"] = 10,
                ["width"] = 3,
                ["height"] = 3
            })["elevation"]!.GetValue<string>());

        client.CallTool("paint_elevation", new JsonObject
        {
            ["op"] = "raise",
            ["shape"] = "cells",
            ["cells"] = new JsonArray(new JsonArray(11, 11)),
            ["symmetry"] = false
        });
        Assert.Equal(
            "3",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 11,
                ["y"] = 11,
                ["width"] = 1,
                ["height"] = 1
            })["elevation"]!.GetValue<string>());
        client.CallTool("paint_elevation", new JsonObject
        {
            ["op"] = "lower",
            ["shape"] = "cells",
            ["cells"] = new JsonArray(new JsonArray(11, 11)),
            ["symmetry"] = false
        });
        client.CallTool("paint_elevation", new JsonObject
        {
            ["op"] = "set_ramp",
            ["shape"] = "cells",
            ["cells"] = new JsonArray(new JsonArray(11, 11)),
            ["symmetry"] = false
        });
        Assert.Equal(
            "r",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 11,
                ["y"] = 11,
                ["width"] = 1,
                ["height"] = 1
            })["elevation"]!.GetValue<string>());
        client.CallTool("paint_elevation", new JsonObject
        {
            ["op"] = "clear_ramp",
            ["shape"] = "cells",
            ["cells"] = new JsonArray(new JsonArray(11, 11)),
            ["symmetry"] = false
        });

        var summary = client.CallTool("get_map_summary", new JsonObject { ["includeAscii"] = true });
        Assert.Equal("sandbox", summary["id"]!.GetValue<string>());
        Assert.Contains("bbbbb", summary["terrainAscii"]!.GetValue<string>());
        Assert.Contains("222", summary["elevationAscii"]!.GetValue<string>());

        var metadata = client.CallTool("set_biome_and_metadata", new JsonObject
        {
            ["id"] = "sandbox_meta",
            ["name"] = "Sandbox Meta",
            ["biome"] = "glass_flats",
            ["author"] = "MCP Test",
            ["description"] = "Tool surface exercise",
            ["layout"] = "custom",
            ["symmetry"] = "mirror_x",
            ["basesPerPlayer"] = 1,
            ["loamPerPlayer"] = 900,
            ["lumenPerPlayer"] = 200,
            ["pathingTiles"] = 42,
            ["waterRoutes"] = 2
        });
        var metaMap = metadata["map"]!;
        Assert.Equal("sandbox_meta", metaMap["id"]!.GetValue<string>());
        Assert.Equal("Sandbox Meta", metaMap["name"]!.GetValue<string>());
        Assert.Equal("glass_flats", metaMap["biome"]!.GetValue<string>());
        Assert.Equal("mirror_x", metaMap["symmetry"]!.GetValue<string>());
        Assert.Equal("MCP Test", metaMap["metadata"]!["author"]!.GetValue<string>());
        Assert.Equal(42, metaMap["metadata"]!["pathingTiles"]!.GetValue<int>());
        Assert.Equal("Tool surface exercise", metaMap["metadata"]!["description"]!.GetValue<string>());

        client.CallTool("upsert_start", new JsonObject { ["slot"] = 0, ["x"] = 6, ["y"] = 6 });
        var starts = client.CallTool("get_map_summary")["starts"]!.AsArray();
        Assert.Single(starts);
        Assert.Equal(0, starts[0]!["slot"]!.GetValue<int>());
        client.CallTool("remove_start", new JsonObject { ["slot"] = 0 });
        Assert.Empty(client.CallTool("get_map_summary")["starts"]!.AsArray());

        var nodeAdded = client.CallTool("upsert_resource_node", new JsonObject
        {
            ["kind"] = "loam",
            ["x"] = 10,
            ["y"] = 10,
            ["amount"] = 1200,
            ["symmetry"] = false
        });
        Assert.Equal(1, nodeAdded["nodeCount"]!.GetValue<int>());
        Assert.Equal("loam", nodeAdded["nodes"]![0]!["kind"]!.GetValue<string>());
        var nodeUpdated = client.CallTool("upsert_resource_node", new JsonObject
        {
            ["kind"] = "lumen",
            ["x"] = 11,
            ["y"] = 11,
            ["amount"] = 1500,
            ["index"] = 0,
            ["symmetry"] = false
        });
        Assert.Equal(1, nodeUpdated["nodeCount"]!.GetValue<int>());
        Assert.Equal("lumen", nodeUpdated["nodes"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal(11, nodeUpdated["nodes"]![0]!["x"]!.GetValue<float>(), 3);
        Assert.Equal(0, client.CallTool("remove_resource_node", new JsonObject { ["index"] = 0 })["nodeCount"]!.GetValue<int>());

        var towerAdded = client.CallTool("upsert_watchtower", new JsonObject
        {
            ["id"] = "tower_1",
            ["x"] = 12,
            ["y"] = 12,
            ["vision"] = 12,
            ["captureRadius"] = 4,
            ["symmetry"] = false
        });
        Assert.Single(towerAdded["watchtowers"]!.AsArray());
        Assert.Equal(12, towerAdded["watchtowers"]![0]!["vision"]!.GetValue<double>(), 3);
        Assert.Empty(client.CallTool("remove_watchtower", new JsonObject { ["id"] = "tower_1" })["watchtowers"]!.AsArray());

        var rockAdded = client.CallTool("upsert_destructible", new JsonObject
        {
            ["id"] = "rock_1",
            ["x"] = 14,
            ["y"] = 14,
            ["radius"] = 0.6,
            ["hp"] = 300,
            ["symmetry"] = false
        });
        Assert.Single(rockAdded["destructibles"]!.AsArray());
        Assert.Equal(300, rockAdded["destructibles"]![0]!["hp"]!.GetValue<int>());
        Assert.Empty(client.CallTool("remove_destructible", new JsonObject { ["id"] = "rock_1" })["destructibles"]!.AsArray());

        var unitPlaced = client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "u1",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.artisan",
            ["x"] = 5,
            ["y"] = 5,
            ["tag"] = "tag_u",
            ["initialOrder"] = "hold"
        });
        Assert.Single(unitPlaced["units"]!.AsArray());
        Assert.Equal("hold", unitPlaced["units"]![0]!["initialOrder"]!.GetValue<string>());
        Assert.Empty(client.CallTool("remove_unit", new JsonObject { ["id"] = "u1" })["units"]!.AsArray());

        var buildingPlaced = client.CallTool("place_building", new JsonObject
        {
            ["id"] = "b1",
            ["ownerSlot"] = 0,
            ["buildingType"] = firstEarthansBuilding,
            ["x"] = 6,
            ["y"] = 6,
            ["isComplete"] = false,
            ["tag"] = "tag_b"
        });
        Assert.Single(buildingPlaced["buildings"]!.AsArray());
        Assert.False(buildingPlaced["buildings"]![0]!["isComplete"]!.GetValue<bool>());
        Assert.Empty(client.CallTool("remove_building", new JsonObject { ["id"] = "b1" })["buildings"]!.AsArray());

        var rectArea = client.CallTool("upsert_area", new JsonObject
        {
            ["id"] = "rect_a",
            ["name"] = "Rect A",
            ["shape"] = "rect",
            ["min"] = new JsonArray(1, 1),
            ["max"] = new JsonArray(4, 4),
            ["color"] = "#ff8800"
        });
        Assert.Equal("rect", rectArea["area"]!["shape"]!.GetValue<string>());
        Assert.Single(rectArea["areas"]!.AsArray());
        Assert.Equal(0, client.CallTool("remove_area", new JsonObject { ["id"] = "rect_a" })["areaCount"]!.GetValue<int>());

        var tempTrigger = client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "trig_temp",
            ["name"] = "Temp Trigger",
            ["enabled"] = false,
            ["repeatable"] = true,
            ["cooldownTicks"] = 10,
            ["maxExecutions"] = 2,
            ["conditionLogic"] = "any",
            ["conditions"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "elapsed_ticks",
                    ["operator"] = ">=",
                    ["ticks"] = 50
                }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "set_variable",
                    ["variableName"] = "score",
                    ["op"] = "set",
                    ["value"] = 5
                }
            }
        });
        var temp = tempTrigger["trigger"]!;
        Assert.False(temp["enabled"]!.GetValue<bool>());
        Assert.True(temp["repeatable"]!.GetValue<bool>());
        Assert.Equal("any", temp["conditionLogic"]!.GetValue<string>());
        Assert.Equal("elapsed_ticks", temp["conditions"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal(50, temp["conditions"]![0]!["ticks"]!.GetValue<int>());
        Assert.Equal("set_variable", temp["tasks"]![0]!["kind"]!.GetValue<string>());
        Assert.Equal("score", temp["tasks"]![0]!["variableName"]!.GetValue<string>());
        Assert.Equal(0, client.CallTool("remove_trigger", new JsonObject { ["id"] = "trig_temp" })["triggerCount"]!.GetValue<int>());

        var depthBefore = client.CallTool("get_map_summary")["undoDepth"]!.GetValue<int>();
        client.CallTool("paint_terrain", new JsonObject
        {
            ["kind"] = "cliff",
            ["shape"] = "cells",
            ["cells"] = new JsonArray(new JsonArray(1, 1)),
            ["symmetry"] = false
        });
        Assert.Equal(
            "#",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 1,
                ["y"] = 1,
                ["width"] = 1,
                ["height"] = 1
            })["terrain"]!.GetValue<string>());
        Assert.Equal(depthBefore + 1, client.CallTool("get_map_summary")["undoDepth"]!.GetValue<int>());

        var undone = client.CallTool("undo", new JsonObject { ["steps"] = 1 });
        Assert.Equal(1, undone["undone"]!.GetValue<int>());
        Assert.Equal(
            ".",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 1,
                ["y"] = 1,
                ["width"] = 1,
                ["height"] = 1
            })["terrain"]!.GetValue<string>());
        var redone = client.CallTool("redo", new JsonObject { ["steps"] = 1 });
        Assert.Equal(1, redone["redone"]!.GetValue<int>());
        Assert.Equal(
            "#",
            client.CallTool("get_terrain_region", new JsonObject
            {
                ["x"] = 1,
                ["y"] = 1,
                ["width"] = 1,
                ["height"] = 1
            })["terrain"]!.GetValue<string>());

        var bridgeStatus = client.CallTool("bridge_control", new JsonObject { ["action"] = "status" });
        Assert.True(bridgeStatus["ok"]!.GetValue<bool>());
        Assert.False(bridgeStatus["connected"]!.GetValue<bool>());
        var disconnected = client.CallTool("bridge_control", new JsonObject { ["action"] = "disconnect" });
        Assert.False(disconnected["connected"]!.GetValue<bool>());
        client.CallToolExpectError("bridge_control", new JsonObject { ["action"] = "not_an_action" });

        client.CallToolExpectError("open_map", new JsonObject { ["id"] = "definitely_missing_map" });
        client.CallToolExpectError("simulate_playtest", new JsonObject { ["ticks"] = 5 });
        client.CallToolExpectError("get_terrain_region", new JsonObject
        {
            ["x"] = 0,
            ["y"] = 0,
            ["width"] = 0,
            ["height"] = 1
        });
    }

    private static double Distance(JsonNode unit, double x, double y)
    {
        var dx = unit["x"]!.GetValue<double>() - x;
        var dy = unit["y"]!.GetValue<double>() - y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private sealed class McpTestClient : IDisposable
    {
        private readonly Process _process;
        private readonly List<string> _stderrLines = new();
        private readonly Task _stderrTask;
        private int _nextId;
        private bool _disposed;

        private McpTestClient(Process process, string customMapsDir)
        {
            _process = process;
            CustomMapsDir = customMapsDir;
            _stderrTask = Task.Run(async () =>
            {
                while (await _process.StandardError.ReadLineAsync() is string line)
                {
                    lock (_stderrLines)
                    {
                        _stderrLines.Add(line);
                    }
                }
            });
        }

        public string CustomMapsDir { get; }

        public static McpTestClient Start()
        {
            var root = FindRepoRoot();
            var project = Path.Combine(root, "tools", "Vibecraft.MapEditor.Mcp", "Vibecraft.MapEditor.Mcp.csproj");
            var serverDll = Path.Combine(
                root,
                "tools",
                "Vibecraft.MapEditor.Mcp",
                "bin",
                "Release",
                "net8.0",
                "Vibecraft.MapEditor.Mcp.dll");
            if (!File.Exists(serverDll))
            {
                var dotnetForBuild = ResolveDotnetHost();
                BuildServer(root, dotnetForBuild, project);
            }

            var customMapsDir = Path.GetFullPath(Path.Combine(
                Path.GetTempPath(),
                "vibecraft_map_editor_mcp_tests",
                Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(customMapsDir);

            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            var info = new ProcessStartInfo
            {
                FileName = ResolveDotnetHost(),
                WorkingDirectory = root,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = utf8,
                StandardOutputEncoding = utf8,
                StandardErrorEncoding = utf8,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            info.ArgumentList.Add(serverDll);
            info.ArgumentList.Add("--data");
            info.ArgumentList.Add(TestData.DataRoot);
            info.ArgumentList.Add("--custom-maps-dir");
            info.ArgumentList.Add(customMapsDir);

            var process = new Process { StartInfo = info };
            if (!process.Start())
            {
                throw new InvalidOperationException("Failed to start the MCP server process.");
            }

            return new McpTestClient(process, customMapsDir);
        }

        private static string ResolveDotnetHost()
        {
            var hostPath = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
            if (!string.IsNullOrWhiteSpace(hostPath) && File.Exists(hostPath))
            {
                return hostPath;
            }

            var executableName = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
            var dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");
            if (!string.IsNullOrWhiteSpace(dotnetRoot))
            {
                var candidate = Path.Combine(dotnetRoot, executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var entry in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var directory = entry.Trim().Trim('"');
                if (directory.Length == 0)
                {
                    continue;
                }

                var candidate = Path.Combine(directory, executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return executableName;
        }

        private static void BuildServer(string root, string dotnet, string project)
        {
            var info = new ProcessStartInfo
            {
                FileName = dotnet,
                WorkingDirectory = root,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            info.ArgumentList.Add("build");
            info.ArgumentList.Add(project);
            info.ArgumentList.Add("-c");
            info.ArgumentList.Add("Release");
            info.ArgumentList.Add("--nologo");
            info.ArgumentList.Add("-v");
            info.ArgumentList.Add("quiet");

            using var build = Process.Start(info)
                ?? throw new InvalidOperationException("Failed to start the map editor MCP server build.");
            var stdoutTask = build.StandardOutput.ReadToEndAsync();
            var stderrTask = build.StandardError.ReadToEndAsync();
            if (!build.WaitForExit(180_000))
            {
                try
                {
                    build.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Ignore kill failures during timeout cleanup.
                }

                throw new TimeoutException("Timed out building the map editor MCP server.");
            }

            var output = stdoutTask.GetAwaiter().GetResult() + stderrTask.GetAwaiter().GetResult();
            if (build.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Failed to build the map editor MCP server (exit code {build.ExitCode}).\n{output}");
            }
        }

        public JsonNode? Call(string method, JsonObject? parameters = null)
        {
            var id = ++_nextId;
            var request = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method
            };
            if (parameters is not null)
            {
                request["params"] = parameters.DeepClone();
            }

            Send(request);
            while (true)
            {
                var line = ReadLineWithTimeout($"response to '{method}'");
                var response = JsonNode.Parse(line)?.AsObject()
                    ?? throw new InvalidOperationException($"Invalid JSON-RPC response: {line}");
                if (response["id"]?.GetValue<int>() != id)
                {
                    continue;
                }

                if (response["error"] is JsonObject error)
                {
                    throw new InvalidOperationException(
                        $"JSON-RPC error for '{method}': {error.ToJsonString()}\n{StderrText()}");
                }

                return response["result"]?.DeepClone();
            }
        }

        public JsonObject CallExpectError(string method, JsonObject? parameters = null)
        {
            var id = ++_nextId;
            var request = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method
            };
            if (parameters is not null)
            {
                request["params"] = parameters.DeepClone();
            }

            Send(request);
            while (true)
            {
                var line = ReadLineWithTimeout($"error response to '{method}'");
                var response = JsonNode.Parse(line)?.AsObject()
                    ?? throw new InvalidOperationException($"Invalid JSON-RPC response: {line}");
                if (response["id"]?.GetValue<int>() != id)
                {
                    continue;
                }

                return response["error"]?.AsObject()
                    ?? throw new InvalidOperationException($"Expected an error for '{method}', got {line}");
            }
        }

        public void Notify(string method, JsonObject? parameters = null)
        {
            var notification = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = method
            };
            if (parameters is not null)
            {
                notification["params"] = parameters.DeepClone();
            }

            Send(notification);
        }

        public JsonObject CallTool(string name, JsonObject? arguments = null)
        {
            var (payload, isError) = InvokeTool(name, arguments);
            if (isError)
            {
                throw new InvalidOperationException(
                    $"Tool '{name}' failed: {payload.ToJsonString()}\n{StderrText()}");
            }

            return payload.AsObject();
        }

        public JsonObject CallToolExpectError(string name, JsonObject? arguments = null)
        {
            var (payload, isError) = InvokeTool(name, arguments);
            if (!isError)
            {
                throw new InvalidOperationException(
                    $"Expected tool '{name}' to fail, got: {payload.ToJsonString()}");
            }

            return payload.AsObject();
        }

        private (JsonNode Payload, bool IsError) InvokeTool(string name, JsonObject? arguments)
        {
            var parameters = new JsonObject
            {
                ["name"] = name,
                ["arguments"] = arguments?.DeepClone() ?? new JsonObject()
            };
            var result = Call("tools/call", parameters)!.AsObject();
            var isError = result["isError"]?.GetValue<bool>() ?? false;
            var content = result["content"]!.AsArray();
            Assert.NotEmpty(content);
            Assert.Equal("text", content[0]!["type"]!.GetValue<string>());
            var payload = JsonNode.Parse(content[0]!["text"]!.GetValue<string>())
                ?? throw new InvalidOperationException($"Tool '{name}' returned empty JSON text.");
            return (payload, isError);
        }

        private void Send(JsonObject message)
        {
            if (_process.HasExited)
            {
                throw new InvalidOperationException(
                    $"MCP server exited early with code {_process.ExitCode}.\n{StderrText()}");
            }

            _process.StandardInput.WriteLine(message.ToJsonString());
            _process.StandardInput.Flush();
        }

        private string ReadLineWithTimeout(string description)
        {
            var readTask = _process.StandardOutput.ReadLineAsync();
            if (!readTask.Wait(TimeSpan.FromSeconds(30)))
            {
                try
                {
                    _process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Ignore kill failures during timeout cleanup.
                }

                throw new TimeoutException($"Timed out waiting for {description}.\n{StderrText()}");
            }

            var line = readTask.Result;
            if (line is null)
            {
                throw new InvalidOperationException(
                    $"MCP server closed stdout while waiting for {description}.\n{StderrText()}");
            }

            return line;
        }

        private string StderrText()
        {
            lock (_stderrLines)
            {
                return _stderrLines.Count == 0 ? "(no stderr)" : string.Join('\n', _stderrLines);
            }
        }

        private static string FindRepoRoot()
        {
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                var directory = new DirectoryInfo(start);
                while (directory is not null)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "scripts", "run_map_editor_mcp.sh")) &&
                        Directory.Exists(Path.Combine(directory.FullName, "tools", "Vibecraft.MapEditor.Mcp")))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }

            throw new InvalidOperationException("Could not locate the repository root from the test output directory.");
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                if (!_process.HasExited)
                {
                    _process.StandardInput.Close();
                    if (!_process.WaitForExit(2000))
                    {
                        _process.Kill(entireProcessTree: true);
                        _process.WaitForExit(2000);
                    }
                }
            }
            catch
            {
                // Best-effort shutdown for the child server process.
            }

            try
            {
                _stderrTask.Wait(TimeSpan.FromSeconds(2));
            }
            catch
            {
                // Ignore stderr reader shutdown races.
            }

            _process.Dispose();
            try
            {
                if (Directory.Exists(CustomMapsDir))
                {
                    Directory.Delete(CustomMapsDir, recursive: true);
                }
            }
            catch
            {
                // Ignore temp directory cleanup failures.
            }
        }
    }
}
