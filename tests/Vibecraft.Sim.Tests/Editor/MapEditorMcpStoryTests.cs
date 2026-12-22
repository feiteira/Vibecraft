using System.Diagnostics;
using System.Text.Json.Nodes;
using Vibecraft.Sim.Editor;

namespace Vibecraft.Sim.Tests.Editor;

public class MapEditorMcpStoryTests
{
    private static readonly string[] ObjectiveKindTokens =
    {
        "destroy_enemy_headquarters", "destroy_all_enemy_buildings", "survive_ticks",
        "kill_enemy_units", "escort", "capture", "boss", "destroy_tagged_buildings",
        "defend_tagged_buildings", "reach_area", "protect_tagged_units", "produce_entity",
        "custom_counter"
    };

    private static readonly string[] CameraModeTokens =
    {
        "tacticalFocus", "establishing", "orbit", "dolly", "spline", "overShoulder", "unitPov", "fixed"
    };

    private static readonly string[] StepKindTokens =
    {
        "dialogue", "choice", "cameraShot", "endCameraShot", "letterbox", "fade", "hud",
        "sfx", "musicMood", "atmosphere", "vfxCue", "unitFace", "unitAnimate", "unitMovePath",
        "setUnitInvulnerable", "transferOwnership", "setAiPaused", "objectiveAdd",
        "objectiveComplete", "objectiveFail", "setVariable", "setCampaignFlag", "unlockRoster",
        "modifyTerrain", "setQuietZone", "wait"
    };

    private static readonly string[] ConditionKindTokens =
    {
        "unit_in_area", "building_in_area", "elapsed_ticks", "unit_count", "building_count",
        "player_resources", "watchtower_controlled", "destructible_destroyed", "variable_compare",
        "trigger_fired", "objective_state", "story_sequence_finished", "unit_health_percent_below",
        "unit_dead", "story_choice_selected", "campaign_flag_compare", "difficulty_compare",
        "quiet_zone_state"
    };

    private static readonly string[] TaskKindTokens =
    {
        "order_units_attack_move", "order_units_move", "order_units_patrol", "order_units_hold",
        "order_units_stop", "spawn_units", "spawn_building", "remove_units", "grant_resources",
        "show_message", "ping_minimap", "reveal_area", "set_variable", "set_trigger_enabled",
        "end_match", "play_story_sequence", "show_dialogue", "show_story_choice", "play_bark",
        "camera_shot", "end_camera_shot", "letterbox", "fade_screen", "set_hud_visible",
        "play_audio", "set_music_mood", "set_atmosphere", "spawn_vfx_cue", "lock_input",
        "unlock_input", "add_objective", "complete_objective", "fail_objective",
        "update_objective_counter", "choreograph_units", "set_ai_paused", "unlock_roster",
        "set_campaign_flag", "modify_terrain", "set_quiet_zone"
    };

    [Fact]
    public void Tier1Crud_AuthorFullStoryRoundTripThroughMcp()
    {
        using var client = McpStoryTestClient.Start();
        client.CallTool("new_map", new JsonObject
        {
            ["id"] = "story_mcp",
            ["name"] = "Story MCP",
            ["width"] = 32,
            ["height"] = 20,
            ["biome"] = "origin_land"
        });

        // Mission story sheet.
        var setStory = client.CallTool("set_mission_story", new JsonObject
        {
            ["missionId"] = "m1",
            ["campaignGroup"] = "earthans",
            ["act"] = "ACT I",
            ["order"] = 1,
            ["title"] = "The Long Watch",
            ["subtitle"] = "A quiet watch",
            ["briefing"] = "Hold the seed archive.",
            ["storyRecap"] = "The ark drifted in silence.",
            ["levelKind"] = "defense",
            ["hingeEventId"] = "hinge.ashfall",
            ["parTicks"] = 900,
            ["race"] = "earthans",
            ["allyRace"] = "rorgh",
            ["enemyRace"] = "choir",
            ["enemyRace2"] = "unwritten",
            ["alliedAi"] = new JsonArray("slot:2"),
            ["aiDifficulty"] = "normal",
            ["enemyAiCount"] = 2,
            ["allowRaceChoice"] = true,
            ["failOnHeadquartersLoss"] = true,
            ["requiresMissions"] = new JsonArray("prior.01"),
            ["difficultyScaling"] = new JsonObject
            {
                ["story"] = new JsonObject { ["enemyHpMultiplier"] = 0.8 },
                ["veteran"] = new JsonObject { ["enemyDamageMultiplier"] = 1.25 }
            },
            ["startingResources"] = new JsonObject
            {
                ["loam"] = 500,
                ["lumen"] = 100,
                ["allyLoam"] = 300,
                ["allyLumen"] = 50
            },
            ["startingForces"] = new JsonObject
            {
                ["player"] = new JsonArray("earthans.artisan"),
                ["enemy"] = new JsonArray("choir.wolfpack")
            },
            ["outcomes"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "ideal",
                    ["name"] = "Ideal",
                    ["description"] = "Best ending",
                    ["requiresObjectives"] = new JsonArray("obj_a"),
                    ["nextMission"] = "m2",
                    ["grantLedgerFlags"] = new JsonObject { ["memory_kept"] = 1 }
                },
                new JsonObject
                {
                    ["id"] = "fallback",
                    ["name"] = "Fallback",
                    ["description"] = "Default ending",
                    ["requiresObjectives"] = new JsonArray()
                }
            },
            ["cast"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "ye",
                    ["displayName"] = "Archivist Ye",
                    ["portraitId"] = "archivist_ye",
                    ["flipbookId"] = "units/earthans_artisan",
                    ["role"] = "advisor",
                    ["factionAccent"] = "#f0c674"
                }
            },
            ["mastery"] = new JsonObject
            {
                ["parTicks"] = 900,
                ["unbrokenObjectiveId"] = "obj_a",
                ["idealRequiresAllBonus"] = true
            }
        });
        var story = setStory["story"]!.AsObject();
        Assert.Equal("m1", story["missionId"]!.GetValue<string>());
        Assert.Equal("The Long Watch", story["title"]!.GetValue<string>());
        Assert.Equal("hinge.ashfall", story["hingeEventId"]!.GetValue<string>());
        Assert.Equal(2, story["outcomes"]!.AsArray().Count);
        Assert.Equal("archivist_ye", story["cast"]![0]!["portraitId"]!.GetValue<string>());
        Assert.True(setStory["dirty"]!.GetValue<bool>());

        var gotStory = client.CallTool("get_story");
        Assert.Equal("m1", gotStory["story"]!["missionId"]!.GetValue<string>());
        Assert.Equal("The Long Watch", gotStory["story"]!["title"]!.GetValue<string>());

        // Player rosters.
        var setRoster = client.CallTool("set_player_roster", new JsonObject
        {
            ["slot"] = 0,
            ["units"] = new JsonArray("earthans.artisan", "earthans.banner_guard"),
            ["buildings"] = new JsonArray("earthans.chancery"),
            ["upgrades"] = new JsonArray("earthans.attack_1"),
            ["addons"] = new JsonArray("earthans.drill_yard")
        });
        Assert.False(setRoster["unrestricted"]!.GetValue<bool>());
        Assert.Equal(2, setRoster["roster"]!["units"]!.AsArray().Count);
        var getRoster = client.CallTool("get_player_roster", new JsonObject { ["slot"] = 0 });
        Assert.Equal("earthans.chancery", getRoster["roster"]!["buildings"]![0]!.GetValue<string>());
        Assert.False(getRoster["unrestricted"]!.GetValue<bool>());

        var clearRoster = client.CallTool("set_player_roster", new JsonObject
        {
            ["slot"] = 0,
            ["unrestricted"] = true
        });
        Assert.True(clearRoster["unrestricted"]!.GetValue<bool>());
        Assert.True(client.CallTool("get_player_roster", new JsonObject { ["slot"] = 0 })["unrestricted"]!.GetValue<bool>());

        // Objectives in all 13 kinds.
        var objectiveIndex = 0;
        foreach (var kind in ObjectiveKindTokens)
        {
            var payload = new JsonObject
            {
                ["id"] = $"obj_{kind}",
                ["description"] = $"Objective {kind}",
                ["kind"] = kind,
                ["primary"] = objectiveIndex == 0,
                ["targetTicks"] = kind == "survive_ticks" ? 120 : 0,
                ["targetCount"] = 2,
                ["targetTag"] = "hero",
                ["region"] = new JsonObject
                {
                    ["center"] = new JsonArray(10, 8),
                    ["radius"] = 2.0
                },
                ["requires"] = objectiveIndex > 0 ? new JsonArray("obj_destroy_enemy_headquarters") : new JsonArray()
            };
            if (kind == "produce_entity")
            {
                payload["unitType"] = "earthans.banner_guard";
            }

            if (kind == "custom_counter")
            {
                payload["variableName"] = "seals";
                payload["counterLabel"] = "Seals";
            }

            if (kind == "reach_area")
            {
                payload["areaId"] = "gate";
            }

            var response = client.CallTool("upsert_objective", payload);
            Assert.Equal(kind, response["objective"]!["kind"]!.GetValue<string>());
            objectiveIndex++;
        }

        var listedObjectives = client.CallTool("list_objectives");
        Assert.Equal(13, listedObjectives["count"]!.GetValue<int>());
        var removedObjective = client.CallTool("remove_objective", new JsonObject { ["id"] = "obj_custom_counter" });
        Assert.Equal(12, removedObjective["objectiveCount"]!.GetValue<int>());

        // Camera shots in all 8 modes.
        foreach (var mode in CameraModeTokens)
        {
            var shot = new JsonObject
            {
                ["id"] = $"shot_{mode}",
                ["name"] = $"Shot {mode}",
                ["mode"] = mode,
                ["target"] = new JsonObject
                {
                    ["kind"] = mode is "unitPov" or "overShoulder" ? "unit" : "area",
                    ["unitId"] = "hero",
                    ["areaId"] = "gate"
                },
                ["lookAt"] = new JsonObject
                {
                    ["kind"] = "point",
                    ["point"] = new JsonArray(12, 9)
                },
                ["durationTicks"] = 60,
                ["blendTicks"] = 8,
                ["ease"] = "cubic",
                ["letterbox"] = true,
                ["suppressHud"] = true,
                ["pipInset"] = true,
                ["follow"] = true,
                ["ignoreFog"] = true
            };
            if (mode is "spline" or "dolly")
            {
                shot["keyframes"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["t"] = 0,
                        ["position"] = new JsonArray(0, 10, 10),
                        ["lookAt"] = new JsonArray(12, 0, 9),
                        ["fov"] = 50
                    },
                    new JsonObject
                    {
                        ["t"] = 1,
                        ["position"] = new JsonArray(14, 9, 8),
                        ["lookAt"] = new JsonArray(12, 0, 9),
                        ["fov"] = 45,
                        ["roll"] = 3
                    }
                };
            }

            if (mode == "unitPov")
            {
                shot["eyeHeightRatio"] = 0.82;
                shot["forwardOffset"] = 0.25;
            }

            var response = client.CallTool("upsert_camera_shot", shot);
            Assert.Equal(mode, response["shot"]!["mode"]!.GetValue<string>());
            Assert.Equal(mode == "unitPov" ? 0.82 : 0.82, response["shot"]!["eyeHeightRatio"]!.GetValue<double>(), 3);
        }

        Assert.Equal(8, client.CallTool("list_camera_shots")["count"]!.GetValue<int>());
        var splineShot = client.CallTool("list_camera_shots")["cameraShots"]!.AsArray()
            .Single(node => node!["id"]!.GetValue<string>() == "shot_spline")!;
        Assert.Equal(2, splineShot["keyframes"]!.AsArray().Count);
        Assert.Equal(7, client.CallTool("remove_camera_shot", new JsonObject { ["id"] = "shot_fixed" })["cameraShotCount"]!.GetValue<int>());

        // Story sequence with all 26 step kinds.
        var steps = new JsonArray();
        var stepIndex = 0;
        foreach (var kind in StepKindTokens)
        {
            var step = new JsonObject
            {
                ["kind"] = kind,
                ["atTick"] = stepIndex,
                ["targetId"] = "hero",
                ["targetTag"] = "hero",
                ["unitId"] = "hero",
                ["quietZoneId"] = "quiet_1",
                ["objectiveId"] = "obj_reach_area",
                ["variableName"] = "choice_var",
                ["flagName"] = "hinge_flag",
                ["value"] = 1,
                ["action"] = "expand",
                ["state"] = "units",
                ["rosterKind"] = "units",
                ["ids"] = new JsonArray("earthans.artisan")
            };
            if (kind == "dialogue")
            {
                step["speaker"] = "Ye";
                step["text"] = "Hold the line.";
                step["portraitOrFlipbookId"] = "archivist_ye";
                step["durationTicks"] = 20;
            }

            if (kind == "choice")
            {
                step["text"] = "Which path?";
                step["options"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = "a",
                        ["label"] = "Open",
                        ["description"] = "Mercy",
                        ["setVariable"] = new JsonObject { ["variableName"] = "choice_var", ["value"] = 1 },
                        ["setCampaignFlag"] = new JsonObject { ["flagName"] = "hinge_flag", ["value"] = 1 },
                        ["jumpToSequenceId"] = "outro"
                    },
                    new JsonObject { ["id"] = "b", ["label"] = "Close" }
                };
            }

            if (kind == "cameraShot")
            {
                step["shotId"] = "shot_spline";
            }

            if (kind == "unitAnimate")
            {
                step["clip"] = "cast";
            }

            if (kind == "unitMovePath")
            {
                step["path"] = new JsonArray(new JsonArray(6, 9), new JsonArray(12, 9));
            }

            if (kind == "musicMood")
            {
                step["mood"] = "cinematic";
            }

            if (kind == "atmosphere")
            {
                step["biome"] = "origin_land";
                step["quietIntensity"] = 0.4;
            }

            if (kind == "vfxCue")
            {
                step["vfxKind"] = "beam";
            }

            if (kind == "modifyTerrain")
            {
                step["areaId"] = "bridge";
                step["terrainKind"] = "deep";
            }

            if (kind == "condition" || stepIndex % 2 == 0)
            {
                step["condition"] = new JsonObject
                {
                    ["kind"] = stepIndex % 4 == 0 ? "if_campaign_flag" : "if_difficulty",
                    ["flagName"] = "hinge_flag",
                    ["value"] = 1,
                    ["difficulty"] = "veteran"
                };
            }

            steps.Add(step);
            stepIndex++;
        }

        var sequence = client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "all_steps",
            ["name"] = "All Steps",
            ["skippable"] = true,
            ["lockInput"] = true,
            ["holdSimulation"] = true,
            ["pauseAi"] = false,
            ["steps"] = steps
        });
        Assert.Equal(26, sequence["sequence"]!["steps"]!.AsArray().Count);
        Assert.Equal(2, sequence["sequence"]!["steps"]!.AsArray()
            .Single(node => node!["kind"]!.GetValue<string>() == "choice")!["options"]!.AsArray().Count);
        Assert.Equal(1, client.CallTool("list_story_sequences")["count"]!.GetValue<int>());
        Assert.Equal(0, client.CallTool("remove_story_sequence", new JsonObject { ["id"] = "all_steps" })["storySequenceCount"]!.GetValue<int>());
        client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "intro",
            ["name"] = "Intro",
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "dialogue",
                    ["atTick"] = 0,
                    ["speaker"] = "Ye",
                    ["text"] = "Welcome."
                }
            }
        });

        // Bark, prop and Quiet zone.
        var bark = client.CallTool("upsert_story_bark", new JsonObject
        {
            ["id"] = "bark_hero",
            ["eventKind"] = "hero_low_hp",
            ["speaker"] = "Ye",
            ["text"] = "Hold!",
            ["portraitOrFlipbookId"] = "archivist_ye",
            ["durationTicks"] = 150,
            ["cooldownTicks"] = 400,
            ["maxPlays"] = 2
        });
        Assert.Equal("hero_low_hp", bark["bark"]!["eventKind"]!.GetValue<string>());
        Assert.Equal(1, client.CallTool("list_story_barks")["count"]!.GetValue<int>());
        Assert.Equal(0, client.CallTool("remove_story_bark", new JsonObject { ["id"] = "bark_hero" })["storyBarkCount"]!.GetValue<int>());
        client.CallTool("upsert_story_bark", new JsonObject
        {
            ["id"] = "bark_hero",
            ["eventKind"] = "hero_low_hp",
            ["speaker"] = "Ye",
            ["text"] = "Hold!"
        });

        var prop = client.CallTool("upsert_narrative_prop", new JsonObject
        {
            ["id"] = "prop_1",
            ["propKind"] = "monolith",
            ["position"] = new JsonArray(12, 9),
            ["yawDeg"] = 30,
            ["scale"] = 1.25,
            ["blocking"] = true,
            ["tag"] = "hinge_anchor",
            ["label"] = "Platform Theta",
            ["glowColor"] = "#55d6ff"
        });
        Assert.Equal("monolith", prop["prop"]!["propKind"]!.GetValue<string>());
        Assert.Equal(1, prop["propCount"]!.GetValue<int>());
        Assert.Equal(0, client.CallTool("remove_narrative_prop", new JsonObject { ["id"] = "prop_1" })["propCount"]!.GetValue<int>());
        client.CallTool("upsert_narrative_prop", new JsonObject
        {
            ["id"] = "prop_1",
            ["propKind"] = "monolith",
            ["x"] = 12,
            ["y"] = 9
        });

        var quiet = client.CallTool("upsert_quiet_zone", new JsonObject
        {
            ["id"] = "quiet_1",
            ["name"] = "Quiet Breach",
            ["shape"] = "circle",
            ["center"] = new JsonArray(20, 10),
            ["radius"] = 3,
            ["effect"] = "slow_and_mute",
            ["severity"] = 0.5,
            ["expandPerTick"] = 0.05,
            ["maxRadius"] = 6,
            ["anchorTag"] = "hinge_anchor"
        });
        Assert.Equal("slow_and_mute", quiet["quietZone"]!["effect"]!.GetValue<string>());
        Assert.Equal(1, quiet["quietZoneCount"]!.GetValue<int>());
        Assert.Equal(0, client.CallTool("remove_quiet_zone", new JsonObject { ["id"] = "quiet_1" })["quietZoneCount"]!.GetValue<int>());
        client.CallTool("upsert_quiet_zone", new JsonObject
        {
            ["id"] = "quiet_1",
            ["name"] = "Quiet Breach",
            ["shape"] = "rect",
            ["min"] = new JsonArray(18, 8),
            ["max"] = new JsonArray(22, 12),
            ["effect"] = "unhappening_dot",
            ["severity"] = 0.5
        });

        // Extended place_unit + configure_players roster + map summary v3 counts.
        var placed = client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "hero",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.banner_guard",
            ["x"] = 6,
            ["y"] = 9,
            ["tag"] = "hero",
            ["initialOrder"] = "hold",
            ["displayName"] = "General Han Rui",
            ["storyRole"] = "hero",
            ["invulnerable"] = true,
            ["revivePolicy"] = "retreat_and_recover",
            ["hpMultiplier"] = 1.5,
            ["damageMultiplier"] = 1.25,
            ["facingDeg"] = 90,
            ["bossPhases"] = new JsonArray
            {
                new JsonObject { ["name"] = "Phase 2", ["healthPercentThreshold"] = 0.5 }
            }
        });
        var placedUnit = placed["units"]!.AsArray().Single(node => node!["id"]!.GetValue<string>() == "hero")!;
        Assert.Equal("General Han Rui", placedUnit["displayName"]!.GetValue<string>());
        Assert.Equal("hero", placedUnit["storyRole"]!.GetValue<string>());
        Assert.True(placedUnit["invulnerable"]!.GetValue<bool>());
        Assert.Equal("retreat_and_recover", placedUnit["revivePolicy"]!.GetValue<string>());
        Assert.Equal(1.5, placedUnit["hpMultiplier"]!.GetValue<double>(), 3);
        Assert.Equal(1.25, placedUnit["damageMultiplier"]!.GetValue<double>(), 3);
        Assert.Equal(90, placedUnit["facingDeg"]!.GetValue<double>(), 3);
        Assert.Single(placedUnit["bossPhases"]!.AsArray());

        var configured = client.CallTool("configure_players", new JsonObject
        {
            ["players"] = new JsonArray
            {
                new JsonObject
                {
                    ["slot"] = 0,
                    ["defaultRace"] = "earthans",
                    ["team"] = 0,
                    ["controller"] = "human",
                    ["spawnDefaultHeadquarters"] = false,
                    ["roster"] = new JsonObject
                    {
                        ["units"] = new JsonArray("earthans.artisan"),
                        ["buildings"] = new JsonArray(),
                        ["upgrades"] = new JsonArray(),
                        ["addons"] = new JsonArray()
                    }
                },
                new JsonObject
                {
                    ["slot"] = 1,
                    ["defaultRace"] = "choir",
                    ["team"] = 1,
                    ["controller"] = "scripted",
                    ["spawnDefaultHeadquarters"] = false
                }
            }
        });
        var slotZero = configured["playerSlots"]!.AsArray().Single(node => node!["slot"]!.GetValue<int>() == 0)!;
        Assert.Equal("earthans.artisan", slotZero["roster"]!["units"]![0]!.GetValue<string>());

        // Trigger parser covers all 18 conditions and all 40 tasks.
        var conditions = new JsonArray();
        foreach (var kind in ConditionKindTokens)
        {
            conditions.Add(new JsonObject
            {
                ["kind"] = kind,
                ["owner"] = "player",
                ["areaId"] = "gate",
                ["unitTypeId"] = "earthans.banner_guard",
                ["tag"] = "hero",
                ["operator"] = ">=",
                ["count"] = 1,
                ["ticks"] = 10,
                ["amount"] = 100,
                ["value"] = 1,
                ["targetId"] = kind == "objective_state" ? "obj_reach_area"
                    : kind == "story_sequence_finished" ? "intro"
                    : kind == "quiet_zone_state" ? "quiet_1" : "intro",
                ["variableName"] = "choice_var",
                ["state"] = kind == "objective_state" ? "completed"
                    : kind == "difficulty_compare" ? "veteran"
                    : kind == "quiet_zone_state" ? "active" : "flag",
                ["excludeEchoes"] = false,
                ["onlyIdle"] = true,
                ["negate"] = false
            });
        }

        var tasks = new JsonArray();
        foreach (var kind in TaskKindTokens)
        {
            tasks.Add(new JsonObject
            {
                ["kind"] = kind,
                ["owner"] = "player",
                ["targetId"] = kind == "play_story_sequence" ? "intro"
                    : kind == "camera_shot" ? "shot_spline"
                    : kind == "play_bark" ? "bark_hero"
                    : kind == "complete_objective" ? "obj_reach_area"
                    : kind == "set_quiet_zone" ? "quiet_1" : "hero",
                ["text"] = kind == "play_audio" ? "dialog" : "Trigger text",
                ["speaker"] = "Ye",
                ["variableName"] = "choice_var",
                ["op"] = "set",
                ["value"] = 2,
                ["state"] = kind == "set_music_mood" ? "cinematic"
                    : kind == "modify_terrain" ? "deep"
                    : kind == "set_quiet_zone" ? "expand"
                    : kind == "unlock_roster" ? "units"
                    : kind == "play_audio" ? "sfx"
                    : kind == "set_atmosphere" ? "origin_land"
                    : kind == "spawn_vfx_cue" ? "beam"
                    : kind == "choreograph_units" ? "face"
                    : "enable",
                ["ids"] = new JsonArray("earthans.artisan"),
                ["portraitOrFlipbookId"] = "archivist_ye",
                ["durationTicks"] = 20,
                ["intensity"] = 0.5
            });
        }

        var triggerResponse = client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "all_kinds",
            ["name"] = "All Kinds",
            ["conditions"] = conditions,
            ["tasks"] = tasks
        });
        Assert.Equal(18, triggerResponse["trigger"]!["conditions"]!.AsArray().Count);
        Assert.Equal(40, triggerResponse["trigger"]!["tasks"]!.AsArray().Count);
        Assert.Contains(
            triggerResponse["trigger"]!["tasks"]!.AsArray(),
            node => node!["kind"]!.GetValue<string>() == "set_quiet_zone" && node!["state"]!.GetValue<string>() == "expand");

        var summary = client.CallTool("get_map_summary");
        Assert.Equal("m1", summary["story"]!["missionId"]!.GetValue<string>());
        Assert.Equal(12, summary["counts"]!["objectives"]!.GetValue<int>());
        Assert.Equal(7, summary["counts"]!["cameraShots"]!.GetValue<int>());
        Assert.Equal(1, summary["counts"]!["storySequences"]!.GetValue<int>());
        Assert.Equal(1, summary["counts"]!["storyBarks"]!.GetValue<int>());
        Assert.Equal(1, summary["counts"]!["props"]!.GetValue<int>());
        Assert.Equal(1, summary["counts"]!["quietZones"]!.GetValue<int>());
        Assert.Equal(1, summary["counts"]!["rosterRestrictedSlots"]!.GetValue<int>());
        Assert.True(summary["hasV3Content"]!.GetValue<bool>());
        Assert.Equal(3, summary["formatVersion"]!.GetValue<int>());

        // Undo/redo works through MCP for story operations.
        var undo = client.CallTool("undo", new JsonObject { ["steps"] = 1 });
        Assert.Equal(1, undo["undone"]!.GetValue<int>());
        var redo = client.CallTool("redo", new JsonObject { ["steps"] = 1 });
        Assert.Equal(1, redo["redone"]!.GetValue<int>());

        // Validation surfaces v3 story issues with focus points.
        client.CallTool("upsert_camera_shot", new JsonObject
        {
            ["id"] = "bad_spline",
            ["mode"] = "spline",
            ["keyframes"] = new JsonArray
            {
                new JsonObject
                {
                    ["t"] = 0,
                    ["position"] = new JsonArray(1, 5, 5),
                    ["lookAt"] = new JsonArray(5, 0, 5),
                    ["fov"] = 50
                }
            }
        });
        var validation = client.CallTool("validate_map");
        Assert.False(validation["ok"]!.GetValue<bool>());
        Assert.Contains(
            validation["errors"]!.AsArray(),
            issue => issue!["code"]!.GetValue<string>() == "camera-keyframes");
    }

    [Fact]
    public void CampaignManifestPackValidateAndContinuityAudit_ValidAndBrokenCampaigns()
    {
        using var client = McpStoryTestClient.Start();
        client.CallTool("new_map", new JsonObject
        {
            ["id"] = "m1_map",
            ["name"] = "Mission One",
            ["width"] = 32,
            ["height"] = 20,
            ["biome"] = "origin_land"
        });
        client.CallTool("set_biome_and_metadata", new JsonObject
        {
            ["layout"] = "campaign",
            ["author"] = "Story Tests"
        });
        client.CallTool("set_mission_story", new JsonObject
        {
            ["missionId"] = "m1",
            ["campaignGroup"] = "earthans",
            ["act"] = "ACT I",
            ["order"] = 1,
            ["title"] = "Mission One",
            ["briefing"] = "Briefing",
            ["race"] = "earthans",
            ["enemyRace"] = "choir",
            ["hingeEventId"] = "hinge.theta",
            ["outcomes"] = new JsonArray
            {
                new JsonObject { ["id"] = "fallback", ["name"] = "Fallback", ["requiresObjectives"] = new JsonArray() }
            },
            ["cast"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "ye",
                    ["displayName"] = "Archivist Ye",
                    ["portraitId"] = "archivist_ye"
                }
            }
        });
        client.CallTool("upsert_area", new JsonObject
        {
            ["id"] = "gate",
            ["shape"] = "circle",
            ["center"] = new JsonArray(12, 9),
            ["radius"] = 2
        });
        client.CallTool("upsert_narrative_prop", new JsonObject
        {
            ["id"] = "theta_landmark",
            ["propKind"] = "monolith",
            ["position"] = new JsonArray(12, 9),
            ["tag"] = "theta_anchor"
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj1",
            ["description"] = "Reach the gate",
            ["kind"] = "reach_area",
            ["areaId"] = "gate",
            ["region"] = new JsonObject
            {
                ["center"] = new JsonArray(12, 9),
                ["radius"] = 2
            }
        });
        client.CallTool("upsert_camera_shot", new JsonObject
        {
            ["id"] = "shot_intro",
            ["mode"] = "establishing",
            ["target"] = new JsonObject { ["kind"] = "area", ["areaId"] = "gate" }
        });
        client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "intro",
            ["name"] = "Intro",
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "dialogue",
                    ["speaker"] = "Ye",
                    ["text"] = "Ready.",
                    ["portraitOrFlipbookId"] = "archivist_ye"
                },
                new JsonObject
                {
                    ["kind"] = "sfx",
                    ["sfxId"] = "dialog"
                },
                new JsonObject
                {
                    ["kind"] = "cameraShot",
                    ["shotId"] = "shot_intro"
                }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "flag_reader",
            ["name"] = "Read Flag",
            ["conditions"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "campaign_flag_compare",
                    ["variableName"] = "memory_kept",
                    ["operator"] = ">=",
                    ["value"] = 1
                }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject { ["kind"] = "show_message", ["text"] = "Remembered." }
            }
        });
        client.CallTool("set_player_roster", new JsonObject
        {
            ["slot"] = 0,
            ["units"] = new JsonArray("earthans.artisan"),
            ["buildings"] = new JsonArray("earthans.chancery"),
            ["upgrades"] = new JsonArray(),
            ["addons"] = new JsonArray()
        });
        client.CallTool("configure_players", new JsonObject
        {
            ["players"] = new JsonArray
            {
                new JsonObject
                {
                    ["slot"] = 0,
                    ["defaultRace"] = "earthans",
                    ["team"] = 0,
                    ["controller"] = "human",
                    ["spawnDefaultHeadquarters"] = false,
                    ["roster"] = new JsonObject
                    {
                        ["units"] = new JsonArray("earthans.artisan"),
                        ["buildings"] = new JsonArray("earthans.chancery"),
                        ["upgrades"] = new JsonArray(),
                        ["addons"] = new JsonArray()
                    }
                }
            }
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "hero",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.artisan",
            ["x"] = 5,
            ["y"] = 9
        });

        var manifest = new JsonObject
        {
            ["schemaVersion"] = 2,
            ["title"] = "Continuity Campaign",
            ["author"] = "Story Tests",
            ["version"] = "1.0",
            ["description"] = "A campaign",
            ["missions"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "m1",
                    ["mapId"] = "m1_map",
                    ["group"] = "earthans",
                    ["act"] = "ACT I",
                    ["order"] = 1,
                    ["race"] = "earthans",
                    ["unlockedByDefault"] = true
                }
            },
            ["hingeEvents"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "hinge.theta",
                    ["name"] = "Platform Theta",
                    ["description"] = "Shared landmark",
                    ["perspectives"] = new JsonArray
                    {
                        new JsonObject { ["missionId"] = "m1", ["race"] = "earthans" }
                    },
                    ["sharedAnchors"] = new JsonArray("theta_anchor")
                }
            },
            ["doctrines"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "earthans.custom",
                    ["raceId"] = "earthans",
                    ["tier"] = 1,
                    ["name"] = "Custom Doctrine",
                    ["description"] = "Choice",
                    ["options"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "earthans.custom.a",
                            ["name"] = "A",
                            ["description"] = "Bonus A",
                            ["modifiers"] = new JsonObject { ["attack_damage_multiplier"] = 1.1 }
                        },
                        new JsonObject
                        {
                            ["id"] = "earthans.custom.b",
                            ["name"] = "B",
                            ["description"] = "Bonus B",
                            ["modifiers"] = new JsonObject()
                        }
                    }
                }
            }
        };
        var manifestResponse = client.CallTool("upsert_campaign_manifest", new JsonObject
        {
            ["manifest"] = manifest.DeepClone()
        });
        Assert.Equal("Continuity Campaign", manifestResponse["manifest"]!["title"]!.GetValue<string>());
        Assert.Equal(1, manifestResponse["missionCount"]!.GetValue<int>());

        var intermission = client.CallTool("upsert_intermission", new JsonObject
        {
            ["id"] = "m1.deck",
            ["raceId"] = "earthans",
            ["title"] = "Command Deck",
            ["condition"] = new JsonObject
            {
                ["kind"] = "if_campaign_flag",
                ["flagName"] = "memory_kept",
                ["value"] = 1
            },
            ["conversationIds"] = new JsonArray("chat_1")
        });
        Assert.Equal("m1.deck", intermission["intermission"]!["id"]!.GetValue<string>());

        var doctrine = client.CallTool("upsert_doctrine", new JsonObject
        {
            ["id"] = "earthans.test_doctrine",
            ["raceId"] = "earthans",
            ["tier"] = 1,
            ["name"] = "Test Doctrine",
            ["options"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "earthans.test_doctrine.a",
                    ["name"] = "A",
                    ["modifiers"] = new JsonObject { ["hero_durability_multiplier"] = 1.2 }
                }
            }
        });
        Assert.Equal("earthans.test_doctrine", doctrine["doctrine"]!["id"]!.GetValue<string>());

        var validated = client.CallTool("validate_campaign");
        Assert.True(validated["ok"]!.GetValue<bool>(), validated.ToJsonString());
        Assert.Equal(0, validated["errorCount"]!.GetValue<int>());

        var audit = client.CallTool("audit_campaign_continuity");
        Assert.True(audit["ok"]!.GetValue<bool>(), audit.ToJsonString());
        Assert.Equal(1, audit["missionCount"]!.GetValue<int>());
        Assert.Equal(1, audit["mapCount"]!.GetValue<int>());
        Assert.Contains(audit["rosterReveal"]!.AsArray(), entry => entry!["id"]!.GetValue<string>() == "earthans.artisan");
        Assert.Contains(audit["ledgerFlags"]!.AsArray(), entry => entry!["flag"]!.GetValue<string>() == "memory_kept");
        Assert.True(audit["uniqueMapCoordinates"]!.GetValue<bool>());
        Assert.Empty(audit["assets"]!["missingPortraits"]!.AsArray());

        var tempDir = Path.Combine(Path.GetTempPath(), "vibecraft_mcp_story_tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var packPath = Path.Combine(tempDir, "campaign.vccamp");
            var exported = client.CallTool("export_campaign_pack", new JsonObject { ["path"] = packPath });
            Assert.True(exported["packValid"]!.GetValue<bool>());
            Assert.Equal(1, exported["mapCount"]!.GetValue<int>());
            Assert.True(File.Exists(packPath));
            var packReport = CampaignPackArchive.Validate(packPath);
            Assert.True(packReport.Ok, packReport.FirstError ?? "pack validation failed");

            client.CallTool("new_map", new JsonObject
            {
                ["id"] = "scratch",
                ["name"] = "Scratch",
                ["width"] = 24,
                ["height"] = 16
            });
            var imported = client.CallTool("import_campaign_pack", new JsonObject
            {
                ["path"] = packPath,
                ["mapId"] = "m1_map"
            });
            Assert.Equal("m1_map", imported["map"]!["id"]!.GetValue<string>());
            Assert.Equal("Continuity Campaign", imported["manifest"]!["title"]!.GetValue<string>());
            Assert.Equal("m1", imported["map"]!["story"]!["missionId"]!.GetValue<string>());

            // Create a broken campaign and confirm continuity diagnostics flag every category.
            client.CallTool("set_mission_story", new JsonObject
            {
                ["missionId"] = "m1",
                ["title"] = "Mission One",
                ["building"] = "ignored",
                ["race"] = "earthans",
                ["enemyRace"] = "choir",
                ["hingeEventId"] = "hinge.other",
                ["outcomes"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = "fallback",
                        ["name"] = "Fallback",
                        ["requiresObjectives"] = new JsonArray(),
                        ["grantLedgerFlags"] = new JsonObject { ["orphan_written"] = 1 }
                    }
                },
                ["cast"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = "ye",
                        ["displayName"] = "Archivist Ye",
                        ["portraitId"] = "missing_portrait_asset"
                    }
                }
            });
            client.CallTool("upsert_objective", new JsonObject
            {
                ["id"] = "offmap",
                ["description"] = "Off map",
                ["kind"] = "reach_area",
                ["region"] = new JsonObject
                {
                    ["center"] = new JsonArray(200, 200),
                    ["radius"] = 2
                }
            });
            client.CallTool("set_player_roster", new JsonObject
            {
                ["slot"] = 0,
                ["units"] = new JsonArray("earthans.not_a_real_unit"),
                ["buildings"] = new JsonArray(),
                ["upgrades"] = new JsonArray(),
                ["addons"] = new JsonArray()
            });
            client.CallTool("upsert_campaign_manifest", new JsonObject
            {
                ["manifest"] = new JsonObject
                {
                    ["schemaVersion"] = 2,
                    ["title"] = "Broken Campaign",
                    ["author"] = "Tests",
                    ["missions"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "m1",
                            ["mapId"] = "m1_map",
                            ["group"] = "earthans",
                            ["act"] = "ACT I",
                            ["order"] = 1,
                            ["race"] = "earthans",
                            ["unlockedByDefault"] = true
                        },
                        new JsonObject
                        {
                            ["id"] = "m2",
                            ["mapId"] = "does_not_exist",
                            ["group"] = "earthans",
                            ["act"] = "ACT I",
                            ["order"] = 2,
                            ["race"] = "earthans",
                            ["requiresMissions"] = new JsonArray("m1")
                        }
                    },
                    ["hingeEvents"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "hinge.theta",
                            ["name"] = "Platform Theta",
                            ["perspectives"] = new JsonArray
                            {
                                new JsonObject { ["missionId"] = "m1", ["race"] = "earthans" }
                            },
                            ["sharedAnchors"] = new JsonArray("missing_anchor")
                        }
                    }
                }
            });
            var brokenValidate = client.CallTool("validate_campaign");
            Assert.False(brokenValidate["ok"]!.GetValue<bool>());
            var invalidAudit = client.CallTool("audit_campaign_continuity");
            Assert.False(invalidAudit["ok"]!.GetValue<bool>());
            var codes = invalidAudit["issues"]!.AsArray()
                .Select(issue => issue!["code"]!.GetValue<string>())
                .ToHashSet();
            Assert.Contains("map-missing", codes);
            Assert.Contains("hinge-mismatch", codes);
            Assert.Contains("hinge-landmark-missing", codes);
            Assert.Contains("asset-portrait-missing", codes);
            Assert.Contains("ledger-producer-orphan", codes);
            Assert.Contains("roster-unknown-id", codes);
            Assert.Contains("region-out-of-bounds", codes);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SimulatePlaytest_StoryAwareFieldsAndStoryCommands()
    {
        using var client = McpStoryTestClient.Start();
        BuildStoryPlaytestMap(client);

        var result = client.CallTool("simulate_playtest", new JsonObject
        {
            ["ticks"] = 80,
            ["difficulty"] = "veteran",
            ["ledgerFlags"] = new JsonObject { ["prior_flag"] = 1 },
            ["doctrines"] = new JsonObject
            {
                ["earthans.memory.oathbound"] = "earthans.memory.oathbound_standards"
            },
            ["storyCommands"] = new JsonArray
            {
                new JsonObject { ["tick"] = 4, ["kind"] = "skip_sequence", ["sequenceId"] = "long_take" },
                new JsonObject { ["tick"] = 12, ["kind"] = "choose_option", ["optionId"] = "a" },
                new JsonObject { ["tick"] = 16, ["kind"] = "advance_story" }
            }
        });
        Assert.Equal("veteran", result["difficulty"]!.GetValue<string>());
        Assert.Equal("winner", result["outcome"]!.GetValue<string>());
        Assert.Equal("join", result["outcomeId"]!.GetValue<string>());
        Assert.False(string.IsNullOrWhiteSpace(result["determinismHash"]!.GetValue<string>()));
        Assert.Equal(3, result["storyCommandsExecuted"]!.GetValue<int>());
        Assert.Equal(0, result["commandsRejected"]!.GetValue<int>());

        Assert.NotEmpty(result["storyEvents"]!.AsArray());
        Assert.Contains(
            result["storyEvents"]!.AsArray(),
            evt => evt!["kind"]!.GetValue<string>() == "SequenceSkipped" &&
                   evt["detail"]!.GetValue<string>() == "long_take");
        Assert.Contains(
            result["dialogueTranscript"]!.AsArray(),
            line => line!["text"]!.GetValue<string>() == "Hold the line.");
        Assert.NotEmpty(result["barkLog"]!.AsArray());
        Assert.NotEmpty(result["choreographyLog"]!.AsArray());
        Assert.NotEmpty(result["terrainMutations"]!.AsArray());
        Assert.Contains(
            result["terrainMutations"]!.AsArray(),
            mutation => mutation!["areaId"]!.GetValue<string>() == "bridge" &&
                        mutation["to"]!.GetValue<string>() == "deep_water");
        Assert.NotEmpty(result["quietZoneStates"]!.AsArray());
        Assert.NotEmpty(result["rosterUnlocks"]!.AsArray());
        Assert.NotEmpty(result["rosterUnlockEntries"]!.AsArray());
        Assert.NotEmpty(result["ledgerWrites"]!.AsArray());
        Assert.Contains(result["rosterUnlockIds"]!.AsArray(), node => node!.GetValue<string>() == "earthans.artisan");
        Assert.Contains(result["rosterUnlocks"]!.AsArray(), node => node!.GetValue<string>() == "earthans.artisan");
        Assert.NotEmpty(result["triggerEvents"]!.AsArray());
        Assert.NotEmpty(result["cameraShots"]!.AsArray());

        var objectives = result["objectives"]!.AsArray();
        Assert.Contains(objectives, node => node!["id"]!.GetValue<string>() == "obj_main" &&
                                            node["state"]!.GetValue<string>() == "completed");
        Assert.Contains(objectives, node => node!["id"]!.GetValue<string>() == "obj_counter" &&
                                            node["state"]!.GetValue<string>() == "completed");
        Assert.True(result["masteryStatus"]!["ideal"]!.GetValue<bool>());
        Assert.Equal(80, result["masteryStatus"]!["parTicks"]!.GetValue<int>());
        Assert.Equal(1, result["variables"]!["choice"]!.GetValue<int>());
        Assert.Equal(7, result["variables"]!["step_done"]!.GetValue<int>());
        Assert.Equal(1, result["ledgerFlags"]!["ledger.a"]!.GetValue<int>());
        Assert.Equal(1, result["ledgerFlags"]!["victory_flag"]!.GetValue<int>());
        Assert.NotEmpty(result["inputLockWindows"]!.AsArray());
        Assert.NotNull(result["actorOverrides"]);
        Assert.Equal("earthans.memory.oathbound_standards", result["doctrines"]!["selected"]!["earthans.memory.oathbound"]!.GetValue<string>());

        // Determinism: identical inputs produce identical hashes.
        var repeat = client.CallTool("simulate_playtest", new JsonObject
        {
            ["ticks"] = 80,
            ["difficulty"] = "veteran",
            ["ledgerFlags"] = new JsonObject { ["prior_flag"] = 1 },
            ["doctrines"] = new JsonObject
            {
                ["earthans.memory.oathbound"] = "earthans.memory.oathbound_standards"
            },
            ["storyCommands"] = new JsonArray
            {
                new JsonObject { ["tick"] = 4, ["kind"] = "skip_sequence", ["sequenceId"] = "long_take" },
                new JsonObject { ["tick"] = 12, ["kind"] = "choose_option", ["optionId"] = "a" },
                new JsonObject { ["tick"] = 16, ["kind"] = "advance_story" }
            }
        });
        Assert.Equal(result["determinismHash"]!.GetValue<string>(), repeat["determinismHash"]!.GetValue<string>());
    }

    [Fact]
    public void SimulateBranchMatrix_ReachabilityAcrossChoicesAndDifficultyTiers()
    {
        using var client = McpStoryTestClient.Start();
        BuildBranchMatrixMap(client);
        var result = client.CallTool("simulate_branch_matrix", new JsonObject
        {
            ["ticks"] = 30,
            ["difficulties"] = new JsonArray("story", "standard"),
            ["maxCombinations"] = 16
        });
        Assert.True(result["ok"]!.GetValue<bool>());
        Assert.Equal(4, result["totalRuns"]!.GetValue<int>());
        Assert.Equal(4, result["rows"]!.AsArray().Count);
        Assert.Equal(0, result["invalidCommands"]!.GetValue<int>());
        Assert.True(result["outcomeReachability"]!["outcome_a"]!.GetValue<bool>());
        Assert.True(result["outcomeReachability"]!["outcome_b"]!.GetValue<bool>());
        Assert.Contains(
            result["bonusObjectives"]!.AsArray(),
            node => node!["id"]!.GetValue<string>() == "obj_a" && node["reachable"]!.GetValue<bool>());
        Assert.Contains(
            result["bonusObjectives"]!.AsArray(),
            node => node!["id"]!.GetValue<string>() == "obj_b" && node["reachable"]!.GetValue<bool>());
        Assert.DoesNotContain("obj_a", result["unreachableBonusObjectives"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.DoesNotContain("obj_b", result["unreachableBonusObjectives"]!.AsArray().Select(node => node!.GetValue<string>()));
        Assert.All(result["rows"]!.AsArray(), row => Assert.Equal(0, row!["invalidCommands"]!.GetValue<int>()));
    }

    [Fact]
    public void AnalyzeMissionPacing_ReportsTelemetryAndWarnings()
    {
        using var client = McpStoryTestClient.Start();
        BuildPacingMap(client);
        var result = client.CallTool("analyze_mission_pacing", new JsonObject { ["ticks"] = 120 });
        Assert.True(result["ok"]!.GetValue<bool>());
        Assert.True(result["durationMinutes"]!.GetValue<double>() > 0);
        Assert.True(result["dialogueCadence"]!["lineCount"]!.GetValue<int>() >= 2);
        Assert.NotNull(result["dialogueCadence"]!["linesPerMinute"]);
        Assert.NotNull(result["combatEngagement"]);
        Assert.NotNull(result["combatEngagementWindows"]);
        Assert.NotNull(result["downtimeGaps"]);
        Assert.NotNull(result["unitUsageDistribution"]);
        Assert.NotNull(result["barkFrequency"]);
        Assert.Equal(60, result["parTicks"]!.GetValue<int>());
        var timing = result["objectiveTiming"]!.AsArray()
            .Single(node => node!["id"]!.GetValue<string>() == "obj_bonus")!;
        Assert.True(timing["withinPar"]!.GetValue<bool>());
        var completedTick = timing["completedTick"]!.GetValue<int>();
        Assert.InRange(completedTick, 25, 31);
        Assert.Equal(completedTick - 60, timing["deltaTicks"]!.GetValue<int>());
        var warnings = result["warnings"]!.AsArray()
            .Select(node => node!["code"]!.GetValue<string>())
            .ToHashSet();
        Assert.Contains("dialogue_pileup", warnings);
        Assert.Contains("dead_zone", warnings);
    }

    [Fact]
    public void CaptureShotPreview_OfflineEvaluatesFramingAndClippingDiagnostics()
    {
        using var client = McpStoryTestClient.Start();
        client.CallTool("new_map", new JsonObject
        {
            ["id"] = "preview_map",
            ["name"] = "Preview",
            ["width"] = 32,
            ["height"] = 20,
            ["biome"] = "origin_land"
        });
        client.CallTool("upsert_area", new JsonObject
        {
            ["id"] = "gate",
            ["shape"] = "circle",
            ["center"] = new JsonArray(12, 9),
            ["radius"] = 2
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "hero",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.banner_guard",
            ["x"] = 6,
            ["y"] = 9,
            ["facingDeg"] = 0
        });
        client.CallTool("upsert_camera_shot", new JsonObject
        {
            ["id"] = "shot_spline",
            ["mode"] = "spline",
            ["target"] = new JsonObject { ["kind"] = "area", ["areaId"] = "gate" },
            ["keyframes"] = new JsonArray
            {
                new JsonObject
                {
                    ["t"] = 0,
                    ["position"] = new JsonArray(0, 10, 10),
                    ["lookAt"] = new JsonArray(12, 0, 9),
                    ["fov"] = 50
                },
                new JsonObject
                {
                    ["t"] = 1,
                    ["position"] = new JsonArray(14, 9, 8),
                    ["lookAt"] = new JsonArray(12, 0, 9),
                    ["fov"] = 45
                }
            }
        });
        client.CallTool("upsert_camera_shot", new JsonObject
        {
            ["id"] = "shot_pov_bad",
            ["mode"] = "unitPov",
            ["target"] = new JsonObject { ["kind"] = "unit", ["unitId"] = "hero" },
            ["eyeHeightRatio"] = 0.2,
            ["forwardOffset"] = 0
        });
        client.CallTool("upsert_camera_shot", new JsonObject
        {
            ["id"] = "shot_missing_target",
            ["mode"] = "fixed",
            ["target"] = new JsonObject { ["kind"] = "unit", ["unitId"] = "missing_unit" }
        });

        var spline = client.CallTool("capture_shot_preview", new JsonObject
        {
            ["shotId"] = "shot_spline",
            ["sampleT"] = 0.5,
            ["outputPath"] = "/tmp/opencode/shot_spline.png"
        });
        Assert.True(spline["ok"]!.GetValue<bool>());
        Assert.False(spline["bridgeConnected"]!.GetValue<bool>());
        Assert.True(spline["bridgeOffline"]!.GetValue<bool>());
        Assert.False(spline["previewCaptured"]!.GetValue<bool>());
        Assert.Equal(3, spline["cameraPosition"]!.AsArray().Count);
        Assert.NotNull(spline["diagnostics"]);
        Assert.True(spline["diagnostics"]!["offline"]!.GetValue<bool>());
        Assert.Contains(
            spline["issues"]!.AsArray(),
            issue => issue!["code"]!.GetValue<string>() == "bridge-offline");

        var pov = client.CallTool("capture_shot_preview", new JsonObject
        {
            ["shotId"] = "shot_pov_bad",
            ["sampleT"] = 0.5
        });
        var povCodes = pov["issues"]!.AsArray().Select(issue => issue!["code"]!.GetValue<string>()).ToHashSet();
        Assert.Contains("pov-eye-height-low", povCodes);
        Assert.Contains("pov-forward-offset-risk", povCodes);
        Assert.True(pov["clippingRisk"]!.GetValue<bool>());

        var missing = client.CallTool("capture_shot_preview", new JsonObject { ["shotId"] = "shot_missing_target" });
        Assert.Contains(
            missing["issues"]!.AsArray(),
            issue => issue!["code"]!.GetValue<string>() == "target-missing");

        client.CallToolExpectError("capture_shot_preview", new JsonObject { ["shotId"] = "no_such_shot" });
    }

    [Fact]
    public void GenerateStoryboardReport_MissionAndCampaignMarkdownDossiers()
    {
        using var client = McpStoryTestClient.Start();
        BuildStoryPlaytestMap(client);
        var tempDir = Path.Combine(Path.GetTempPath(), "vibecraft_mcp_storyboard_tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var outputPath = Path.Combine(tempDir, "dossier.md");
            var response = client.CallTool("generate_storyboard_report", new JsonObject
            {
                ["outputPath"] = outputPath
            });
            Assert.True(response["ok"]!.GetValue<bool>());
            Assert.Equal("mission", response["scope"]!.GetValue<string>());
            var markdown = response["markdown"]!.GetValue<string>();
            Assert.Contains("# Storyboard Dossier", markdown);
            Assert.Contains("### Beat Sheet", markdown);
            Assert.Contains("### Dialogue Script", markdown);
            Assert.Contains("### Shot List", markdown);
            Assert.Contains("### Objective Tree", markdown);
            Assert.Contains("### Roster Delta", markdown);
            Assert.Contains("Hold the line.", markdown);
            Assert.Contains("shot_intro", markdown);
            Assert.Contains("obj_main", markdown);
            Assert.Contains("earthans.banner_guard", markdown);
            Assert.True(File.Exists(outputPath));
            Assert.Contains("Hold the line.", File.ReadAllText(outputPath));

            client.CallTool("upsert_campaign_manifest", new JsonObject
            {
                ["manifest"] = new JsonObject
                {
                    ["schemaVersion"] = 2,
                    ["title"] = "Dossier Campaign",
                    ["author"] = "Tests",
                    ["missions"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "play_m1",
                            ["mapId"] = "story_play",
                            ["group"] = "earthans",
                            ["act"] = "ACT I",
                            ["order"] = 1,
                            ["race"] = "earthans"
                        }
                    }
                }
            });
            var campaign = client.CallTool("generate_storyboard_report", new JsonObject
            {
                ["campaign"] = true
            });
            Assert.Equal("campaign", campaign["scope"]!.GetValue<string>());
            var campaignMarkdown = campaign["markdown"]!.GetValue<string>();
            Assert.Contains("# Campaign Storyboard Dossier — Dossier Campaign", campaignMarkdown);
            Assert.Contains("Playtest Story", campaignMarkdown);
            Assert.Contains("### Beat Sheet", campaignMarkdown);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void InvalidStoryPayloads_ReturnCleanMcpErrors()
    {
        using var client = McpStoryTestClient.Start();
        client.CallTool("new_map", new JsonObject
        {
            ["id"] = "negative_map",
            ["name"] = "Negative",
            ["width"] = 24,
            ["height"] = 16,
            ["biome"] = "origin_land"
        });

        client.CallToolExpectError("get_player_roster", new JsonObject { ["slot"] = null });
        client.CallToolExpectError("upsert_objective", new JsonObject { ["id"] = "missing_kind" });
        client.CallToolExpectError("upsert_objective", new JsonObject
        {
            ["id"] = "bad_kind",
            ["kind"] = "not_a_kind"
        });
        client.CallToolExpectError("upsert_camera_shot", new JsonObject
        {
            ["id"] = "bad_mode",
            ["mode"] = "orbit_impossible"
        });
        client.CallToolExpectError("upsert_story_sequence", new JsonObject
        {
            ["id"] = "bad_steps",
            ["steps"] = new JsonArray
            {
                new JsonObject { ["kind"] = "teleport_everyone" }
            }
        });
        client.CallToolExpectError("upsert_story_bark", new JsonObject
        {
            ["id"] = "bad_bark",
            ["eventKind"] = "never_happens",
            ["speaker"] = "Ye"
        });
        client.CallToolExpectError("upsert_narrative_prop", new JsonObject
        {
            ["id"] = "bad_prop",
            ["propKind"] = "monolith"
        });
        client.CallToolExpectError("upsert_quiet_zone", new JsonObject
        {
            ["id"] = "bad_zone",
            ["shape"] = "triangle"
        });
        client.CallToolExpectError("upsert_story_sequence", new JsonObject
        {
            ["id"] = "bad_condition",
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "dialogue",
                    ["text"] = "Hi",
                    ["condition"] = new JsonObject { ["kind"] = "if_magic" }
                }
            }
        });
        client.CallToolExpectError("simulate_playtest", new JsonObject
        {
            ["ticks"] = 5,
            ["storyCommands"] = new JsonArray
            {
                new JsonObject { ["kind"] = "explode_story" }
            }
        });
        client.CallToolExpectError("simulate_branch_matrix", new JsonObject
        {
            ["ticks"] = 5,
            ["difficulties"] = new JsonArray("impossible")
        });
        client.CallToolExpectError("export_campaign_pack", new JsonObject());
        client.CallToolExpectError("import_campaign_pack", new JsonObject { ["path"] = "/definitely/missing.vccamp" });
        client.CallToolExpectError("capture_shot_preview", new JsonObject { ["shotId"] = "missing" });
        client.CallToolExpectError("generate_storyboard_report", new JsonObject { ["missionId"] = "missing_mission" });
    }

    // ---------------------------------------------------------------------
    // Scenario builders shared by the MCP story tests
    // ---------------------------------------------------------------------

    private static void BuildStoryPlaytestMap(McpStoryTestClient client)
    {
        client.CallTool("new_map", new JsonObject
        {
            ["id"] = "story_play",
            ["name"] = "Playtest Story",
            ["width"] = 32,
            ["height"] = 20,
            ["biome"] = "origin_land"
        });
        client.CallTool("set_biome_and_metadata", new JsonObject { ["layout"] = "campaign" });
        client.CallTool("configure_players", new JsonObject
        {
            ["players"] = new JsonArray
            {
                new JsonObject
                {
                    ["slot"] = 0,
                    ["defaultRace"] = "earthans",
                    ["team"] = 0,
                    ["controller"] = "human",
                    ["spawnDefaultHeadquarters"] = false,
                    ["roster"] = new JsonObject
                    {
                        ["units"] = new JsonArray("earthans.banner_guard", "earthans.artisan"),
                        ["buildings"] = new JsonArray("earthans.chancery"),
                        ["upgrades"] = new JsonArray(),
                        ["addons"] = new JsonArray()
                    }
                },
                new JsonObject
                {
                    ["slot"] = 1,
                    ["defaultRace"] = "choir",
                    ["team"] = 1,
                    ["controller"] = "scripted",
                    ["spawnDefaultHeadquarters"] = false
                }
            }
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "hero",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.banner_guard",
            ["x"] = 5,
            ["y"] = 9,
            ["tag"] = "hero",
            ["initialOrder"] = "hold",
            ["displayName"] = "Han Rui",
            ["storyRole"] = "hero",
            ["revivePolicy"] = "retreat_and_recover",
            ["hpMultiplier"] = 1.3,
            ["facingDeg"] = 0
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "boss",
            ["ownerSlot"] = 1,
            ["unitType"] = "choir.wolfpack",
            ["x"] = 26,
            ["y"] = 9,
            ["tag"] = "boss",
            ["initialOrder"] = "hold",
            ["displayName"] = "Alpha",
            ["storyRole"] = "boss",
            ["bossPhases"] = new JsonArray
            {
                new JsonObject { ["name"] = "Phase 2", ["healthPercentThreshold"] = 0.5 }
            }
        });
        client.CallTool("upsert_area", new JsonObject
        {
            ["id"] = "gate",
            ["shape"] = "circle",
            ["center"] = new JsonArray(12, 10),
            ["radius"] = 2
        });
        client.CallTool("upsert_area", new JsonObject
        {
            ["id"] = "bridge",
            ["shape"] = "rect",
            ["min"] = new JsonArray(14, 8),
            ["max"] = new JsonArray(18, 12)
        });
        client.CallTool("upsert_quiet_zone", new JsonObject
        {
            ["id"] = "zone_test",
            ["name"] = "Quiet Test",
            ["shape"] = "circle",
            ["center"] = new JsonArray(20, 10),
            ["radius"] = 2,
            ["effect"] = "slow_and_mute",
            ["severity"] = 0.4,
            ["expandPerTick"] = 0.05,
            ["maxRadius"] = 4
        });
        client.CallTool("set_mission_story", new JsonObject
        {
            ["missionId"] = "play_m1",
            ["campaignGroup"] = "earthans",
            ["act"] = "ACT I",
            ["order"] = 1,
            ["title"] = "Playtest Story",
            ["briefing"] = "Complete the demonstration mission.",
            ["race"] = "earthans",
            ["enemyRace"] = "choir",
            ["parTicks"] = 80,
            ["outcomes"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "join",
                    ["name"] = "Join",
                    ["description"] = "Both objectives complete",
                    ["requiresObjectives"] = new JsonArray("obj_main", "obj_counter"),
                    ["grantLedgerFlags"] = new JsonObject { ["victory_flag"] = 1 }
                },
                new JsonObject
                {
                    ["id"] = "fallback",
                    ["name"] = "Fallback",
                    ["description"] = "Default",
                    ["requiresObjectives"] = new JsonArray()
                }
            },
            ["cast"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "ye",
                    ["displayName"] = "Archivist Ye",
                    ["portraitId"] = "archivist_ye"
                }
            },
            ["mastery"] = new JsonObject
            {
                ["parTicks"] = 80,
                ["unbrokenObjectiveId"] = "obj_main",
                ["idealRequiresAllBonus"] = true
            }
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj_main",
            ["description"] = "Hold the gate",
            ["kind"] = "reach_area",
            ["primary"] = true,
            ["targetTag"] = "hero",
            ["areaId"] = "gate",
            ["targetCount"] = 1
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj_counter",
            ["description"] = "Seal the breach",
            ["kind"] = "custom_counter",
            ["primary"] = false,
            ["targetCount"] = 2,
            ["variableName"] = "seals",
            ["counterLabel"] = "Seals"
        });
        client.CallTool("upsert_camera_shot", new JsonObject
        {
            ["id"] = "shot_intro",
            ["name"] = "Establishing",
            ["mode"] = "establishing",
            ["target"] = new JsonObject { ["kind"] = "area", ["areaId"] = "gate" },
            ["durationTicks"] = 30,
            ["letterbox"] = true
        });
        client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "intro",
            ["name"] = "Intro",
            ["skippable"] = true,
            ["lockInput"] = true,
            ["holdSimulation"] = false,
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "dialogue",
                    ["atTick"] = 0,
                    ["speaker"] = "Ye",
                    ["text"] = "Hold the line.",
                    ["portraitOrFlipbookId"] = "archivist_ye",
                    ["durationTicks"] = 10
                },
                new JsonObject
                {
                    ["kind"] = "choice",
                    ["atTick"] = 2,
                    ["text"] = "Choose a path.",
                    ["options"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "a",
                            ["label"] = "Open the gate",
                            ["setVariable"] = new JsonObject { ["variableName"] = "choice", ["value"] = 1 },
                            ["setCampaignFlag"] = new JsonObject { ["flagName"] = "chosen_a", ["value"] = 1 },
                            ["jumpToSequenceId"] = "outro"
                        },
                        new JsonObject
                        {
                            ["id"] = "b",
                            ["label"] = "Hold it closed",
                            ["setVariable"] = new JsonObject { ["variableName"] = "choice", ["value"] = 2 }
                        }
                    }
                },
                new JsonObject
                {
                    ["kind"] = "cameraShot",
                    ["atTick"] = 2,
                    ["shotId"] = "shot_intro"
                },
                new JsonObject
                {
                    ["kind"] = "unitFace",
                    ["atTick"] = 2,
                    ["targetTag"] = "hero",
                    ["lookAtAreaId"] = "gate"
                },
                new JsonObject
                {
                    ["kind"] = "setVariable",
                    ["atTick"] = 5,
                    ["variableName"] = "step_done",
                    ["op"] = "set",
                    ["value"] = 7
                }
            }
        });
        client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "outro",
            ["name"] = "Outro",
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "dialogue",
                    ["speaker"] = "Ye",
                    ["text"] = "The gate opens.",
                    ["portraitOrFlipbookId"] = "archivist_ye"
                }
            }
        });
        client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "long_take",
            ["name"] = "Long Take",
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "wait",
                    ["atTick"] = 0,
                    ["durationTicks"] = 200
                },
                new JsonObject
                {
                    ["kind"] = "setCampaignFlag",
                    ["atTick"] = 180,
                    ["flagName"] = "should_not_skip",
                    ["op"] = "set",
                    ["value"] = 1
                }
            }
        });
        client.CallTool("upsert_story_bark", new JsonObject
        {
            ["id"] = "bark_hero",
            ["eventKind"] = "hero_low_hp",
            ["speaker"] = "Ye",
            ["text"] = "Han Rui is down!",
            ["portraitOrFlipbookId"] = "archivist_ye"
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "start_story",
            ["name"] = "Start Story",
            ["conditions"] = new JsonArray
            {
                new JsonObject { ["kind"] = "elapsed_ticks", ["operator"] = ">=", ["ticks"] = 1 }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject { ["kind"] = "play_story_sequence", ["targetId"] = "intro" },
                new JsonObject { ["kind"] = "play_story_sequence", ["targetId"] = "long_take" },
                new JsonObject { ["kind"] = "play_bark", ["targetId"] = "bark_hero" }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "bark_trigger",
            ["name"] = "Bark Trigger",
            ["conditions"] = new JsonArray
            {
                new JsonObject { ["kind"] = "elapsed_ticks", ["operator"] = ">=", ["ticks"] = 3 }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "show_dialogue",
                    ["speaker"] = "Ye",
                    ["text"] = "Trigger line.",
                    ["portraitOrFlipbookId"] = "archivist_ye",
                    ["durationTicks"] = 5
                }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "finish_story",
            ["name"] = "Finish Story",
            ["conditions"] = new JsonArray
            {
                new JsonObject { ["kind"] = "elapsed_ticks", ["operator"] = ">=", ["ticks"] = 20 }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "update_objective_counter",
                    ["targetId"] = "obj_counter",
                    ["op"] = "add",
                    ["value"] = 2
                },
                new JsonObject { ["kind"] = "complete_objective", ["targetId"] = "obj_main" },
                new JsonObject
                {
                    ["kind"] = "set_campaign_flag",
                    ["variableName"] = "ledger.a",
                    ["op"] = "set",
                    ["value"] = 1
                },
                new JsonObject
                {
                    ["kind"] = "unlock_roster",
                    ["state"] = "units",
                    ["ids"] = new JsonArray("earthans.artisan"),
                    ["owner"] = "slot:0"
                },
                new JsonObject
                {
                    ["kind"] = "modify_terrain",
                    ["targetAreaId"] = "bridge",
                    ["state"] = "deep",
                    ["killMode"] = "rescue"
                },
                new JsonObject
                {
                    ["kind"] = "set_quiet_zone",
                    ["targetId"] = "zone_test",
                    ["state"] = "expand",
                    ["intensity"] = 0.5
                }
            }
        });
    }

    private static void BuildBranchMatrixMap(McpStoryTestClient client)
    {
        client.CallTool("new_map", new JsonObject
        {
            ["id"] = "branch_map",
            ["name"] = "Branch Map",
            ["width"] = 24,
            ["height"] = 16,
            ["biome"] = "origin_land"
        });
        client.CallTool("configure_players", new JsonObject
        {
            ["players"] = new JsonArray
            {
                new JsonObject
                {
                    ["slot"] = 0,
                    ["defaultRace"] = "earthans",
                    ["team"] = 0,
                    ["controller"] = "human",
                    ["spawnDefaultHeadquarters"] = false
                },
                new JsonObject
                {
                    ["slot"] = 1,
                    ["defaultRace"] = "choir",
                    ["team"] = 1,
                    ["controller"] = "scripted",
                    ["spawnDefaultHeadquarters"] = false
                }
            }
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "hero",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.banner_guard",
            ["x"] = 5,
            ["y"] = 8,
            ["tag"] = "hero",
            ["initialOrder"] = "hold"
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "enemy",
            ["ownerSlot"] = 1,
            ["unitType"] = "choir.wolfpack",
            ["x"] = 20,
            ["y"] = 8,
            ["initialOrder"] = "hold"
        });
        client.CallTool("set_mission_story", new JsonObject
        {
            ["missionId"] = "branch_m1",
            ["campaignGroup"] = "earthans",
            ["act"] = "ACT I",
            ["order"] = 1,
            ["title"] = "Branch Matrix",
            ["briefing"] = "Pick a branch.",
            ["race"] = "earthans",
            ["enemyRace"] = "choir",
            ["outcomes"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "outcome_a",
                    ["name"] = "Branch A",
                    ["requiresObjectives"] = new JsonArray("obj_a")
                },
                new JsonObject
                {
                    ["id"] = "outcome_b",
                    ["name"] = "Branch B",
                    ["requiresObjectives"] = new JsonArray("obj_b")
                },
                new JsonObject
                {
                    ["id"] = "fallback",
                    ["name"] = "Fallback",
                    ["requiresObjectives"] = new JsonArray()
                }
            }
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj_main",
            ["description"] = "Main",
            ["kind"] = "kill_enemy_units",
            ["primary"] = true,
            ["targetCount"] = 99
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj_a",
            ["description"] = "Bonus A",
            ["kind"] = "custom_counter",
            ["primary"] = false,
            ["targetCount"] = 1,
            ["variableName"] = "branch_a"
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj_b",
            ["description"] = "Bonus B",
            ["kind"] = "custom_counter",
            ["primary"] = false,
            ["targetCount"] = 1,
            ["variableName"] = "branch_b"
        });
        client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "branch",
            ["name"] = "Branch Choice",
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "choice",
                    ["atTick"] = 0,
                    ["text"] = "Branch?",
                    ["options"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["id"] = "a",
                            ["label"] = "A",
                            ["setVariable"] = new JsonObject { ["variableName"] = "branch", ["value"] = 1 }
                        },
                        new JsonObject
                        {
                            ["id"] = "b",
                            ["label"] = "B",
                            ["setVariable"] = new JsonObject { ["variableName"] = "branch", ["value"] = 2 }
                        }
                    }
                }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "start_branch",
            ["name"] = "Start Branch",
            ["conditions"] = new JsonArray
            {
                new JsonObject { ["kind"] = "elapsed_ticks", ["operator"] = ">=", ["ticks"] = 1 }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject { ["kind"] = "play_story_sequence", ["targetId"] = "branch" }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "branch_a",
            ["name"] = "Branch A",
            ["conditions"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "variable_compare",
                    ["variableName"] = "branch",
                    ["operator"] = "==",
                    ["value"] = 1
                }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "update_objective_counter",
                    ["targetId"] = "obj_a",
                    ["op"] = "add",
                    ["value"] = 1
                }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "branch_b",
            ["name"] = "Branch B",
            ["conditions"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "variable_compare",
                    ["variableName"] = "branch",
                    ["operator"] = "==",
                    ["value"] = 2
                }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "update_objective_counter",
                    ["targetId"] = "obj_b",
                    ["op"] = "add",
                    ["value"] = 1
                }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "complete_main",
            ["name"] = "Complete Main",
            ["conditions"] = new JsonArray
            {
                new JsonObject { ["kind"] = "elapsed_ticks", ["operator"] = ">=", ["ticks"] = 6 }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject { ["kind"] = "complete_objective", ["targetId"] = "obj_main" }
            }
        });
    }

    private static void BuildPacingMap(McpStoryTestClient client)
    {
        client.CallTool("new_map", new JsonObject
        {
            ["id"] = "pacing_map",
            ["name"] = "Pacing Map",
            ["width"] = 32,
            ["height"] = 20,
            ["biome"] = "origin_land"
        });
        client.CallTool("configure_players", new JsonObject
        {
            ["players"] = new JsonArray
            {
                new JsonObject
                {
                    ["slot"] = 0,
                    ["defaultRace"] = "earthans",
                    ["team"] = 0,
                    ["controller"] = "human",
                    ["spawnDefaultHeadquarters"] = false
                },
                new JsonObject
                {
                    ["slot"] = 1,
                    ["defaultRace"] = "choir",
                    ["team"] = 1,
                    ["controller"] = "scripted",
                    ["spawnDefaultHeadquarters"] = false
                }
            }
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "hero",
            ["ownerSlot"] = 0,
            ["unitType"] = "earthans.banner_guard",
            ["x"] = 4,
            ["y"] = 10,
            ["initialOrder"] = "hold"
        });
        client.CallTool("place_unit", new JsonObject
        {
            ["id"] = "enemy",
            ["ownerSlot"] = 1,
            ["unitType"] = "choir.wolfpack",
            ["x"] = 28,
            ["y"] = 10,
            ["initialOrder"] = "hold"
        });
        client.CallTool("set_mission_story", new JsonObject
        {
            ["missionId"] = "pacing_m1",
            ["campaignGroup"] = "earthans",
            ["act"] = "ACT I",
            ["order"] = 1,
            ["title"] = "Pacing Mission",
            ["briefing"] = "Pacing.",
            ["race"] = "earthans",
            ["enemyRace"] = "choir",
            ["parTicks"] = 60,
            ["outcomes"] = new JsonArray
            {
                new JsonObject { ["id"] = "fallback", ["name"] = "Fallback", ["requiresObjectives"] = new JsonArray() }
            }
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj_never",
            ["description"] = "Never completes",
            ["kind"] = "kill_enemy_units",
            ["primary"] = true,
            ["targetCount"] = 99
        });
        client.CallTool("upsert_objective", new JsonObject
        {
            ["id"] = "obj_bonus",
            ["description"] = "Complete on time",
            ["kind"] = "custom_counter",
            ["primary"] = false,
            ["targetCount"] = 1,
            ["variableName"] = "bonus"
        });
        client.CallTool("upsert_story_sequence", new JsonObject
        {
            ["id"] = "pacing_talk",
            ["name"] = "Pacing Talk",
            ["steps"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "dialogue",
                    ["atTick"] = 0,
                    ["speaker"] = "Ye",
                    ["text"] = "First line.",
                    ["durationTicks"] = 5
                },
                new JsonObject
                {
                    ["kind"] = "dialogue",
                    ["atTick"] = 0,
                    ["speaker"] = "Han",
                    ["text"] = "Second line at the same tick.",
                    ["durationTicks"] = 5
                }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "pacing_start",
            ["name"] = "Start Pacing Talk",
            ["conditions"] = new JsonArray
            {
                new JsonObject { ["kind"] = "elapsed_ticks", ["operator"] = ">=", ["ticks"] = 1 }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject { ["kind"] = "play_story_sequence", ["targetId"] = "pacing_talk" }
            }
        });
        client.CallTool("upsert_trigger", new JsonObject
        {
            ["id"] = "pacing_bonus",
            ["name"] = "Bonus Complete",
            ["conditions"] = new JsonArray
            {
                new JsonObject { ["kind"] = "elapsed_ticks", ["operator"] = ">=", ["ticks"] = 30 }
            },
            ["tasks"] = new JsonArray
            {
                new JsonObject
                {
                    ["kind"] = "update_objective_counter",
                    ["targetId"] = "obj_bonus",
                    ["op"] = "add",
                    ["value"] = 1
                }
            }
        });
    }

    // ---------------------------------------------------------------------
    // Minimal stdio MCP client for the story tests
    // ---------------------------------------------------------------------

    private sealed class McpStoryTestClient : IDisposable
    {
        private readonly Process _process;
        private readonly List<string> _stderrLines = new();
        private readonly Task _stderrTask;
        private int _nextId;
        private bool _disposed;

        private McpStoryTestClient(Process process, string customMapsDir)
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

        public static McpStoryTestClient Start()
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
                var dotnet = ResolveDotnetHost();
                var buildInfo = new ProcessStartInfo
                {
                    FileName = dotnet,
                    WorkingDirectory = root,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                buildInfo.ArgumentList.Add("build");
                buildInfo.ArgumentList.Add(project);
                buildInfo.ArgumentList.Add("-c");
                buildInfo.ArgumentList.Add("Release");
                buildInfo.ArgumentList.Add("--nologo");
                buildInfo.ArgumentList.Add("-v");
                buildInfo.ArgumentList.Add("quiet");
                using var build = Process.Start(buildInfo)
                    ?? throw new InvalidOperationException("Failed to start MCP server build.");
                var stdoutTask = build.StandardOutput.ReadToEndAsync();
                var stderrTask = build.StandardError.ReadToEndAsync();
                if (!build.WaitForExit(180_000))
                {
                    build.Kill(entireProcessTree: true);
                    throw new TimeoutException("Timed out building the map editor MCP server.");
                }

                if (build.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"Failed to build MCP server:\n{stdoutTask.Result}\n{stderrTask.Result}");
                }
            }

            var customMapsDir = Path.Combine(
                Path.GetTempPath(),
                "vibecraft_mcp_story_tests_maps",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(customMapsDir);
            var utf8 = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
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

            return new McpStoryTestClient(process, customMapsDir);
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

            foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                         .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(entry.Trim().Trim('"'), executableName);
                if (entry.Length > 0 && File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return executableName;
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
            var payload = JsonNode.Parse(content[0]!["text"]!.GetValue<string>())
                ?? throw new InvalidOperationException($"Tool '{name}' returned no payload.");
            return (payload, isError);
        }

        private JsonNode? Call(string method, JsonObject? parameters = null)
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
                    // Ignore kill failures.
                }

                throw new TimeoutException($"Timed out waiting for {description}.\n{StderrText()}");
            }

            return readTask.Result
                ?? throw new InvalidOperationException($"MCP server closed stdout.\n{StderrText()}");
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

            throw new InvalidOperationException("Could not locate repository root.");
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
                // Best-effort shutdown.
            }

            try
            {
                _stderrTask.Wait(TimeSpan.FromSeconds(2));
            }
            catch
            {
                // Ignore stderr shutdown races.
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
                // Ignore temp cleanup failures.
            }
        }
    }
}
