using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.MapEditor.Mcp;

public sealed partial class McpToolRegistry
{
    // ---------------------------------------------------------------------
    // Story Architect tool definitions (Tier 1 + Tier 2)
    // ---------------------------------------------------------------------

    private static IEnumerable<McpToolDefinition> BuildStoryToolDefinitions()
    {
        var storyRoleEnum = new[] { "hero", "guest", "boss", "escort", "quiet_anomaly" };
        var reviveEnum = new[] { "fail_mission", "retreat_and_recover", "bleedout_rescue" };
        var objectiveKinds = new[]
        {
            "destroy_enemy_headquarters", "destroy_all_enemy_buildings", "survive_ticks",
            "kill_enemy_units", "escort", "capture", "boss", "destroy_tagged_buildings",
            "defend_tagged_buildings", "reach_area", "protect_tagged_units", "produce_entity",
            "custom_counter"
        };
        var cameraModes = new[]
        {
            "tacticalFocus", "establishing", "orbit", "dolly", "spline",
            "overShoulder", "unitPov", "fixed"
        };
        var stepKinds = new[]
        {
            "dialogue", "choice", "cameraShot", "endCameraShot", "letterbox", "fade", "hud",
            "sfx", "musicMood", "atmosphere", "vfxCue", "unitFace", "unitAnimate", "unitMovePath",
            "setUnitInvulnerable", "transferOwnership", "setAiPaused", "objectiveAdd",
            "objectiveComplete", "objectiveFail", "setVariable", "setCampaignFlag", "unlockRoster",
            "modifyTerrain", "setQuietZone", "wait"
        };
        var barkKinds = new[]
        {
            "first_unit_trained", "first_building_built", "hero_low_hp", "objective_halfway",
            "boss_spotted", "quiet_surge", "ally_under_attack", "idle_nudge"
        };
        var quietEffects = new[] { "slow_and_mute", "unhappening_dot", "vision_blind", "anchor_drain" };
        var difficulties = new[] { "story", "standard", "veteran", "master" };

        return new[]
        {
            new McpToolDefinition(
                "get_story",
                "Return the current map's v3 mission story sheet (briefing, cast, outcomes, scaling, mastery, Hinge link).",
                Schema(new Dictionary<string, object?>())),
            new McpToolDefinition(
                "set_mission_story",
                "Create or update the v3 mission story sheet (metadata, briefing, recap, cast, outcomes, difficulty scaling, mastery, Hinge link).",
                Schema(new Dictionary<string, object?>
                {
                    ["story"] = Obj("Optional nested story object (alternative to top-level fields).", new Dictionary<string, object?>()),
                    ["clear"] = Bool("Clear the mission story block."),
                    ["missionId"] = Str("Mission id."),
                    ["campaignGroup"] = Str("Campaign group / race arc id."),
                    ["act"] = Str("Act token, for example ACT I."),
                    ["order"] = Int("Ordering index within the act."),
                    ["title"] = Str("Mission title."),
                    ["subtitle"] = Str("Optional subtitle."),
                    ["briefing"] = Str("Mission briefing text."),
                    ["storyRecap"] = Str("Optional story recap."),
                    ["levelKind"] = Str("Mission archetype/level kind."),
                    ["hingeEventId"] = Str("Hinge Event id link."),
                    ["parTicks"] = Int("Par completion ticks."),
                    ["race"] = Str("Player race id."),
                    ["allyRace"] = Str("Optional allied race id."),
                    ["enemyRace"] = Str("Enemy race id."),
                    ["enemyRace2"] = Str("Optional second enemy race id."),
                    ["alliedAi"] = Arr("Allied AI slot tokens.", Str("Slot token.")),
                    ["aiDifficulty"] = EnumSchema("Enemy AI difficulty.", "easy", "normal", "hard"),
                    ["enemyAiCount"] = Int("Enemy AI count."),
                    ["allowRaceChoice"] = Bool("Allow player race choice."),
                    ["failOnHeadquartersLoss"] = Bool("Fail mission when HQ is lost."),
                    ["requiresMissions"] = Arr("Required prior mission ids.", Str("Mission id.")),
                    ["difficultyScaling"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["startingResources"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["startingForces"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["outcomes"] = Arr("Story outcome definitions.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["cast"] = Arr("Structured cast speaker records.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["mastery"] = new Dictionary<string, object?> { ["type"] = "object" }
                })),
            new McpToolDefinition(
                "get_player_roster",
                "Read one player slot's roster allowlist or all configured slots when slot is omitted.",
                Schema(new Dictionary<string, object?>
                {
                    ["slot"] = Int("Optional player slot.")
                })),
            new McpToolDefinition(
                "set_player_roster",
                "Set or clear a player slot's mission roster allowlist (units/buildings/upgrades/addons).",
                Schema(new Dictionary<string, object?>
                {
                    ["slot"] = Int("Player slot."),
                    ["unrestricted"] = Bool("Clear the allowlist (unrestricted = null)."),
                    ["roster"] = Obj("Nested roster allowlist object.", new Dictionary<string, object?>
                    {
                        ["units"] = Arr("Allowed unit ids.", Str("Unit id.")),
                        ["buildings"] = Arr("Allowed building ids.", Str("Building id.")),
                        ["upgrades"] = Arr("Allowed upgrade ids.", Str("Upgrade id.")),
                        ["addons"] = Arr("Allowed addon ids.", Str("Addon id."))
                    }),
                    ["units"] = Arr("Allowed unit ids.", Str("Unit id.")),
                    ["buildings"] = Arr("Allowed building ids.", Str("Building id.")),
                    ["upgrades"] = Arr("Allowed upgrade ids.", Str("Upgrade id.")),
                    ["addons"] = Arr("Allowed addon ids.", Str("Addon id."))
                }, "slot")),
            new McpToolDefinition(
                "upsert_objective",
                "Create or update a v3 story objective (all 13 StoryObjectiveKind values).",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique objective id."),
                    ["description"] = Str("Objective description."),
                    ["kind"] = EnumSchema("Objective kind.", objectiveKinds),
                    ["primary"] = Bool("Primary objective (default true)."),
                    ["targetTicks"] = Int("Target ticks for timed/defend objectives."),
                    ["targetCount"] = Int("Target count."),
                    ["unitType"] = Str("Unit type id."),
                    ["buildingType"] = Str("Building type id."),
                    ["upgradeId"] = Str("Upgrade id."),
                    ["targetTag"] = Str("Target unit/building tag."),
                    ["areaId"] = Str("Named area id."),
                    ["region"] = Obj("Objective region.", new Dictionary<string, object?>
                    {
                        ["center"] = Position("Region center."),
                        ["radius"] = Num("Region radius.")
                    }, "center", "radius"),
                    ["variableName"] = Str("Story variable name for custom_counter."),
                    ["counterLabel"] = Str("Progress bar label."),
                    ["requires"] = Arr("Required objective ids.", Str("Objective id.")),
                    ["failOnLoss"] = Bool("Fail mission on loss."),
                    ["requireBothPlayers"] = Bool("Require both players to contribute."),
                    ["assignedPlayerSlot"] = Int("Assigned player slot."),
                    ["hidden"] = Bool("Hide until activated."),
                    ["showProgressBar"] = Bool("Show progress bar (default true).")
                }, "id")),
            new McpToolDefinition(
                "remove_objective",
                "Remove a story objective by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Objective id.") }, "id")),
            new McpToolDefinition(
                "list_objectives",
                "List all story objectives with their full definitions.",
                Schema(new Dictionary<string, object?>())),
            new McpToolDefinition(
                "upsert_camera_shot",
                "Create or update a v3 camera shot (all 8 modes, spline keyframes, PoV eye-height ratios, PiP/fallback flags).",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique shot id."),
                    ["name"] = Str("Display name."),
                    ["mode"] = EnumSchema("Camera shot mode.", cameraModes),
                    ["target"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["lookAt"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["keyframes"] = Arr("Spline/dolly keyframes.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["yaw"] = Num("Yaw in degrees."),
                    ["pitch"] = Num("Pitch in degrees."),
                    ["roll"] = Num("Roll in degrees."),
                    ["offset"] = new Dictionary<string, object?> { ["type"] = "array" },
                    ["distance"] = Num("Camera distance."),
                    ["eyeHeightRatio"] = Num("Normalized rig-derived PoV eye height ratio (default 0.82)."),
                    ["eyeHeightOverride"] = Num("Explicit world-space eye height override."),
                    ["forwardOffset"] = Num("PoV near-plane clearance forward offset."),
                    ["fov"] = Num("Field of view in degrees."),
                    ["durationTicks"] = Int("Shot duration in ticks."),
                    ["blendTicks"] = Int("Blend ticks (0 = hard cut)."),
                    ["ease"] = EnumSchema("Blend easing.", "linear", "easeInOut", "cubic"),
                    ["follow"] = Bool("Follow moving target."),
                    ["shake"] = Bool("Enable camera shake."),
                    ["ignoreFog"] = Bool("Ignore fog of war."),
                    ["letterbox"] = Bool("Enable letterbox."),
                    ["suppressHud"] = Bool("Suppress HUD."),
                    ["pipInset"] = Bool("Enable picture-in-picture inset."),
                    ["dialogueAnchor"] = Str("Dialogue anchor token."),
                    ["fallbackShotId"] = Str("Fallback shot id when target dies.")
                }, "id")),
            new McpToolDefinition(
                "remove_camera_shot",
                "Remove a camera shot by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Shot id.") }, "id")),
            new McpToolDefinition(
                "list_camera_shots",
                "List all camera shots with keyframes and PoV ratios.",
                Schema(new Dictionary<string, object?>())),
            new McpToolDefinition(
                "upsert_story_sequence",
                "Create or update a v3 story sequence with all 26 step kinds, conditions, structured choices and actor choreography.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique sequence id."),
                    ["name"] = Str("Display name."),
                    ["skippable"] = Bool("Whether the sequence can be skipped (default true)."),
                    ["lockInput"] = Bool("Lock tactical input while active."),
                    ["holdSimulation"] = Bool("Hold gameplay simulation while active."),
                    ["pauseAi"] = Bool("Pause AI while active."),
                    ["steps"] = Arr("Ordered story steps.", new Dictionary<string, object?>
                    {
                        ["type"] = "object",
                        ["properties"] = new Dictionary<string, object?>
                        {
                            ["kind"] = EnumSchema("Step kind.", stepKinds),
                            ["atTick"] = Int("Relative StoryTick."),
                            ["condition"] = new Dictionary<string, object?> { ["type"] = "object" }
                        },
                        ["required"] = new[] { "kind" }
                    })
                }, "id")),
            new McpToolDefinition(
                "remove_story_sequence",
                "Remove a story sequence by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Sequence id.") }, "id")),
            new McpToolDefinition(
                "list_story_sequences",
                "List all story sequences with their full step definitions.",
                Schema(new Dictionary<string, object?>())),
            new McpToolDefinition(
                "upsert_story_bark",
                "Create or update a reactive battlefield bark.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique bark id."),
                    ["eventKind"] = EnumSchema("Triggering gameplay event.", barkKinds),
                    ["speaker"] = Str("Speaker name."),
                    ["text"] = Str("Bark text."),
                    ["targetFilter"] = Str("Optional target filter."),
                    ["portraitOrFlipbookId"] = Str("Portrait or animated flipbook id."),
                    ["durationTicks"] = Int("Display duration ticks (default 140)."),
                    ["cooldownTicks"] = Int("Cooldown ticks (default 400)."),
                    ["maxPlays"] = Int("Maximum plays (default 1)."),
                    ["condition"] = new Dictionary<string, object?> { ["type"] = "object" }
                }, "id", "eventKind", "speaker")),
            new McpToolDefinition(
                "remove_story_bark",
                "Remove a story bark by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Bark id.") }, "id")),
            new McpToolDefinition(
                "list_story_barks",
                "List all reactive story barks.",
                Schema(new Dictionary<string, object?>())),
            new McpToolDefinition(
                "upsert_narrative_prop",
                "Create or update a narrative landmark/prop.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique prop id."),
                    ["propKind"] = Str("Prop kind token."),
                    ["position"] = Position("Prop position."),
                    ["x"] = Num("Prop X (alternative to position)."),
                    ["y"] = Num("Prop Y (alternative to position)."),
                    ["yawDeg"] = Num("Yaw degrees."),
                    ["scale"] = Num("Scale (default 1)."),
                    ["blocking"] = Bool("Blocks movement/pathing."),
                    ["tag"] = Str("Optional landmark tag."),
                    ["label"] = Str("Optional display label."),
                    ["glowColor"] = Str("Optional glow color.")
                }, "id", "propKind")),
            new McpToolDefinition(
                "remove_narrative_prop",
                "Remove a narrative prop by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Prop id.") }, "id")),
            new McpToolDefinition(
                "upsert_quiet_zone",
                "Create or update a dynamic Quiet environmental hazard zone.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Unique zone id."),
                    ["name"] = Str("Display name."),
                    ["shape"] = EnumSchema("Zone shape.", "circle", "rect"),
                    ["center"] = Position("Circle center."),
                    ["radius"] = Num("Circle radius."),
                    ["min"] = Position("Rect minimum."),
                    ["max"] = Position("Rect maximum."),
                    ["enabledInitially"] = Bool("Enabled initially (default true)."),
                    ["effect"] = EnumSchema("Quiet effect.", quietEffects),
                    ["severity"] = Num("Severity 0..1."),
                    ["expandPerTick"] = Num("Expansion per tick."),
                    ["maxRadius"] = Num("Maximum radius."),
                    ["anchorTag"] = Str("Stabilizing anchor tag.")
                }, "id", "shape")),
            new McpToolDefinition(
                "remove_quiet_zone",
                "Remove a Quiet zone by id.",
                Schema(new Dictionary<string, object?> { ["id"] = Str("Quiet zone id.") }, "id")),
            new McpToolDefinition(
                "upsert_campaign_manifest",
                "Create or update the campaign manifest v2 (missions, hinge events, difficulties, doctrines, intermissions, trials).",
                Schema(new Dictionary<string, object?>
                {
                    ["manifest"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["schemaVersion"] = Int("Manifest schema version (must be 2)."),
                    ["title"] = Str("Campaign title."),
                    ["author"] = Str("Campaign author."),
                    ["version"] = Str("Campaign version."),
                    ["description"] = Str("Campaign description."),
                    ["coverArtId"] = Str("Cover keyart id."),
                    ["missions"] = Arr("Manifest mission entries.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["hingeEvents"] = Arr("Hinge Event definitions.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["difficulties"] = Arr("Difficulty presets.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["doctrines"] = Arr("Register Doctrine definitions.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["intermissions"] = Arr("Command Deck intermissions.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["trials"] = Arr("Curator's Trial mutators.", new Dictionary<string, object?> { ["type"] = "object" })
                })),
            new McpToolDefinition(
                "upsert_intermission",
                "Create or update a Command Deck intermission entry in the campaign manifest.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Intermission id."),
                    ["raceId"] = Str("Race id."),
                    ["title"] = Str("Intermission title."),
                    ["condition"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["conversationIds"] = Arr("Conversation ids.", Str("Conversation id."))
                }, "id")),
            new McpToolDefinition(
                "upsert_doctrine",
                "Create or update a campaign-only Register Doctrine definition in the campaign manifest.",
                Schema(new Dictionary<string, object?>
                {
                    ["id"] = Str("Doctrine id."),
                    ["raceId"] = Str("Race id."),
                    ["tier"] = Int("Doctrine tier."),
                    ["name"] = Str("Doctrine name."),
                    ["description"] = Str("Doctrine description."),
                    ["unlockCriteria"] = Str("Unlock criteria."),
                    ["options"] = Arr("Paired doctrine options.", new Dictionary<string, object?> { ["type"] = "object" })
                }, "id")),
            new McpToolDefinition(
                "validate_campaign",
                "Validate the campaign manifest, mission graph, references, hatch/ledger continuity and pack export readiness.",
                Schema(new Dictionary<string, object?>
                {
                    ["manifestPath"] = Str("Optional campaign JSON or .vccamp path to validate."),
                    ["manifest"] = new Dictionary<string, object?> { ["type"] = "object" }
                })),
            new McpToolDefinition(
                "export_campaign_pack",
                "Validate and export the current campaign/map as a shareable .vccamp archive.",
                Schema(new Dictionary<string, object?>
                {
                    ["path"] = Str("Destination .vccamp path."),
                    ["outputPath"] = Str("Alias for path."),
                    ["manifest"] = new Dictionary<string, object?> { ["type"] = "object" }
                }, "path")),
            new McpToolDefinition(
                "import_campaign_pack",
                "Import a .vccamp pack (validated), loading its manifest and a selected/primary map into the editor session.",
                Schema(new Dictionary<string, object?>
                {
                    ["path"] = Str("Campaign pack path."),
                    ["mapId"] = Str("Optional map id to load."),
                    ["missionId"] = Str("Optional mission id whose map to load.")
                }, "path")),
            new McpToolDefinition(
                "capture_shot_preview",
                "Frame a camera shot in the live Godot bridge (or evaluate deterministic headless framing diagnostics) and return clipping/visibility diagnostics.",
                Schema(new Dictionary<string, object?>
                {
                    ["shotId"] = Str("Camera shot id."),
                    ["sampleT"] = Num("Normalized sample time 0..1 along the shot/spline (default 0.5)."),
                    ["outputPath"] = Str("Optional PNG output path for live capture.")
                }, "shotId")),
            new McpToolDefinition(
                "simulate_branch_matrix",
                "Run deterministic headless simulations across story choices, difficulty tiers and Ledger flags, returning outcome/bonus reachability and invalid command counts.",
                Schema(new Dictionary<string, object?>
                {
                    ["ticks"] = Int("Ticks per run (default 600)."),
                    ["difficulties"] = Arr("Difficulty tiers to test.", EnumSchema("Difficulty.", difficulties)),
                    ["ledgerFlags"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["ledgerFlagVariants"] = Arr("Optional array of Ledger flag sets.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["choices"] = Arr("Optional choice option plan.", Str("Option id.")),
                    ["maxCombinations"] = Int("Maximum simulation combinations (default 32).")
                })),
            new McpToolDefinition(
                "analyze_mission_pacing",
                "Simulate a mission and return structured pacing telemetry with automated dead-zone and dialogue pile-up warnings.",
                Schema(new Dictionary<string, object?>
                {
                    ["ticks"] = Int("Ticks to simulate (default 600)."),
                    ["difficulty"] = EnumSchema("Difficulty tier.", difficulties),
                    ["ledgerFlags"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["doctrines"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["commands"] = Arr("Optional regular commands.", new Dictionary<string, object?> { ["type"] = "object" }),
                    ["storyCommands"] = Arr("Optional story commands.", new Dictionary<string, object?> { ["type"] = "object" })
                })),
            new McpToolDefinition(
                "audit_campaign_continuity",
                "Scan a campaign manifest and all referenced v3 maps for roster reveal order, Hinge landmark consistency, Ledger producer/consumer coverage, asset existence and unique map/region coordinates.",
                Schema(new Dictionary<string, object?>
                {
                    ["manifestPath"] = Str("Optional campaign manifest JSON or .vccamp path."),
                    ["manifest"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["mapPaths"] = new Dictionary<string, object?> { ["type"] = "object" },
                    ["mapsDir"] = Str("Optional directory for campaign map files.")
                })),
            new McpToolDefinition(
                "generate_storyboard_report",
                "Generate a complete Markdown storyboard dossier (beat sheet, dialogue script, shot list, objective tree, roster delta) for a mission or campaign.",
                Schema(new Dictionary<string, object?>
                {
                    ["missionId"] = Str("Optional mission/map id (defaults to the current document)."),
                    ["campaign"] = Bool("Generate the dossier for the whole campaign manifest."),
                    ["scope"] = EnumSchema("Report scope.", "mission", "campaign"),
                    ["outputPath"] = Str("Optional path to write the Markdown dossier."),
                    ["mapPaths"] = new Dictionary<string, object?> { ["type"] = "object" }
                }))
        };
    }

    // ---------------------------------------------------------------------
    // Story token & JSON helpers
    // ---------------------------------------------------------------------

    private static string NormalizeStoryToken(string token) => NormalizeToken(token.Trim());

    private static StoryUnitRole ParseStoryUnitRole(string token) => NormalizeStoryToken(token) switch
    {
        "hero" => StoryUnitRole.Hero,
        "guest" => StoryUnitRole.Guest,
        "boss" => StoryUnitRole.Boss,
        "escort" => StoryUnitRole.Escort,
        "quiet_anomaly" or "quietanomaly" => StoryUnitRole.QuietAnomaly,
        _ => throw new McpToolException($"Unknown story role '{token}'.")
    };

    private static string StoryUnitRoleToken(StoryUnitRole role) => role switch
    {
        StoryUnitRole.Hero => "hero",
        StoryUnitRole.Guest => "guest",
        StoryUnitRole.Boss => "boss",
        StoryUnitRole.Escort => "escort",
        StoryUnitRole.QuietAnomaly => "quiet_anomaly",
        _ => "guest"
    };

    private static StoryRevivePolicy ParseStoryRevivePolicy(string token) => NormalizeStoryToken(token) switch
    {
        "fail_mission" or "fail" => StoryRevivePolicy.FailMission,
        "retreat_and_recover" or "retreat" or "recover" => StoryRevivePolicy.RetreatAndRecover,
        "bleedout_rescue" or "bleedout" or "rescue" => StoryRevivePolicy.BleedoutRescue,
        _ => throw new McpToolException($"Unknown revive policy '{token}'.")
    };

    private static string StoryRevivePolicyToken(StoryRevivePolicy policy) => policy switch
    {
        StoryRevivePolicy.FailMission => "fail_mission",
        StoryRevivePolicy.RetreatAndRecover => "retreat_and_recover",
        StoryRevivePolicy.BleedoutRescue => "bleedout_rescue",
        _ => "fail_mission"
    };

    private static StoryObjectiveKind ParseObjectiveKind(string token) => NormalizeStoryToken(token) switch
    {
        "destroy_enemy_headquarters" or "destroyenemyheadquarters" => StoryObjectiveKind.DestroyEnemyHeadquarters,
        "destroy_all_enemy_buildings" or "destroyallenemybuildings" => StoryObjectiveKind.DestroyAllEnemyBuildings,
        "survive_ticks" or "survive" or "surveticks" => StoryObjectiveKind.SurviveTicks,
        "kill_enemy_units" or "killenemyunits" or "kill_units" => StoryObjectiveKind.KillEnemyUnits,
        "escort" => StoryObjectiveKind.Escort,
        "capture" => StoryObjectiveKind.Capture,
        "boss" => StoryObjectiveKind.Boss,
        "destroy_tagged_buildings" or "destroytaggedbuildings" => StoryObjectiveKind.DestroyTaggedBuildings,
        "defend_tagged_buildings" or "defendtaggedbuildings" => StoryObjectiveKind.DefendTaggedBuildings,
        "reach_area" or "reach" or "reacharea" => StoryObjectiveKind.ReachArea,
        "protect_tagged_units" or "protecttaggedunits" => StoryObjectiveKind.ProtectTaggedUnits,
        "produce_entity" or "produce" or "produceentity" => StoryObjectiveKind.ProduceEntity,
        "custom_counter" or "custom" or "customcounter" => StoryObjectiveKind.CustomCounter,
        _ => throw new McpToolException($"Unknown objective kind '{token}'.")
    };

    private static string ObjectiveKindToken(StoryObjectiveKind kind) => kind switch
    {
        StoryObjectiveKind.DestroyEnemyHeadquarters => "destroy_enemy_headquarters",
        StoryObjectiveKind.DestroyAllEnemyBuildings => "destroy_all_enemy_buildings",
        StoryObjectiveKind.SurviveTicks => "survive_ticks",
        StoryObjectiveKind.KillEnemyUnits => "kill_enemy_units",
        StoryObjectiveKind.Escort => "escort",
        StoryObjectiveKind.Capture => "capture",
        StoryObjectiveKind.Boss => "boss",
        StoryObjectiveKind.DestroyTaggedBuildings => "destroy_tagged_buildings",
        StoryObjectiveKind.DefendTaggedBuildings => "defend_tagged_buildings",
        StoryObjectiveKind.ReachArea => "reach_area",
        StoryObjectiveKind.ProtectTaggedUnits => "protect_tagged_units",
        StoryObjectiveKind.ProduceEntity => "produce_entity",
        StoryObjectiveKind.CustomCounter => "custom_counter",
        _ => "kill_enemy_units"
    };

    private static CameraShotMode ParseCameraShotModeToken(string token) => NormalizeStoryToken(token) switch
    {
        "tactical_focus" or "tacticalfocus" => CameraShotMode.TacticalFocus,
        "establishing" => CameraShotMode.Establishing,
        "orbit" => CameraShotMode.Orbit,
        "dolly" => CameraShotMode.Dolly,
        "spline" => CameraShotMode.Spline,
        "over_shoulder" or "overshoulder" => CameraShotMode.OverShoulder,
        "unit_pov" or "unitpov" or "pov" => CameraShotMode.UnitPov,
        "fixed" or "static" => CameraShotMode.Fixed,
        _ => throw new McpToolException($"Unknown camera shot mode '{token}'.")
    };

    private static string CameraShotModeToken(CameraShotMode mode) => mode switch
    {
        CameraShotMode.TacticalFocus => "tacticalFocus",
        CameraShotMode.Establishing => "establishing",
        CameraShotMode.Orbit => "orbit",
        CameraShotMode.Dolly => "dolly",
        CameraShotMode.Spline => "spline",
        CameraShotMode.OverShoulder => "overShoulder",
        CameraShotMode.UnitPov => "unitPov",
        CameraShotMode.Fixed => "fixed",
        _ => "fixed"
    };

    private static StoryCameraTargetKind ParseCameraTargetKind(string token) => NormalizeStoryToken(token) switch
    {
        "unit" => StoryCameraTargetKind.Unit,
        "tag" => StoryCameraTargetKind.Tag,
        "area" => StoryCameraTargetKind.Area,
        "prop" => StoryCameraTargetKind.Prop,
        "point" or "position" => StoryCameraTargetKind.Point,
        _ => throw new McpToolException($"Unknown camera target kind '{token}'.")
    };

    private static string CameraTargetKindToken(StoryCameraTargetKind kind) => kind switch
    {
        StoryCameraTargetKind.Unit => "unit",
        StoryCameraTargetKind.Tag => "tag",
        StoryCameraTargetKind.Area => "area",
        StoryCameraTargetKind.Prop => "prop",
        StoryCameraTargetKind.Point => "point",
        _ => "point"
    };

    private static CameraEase ParseCameraEaseToken(string token) => NormalizeStoryToken(token) switch
    {
        "linear" => CameraEase.Linear,
        "ease_in_out" or "easeinout" or "ease" => CameraEase.EaseInOut,
        "cubic" => CameraEase.Cubic,
        _ => throw new McpToolException($"Unknown camera ease '{token}'.")
    };

    private static string CameraEaseToken(CameraEase ease) => ease switch
    {
        CameraEase.Linear => "linear",
        CameraEase.EaseInOut => "easeInOut",
        CameraEase.Cubic => "cubic",
        _ => "easeInOut"
    };

    private static StorySequenceStepKind ParseSequenceStepKindToken(string token) => NormalizeStoryToken(token) switch
    {
        "dialogue" => StorySequenceStepKind.Dialogue,
        "end_camera_shot" or "endcamerashot" => StorySequenceStepKind.EndCameraShot,
        "camera_shot" or "camerashot" => StorySequenceStepKind.CameraShot,
        "choice" => StorySequenceStepKind.Choice,
        "letterbox" => StorySequenceStepKind.Letterbox,
        "fade" => StorySequenceStepKind.Fade,
        "hud" => StorySequenceStepKind.Hud,
        "sfx" => StorySequenceStepKind.Sfx,
        "music_mood" or "musicmood" => StorySequenceStepKind.MusicMood,
        "atmosphere" => StorySequenceStepKind.Atmosphere,
        "vfx_cue" or "vfxcue" => StorySequenceStepKind.VfxCue,
        "unit_face" or "unitface" => StorySequenceStepKind.UnitFace,
        "unit_animate" or "unitanimate" => StorySequenceStepKind.UnitAnimate,
        "unit_move_path" or "unitmovepath" => StorySequenceStepKind.UnitMovePath,
        "set_unit_invulnerable" or "setunitinvulnerable" => StorySequenceStepKind.SetUnitInvulnerable,
        "transfer_ownership" or "transferownership" => StorySequenceStepKind.TransferOwnership,
        "set_ai_paused" or "setaipaused" => StorySequenceStepKind.SetAiPaused,
        "objective_add" or "objectiveadd" => StorySequenceStepKind.ObjectiveAdd,
        "objective_complete" or "objectivecomplete" => StorySequenceStepKind.ObjectiveComplete,
        "objective_fail" or "objectivefail" => StorySequenceStepKind.ObjectiveFail,
        "set_variable" or "setvariable" => StorySequenceStepKind.SetVariable,
        "set_campaign_flag" or "setcampaignflag" => StorySequenceStepKind.SetCampaignFlag,
        "unlock_roster" or "unlockroster" => StorySequenceStepKind.UnlockRoster,
        "modify_terrain" or "modifyterrain" => StorySequenceStepKind.ModifyTerrain,
        "set_quiet_zone" or "setquietzone" => StorySequenceStepKind.SetQuietZone,
        "wait" or "delay" => StorySequenceStepKind.Wait,
        _ => throw new McpToolException($"Unknown story sequence step kind '{token}'.")
    };

    private static string SequenceStepKindToken(StorySequenceStepKind kind) => kind switch
    {
        StorySequenceStepKind.Dialogue => "dialogue",
        StorySequenceStepKind.EndCameraShot => "endCameraShot",
        StorySequenceStepKind.CameraShot => "cameraShot",
        StorySequenceStepKind.Choice => "choice",
        StorySequenceStepKind.Letterbox => "letterbox",
        StorySequenceStepKind.Fade => "fade",
        StorySequenceStepKind.Hud => "hud",
        StorySequenceStepKind.Sfx => "sfx",
        StorySequenceStepKind.MusicMood => "musicMood",
        StorySequenceStepKind.Atmosphere => "atmosphere",
        StorySequenceStepKind.VfxCue => "vfxCue",
        StorySequenceStepKind.UnitFace => "unitFace",
        StorySequenceStepKind.UnitAnimate => "unitAnimate",
        StorySequenceStepKind.UnitMovePath => "unitMovePath",
        StorySequenceStepKind.SetUnitInvulnerable => "setUnitInvulnerable",
        StorySequenceStepKind.TransferOwnership => "transferOwnership",
        StorySequenceStepKind.SetAiPaused => "setAiPaused",
        StorySequenceStepKind.ObjectiveAdd => "objectiveAdd",
        StorySequenceStepKind.ObjectiveComplete => "objectiveComplete",
        StorySequenceStepKind.ObjectiveFail => "objectiveFail",
        StorySequenceStepKind.SetVariable => "setVariable",
        StorySequenceStepKind.SetCampaignFlag => "setCampaignFlag",
        StorySequenceStepKind.UnlockRoster => "unlockRoster",
        StorySequenceStepKind.ModifyTerrain => "modifyTerrain",
        StorySequenceStepKind.SetQuietZone => "setQuietZone",
        StorySequenceStepKind.Wait => "wait",
        _ => "wait"
    };

    private static StoryStepConditionKind ParseStepConditionKindToken(string token) => NormalizeStoryToken(token) switch
    {
        "if_variable" or "ifvariable" or "variable" => StoryStepConditionKind.IfVariable,
        "if_campaign_flag" or "ifcampaignflag" or "campaign_flag" or "flag" => StoryStepConditionKind.IfCampaignFlag,
        "if_objective_state" or "ifobjectivestate" or "objective_state" => StoryStepConditionKind.IfObjectiveState,
        "if_difficulty" or "ifdifficulty" or "difficulty" => StoryStepConditionKind.IfDifficulty,
        _ => throw new McpToolException($"Unknown step condition kind '{token}'.")
    };

    private static string StepConditionKindToken(StoryStepConditionKind kind) => kind switch
    {
        StoryStepConditionKind.IfVariable => "ifVariable",
        StoryStepConditionKind.IfCampaignFlag => "ifCampaignFlag",
        StoryStepConditionKind.IfObjectiveState => "ifObjectiveState",
        StoryStepConditionKind.IfDifficulty => "ifDifficulty",
        _ => "ifVariable"
    };

    private static StoryObjectiveState ParseObjectiveStateToken(string token) => NormalizeStoryToken(token) switch
    {
        "locked" => StoryObjectiveState.Locked,
        "active" => StoryObjectiveState.Active,
        "completed" or "complete" => StoryObjectiveState.Completed,
        "failed" or "fail" => StoryObjectiveState.Failed,
        _ => throw new McpToolException($"Unknown objective state '{token}'.")
    };

    private static string ObjectiveStateToken(StoryObjectiveState state) => state switch
    {
        StoryObjectiveState.Locked => "locked",
        StoryObjectiveState.Active => "active",
        StoryObjectiveState.Completed => "completed",
        StoryObjectiveState.Failed => "failed",
        _ => "active"
    };

    private static CampaignDifficulty ParseDifficultyToken(string token) => NormalizeStoryToken(token) switch
    {
        "story" => CampaignDifficulty.Story,
        "standard" or "normal" => CampaignDifficulty.Standard,
        "veteran" or "hard" => CampaignDifficulty.Veteran,
        "master" or "brutal" => CampaignDifficulty.Master,
        _ => throw new McpToolException($"Unknown difficulty '{token}'.")
    };

    private static string DifficultyToken(CampaignDifficulty difficulty) => difficulty switch
    {
        CampaignDifficulty.Story => "story",
        CampaignDifficulty.Standard => "standard",
        CampaignDifficulty.Veteran => "veteran",
        CampaignDifficulty.Master => "master",
        _ => "standard"
    };

    private static StoryBarkEventKind ParseBarkEventKind(string token) => NormalizeStoryToken(token) switch
    {
        "first_unit_trained" or "firstunittrained" => StoryBarkEventKind.FirstUnitTrained,
        "first_building_built" or "firstbuildingbuilt" => StoryBarkEventKind.FirstBuildingBuilt,
        "hero_low_hp" or "herolowhp" => StoryBarkEventKind.HeroLowHp,
        "objective_halfway" or "objectivehalfway" => StoryBarkEventKind.ObjectiveHalfway,
        "boss_spotted" or "bossspotted" => StoryBarkEventKind.BossSpotted,
        "quiet_surge" or "quietsurge" => StoryBarkEventKind.QuietSurge,
        "ally_under_attack" or "allyunderattack" => StoryBarkEventKind.AllyUnderAttack,
        "idle_nudge" or "idlenudge" => StoryBarkEventKind.IdleNudge,
        _ => throw new McpToolException($"Unknown bark event kind '{token}'.")
    };

    private static string BarkEventKindToken(StoryBarkEventKind kind) => kind switch
    {
        StoryBarkEventKind.FirstUnitTrained => "first_unit_trained",
        StoryBarkEventKind.FirstBuildingBuilt => "first_building_built",
        StoryBarkEventKind.HeroLowHp => "hero_low_hp",
        StoryBarkEventKind.ObjectiveHalfway => "objective_halfway",
        StoryBarkEventKind.BossSpotted => "boss_spotted",
        StoryBarkEventKind.QuietSurge => "quiet_surge",
        StoryBarkEventKind.AllyUnderAttack => "ally_under_attack",
        StoryBarkEventKind.IdleNudge => "idle_nudge",
        _ => "idle_nudge"
    };

    private static QuietZoneEffect ParseQuietZoneEffect(string token) => NormalizeStoryToken(token) switch
    {
        "slow_and_mute" or "slowandmute" or "slow" => QuietZoneEffect.SlowAndMute,
        "unhappening_dot" or "unhappeningdot" or "dot" => QuietZoneEffect.UnhappeningDot,
        "vision_blind" or "visionblind" or "blind" => QuietZoneEffect.VisionBlind,
        "anchor_drain" or "anchordrain" or "drain" => QuietZoneEffect.AnchorDrain,
        _ => throw new McpToolException($"Unknown Quiet zone effect '{token}'.")
    };

    private static string QuietZoneEffectToken(QuietZoneEffect effect) => effect switch
    {
        QuietZoneEffect.SlowAndMute => "slow_and_mute",
        QuietZoneEffect.UnhappeningDot => "unhappening_dot",
        QuietZoneEffect.VisionBlind => "vision_blind",
        QuietZoneEffect.AnchorDrain => "anchor_drain",
        _ => "slow_and_mute"
    };

    private static StoryAnimationClip ParseAnimationClip(string token) => NormalizeStoryToken(token) switch
    {
        "idle" => StoryAnimationClip.Idle,
        "move" => StoryAnimationClip.Move,
        "attack" => StoryAnimationClip.Attack,
        "cast" => StoryAnimationClip.Cast,
        "death" => StoryAnimationClip.Death,
        _ => throw new McpToolException($"Unknown animation clip '{token}'.")
    };

    private static string AnimationClipToken(StoryAnimationClip clip) => NormalizeStoryToken(clip.ToString().ToLowerInvariant());

    private static StoryMusicMood ParseMusicMood(string token) => NormalizeStoryToken(token) switch
    {
        "calm" => StoryMusicMood.Calm,
        "tension" => StoryMusicMood.Tension,
        "battle" => StoryMusicMood.Battle,
        "cinematic" => StoryMusicMood.Cinematic,
        "quiet" => StoryMusicMood.Quiet,
        "victory" => StoryMusicMood.Victory,
        _ => throw new McpToolException($"Unknown music mood '{token}'.")
    };

    private static string MusicMoodToken(StoryMusicMood mood) => mood switch
    {
        StoryMusicMood.Calm => "calm",
        StoryMusicMood.Tension => "tension",
        StoryMusicMood.Battle => "battle",
        StoryMusicMood.Cinematic => "cinematic",
        StoryMusicMood.Quiet => "quiet",
        StoryMusicMood.Victory => "victory",
        _ => "calm"
    };

    private static StoryVfxKind ParseVfxKind(string token) => NormalizeStoryToken(token) switch
    {
        "burst" => StoryVfxKind.Burst,
        "beam" => StoryVfxKind.Beam,
        "warp" => StoryVfxKind.Warp,
        "rift_pulse" or "riftpulse" or "rift" => StoryVfxKind.RiftPulse,
        _ => throw new McpToolException($"Unknown VFX kind '{token}'.")
    };

    private static string VfxKindToken(StoryVfxKind kind) => kind switch
    {
        StoryVfxKind.Burst => "burst",
        StoryVfxKind.Beam => "beam",
        StoryVfxKind.Warp => "warp",
        StoryVfxKind.RiftPulse => "rift_pulse",
        _ => "burst"
    };

    private static StrandedUnitPolicy ParseStrandedPolicy(string token) => NormalizeStoryToken(token) switch
    {
        "kill" => StrandedUnitPolicy.Kill,
        "rescue" or "push" => StrandedUnitPolicy.Rescue,
        _ => throw new McpToolException($"Unknown stranded unit policy '{token}'.")
    };

    private static string StrandedPolicyToken(StrandedUnitPolicy policy) => policy switch
    {
        StrandedUnitPolicy.Kill => "kill",
        StrandedUnitPolicy.Rescue => "rescue",
        _ => "rescue"
    };

    private static object? JsonValueFromElement(JsonElement element) => JsonNode.Parse(element.GetRawText());

    private static List<string>? ParseStringListRaw(JsonElement? raw, bool allowSingleString = true)
    {
        if (raw is null || raw.Value.ValueKind == JsonValueKind.Null || raw.Value.ValueKind == JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind == JsonValueKind.String)
        {
            if (!allowSingleString)
            {
                throw new McpToolException("Expected an array of strings.");
            }

            var single = raw.Value.GetString();
            return string.IsNullOrWhiteSpace(single) ? new List<string>() : new List<string> { single! };
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("Expected an array of strings.");
        }

        var list = new List<string>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String)
            {
                throw new McpToolException("Array entries must be strings.");
            }

            var value = entry.GetString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                list.Add(value!);
            }
        }

        return list;
    }

    private static List<string>? GetStringArray(ToolArgs args, params string[] names)
    {
        foreach (var name in names)
        {
            if (args.HasProperty(name))
            {
                return ParseStringListRaw(args.GetRaw(name));
            }
        }

        return null;
    }

    private static Vec2? GetPositionAny(ToolArgs args, params string[] names)
    {
        foreach (var name in names)
        {
            if (args.Has(name))
            {
                var position = args.GetPosition(name);
                if (position is Vec2 value)
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static Vec3? GetVec3Any(ToolArgs args, params string[] names)
    {
        foreach (var name in names)
        {
            var raw = args.GetRaw(name);
            if (raw is null || raw.Value.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            return ParseVec3Element(raw.Value, name);
        }

        return null;
    }

    private static Vec3 ParseVec3Element(JsonElement value, string label)
    {
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == 3)
        {
            return new Vec3(
                ReadFloat(value[0], label),
                ReadFloat(value[1], label),
                ReadFloat(value[2], label));
        }

        if (value.ValueKind == JsonValueKind.Object &&
            value.TryGetProperty("x", out var x) &&
            value.TryGetProperty("y", out var y) &&
            value.TryGetProperty("z", out var z))
        {
            return new Vec3(ReadFloat(x, label), ReadFloat(y, label), ReadFloat(z, label));
        }

        throw new McpToolException($"Argument '{label}' must be an [x,y,z] array or an object with x, y and z.");
    }

    private static float ReadFloat(JsonElement value, string label)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number))
        {
            return (float)number;
        }

        throw new McpToolException($"Argument '{label}' must contain numeric coordinates.");
    }

    private static float? GetNullableFloat(ToolArgs args, string name, float? fallback)
    {
        if (!args.HasProperty(name))
        {
            return fallback;
        }

        var raw = args.GetRaw(name);
        return raw is null || raw.Value.ValueKind == JsonValueKind.Null
            ? null
            : args.GetFloat(name, 0f);
    }

    private static int? GetNullableIntWithFallback(ToolArgs args, string name, int? fallback)
    {
        if (!args.HasProperty(name))
        {
            return fallback;
        }

        var raw = args.GetRaw(name);
        return raw is null || raw.Value.ValueKind == JsonValueKind.Null
            ? null
            : args.GetNullableInt(name);
    }

    private static string? GetStringWithFallback(ToolArgs args, string name, string? fallback) =>
        args.HasProperty(name) ? args.GetString(name) : fallback;

    private static bool GetBoolWithFallback(ToolArgs args, string name, bool fallback) =>
        args.HasProperty(name) ? args.GetBool(name, fallback) : fallback;

    private static IReadOnlyList<BossPhaseDefinition>? ParseBossPhases(ToolArgs args)
    {
        var raw = args.GetRaw("bossPhases");
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("Argument 'bossPhases' must be an array.");
        }

        var phases = new List<BossPhaseDefinition>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each boss phase must be an object.");
            }

            var phaseArgs = new ToolArgs(entry);
            var name = phaseArgs.GetString("name") ?? $"Phase {phases.Count + 1}";
            var threshold = phaseArgs.GetNullableDouble("healthPercentThreshold")
                            ?? phaseArgs.GetNullableDouble("threshold")
                            ?? phaseArgs.GetNullableDouble("healthPercent")
                            ?? 0d;
            if (threshold > 1d)
            {
                threshold /= 100d;
            }

            phases.Add(new BossPhaseDefinition(name, (float)threshold));
        }

        return phases;
    }

    private static ScenarioRosterRestriction ParseRosterRestriction(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Roster must be a JSON object with optional units/buildings/upgrades/addons arrays.");
        }

        var args = new ToolArgs(element);
        if (args.GetBool("unrestricted", false))
        {
            return new ScenarioRosterRestriction();
        }

        return new ScenarioRosterRestriction(
            GetStringArray(args, "units"),
            GetStringArray(args, "buildings"),
            GetStringArray(args, "upgrades"),
            GetStringArray(args, "addons"));
    }

    private static Dictionary<string, object?> SerializeRoster(ScenarioRosterRestriction? roster)
    {
        if (roster is null)
        {
            return new Dictionary<string, object?> { ["unrestricted"] = true };
        }

        return new Dictionary<string, object?>
        {
            ["unrestricted"] = false,
            ["units"] = roster.Units?.ToArray(),
            ["buildings"] = roster.Buildings?.ToArray(),
            ["upgrades"] = roster.Upgrades?.ToArray(),
            ["addons"] = roster.Addons?.ToArray()
        };
    }

    private static List<StoryChoiceOption>? ParseChoiceOptionsArray(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("Choice options must be an array.");
        }

        var options = new List<StoryChoiceOption>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String)
            {
                var id = entry.GetString() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(id))
                {
                    options.Add(new StoryChoiceOption(id, id));
                }

                continue;
            }

            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each choice option must be a string or object.");
            }

            options.Add(ParseChoiceOptionElement(entry));
        }

        return options;
    }

    private static StoryChoiceOption ParseChoiceOptionElement(JsonElement element)
    {
        var args = new ToolArgs(element);
        var id = args.RequireString("id");
        var label = args.GetString("label") ?? id;
        StoryVariableAssignment? setVariable = null;
        if (args.GetRaw("setVariable") is JsonElement variableElement &&
            variableElement.ValueKind == JsonValueKind.Object)
        {
            var variableArgs = new ToolArgs(variableElement);
            var variableName = variableArgs.GetString("variableName") ?? variableArgs.GetString("name")
                ?? throw new McpToolException("Choice option setVariable requires variableName.");
            setVariable = new StoryVariableAssignment(
                variableName,
                variableArgs.GetInt("value", variableArgs.GetInt("delta", 1)));
        }

        StoryFlagAssignment? setFlag = null;
        if (args.GetRaw("setCampaignFlag") is JsonElement flagElement &&
            flagElement.ValueKind == JsonValueKind.Object)
        {
            var flagArgs = new ToolArgs(flagElement);
            var flagName = flagArgs.GetString("flagName") ?? flagArgs.GetString("name")
                ?? throw new McpToolException("Choice option setCampaignFlag requires flagName.");
            setFlag = new StoryFlagAssignment(flagName, flagArgs.GetInt("value", 1));
        }

        return new StoryChoiceOption(
            id,
            label,
            args.GetString("description"),
            setVariable,
            setFlag,
            args.GetString("jumpToSequenceId") ?? args.GetString("jumpTo"));
    }

    private static StoryStepCondition? ParseStepConditionElement(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Step condition must be an object.");
        }

        var args = new ToolArgs(raw.Value);
        var kind = ParseStepConditionKindToken(
            args.GetString("kind") ?? args.GetString("type") ?? "if_variable");
        StoryObjectiveState? state = null;
        if (args.Has("objectiveState") || args.Has("state"))
        {
            state = ParseObjectiveStateToken(args.GetString("objectiveState") ?? args.GetString("state") ?? "active");
        }

        CampaignDifficulty? difficulty = null;
        if (args.Has("difficulty"))
        {
            difficulty = ParseDifficultyToken(args.GetString("difficulty") ?? "standard");
        }

        return new StoryStepCondition(
            kind,
            args.GetString("variableName") ?? args.GetString("name"),
            args.GetInt("value", 0),
            args.GetString("flagName") ?? args.GetString("flag"),
            args.GetString("objectiveId"),
            state,
            difficulty);
    }

    // ---------------------------------------------------------------------
    // Story serializers
    // ---------------------------------------------------------------------

    private static Dictionary<string, object?> SerializeStory(StoryMissionDefinition story)
    {
        var data = new Dictionary<string, object?>
        {
            ["missionId"] = story.MissionId,
            ["campaignGroup"] = story.CampaignGroup,
            ["act"] = story.Act,
            ["order"] = story.Order,
            ["title"] = story.Title,
            ["briefing"] = story.Briefing,
            ["race"] = story.Race,
            ["enemyRace"] = story.EnemyRace,
            ["aiDifficulty"] = story.AiDifficulty,
            ["enemyAiCount"] = story.EnemyAiCount,
            ["allowRaceChoice"] = story.AllowRaceChoice,
            ["failOnHeadquartersLoss"] = story.FailOnHeadquartersLoss,
            ["outcomes"] = story.OutcomeList.Select(SerializeOutcome).ToArray(),
            ["cast"] = story.CastList.Select(SerializeCastMember).ToArray()
        };
        AddIfNotNull(data, "subtitle", story.Subtitle);
        AddIfNotNull(data, "storyRecap", story.StoryRecap);
        AddIfNotNull(data, "levelKind", story.LevelKind);
        AddIfNotNull(data, "hingeEventId", story.HingeEventId);
        if (story.ParTicks is int parTicks) data["parTicks"] = parTicks;
        AddIfNotNull(data, "allyRace", story.AllyRace);
        AddIfNotNull(data, "enemyRace2", story.EnemyRace2);
        if (story.AlliedAi is not null) data["alliedAi"] = story.AlliedAi.ToArray();
        if (story.DifficultyScaling is not null)
        {
            data["difficultyScaling"] = SerializeDifficultyScaling(story.DifficultyScaling);
        }

        if (story.StartingResources is not null)
        {
            data["startingResources"] = new Dictionary<string, object?>
            {
                ["loam"] = story.StartingResources.Loam,
                ["lumen"] = story.StartingResources.Lumen,
                ["allyLoam"] = story.StartingResources.AllyLoam,
                ["allyLumen"] = story.StartingResources.AllyLumen
            };
        }

        if (story.StartingForces is not null)
        {
            data["startingForces"] = new Dictionary<string, object?>
            {
                ["player"] = story.StartingForces.Player?.ToArray(),
                ["enemy"] = story.StartingForces.Enemy?.ToArray(),
                ["ally"] = story.StartingForces.Ally?.ToArray(),
                ["enemy2"] = story.StartingForces.Enemy2?.ToArray()
            };
        }

        if (story.RequiresMissions is not null) data["requiresMissions"] = story.RequiresMissions.ToArray();
        if (story.Mastery is not null) data["mastery"] = SerializeMastery(story.Mastery);
        return data;
    }

    private static Dictionary<string, object?> SerializeOutcome(StoryOutcomeDefinition outcome)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = outcome.Id,
            ["name"] = outcome.Name,
            ["description"] = outcome.Description,
            ["requiresObjectives"] = outcome.RequirementIds.ToArray()
        };
        AddIfNotNull(data, "nextMission", outcome.NextMissionId);
        if (outcome.GrantLedgerFlags is not null)
        {
            data["grantLedgerFlags"] = outcome.GrantLedgerFlags
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value);
        }

        return data;
    }

    private static Dictionary<string, object?> SerializeCastMember(CampaignStoryCastMember member)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = member.Id,
            ["displayName"] = member.DisplayName
        };
        AddIfNotNull(data, "portraitId", member.PortraitId);
        AddIfNotNull(data, "flipbookId", member.FlipbookId);
        AddIfNotNull(data, "role", member.Role);
        AddIfNotNull(data, "factionAccent", member.FactionAccent);
        return data;
    }

    private static Dictionary<string, object?> SerializeDifficultyScaling(CampaignDifficultyScaling scaling) => new()
    {
        ["story"] = SerializeTierScaling(scaling.Story),
        ["standard"] = SerializeTierScaling(scaling.Standard),
        ["veteran"] = SerializeTierScaling(scaling.Veteran),
        ["master"] = SerializeTierScaling(scaling.Master)
    };

    private static Dictionary<string, object?>? SerializeTierScaling(CampaignDifficultyTierScaling? tier)
    {
        if (tier is null)
        {
            return null;
        }

        return new Dictionary<string, object?>
        {
            ["waveIntervalMultiplier"] = tier.WaveIntervalMultiplier,
            ["enemyHpMultiplier"] = tier.EnemyHpMultiplier,
            ["enemyDamageMultiplier"] = tier.EnemyDamageMultiplier,
            ["bonusTimerMultiplier"] = tier.BonusTimerMultiplier,
            ["heroDurabilityMultiplier"] = tier.HeroDurabilityMultiplier
        };
    }

    private static Dictionary<string, object?> SerializeMastery(StoryMasteryDefinition mastery)
    {
        var data = new Dictionary<string, object?>
        {
            ["parTicks"] = mastery.ParTicks,
            ["idealRequiresAllBonus"] = mastery.IdealRequiresAllBonus
        };
        AddIfNotNull(data, "unbrokenObjectiveId", mastery.UnbrokenObjectiveId);
        return data;
    }

    private static Dictionary<string, object?> SerializeObjective(StoryObjectiveDefinition objective)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = objective.Id,
            ["description"] = objective.Description,
            ["kind"] = ObjectiveKindToken(objective.Kind),
            ["primary"] = objective.Primary,
            ["targetTicks"] = objective.TargetTicks,
            ["targetCount"] = objective.TargetCount,
            ["failOnLoss"] = objective.FailOnLoss,
            ["requireBothPlayers"] = objective.RequireBothPlayers,
            ["hidden"] = objective.Hidden,
            ["showProgressBar"] = objective.ShowProgressBar,
            ["requires"] = objective.RequirementIds.ToArray()
        };
        AddIfNotNull(data, "unitType", objective.UnitTypeId);
        AddIfNotNull(data, "buildingType", objective.BuildingTypeId);
        AddIfNotNull(data, "upgradeId", objective.UpgradeId);
        AddIfNotNull(data, "targetTag", objective.TargetTag);
        AddIfNotNull(data, "areaId", objective.AreaId);
        if (objective.RegionCenter is Vec2 center)
        {
            data["region"] = new Dictionary<string, object?>
            {
                ["center"] = PointArray(center),
                ["radius"] = objective.RegionRadius
            };
        }

        AddIfNotNull(data, "variableName", objective.VariableName);
        AddIfNotNull(data, "counterLabel", objective.CounterLabel);
        if (objective.AssignedPlayerSlot is int slot) data["assignedPlayerSlot"] = slot;
        return data;
    }

    private static Dictionary<string, object?>? SerializeCameraTarget(StoryCameraTarget? target)
    {
        if (target is null)
        {
            return null;
        }

        var data = new Dictionary<string, object?>
        {
            ["kind"] = CameraTargetKindToken(target.Kind)
        };
        AddIfNotNull(data, "unitId", target.UnitId);
        AddIfNotNull(data, "tag", target.Tag);
        AddIfNotNull(data, "areaId", target.AreaId);
        AddIfNotNull(data, "propId", target.PropId);
        if (target.Point is Vec2 point) data["point"] = PointArray(point);
        return data;
    }

    private static Dictionary<string, object?> SerializeCameraShot(CameraShotDefinition shot)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = shot.Id,
            ["name"] = shot.Name,
            ["mode"] = CameraShotModeToken(shot.Mode),
            ["eyeHeightRatio"] = shot.EyeHeightRatio,
            ["forwardOffset"] = shot.ForwardOffset,
            ["durationTicks"] = shot.DurationTicks,
            ["blendTicks"] = shot.BlendTicks,
            ["ease"] = CameraEaseToken(shot.Ease),
            ["follow"] = shot.Follow,
            ["shake"] = shot.Shake,
            ["ignoreFog"] = shot.IgnoreFog,
            ["letterbox"] = shot.Letterbox,
            ["suppressHud"] = shot.SuppressHud,
            ["pipInset"] = shot.PipInset
        };
        if (SerializeCameraTarget(shot.Target) is { } target) data["target"] = target;
        if (SerializeCameraTarget(shot.LookAt) is { } lookAt) data["lookAt"] = lookAt;
        if (shot.Keyframes is not null)
        {
            data["keyframes"] = shot.Keyframes.Select(frame => new Dictionary<string, object?>
            {
                ["t"] = frame.T,
                ["position"] = new[] { frame.Position.X, frame.Position.Y, frame.Position.Z },
                ["lookAt"] = new[] { frame.LookAt.X, frame.LookAt.Y, frame.LookAt.Z },
                ["fov"] = frame.Fov,
                ["roll"] = frame.Roll
            }).ToArray();
        }

        if (shot.Yaw is float yaw) data["yaw"] = yaw;
        if (shot.Pitch is float pitch) data["pitch"] = pitch;
        if (shot.Roll is float roll) data["roll"] = roll;
        if (shot.Offset is Vec3 offset) data["offset"] = new[] { offset.X, offset.Y, offset.Z };
        if (shot.Distance is float distance) data["distance"] = distance;
        if (shot.EyeHeightOverride is float eyeOverride) data["eyeHeightOverride"] = eyeOverride;
        if (shot.Fov is float fov) data["fov"] = fov;
        AddIfNotNull(data, "dialogueAnchor", shot.DialogueAnchor);
        AddIfNotNull(data, "fallbackShotId", shot.FallbackShotId);
        return data;
    }

    private static Dictionary<string, object?> SerializeChoiceOption(StoryChoiceOption option)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = option.Id,
            ["label"] = option.Label
        };
        AddIfNotNull(data, "description", option.Description);
        if (option.SetVariable is not null)
        {
            data["setVariable"] = new Dictionary<string, object?>
            {
                ["variableName"] = option.SetVariable.VariableName,
                ["value"] = option.SetVariable.Value
            };
        }

        if (option.SetCampaignFlag is not null)
        {
            data["setCampaignFlag"] = new Dictionary<string, object?>
            {
                ["flagName"] = option.SetCampaignFlag.FlagName,
                ["value"] = option.SetCampaignFlag.Value
            };
        }

        AddIfNotNull(data, "jumpToSequenceId", option.JumpToSequenceId);
        return data;
    }

    private static Dictionary<string, object?> SerializeStepCondition(StoryStepCondition condition)
    {
        var data = new Dictionary<string, object?>
        {
            ["kind"] = StepConditionKindToken(condition.Kind),
            ["value"] = condition.Value
        };
        AddIfNotNull(data, "variableName", condition.VariableName);
        AddIfNotNull(data, "flagName", condition.FlagName);
        AddIfNotNull(data, "objectiveId", condition.ObjectiveId);
        if (condition.ObjectiveState is StoryObjectiveState state) data["objectiveState"] = ObjectiveStateToken(state);
        if (condition.Difficulty is CampaignDifficulty difficulty) data["difficulty"] = DifficultyToken(difficulty);
        return data;
    }

    private static Dictionary<string, object?> SerializeStoryStep(StorySequenceStepDefinition step)
    {
        var data = new Dictionary<string, object?>
        {
            ["kind"] = SequenceStepKindToken(step.Kind),
            ["atTick"] = step.AtTick,
            ["enabled"] = step.Enabled,
            ["invulnerable"] = step.Invulnerable,
            ["paused"] = step.Paused,
            ["quietIntensity"] = step.QuietIntensity,
            ["value"] = step.Value,
            ["strandedPolicy"] = StrandedPolicyToken(step.StrandedPolicy)
        };
        if (step.Condition is not null) data["condition"] = SerializeStepCondition(step.Condition);
        AddIfNotNull(data, "speaker", step.Speaker);
        AddIfNotNull(data, "text", step.Text);
        AddIfNotNull(data, "portraitOrFlipbookId", step.PortraitOrFlipbookId);
        if (step.DurationTicks != 0) data["durationTicks"] = step.DurationTicks;
        AddIfNotNull(data, "shotId", step.ShotId);
        AddIfNotNull(data, "color", step.Color);
        AddIfNotNull(data, "sfxId", step.SfxId);
        if (step.Mood is StoryMusicMood mood) data["mood"] = MusicMoodToken(mood);
        AddIfNotNull(data, "biome", step.Biome);
        if (step.VfxKind is StoryVfxKind vfx) data["vfxKind"] = VfxKindToken(vfx);
        AddIfNotNull(data, "targetId", step.TargetId);
        AddIfNotNull(data, "targetTag", step.TargetTag);
        AddIfNotNull(data, "unitId", step.UnitId);
        AddIfNotNull(data, "lookAtAreaId", step.LookAtAreaId);
        if (step.LookAtPoint is Vec2 lookAt) data["lookAtPoint"] = PointArray(lookAt);
        if (step.Clip is StoryAnimationClip clip) data["clip"] = AnimationClipToken(clip);
        if (step.Path is not null) data["path"] = step.Path.Select(PointArray).ToArray();
        AddIfNotNull(data, "owner", step.Owner);
        AddIfNotNull(data, "objectiveId", step.ObjectiveId);
        AddIfNotNull(data, "variableName", step.VariableName);
        AddIfNotNull(data, "op", step.Op);
        AddIfNotNull(data, "flagName", step.FlagName);
        AddIfNotNull(data, "areaId", step.AreaId);
        if (step.TerrainKind is TerrainKind terrain) data["terrainKind"] = TerrainKindToken(terrain);
        AddIfNotNull(data, "quietZoneId", step.QuietZoneId);
        AddIfNotNull(data, "action", step.Action);
        if (step.OptionsIds is not null) data["optionsIds"] = step.OptionsIds.ToArray();
        if (step.Options is not null) data["options"] = step.Options.Select(SerializeChoiceOption).ToArray();
        if (step.RosterIds is not null) data["ids"] = step.RosterIds.ToArray();
        AddIfNotNull(data, "rosterKind", step.RosterKind);
        return data;
    }

    private static Dictionary<string, object?> SerializeStorySequence(StorySequenceDefinition sequence) => new()
    {
        ["id"] = sequence.Id,
        ["name"] = sequence.Name,
        ["skippable"] = sequence.Skippable,
        ["lockInput"] = sequence.LockInput,
        ["holdSimulation"] = sequence.HoldSimulation,
        ["pauseAi"] = sequence.PauseAi,
        ["steps"] = sequence.StepList.Select(SerializeStoryStep).ToArray()
    };

    private static Dictionary<string, object?> SerializeStoryBark(StoryBarkDefinition bark)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = bark.Id,
            ["eventKind"] = BarkEventKindToken(bark.EventKind),
            ["speaker"] = bark.Speaker,
            ["text"] = bark.Text,
            ["durationTicks"] = bark.DurationTicks,
            ["cooldownTicks"] = bark.CooldownTicks,
            ["maxPlays"] = bark.MaxPlays
        };
        AddIfNotNull(data, "targetFilter", bark.TargetFilter);
        AddIfNotNull(data, "portraitOrFlipbookId", bark.PortraitOrFlipbookId);
        if (bark.Condition is not null) data["condition"] = SerializeStepCondition(bark.Condition);
        return data;
    }

    private static Dictionary<string, object?> SerializeProp(MapPropDefinition prop)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = prop.Id,
            ["propKind"] = prop.PropKind,
            ["position"] = PointArray(prop.Position),
            ["yawDeg"] = prop.YawDeg,
            ["scale"] = prop.Scale,
            ["blocking"] = prop.Blocking
        };
        AddIfNotNull(data, "tag", prop.Tag);
        AddIfNotNull(data, "label", prop.Label);
        AddIfNotNull(data, "glowColor", prop.GlowColor);
        return data;
    }

    private static Dictionary<string, object?> SerializeQuietZone(QuietZoneDefinition zone)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = zone.Id,
            ["name"] = zone.Name,
            ["shape"] = zone.Shape == MapAreaShape.Rect ? "rect" : "circle",
            ["enabledInitially"] = zone.EnabledInitially,
            ["effect"] = QuietZoneEffectToken(zone.Effect),
            ["severity"] = zone.Severity,
            ["expandPerTick"] = zone.ExpandPerTick
        };
        if (zone.Shape == MapAreaShape.Rect)
        {
            data["min"] = PointArray(zone.Min);
            data["max"] = PointArray(zone.Max);
        }
        else
        {
            data["center"] = PointArray(zone.Center);
            data["radius"] = zone.Radius;
        }

        if (zone.MaxRadius is float maxRadius) data["maxRadius"] = maxRadius;
        AddIfNotNull(data, "anchorTag", zone.AnchorTag);
        return data;
    }

    // ---------------------------------------------------------------------
    // Tier 1 Story Architect CRUD tools
    // ---------------------------------------------------------------------

    private object GetStory(ToolArgs args)
    {
        _ = args;
        var response = BaseResponse();
        response["story"] = _session.Document.Story is null ? null : SerializeStory(_session.Document.Story);
        response["missionId"] = _session.Document.Story?.MissionId;
        return response;
    }

    private object SetMissionStory(ToolArgs args)
    {
        if (args.GetBool("clear", false))
        {
            _session.ClearMissionStory();
            var cleared = BaseResponse();
            cleared["story"] = null;
            return cleared;
        }

        var root = args.GetRaw("story") is JsonElement storyElement && storyElement.ValueKind == JsonValueKind.Object
            ? new ToolArgs(storyElement)
            : args;
        var existing = _session.Document.Story;
        var missionId = root.GetString("missionId") ?? root.GetString("id") ?? existing?.MissionId;
        if (string.IsNullOrWhiteSpace(missionId))
        {
            throw new McpToolException("set_mission_story requires 'missionId'.");
        }

        var story = new StoryMissionDefinition(
            missionId!,
            root.GetString("campaignGroup") ?? root.GetString("group") ?? existing?.CampaignGroup ?? string.Empty,
            root.GetString("act") ?? existing?.Act ?? string.Empty,
            root.HasProperty("order") ? root.GetNullableInt("order") ?? 0 : existing?.Order ?? 0,
            root.GetString("title") ?? existing?.Title ?? string.Empty,
            root.GetString("briefing") ?? existing?.Briefing ?? string.Empty,
            root.GetString("race") ?? existing?.Race ?? string.Empty,
            root.GetString("enemyRace") ?? existing?.EnemyRace ?? string.Empty,
            GetStringWithFallback(root, "subtitle", existing?.Subtitle),
            GetStringWithFallback(root, "storyRecap", existing?.StoryRecap)
                ?? GetStringWithFallback(root, "recap", existing?.StoryRecap),
            GetStringWithFallback(root, "levelKind", existing?.LevelKind),
            GetStringWithFallback(root, "hingeEventId", existing?.HingeEventId),
            GetNullableIntWithFallback(root, "parTicks", existing?.ParTicks),
            GetStringWithFallback(root, "allyRace", existing?.AllyRace),
            GetStringWithFallback(root, "enemyRace2", existing?.EnemyRace2),
            root.HasProperty("alliedAi") || root.HasProperty("alliedAI")
                ? GetStringArray(root, "alliedAi", "alliedAI")
                : existing?.AlliedAi,
            root.GetString("aiDifficulty") ?? existing?.AiDifficulty ?? "easy",
            root.HasProperty("enemyAiCount") ? root.GetNullableInt("enemyAiCount") ?? 1 : existing?.EnemyAiCount ?? 1,
            GetBoolWithFallback(root, "allowRaceChoice", existing?.AllowRaceChoice ?? false),
            ParseDifficultyScalingField(root, existing?.DifficultyScaling),
            ParseStartingResourcesField(root, existing?.StartingResources),
            ParseStartingForcesField(root, existing?.StartingForces),
            GetBoolWithFallback(root, "failOnHeadquartersLoss", existing?.FailOnHeadquartersLoss ?? false),
            root.HasProperty("outcomes")
                ? ParseStoryOutcomes(root.GetRaw("outcomes"))
                : existing?.Outcomes,
            root.HasProperty("requiresMissions") || root.HasProperty("requiredMissions")
                ? GetStringArray(root, "requiresMissions", "requiredMissions")
                : existing?.RequiresMissions,
            root.HasProperty("cast") || root.HasProperty("speakers")
                ? ParseStoryCast(root.GetRaw("cast") ?? root.GetRaw("speakers"))
                : existing?.Cast,
            ParseMasteryField(root, existing?.Mastery));
        _session.SetMissionStory(story);
        var response = BaseResponse();
        response["story"] = SerializeStory(story);
        response["missionId"] = story.MissionId;
        return response;
    }

    private static CampaignDifficultyScaling? ParseDifficultyScalingField(ToolArgs root, CampaignDifficultyScaling? existing)
    {
        if (!root.HasProperty("difficultyScaling"))
        {
            return existing;
        }

        var raw = root.GetRaw("difficultyScaling");
        if (raw is null || raw.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("difficultyScaling must be an object.");
        }

        return new CampaignDifficultyScaling(
            ParseTierScalingObject(raw.Value, "story"),
            ParseTierScalingObject(raw.Value, "standard"),
            ParseTierScalingObject(raw.Value, "veteran"),
            ParseTierScalingObject(raw.Value, "master"));
    }

    private static CampaignDifficultyTierScaling? ParseTierScalingObject(JsonElement element, string tierName)
    {
        if (!element.TryGetProperty(tierName, out var tier) || tier.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var args = new ToolArgs(tier);
        return new CampaignDifficultyTierScaling(
            args.GetFloat("waveIntervalMultiplier", 1f),
            args.GetFloat("enemyHpMultiplier", 1f),
            args.GetFloat("enemyDamageMultiplier", 1f),
            args.GetFloat("bonusTimerMultiplier", 1f),
            args.GetFloat("heroDurabilityMultiplier", 1f));
    }

    private static StoryStartingResources? ParseStartingResourcesField(ToolArgs root, StoryStartingResources? existing)
    {
        if (!root.HasProperty("startingResources"))
        {
            return existing;
        }

        var raw = root.GetRaw("startingResources");
        if (raw is null || raw.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("startingResources must be an object.");
        }

        var args = new ToolArgs(raw.Value);
        return new StoryStartingResources(
            args.GetInt("loam", 0),
            args.GetInt("lumen", 0),
            args.GetNullableInt("allyLoam"),
            args.GetNullableInt("allyLumen"));
    }

    private static StoryStartingForces? ParseStartingForcesField(ToolArgs root, StoryStartingForces? existing)
    {
        if (!root.HasProperty("startingForces"))
        {
            return existing;
        }

        var raw = root.GetRaw("startingForces");
        if (raw is null || raw.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("startingForces must be an object.");
        }

        var args = new ToolArgs(raw.Value);
        return new StoryStartingForces(
            GetStringArray(args, "player"),
            GetStringArray(args, "enemy"),
            GetStringArray(args, "ally"),
            GetStringArray(args, "enemy2"));
    }

    private static IReadOnlyList<StoryOutcomeDefinition>? ParseStoryOutcomes(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("story outcomes must be an array.");
        }

        var list = new List<StoryOutcomeDefinition>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each story outcome must be an object.");
            }

            var args = new ToolArgs(entry);
            Dictionary<string, int>? flags = null;
            if (args.GetRaw("grantLedgerFlags") is JsonElement flagsElement &&
                flagsElement.ValueKind == JsonValueKind.Object)
            {
                flags = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var property in flagsElement.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt32(out var value))
                    {
                        flags[property.Name] = value;
                    }
                    else if (property.Value.ValueKind == JsonValueKind.True)
                    {
                        flags[property.Name] = 1;
                    }
                    else if (property.Value.ValueKind == JsonValueKind.False)
                    {
                        flags[property.Name] = 0;
                    }
                    else
                    {
                        throw new McpToolException($"grantLedgerFlags.{property.Name} must be an integer.");
                    }
                }
            }

            list.Add(new StoryOutcomeDefinition(
                args.RequireString("id"),
                args.GetString("name") ?? args.RequireString("id"),
                args.GetString("description") ?? string.Empty,
                GetStringArray(args, "requiresObjectives", "requires") ?? new List<string>(),
                args.GetString("nextMission") ?? args.GetString("nextMissionId"),
                flags));
        }

        return list;
    }

    private static IReadOnlyList<CampaignStoryCastMember>? ParseStoryCast(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("story cast must be an array.");
        }

        var list = new List<CampaignStoryCastMember>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each cast member must be an object.");
            }

            var args = new ToolArgs(entry);
            list.Add(new CampaignStoryCastMember(
                args.RequireString("id"),
                args.GetString("displayName") ?? args.GetString("name") ?? args.RequireString("id"),
                args.GetString("portraitId"),
                args.GetString("flipbookId"),
                args.GetString("role"),
                args.GetString("factionAccent")));
        }

        return list;
    }

    private static StoryMasteryDefinition? ParseMasteryField(ToolArgs root, StoryMasteryDefinition? existing)
    {
        if (!root.HasProperty("mastery"))
        {
            return existing;
        }

        var raw = root.GetRaw("mastery");
        if (raw is null || raw.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("mastery must be an object.");
        }

        var args = new ToolArgs(raw.Value);
        return new StoryMasteryDefinition(
            args.GetInt("parTicks", 0),
            args.GetString("unbrokenObjectiveId"),
            args.GetBool("idealRequiresAllBonus", false));
    }

    private object GetPlayerRoster(ToolArgs args)
    {
        var response = BaseResponse();
        var slots = _session.Document.PlayerSlots
            .OrderBy(slot => slot.Slot)
            .Select(slot => new Dictionary<string, object?>
            {
                ["slot"] = slot.Slot,
                ["roster"] = slot.Roster is null ? null : SerializeRoster(slot.Roster),
                ["unrestricted"] = slot.Roster is null
            })
            .ToArray();
        response["slots"] = slots;
        response["rosters"] = slots;
        if (args.HasProperty("slot"))
        {
            var slot = args.RequireInt("slot");
            var definition = _session.Document.PlayerSlots.FirstOrDefault(candidate => candidate.Slot == slot);
            response["slot"] = slot;
            response["roster"] = definition?.Roster is null ? null : SerializeRoster(definition.Roster);
            response["unrestricted"] = definition?.Roster is null;
        }

        return response;
    }

    private object SetPlayerRoster(ToolArgs args)
    {
        var slot = args.RequireInt("slot");
        ScenarioRosterRestriction? roster;
        if (args.GetBool("unrestricted", false))
        {
            roster = null;
        }
        else if (args.HasProperty("roster"))
        {
            var raw = args.GetRaw("roster");
            roster = raw is null || raw.Value.ValueKind == JsonValueKind.Null
                ? null
                : ParseRosterRestriction(raw.Value);
        }
        else if (args.HasProperty("units") || args.HasProperty("buildings") ||
                 args.HasProperty("upgrades") || args.HasProperty("addons"))
        {
            roster = new ScenarioRosterRestriction(
                GetStringArray(args, "units"),
                GetStringArray(args, "buildings"),
                GetStringArray(args, "upgrades"),
                GetStringArray(args, "addons"));
        }
        else
        {
            throw new McpToolException(
                "set_player_roster requires 'roster', 'unrestricted', or units/buildings/upgrades/addons arrays.");
        }

        _session.SetPlayerRoster(slot, roster);
        var response = BaseResponse();
        response["slot"] = slot;
        response["roster"] = roster is null ? null : SerializeRoster(roster);
        response["unrestricted"] = roster is null;
        return response;
    }

    private object UpsertObjective(ToolArgs args)
    {
        var id = args.RequireString("id");
        var existing = _session.Document.Objectives.FirstOrDefault(item => item.Id == id);
        var kind = args.Has("kind")
            ? ParseObjectiveKind(args.RequireString("kind"))
            : existing?.Kind ?? throw new McpToolException("upsert_objective requires 'kind'.");
        var description = args.GetString("description") ?? existing?.Description ?? string.Empty;
        var primary = GetBoolWithFallback(args, "primary", existing?.Primary ?? true);
        var targetTicks = GetNullableIntWithFallback(args, "targetTicks", existing?.TargetTicks ?? 0) ?? 0;
        var targetCount = GetNullableIntWithFallback(args, "targetCount", existing?.TargetCount ?? 0) ?? 0;
        var unitType = GetStringWithFallback(args, "unitType", existing?.UnitTypeId)
            ?? GetStringWithFallback(args, "unitTypeId", existing?.UnitTypeId);
        var buildingType = GetStringWithFallback(args, "buildingType", existing?.BuildingTypeId)
            ?? GetStringWithFallback(args, "buildingTypeId", existing?.BuildingTypeId);
        var upgradeId = GetStringWithFallback(args, "upgradeId", existing?.UpgradeId);
        var targetTag = GetStringWithFallback(args, "targetTag", existing?.TargetTag)
            ?? GetStringWithFallback(args, "tag", existing?.TargetTag);
        var areaId = GetStringWithFallback(args, "areaId", existing?.AreaId);
        Vec2? regionCenter = existing?.RegionCenter;
        var regionRadius = existing?.RegionRadius ?? 0f;
        if (args.GetRaw("region") is JsonElement regionElement && regionElement.ValueKind == JsonValueKind.Object)
        {
            var regionArgs = new ToolArgs(regionElement);
            regionCenter = regionArgs.GetPosition("center") ?? regionCenter;
            regionRadius = regionArgs.GetFloat("radius", regionRadius);
        }
        else if (args.HasProperty("region"))
        {
            regionCenter = null;
            regionRadius = 0f;
        }

        if (GetPositionAny(args, "regionCenter", "center") is Vec2 center)
        {
            regionCenter = center;
        }

        if (args.HasProperty("regionRadius"))
        {
            regionRadius = args.GetFloat("regionRadius", 0f);
        }
        else if (args.HasProperty("radius") && regionCenter is not null)
        {
            regionRadius = args.GetFloat("radius", regionRadius);
        }

        var variableName = GetStringWithFallback(args, "variableName", existing?.VariableName);
        var counterLabel = GetStringWithFallback(args, "counterLabel", existing?.CounterLabel);
        var requires = args.HasProperty("requires") || args.HasProperty("requirementIds")
            ? GetStringArray(args, "requires", "requirementIds")
            : existing?.Requires;
        var failOnLoss = GetBoolWithFallback(args, "failOnLoss", existing?.FailOnLoss ?? false);
        var both = GetBoolWithFallback(args, "requireBothPlayers", existing?.RequireBothPlayers ?? false);
        var assignedSlot = args.HasProperty("assignedPlayerSlot")
            ? args.GetNullableInt("assignedPlayerSlot")
            : existing?.AssignedPlayerSlot;
        var hidden = GetBoolWithFallback(args, "hidden", existing?.Hidden ?? false);
        var showProgress = GetBoolWithFallback(args, "showProgressBar", existing?.ShowProgressBar ?? true);

        var objective = new StoryObjectiveDefinition(
            id,
            description,
            kind,
            primary,
            targetTicks,
            targetCount,
            unitType,
            buildingType,
            upgradeId,
            targetTag,
            areaId,
            regionCenter,
            regionRadius,
            variableName,
            counterLabel,
            requires,
            failOnLoss,
            both,
            assignedSlot,
            hidden,
            showProgress);
        _session.UpsertObjective(objective);
        var response = BaseResponse();
        response["objective"] = SerializeObjective(objective);
        response["objectiveCount"] = _session.Document.Objectives.Count;
        response["objectives"] = _session.Document.Objectives.Select(SerializeObjective).ToArray();
        return response;
    }

    private object RemoveObjective(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveObjective(id);
        var response = BaseResponse();
        response["objectiveCount"] = _session.Document.Objectives.Count;
        response["objectives"] = _session.Document.Objectives.Select(SerializeObjective).ToArray();
        return response;
    }

    private object ListObjectives(ToolArgs args)
    {
        _ = args;
        var response = BaseResponse();
        response["objectives"] = _session.Document.Objectives.Select(SerializeObjective).ToArray();
        response["count"] = _session.Document.Objectives.Count;
        return response;
    }

    private static StoryCameraTarget? ParseCameraTargetObject(ToolArgs args, string name)
    {
        var raw = args.GetRaw(name);
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind == JsonValueKind.String)
        {
            var text = raw.Value.GetString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            return new StoryCameraTarget(StoryCameraTargetKind.Point, Point: args.GetPosition("point"));
        }

        if (raw.Value.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException($"Argument '{name}' must be an object.");
        }

        var targetArgs = new ToolArgs(raw.Value);
        var kind = ParseCameraTargetKind(targetArgs.GetString("kind") ?? targetArgs.GetString("type") ?? "point");
        Vec2? point = targetArgs.GetPosition("point") ?? targetArgs.GetPosition("position");
        if (point is null && targetArgs.Has("x") && targetArgs.Has("y"))
        {
            point = targetArgs.RequireXY("x", "y");
        }

        return new StoryCameraTarget(
            kind,
            targetArgs.GetString("unitId") ?? targetArgs.GetString("id"),
            targetArgs.GetString("tag"),
            targetArgs.GetString("areaId"),
            targetArgs.GetString("propId"),
            point);
    }

    private static IReadOnlyList<CameraKeyframeDefinition>? ParseCameraKeyframes(ToolArgs args)
    {
        var raw = args.GetRaw("keyframes");
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("keyframes must be an array.");
        }

        var frames = new List<CameraKeyframeDefinition>();
        var index = 0;
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException($"keyframes[{index}] must be an object.");
            }

            var frameArgs = new ToolArgs(entry);
            var positionRaw = frameArgs.GetRaw("position");
            var lookAtRaw = frameArgs.GetRaw("lookAt");
            if (positionRaw is null || positionRaw.Value.ValueKind == JsonValueKind.Null)
            {
                throw new McpToolException($"keyframes[{index}].position is required.");
            }

            if (lookAtRaw is null || lookAtRaw.Value.ValueKind == JsonValueKind.Null)
            {
                throw new McpToolException($"keyframes[{index}].lookAt is required.");
            }

            frames.Add(new CameraKeyframeDefinition(
                frameArgs.GetFloat("t", 0f),
                ParseVec3Element(positionRaw.Value, "position"),
                ParseVec3Element(lookAtRaw.Value, "lookAt"),
                frameArgs.GetFloat("fov", 0f),
                frameArgs.GetFloat("roll", 0f)));
            index++;
        }

        return frames;
    }

    private object UpsertCameraShot(ToolArgs args)
    {
        var id = args.RequireString("id");
        var existing = _session.Document.CameraShots.FirstOrDefault(item => item.Id == id);
        var mode = args.Has("mode")
            ? ParseCameraShotModeToken(args.RequireString("mode"))
            : existing?.Mode ?? throw new McpToolException("upsert_camera_shot requires 'mode'.");
        var name = args.GetString("name") ?? existing?.Name ?? id;
        var target = args.HasProperty("target") ? ParseCameraTargetObject(args, "target") : existing?.Target;
        var lookAt = args.HasProperty("lookAt") ? ParseCameraTargetObject(args, "lookAt") : existing?.LookAt;
        var keyframes = args.HasProperty("keyframes") ? ParseCameraKeyframes(args) : existing?.Keyframes;
        var yaw = GetNullableFloat(args, "yaw", existing?.Yaw);
        var pitch = GetNullableFloat(args, "pitch", existing?.Pitch);
        var roll = GetNullableFloat(args, "roll", existing?.Roll);
        var offset = args.HasProperty("offset") ? GetVec3Any(args, "offset") : existing?.Offset;
        var distance = GetNullableFloat(args, "distance", existing?.Distance);
        var eyeRatio = args.HasProperty("eyeHeightRatio")
            ? args.GetFloat("eyeHeightRatio", 0.82f)
            : existing?.EyeHeightRatio ?? 0.82f;
        var eyeOverride = GetNullableFloat(args, "eyeHeightOverride", existing?.EyeHeightOverride);
        var forwardOffset = args.HasProperty("forwardOffset")
            ? args.GetFloat("forwardOffset", 0f)
            : existing?.ForwardOffset ?? 0f;
        var fov = GetNullableFloat(args, "fov", existing?.Fov);
        var durationTicks = args.HasProperty("durationTicks")
            ? args.GetInt("durationTicks", 0)
            : existing?.DurationTicks ?? 0;
        var blendTicks = args.HasProperty("blendTicks")
            ? args.GetInt("blendTicks", 0)
            : existing?.BlendTicks ?? 0;
        var ease = args.Has("ease")
            ? ParseCameraEaseToken(args.RequireString("ease"))
            : existing?.Ease ?? CameraEase.EaseInOut;
        var follow = GetBoolWithFallback(args, "follow", existing?.Follow ?? false);
        var shake = GetBoolWithFallback(args, "shake", existing?.Shake ?? false);
        var ignoreFog = GetBoolWithFallback(args, "ignoreFog", existing?.IgnoreFog ?? false);
        var letterbox = GetBoolWithFallback(args, "letterbox", existing?.Letterbox ?? false);
        var suppressHud = GetBoolWithFallback(args, "suppressHud", existing?.SuppressHud ?? false);
        var pipInset = GetBoolWithFallback(args, "pipInset", existing?.PipInset ?? false);
        var dialogueAnchor = GetStringWithFallback(args, "dialogueAnchor", existing?.DialogueAnchor);
        var fallbackShotId = GetStringWithFallback(args, "fallbackShotId", existing?.FallbackShotId);
        if (fallbackShotId is null && args.HasProperty("fallbackShotId"))
        {
            fallbackShotId = args.GetString("fallbackShotId");
        }

        var shot = new CameraShotDefinition(
            id,
            name,
            mode,
            target,
            lookAt,
            keyframes,
            yaw,
            pitch,
            roll,
            offset,
            distance,
            eyeRatio,
            eyeOverride,
            forwardOffset,
            fov,
            durationTicks,
            blendTicks,
            ease,
            follow,
            shake,
            ignoreFog,
            letterbox,
            suppressHud,
            pipInset,
            dialogueAnchor,
            fallbackShotId);
        _session.UpsertCameraShot(shot);
        var response = BaseResponse();
        response["shot"] = SerializeCameraShot(shot);
        response["cameraShotCount"] = _session.Document.CameraShots.Count;
        response["cameraShots"] = _session.Document.CameraShots.Select(SerializeCameraShot).ToArray();
        return response;
    }

    private object RemoveCameraShot(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveCameraShot(id);
        var response = BaseResponse();
        response["cameraShotCount"] = _session.Document.CameraShots.Count;
        response["cameraShots"] = _session.Document.CameraShots.Select(SerializeCameraShot).ToArray();
        return response;
    }

    private object ListCameraShots(ToolArgs args)
    {
        _ = args;
        var response = BaseResponse();
        response["cameraShots"] = _session.Document.CameraShots.Select(SerializeCameraShot).ToArray();
        response["count"] = _session.Document.CameraShots.Count;
        return response;
    }

    private static List<StorySequenceStepDefinition> ParseStorySteps(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return new List<StorySequenceStepDefinition>();
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("story sequence steps must be an array.");
        }

        var steps = new List<StorySequenceStepDefinition>();
        var index = 0;
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException($"steps[{index}] must be an object.");
            }

            var args = new ToolArgs(entry);
            var kind = ParseSequenceStepKindToken(args.RequireString("kind"));
            var condition = ParseStepConditionElement(args.GetRaw("condition"));
            var options = args.HasProperty("options") ? ParseChoiceOptionsArray(args.GetRaw("options")) : null;
            var optionIds = args.HasProperty("optionsIds") || args.HasProperty("optionIds")
                ? ParseStringListRaw(args.GetRaw("optionsIds") ?? args.GetRaw("optionIds"))
                : null;
            if (options is { Count: > 0 } && optionIds is null)
            {
                optionIds = options.Select(option => option.Id).ToList();
            }

            TerrainKind? terrainKind = null;
            if (args.Has("terrainKind"))
            {
                terrainKind = ParseTerrainKind(args.RequireString("terrainKind"));
            }
            else if (args.Has("terrain"))
            {
                terrainKind = ParseTerrainKind(args.RequireString("terrain"));
            }

            StoryMusicMood? mood = null;
            if (args.Has("mood"))
            {
                mood = ParseMusicMood(args.RequireString("mood"));
            }

            StoryVfxKind? vfx = null;
            if (args.Has("vfxKind"))
            {
                vfx = ParseVfxKind(args.RequireString("vfxKind"));
            }

            StoryAnimationClip? clip = null;
            if (args.Has("clip"))
            {
                clip = ParseAnimationClip(args.RequireString("clip"));
            }

            List<Vec2>? path = null;
            if (args.GetRaw("path") is JsonElement pathRaw &&
                pathRaw.ValueKind is JsonValueKind.Array)
            {
                path = new List<Vec2>();
                foreach (var point in pathRaw.EnumerateArray())
                {
                    path.Add(ToolArgs.ParsePosition(point, "path"));
                }
            }

            var strandedPolicy = args.Has("strandedPolicy")
                ? ParseStrandedPolicy(args.RequireString("strandedPolicy"))
                : StrandedUnitPolicy.Rescue;
            var portrait = args.GetString("portraitOrFlipbookId") ?? args.GetString("flipbookId")
                ?? args.GetString("portraitId");
            var targetId = args.GetString("targetId") ?? args.GetString("objectiveId")
                ?? args.GetString("quietZoneId");
            var lookAtPoint = args.GetPosition("lookAtPoint");
            steps.Add(new StorySequenceStepDefinition(
                kind,
                args.GetInt("atTick", 0),
                condition,
                args.GetString("speaker"),
                args.GetString("text"),
                portrait,
                args.GetInt("durationTicks", 0),
                args.GetString("shotId"),
                args.GetBool("enabled", true),
                args.GetString("color"),
                args.GetString("sfxId"),
                mood,
                args.GetString("biome"),
                args.GetFloat("quietIntensity", 0f),
                vfx,
                targetId,
                args.GetString("targetTag") ?? args.GetString("tag"),
                args.GetString("unitId"),
                args.GetString("lookAtAreaId"),
                lookAtPoint,
                clip,
                path,
                args.GetBool("invulnerable", false),
                args.GetString("owner"),
                args.GetBool("paused", false),
                args.GetString("objectiveId") ?? targetId,
                args.GetString("variableName"),
                args.GetString("op"),
                args.GetInt("value", 0),
                args.GetString("flagName"),
                args.GetString("areaId"),
                terrainKind,
                strandedPolicy,
                args.GetString("quietZoneId") ?? targetId,
                args.GetString("action") ?? args.GetString("state"),
                optionIds,
                ParseStringListRaw(args.GetRaw("ids") ?? args.GetRaw("rosterIds")),
                args.GetString("rosterKind") ?? args.GetString("state"),
                options));
            index++;
        }

        return steps;
    }

    private object UpsertStorySequence(ToolArgs args)
    {
        var id = args.RequireString("id");
        var existing = _session.Document.StorySequences.FirstOrDefault(item => item.Id == id);
        var name = args.GetString("name") ?? existing?.Name ?? id;
        var skippable = GetBoolWithFallback(args, "skippable", existing?.Skippable ?? true);
        var lockInput = GetBoolWithFallback(args, "lockInput", existing?.LockInput ?? false);
        var holdSimulation = GetBoolWithFallback(args, "holdSimulation", existing?.HoldSimulation ?? false);
        var pauseAi = GetBoolWithFallback(args, "pauseAi", existing?.PauseAi ?? false);
        var steps = args.HasProperty("steps")
            ? ParseStorySteps(args.GetRaw("steps"))
            : existing?.StepList.ToList() ?? new List<StorySequenceStepDefinition>();
        var sequence = new StorySequenceDefinition(
            id,
            name,
            skippable,
            lockInput,
            holdSimulation,
            pauseAi,
            steps);
        _session.UpsertStorySequence(sequence);
        var response = BaseResponse();
        response["sequence"] = SerializeStorySequence(sequence);
        response["storySequenceCount"] = _session.Document.StorySequences.Count;
        response["storySequences"] = _session.Document.StorySequences.Select(SerializeStorySequence).ToArray();
        return response;
    }

    private object RemoveStorySequence(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveStorySequence(id);
        var response = BaseResponse();
        response["storySequenceCount"] = _session.Document.StorySequences.Count;
        response["storySequences"] = _session.Document.StorySequences.Select(SerializeStorySequence).ToArray();
        return response;
    }

    private object ListStorySequences(ToolArgs args)
    {
        _ = args;
        var response = BaseResponse();
        response["storySequences"] = _session.Document.StorySequences.Select(SerializeStorySequence).ToArray();
        response["count"] = _session.Document.StorySequences.Count;
        return response;
    }

    private object UpsertStoryBark(ToolArgs args)
    {
        var id = args.RequireString("id");
        var existing = _session.Document.StoryBarks.FirstOrDefault(item => item.Id == id);
        var eventKind = args.Has("eventKind")
            ? ParseBarkEventKind(args.RequireString("eventKind"))
            : existing?.EventKind ?? throw new McpToolException("upsert_story_bark requires 'eventKind'.");
        var speaker = args.GetString("speaker") ?? existing?.Speaker ?? throw new McpToolException("upsert_story_bark requires 'speaker'.");
        var text = args.GetString("text") ?? existing?.Text ?? string.Empty;
        var targetFilter = GetStringWithFallback(args, "targetFilter", existing?.TargetFilter);
        var portrait = args.HasProperty("portraitOrFlipbookId") || args.HasProperty("flipbookId")
            ? args.GetString("portraitOrFlipbookId") ?? args.GetString("flipbookId")
            : existing?.PortraitOrFlipbookId;
        var duration = args.HasProperty("durationTicks") ? args.GetInt("durationTicks", 140) : existing?.DurationTicks ?? 140;
        var cooldown = args.HasProperty("cooldownTicks") ? args.GetInt("cooldownTicks", 400) : existing?.CooldownTicks ?? 400;
        var maxPlays = args.HasProperty("maxPlays") ? args.GetInt("maxPlays", 1) : existing?.MaxPlays ?? 1;
        var condition = args.HasProperty("condition")
            ? ParseStepConditionElement(args.GetRaw("condition"))
            : existing?.Condition;
        var bark = new StoryBarkDefinition(
            id,
            eventKind,
            speaker,
            text,
            targetFilter,
            portrait,
            duration,
            cooldown,
            maxPlays,
            condition);
        _session.UpsertStoryBark(bark);
        var response = BaseResponse();
        response["bark"] = SerializeStoryBark(bark);
        response["storyBarkCount"] = _session.Document.StoryBarks.Count;
        response["storyBarks"] = _session.Document.StoryBarks.Select(SerializeStoryBark).ToArray();
        return response;
    }

    private object RemoveStoryBark(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveStoryBark(id);
        var response = BaseResponse();
        response["storyBarkCount"] = _session.Document.StoryBarks.Count;
        response["storyBarks"] = _session.Document.StoryBarks.Select(SerializeStoryBark).ToArray();
        return response;
    }

    private object ListStoryBarks(ToolArgs args)
    {
        _ = args;
        var response = BaseResponse();
        response["storyBarks"] = _session.Document.StoryBarks.Select(SerializeStoryBark).ToArray();
        response["count"] = _session.Document.StoryBarks.Count;
        return response;
    }

    private object UpsertNarrativeProp(ToolArgs args)
    {
        var id = args.RequireString("id");
        var existing = _session.Document.Props.FirstOrDefault(item => item.Id == id);
        var propKind = args.GetString("propKind") ?? existing?.PropKind
            ?? throw new McpToolException("upsert_narrative_prop requires 'propKind'.");
        var position = args.HasProperty("position") || (args.Has("x") && args.Has("y"))
            ? GetPositionAny(args, "position") ?? args.RequireXY("x", "y")
            : existing?.Position ?? throw new McpToolException("upsert_narrative_prop requires position/x,y.");
        var yaw = args.HasProperty("yawDeg") ? args.GetFloat("yawDeg", 0f) : existing?.YawDeg ?? 0f;
        var scale = args.HasProperty("scale") ? args.GetFloat("scale", 1f) : existing?.Scale ?? 1f;
        var blocking = GetBoolWithFallback(args, "blocking", existing?.Blocking ?? false);
        var tag = GetStringWithFallback(args, "tag", existing?.Tag);
        var label = GetStringWithFallback(args, "label", existing?.Label);
        var glow = GetStringWithFallback(args, "glowColor", existing?.GlowColor);
        var prop = new MapPropDefinition(id, propKind, position, yaw, scale, blocking, tag, label, glow);
        _session.UpsertNarrativeProp(prop);
        var response = BaseResponse();
        response["prop"] = SerializeProp(prop);
        response["propCount"] = _session.Document.Props.Count;
        response["props"] = _session.Document.Props.Select(SerializeProp).ToArray();
        return response;
    }

    private object RemoveNarrativeProp(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveNarrativeProp(id);
        var response = BaseResponse();
        response["propCount"] = _session.Document.Props.Count;
        response["props"] = _session.Document.Props.Select(SerializeProp).ToArray();
        return response;
    }

    private object UpsertQuietZone(ToolArgs args)
    {
        var id = args.RequireString("id");
        var existing = _session.Document.QuietZones.FirstOrDefault(item => item.Id == id);
        var shape = args.Has("shape")
            ? ParseAreaShape(args.RequireString("shape"))
            : existing?.Shape ?? MapAreaShape.Circle;
        var name = args.GetString("name") ?? existing?.Name ?? id;
        Vec2 center = existing?.Center ?? Vec2.Zero;
        float radius = existing?.Radius ?? 0f;
        Vec2 min = existing?.Min ?? Vec2.Zero;
        Vec2 max = existing?.Max ?? Vec2.Zero;
        if (shape == MapAreaShape.Circle)
        {
            center = GetPositionAny(args, "center", "position") ?? center;
            if (args.Has("cx") || args.Has("cy"))
            {
                center = args.RequireXY("cx", "cy");
            }
            else if (args.Has("x") && args.Has("y"))
            {
                center = args.RequireXY("x", "y");
            }

            if (args.HasProperty("radius"))
            {
                radius = args.RequireFloat("radius");
            }
            else if (existing is null || existing.Shape != MapAreaShape.Circle)
            {
                throw new McpToolException("Circle Quiet zone requires 'radius'.");
            }
        }
        else
        {
            min = GetPositionAny(args, "min") ?? min;
            max = GetPositionAny(args, "max") ?? max;
            if (args.Has("minX") && args.Has("minY"))
            {
                min = args.RequireXY("minX", "minY");
            }

            if (args.Has("maxX") && args.Has("maxY"))
            {
                max = args.RequireXY("maxX", "maxY");
            }

            if (existing is null && min == Vec2.Zero && max == Vec2.Zero)
            {
                throw new McpToolException("Rect Quiet zone requires 'min' and 'max'.");
            }
        }

        var enabled = GetBoolWithFallback(args, "enabledInitially", existing?.EnabledInitially ?? true);
        var effect = args.Has("effect")
            ? ParseQuietZoneEffect(args.RequireString("effect"))
            : existing?.Effect ?? QuietZoneEffect.SlowAndMute;
        var severity = args.HasProperty("severity") ? args.GetFloat("severity", 0f) : existing?.Severity ?? 0f;
        var expand = args.HasProperty("expandPerTick") ? args.GetFloat("expandPerTick", 0f) : existing?.ExpandPerTick ?? 0f;
        var maxRadius = args.HasProperty("maxRadius")
            ? args.GetNullableDouble("maxRadius") is double d ? (float)d : (float?)null
            : existing?.MaxRadius;
        var anchorTag = GetStringWithFallback(args, "anchorTag", existing?.AnchorTag);
        var zone = new QuietZoneDefinition(
            id,
            name,
            shape,
            center,
            min,
            max,
            radius,
            enabled,
            effect,
            severity,
            expand,
            maxRadius,
            anchorTag);
        _session.UpsertQuietZone(zone);
        var response = BaseResponse();
        response["quietZone"] = SerializeQuietZone(zone);
        response["quietZoneCount"] = _session.Document.QuietZones.Count;
        response["quietZones"] = _session.Document.QuietZones.Select(SerializeQuietZone).ToArray();
        return response;
    }

    private object RemoveQuietZone(ToolArgs args)
    {
        var id = args.RequireString("id");
        _session.RemoveQuietZone(id);
        var response = BaseResponse();
        response["quietZoneCount"] = _session.Document.QuietZones.Count;
        response["quietZones"] = _session.Document.QuietZones.Select(SerializeQuietZone).ToArray();
        return response;
    }

    // ---------------------------------------------------------------------
    // Campaign manifest tooling
    // ---------------------------------------------------------------------

    private object UpsertCampaignManifest(ToolArgs args)
    {
        var root = args.GetRaw("manifest") is JsonElement manifestElement &&
                   manifestElement.ValueKind == JsonValueKind.Object
            ? new ToolArgs(manifestElement)
            : args;
        var existing = _session.CampaignManifest;
        var manifest = ParseCampaignManifest(root, existing);
        _session.SetCampaignManifest(manifest);
        var response = BaseResponse();
        response["manifest"] = SerializeCampaignManifest(manifest);
        response["missionCount"] = manifest.Missions?.Count ?? 0;
        response["doctrineCount"] = manifest.Doctrines?.Count ?? 0;
        response["intermissionCount"] = manifest.Intermissions?.Count ?? 0;
        return response;
    }

    private static CampaignManifestDefinition ParseCampaignManifest(ToolArgs args, CampaignManifestDefinition? existing)
    {
        var schemaVersion = args.HasProperty("schemaVersion")
            ? args.GetInt("schemaVersion", 2)
            : existing?.SchemaVersion ?? 2;
        if (schemaVersion != 2)
        {
            throw new McpToolException("Campaign manifest schemaVersion must be 2.");
        }

        return new CampaignManifestDefinition(
            schemaVersion,
            args.GetString("title") ?? existing?.Title ?? string.Empty,
            args.GetString("author") ?? existing?.Author ?? string.Empty,
            args.GetString("version") ?? existing?.Version ?? "1.0.0",
            GetStringWithFallback(args, "description", existing?.Description),
            GetStringWithFallback(args, "coverArtId", existing?.CoverArtId),
            args.HasProperty("missions") ? ParseManifestMissions(args.GetRaw("missions")) : existing?.Missions,
            args.HasProperty("hingeEvents") ? ParseHingeEvents(args.GetRaw("hingeEvents")) : existing?.HingeEvents,
            args.HasProperty("difficulties") ? ParseManifestDifficulties(args.GetRaw("difficulties")) : existing?.Difficulties,
            args.HasProperty("doctrines") ? ParseDoctrines(args.GetRaw("doctrines")) : existing?.Doctrines,
            args.HasProperty("intermissions") ? ParseIntermissions(args.GetRaw("intermissions")) : existing?.Intermissions,
            args.HasProperty("trials") ? ParseManifestTrials(args.GetRaw("trials")) : existing?.Trials);
    }

    private static IReadOnlyList<CampaignManifestMission>? ParseManifestMissions(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("manifest missions must be an array.");
        }

        var list = new List<CampaignManifestMission>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each manifest mission must be an object.");
            }

            var args = new ToolArgs(entry);
            var id = args.RequireString("id");
            var mapId = args.GetString("mapId") ?? args.GetString("map") ?? id;
            IReadOnlyList<ManifestOutcomeEdge>? edges = null;
            if (args.GetRaw("requiresOutcomes") is JsonElement edgeArray && edgeArray.ValueKind == JsonValueKind.Array)
            {
                var edgeList = new List<ManifestOutcomeEdge>();
                foreach (var edge in edgeArray.EnumerateArray())
                {
                    if (edge.ValueKind == JsonValueKind.Object)
                    {
                        var edgeArgs = new ToolArgs(edge);
                        edgeList.Add(new ManifestOutcomeEdge(
                            edgeArgs.GetString("missionId") ?? edgeArgs.GetString("mission") ?? string.Empty,
                            edgeArgs.GetString("outcomeId") ?? edgeArgs.GetString("outcome") ?? string.Empty));
                    }
                }

                edges = edgeList;
            }

            list.Add(new CampaignManifestMission(
                id,
                mapId,
                args.GetString("group") ?? args.GetString("campaignGroup") ?? string.Empty,
                args.GetString("act") ?? string.Empty,
                args.GetInt("order", 0),
                args.GetString("race") ?? string.Empty,
                GetStringArray(args, "requiresMissions", "requiredMissions"),
                edges,
                args.GetBool("unlockedByDefault", false)));
        }

        return list;
    }

    private static IReadOnlyList<HingeEventDefinition>? ParseHingeEvents(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("manifest hingeEvents must be an array.");
        }

        var list = new List<HingeEventDefinition>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each hinge event must be an object.");
            }

            var args = new ToolArgs(entry);
            List<HingeEventPerspective>? perspectives = null;
            if (args.GetRaw("perspectives") is JsonElement perspectiveArray &&
                perspectiveArray.ValueKind == JsonValueKind.Array)
            {
                perspectives = new List<HingeEventPerspective>();
                foreach (var perspective in perspectiveArray.EnumerateArray())
                {
                    if (perspective.ValueKind == JsonValueKind.Object)
                    {
                        var pArgs = new ToolArgs(perspective);
                        perspectives.Add(new HingeEventPerspective(
                            pArgs.GetString("missionId") ?? pArgs.GetString("mission") ?? string.Empty,
                            pArgs.GetString("race") ?? string.Empty,
                            pArgs.GetString("label")));
                    }
                    else if (perspective.ValueKind == JsonValueKind.String)
                    {
                        perspectives.Add(new HingeEventPerspective(perspective.GetString() ?? string.Empty, string.Empty));
                    }
                }
            }

            list.Add(new HingeEventDefinition(
                args.RequireString("id"),
                args.GetString("name") ?? args.RequireString("id"),
                args.GetString("description"),
                perspectives,
                GetStringArray(args, "sharedAnchors", "anchors")));
        }

        return list;
    }

    private static IReadOnlyList<CampaignDifficultyPreset>? ParseManifestDifficulties(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("manifest difficulties must be an array.");
        }

        var list = new List<CampaignDifficultyPreset>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each difficulty preset must be an object.");
            }

            var args = new ToolArgs(entry);
            var idToken = args.GetString("id") ?? args.GetString("name") ?? "standard";
            list.Add(new CampaignDifficultyPreset(
                ParseDifficultyToken(idToken),
                args.GetString("name") ?? idToken,
                args.GetFloat("waveIntervalMultiplier", 1f),
                args.GetFloat("enemyHpMultiplier", 1f),
                args.GetFloat("enemyDamageMultiplier", 1f),
                args.GetFloat("bonusTimerMultiplier", 1f),
                args.GetFloat("heroDurabilityMultiplier", 1f)));
        }

        return list;
    }

    private static IReadOnlyList<CampaignDoctrineDefinition>? ParseDoctrines(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("manifest doctrines must be an array.");
        }

        return raw.Value.EnumerateArray().Select(ParseDoctrineElement).ToArray();
    }

    private static CampaignDoctrineDefinition ParseDoctrineElement(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Each doctrine must be an object.");
        }

        var args = new ToolArgs(element);
        var id = args.RequireString("id");
        var options = new List<CampaignDoctrineOption>();
        if (args.GetRaw("options") is JsonElement optionArray && optionArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var optionElement in optionArray.EnumerateArray())
            {
                if (optionElement.ValueKind != JsonValueKind.Object)
                {
                    throw new McpToolException("Each doctrine option must be an object.");
                }

                var optionArgs = new ToolArgs(optionElement);
                var modifiers = new Dictionary<string, float>(StringComparer.Ordinal);
                if (optionArgs.GetRaw("modifiers") is JsonElement modifierObject &&
                    modifierObject.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in modifierObject.EnumerateObject())
                    {
                        if (property.Value.ValueKind != JsonValueKind.Number)
                        {
                            throw new McpToolException($"Doctrine modifier '{property.Name}' must be a number.");
                        }

                        modifiers[property.Name] = property.Value.GetSingle();
                    }
                }

                options.Add(new CampaignDoctrineOption(
                    optionArgs.RequireString("id"),
                    optionArgs.GetString("name") ?? optionArgs.RequireString("id"),
                    optionArgs.GetString("description") ?? string.Empty,
                    modifiers));
            }
        }

        return new CampaignDoctrineDefinition(
            id,
            args.GetString("raceId") ?? args.GetString("race") ?? string.Empty,
            args.GetInt("tier", 1),
            args.GetString("name") ?? id,
            args.GetString("description") ?? string.Empty,
            options,
            args.GetString("unlockCriteria"));
    }

    private static CampaignIntermissionDefinition ParseIntermissionElement(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new McpToolException("Each intermission must be an object.");
        }

        var args = new ToolArgs(element);
        var id = args.RequireString("id");
        var condition = args.HasProperty("condition")
            ? ParseConditionObject(args.GetRaw("condition"))
            : null;
        return new CampaignIntermissionDefinition(
            id,
            args.GetString("raceId") ?? args.GetString("race") ?? string.Empty,
            args.GetString("title") ?? id,
            condition,
            GetStringArray(args, "conversationIds", "conversations"));
    }

    private static StoryStepCondition? ParseConditionObject(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        return ParseStepConditionElement(raw);
    }

    private static IReadOnlyList<CampaignIntermissionDefinition>? ParseIntermissions(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("manifest intermissions must be an array.");
        }

        return raw.Value.EnumerateArray().Select(ParseIntermissionElement).ToArray();
    }

    private static IReadOnlyList<CampaignTrialDefinition>? ParseManifestTrials(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (raw.Value.ValueKind != JsonValueKind.Array)
        {
            throw new McpToolException("manifest trials must be an array.");
        }

        var list = new List<CampaignTrialDefinition>();
        foreach (var entry in raw.Value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                throw new McpToolException("Each trial must be an object.");
            }

            var args = new ToolArgs(entry);
            List<CampaignTrialMutator>? mutators = null;
            if (args.GetRaw("mutators") is JsonElement mutatorArray && mutatorArray.ValueKind == JsonValueKind.Array)
            {
                mutators = new List<CampaignTrialMutator>();
                foreach (var mutator in mutatorArray.EnumerateArray())
                {
                    if (mutator.ValueKind == JsonValueKind.Object)
                    {
                        var mArgs = new ToolArgs(mutator);
                        mutators.Add(new CampaignTrialMutator(
                            mArgs.GetString("kind") ?? string.Empty,
                            mArgs.GetFloat("amount", 1f)));
                    }
                }
            }

            var id = args.RequireString("id");
            list.Add(new CampaignTrialDefinition(
                id,
                args.GetString("name") ?? id,
                args.GetString("description") ?? string.Empty,
                args.GetString("unlockRequirement"),
                mutators));
        }

        return list;
    }

    private object UpsertIntermission(ToolArgs args)
    {
        CampaignIntermissionDefinition intermission;
        if (args.GetRaw("intermission") is JsonElement nested && nested.ValueKind == JsonValueKind.Object)
        {
            intermission = ParseIntermissionElement(nested);
        }
        else
        {
            var id = args.RequireString("id");
            var condition = args.HasProperty("condition")
                ? ParseConditionObject(args.GetRaw("condition"))
                : null;
            intermission = new CampaignIntermissionDefinition(
                id,
                args.GetString("raceId") ?? args.GetString("race") ?? string.Empty,
                args.GetString("title") ?? id,
                condition,
                GetStringArray(args, "conversationIds", "conversations"));
        }

        _session.UpsertCampaignIntermission(intermission);
        var response = BaseResponse();
        response["intermission"] = SerializeIntermission(intermission);
        response["manifest"] = _session.CampaignManifest is null
            ? null
            : SerializeCampaignManifest(_session.CampaignManifest);
        return response;
    }

    private object UpsertDoctrine(ToolArgs args)
    {
        CampaignDoctrineDefinition doctrine;
        if (args.GetRaw("doctrine") is JsonElement nested && nested.ValueKind == JsonValueKind.Object)
        {
            doctrine = ParseDoctrineElement(nested);
        }
        else
        {
            doctrine = ParseDoctrineFromArgs(args);
        }

        _session.UpsertCampaignDoctrine(doctrine);
        var response = BaseResponse();
        response["doctrine"] = SerializeDoctrine(doctrine);
        response["manifest"] = _session.CampaignManifest is null
            ? null
            : SerializeCampaignManifest(_session.CampaignManifest);
        return response;
    }

    private static CampaignDoctrineDefinition ParseDoctrineFromArgs(ToolArgs args)
    {
        var id = args.RequireString("id");
        var options = new List<CampaignDoctrineOption>();
        if (args.GetRaw("options") is JsonElement optionArray && optionArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var optionElement in optionArray.EnumerateArray())
            {
                if (optionElement.ValueKind != JsonValueKind.Object)
                {
                    throw new McpToolException("Each doctrine option must be an object.");
                }

                var optionArgs = new ToolArgs(optionElement);
                var modifiers = new Dictionary<string, float>(StringComparer.Ordinal);
                if (optionArgs.GetRaw("modifiers") is JsonElement modifierObject &&
                    modifierObject.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in modifierObject.EnumerateObject())
                    {
                        if (property.Value.ValueKind != JsonValueKind.Number)
                        {
                            throw new McpToolException($"Doctrine modifier '{property.Name}' must be a number.");
                        }

                        modifiers[property.Name] = property.Value.GetSingle();
                    }
                }

                options.Add(new CampaignDoctrineOption(
                    optionArgs.RequireString("id"),
                    optionArgs.GetString("name") ?? optionArgs.RequireString("id"),
                    optionArgs.GetString("description") ?? string.Empty,
                    modifiers));
            }
        }

        return new CampaignDoctrineDefinition(
            id,
            args.GetString("raceId") ?? args.GetString("race") ?? string.Empty,
            args.GetInt("tier", 1),
            args.GetString("name") ?? id,
            args.GetString("description") ?? string.Empty,
            options,
            args.GetString("unlockCriteria"));
    }

    private static Dictionary<string, object?> SerializeManifestMission(CampaignManifestMission mission)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = mission.Id,
            ["mapId"] = mission.MapId,
            ["group"] = mission.Group,
            ["act"] = mission.Act,
            ["order"] = mission.Order,
            ["race"] = mission.Race,
            ["unlockedByDefault"] = mission.UnlockedByDefault
        };
        if (mission.RequiresMissions is not null) data["requiresMissions"] = mission.RequiresMissions.ToArray();
        if (mission.RequiresOutcomes is not null)
        {
            data["requiresOutcomes"] = mission.RequiresOutcomes.Select(edge => new Dictionary<string, object?>
            {
                ["missionId"] = edge.MissionId,
                ["outcomeId"] = edge.OutcomeId
            }).ToArray();
        }

        return data;
    }

    private static Dictionary<string, object?> SerializeHingeEvent(HingeEventDefinition hingeEvent)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = hingeEvent.Id,
            ["name"] = hingeEvent.Name
        };
        AddIfNotNull(data, "description", hingeEvent.Description);
        if (hingeEvent.Perspectives is not null)
        {
            data["perspectives"] = hingeEvent.Perspectives.Select(perspective => new Dictionary<string, object?>
            {
                ["missionId"] = perspective.MissionId,
                ["race"] = perspective.Race,
                ["label"] = perspective.Label
            }).ToArray();
        }

        if (hingeEvent.SharedAnchors is not null) data["sharedAnchors"] = hingeEvent.SharedAnchors.ToArray();
        return data;
    }

    private static Dictionary<string, object?> SerializeDifficultyPreset(CampaignDifficultyPreset preset) => new()
    {
        ["id"] = DifficultyToken(preset.Id),
        ["name"] = preset.Name,
        ["waveIntervalMultiplier"] = preset.WaveIntervalMultiplier,
        ["enemyHpMultiplier"] = preset.EnemyHpMultiplier,
        ["enemyDamageMultiplier"] = preset.EnemyDamageMultiplier,
        ["bonusTimerMultiplier"] = preset.BonusTimerMultiplier,
        ["heroDurabilityMultiplier"] = preset.HeroDurabilityMultiplier
    };

    private static Dictionary<string, object?> SerializeDoctrine(CampaignDoctrineDefinition doctrine) => new()
    {
        ["id"] = doctrine.Id,
        ["raceId"] = doctrine.RaceId,
        ["tier"] = doctrine.Tier,
        ["name"] = doctrine.Name,
        ["description"] = doctrine.Description,
        ["unlockCriteria"] = doctrine.UnlockCriteria,
        ["options"] = doctrine.OptionList.Select(option => new Dictionary<string, object?>
        {
            ["id"] = option.Id,
            ["name"] = option.Name,
            ["description"] = option.Description,
            ["modifiers"] = option.Modifiers.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value)
        }).ToArray()
    };

    private static Dictionary<string, object?> SerializeIntermission(CampaignIntermissionDefinition intermission)
    {
        var data = new Dictionary<string, object?>
        {
            ["id"] = intermission.Id,
            ["raceId"] = intermission.RaceId,
            ["title"] = intermission.Title
        };
        if (intermission.Condition is not null) data["condition"] = SerializeStepCondition(intermission.Condition);
        if (intermission.ConversationIds is not null) data["conversationIds"] = intermission.ConversationIds.ToArray();
        return data;
    }

    private static Dictionary<string, object?> SerializeTrial(CampaignTrialDefinition trial) => new()
    {
        ["id"] = trial.Id,
        ["name"] = trial.Name,
        ["description"] = trial.Description,
        ["unlockRequirement"] = trial.UnlockRequirement,
        ["mutators"] = trial.Mutators?.Select(mutator => new Dictionary<string, object?>
        {
            ["kind"] = mutator.Kind,
            ["amount"] = mutator.Amount
        }).ToArray()
    };

    private static Dictionary<string, object?> SerializeCampaignManifest(CampaignManifestDefinition manifest) => new()
    {
        ["schemaVersion"] = manifest.SchemaVersion,
        ["title"] = manifest.Title,
        ["author"] = manifest.Author,
        ["version"] = manifest.Version,
        ["description"] = manifest.Description,
        ["coverArtId"] = manifest.CoverArtId,
        ["missions"] = manifest.Missions?.Select(SerializeManifestMission).ToArray() ?? Array.Empty<Dictionary<string, object?>>(),
        ["hingeEvents"] = manifest.HingeEvents?.Select(SerializeHingeEvent).ToArray() ?? Array.Empty<Dictionary<string, object?>>(),
        ["difficulties"] = manifest.Difficulties?.Select(SerializeDifficultyPreset).ToArray() ?? Array.Empty<Dictionary<string, object?>>(),
        ["doctrines"] = manifest.Doctrines?.Select(SerializeDoctrine).ToArray() ?? Array.Empty<Dictionary<string, object?>>(),
        ["intermissions"] = manifest.Intermissions?.Select(SerializeIntermission).ToArray() ?? Array.Empty<Dictionary<string, object?>>(),
        ["trials"] = manifest.Trials?.Select(SerializeTrial).ToArray() ?? Array.Empty<Dictionary<string, object?>>()
    };

    private object ValidateCampaign(ToolArgs args)
    {
        var manifest = ResolveManifestForArgs(args, out var manifestPath);
        var audit = BuildCampaignAudit(manifest, manifestPath, args);
        var response = BaseResponse();
        response["ok"] = audit.ErrorCount == 0;
        response["errorCount"] = audit.ErrorCount;
        response["warningCount"] = audit.WarningCount;
        response["errors"] = audit.Issues.Where(issue => issue.Severity == "error").ToArray();
        response["warnings"] = audit.Issues.Where(issue => issue.Severity == "warning").ToArray();
        response["issues"] = audit.Issues;
        response["missionCount"] = audit.MissionCount;
        response["mapCount"] = audit.MapCount;
        response["manifest"] = audit.Manifest is null ? null : SerializeCampaignManifest(audit.Manifest);
        return response;
    }

    private CampaignManifestDefinition? ResolveManifestForArgs(ToolArgs args, out string? manifestPath)
    {
        manifestPath = args.GetString("manifestPath");
        if (!string.IsNullOrWhiteSpace(manifestPath))
        {
            if (manifestPath!.EndsWith(".vccamp", StringComparison.OrdinalIgnoreCase))
            {
                return CampaignPackArchive.Read(manifestPath).Manifest;
            }

            var resolved = ResolveExistingPath(manifestPath);
            var raw = System.IO.File.ReadAllText(resolved);
            using var document = JsonDocument.Parse(raw, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            var options = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true
            };
            return JsonSerializer.Deserialize<CampaignManifestDefinition>(raw, options);
        }

        if (args.GetRaw("manifest") is JsonElement manifestElement &&
            manifestElement.ValueKind == JsonValueKind.Object)
        {
            return ParseCampaignManifest(new ToolArgs(manifestElement), _session.CampaignManifest);
        }

        return _session.CampaignManifest;
    }

    private object ExportCampaignPack(ToolArgs args)
    {
        var path = args.GetString("path") ?? args.GetString("outputPath")
            ?? throw new McpToolException("export_campaign_pack requires 'path'.");
        var manifest = VerifyCampaignManifestForExport(args);
        var audit = BuildCampaignAudit(manifest, null, args);
        if (audit.ErrorCount > 0)
        {
            throw new McpToolException(
                $"export_campaign_pack failed campaign validation: " +
                string.Join("; ", audit.Issues.Where(issue => issue.Severity == "error").Select(issue => $"{issue.Code}: {issue.Message}")));
        }

        var maps = ResolveCampaignMapJsonMap(manifest, args);
        maps[$"maps/{SanitizePackId(_session.Document.Id)}.vcmap.json"] = _session.Document.ToJson();
        var pack = new CampaignPack
        {
            Manifest = manifest,
            Maps = maps
        };
        var fullPath = Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
        var bytes = CampaignPackArchive.CreatePack(pack);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(fullPath, bytes);
        var validation = CampaignPackArchive.Validate(bytes);
        var response = BaseResponse();
        response["path"] = fullPath;
        response["bytes"] = bytes.LongLength;
        response["sha256"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        response["packValid"] = validation.Ok;
        response["mapCount"] = maps.Count;
        response["packMaps"] = maps.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();
        response["manifest"] = SerializeCampaignManifest(manifest);
        return response;
    }

    private CampaignManifestDefinition VerifyCampaignManifestForExport(ToolArgs args)
    {
        if (args.GetRaw("manifest") is JsonElement manifestElement &&
            manifestElement.ValueKind == JsonValueKind.Object)
        {
            return ParseCampaignManifest(new ToolArgs(manifestElement), _session.CampaignManifest);
        }

        var manifest = _session.CampaignManifest;
        if (manifest is null || (manifest.Missions is null || manifest.Missions.Count == 0))
        {
            var story = _session.Document.Story;
            manifest = (manifest ?? new CampaignManifestDefinition(
                SchemaVersion: 2,
                Title: _session.Document.Name,
                Author: _session.Document.Metadata?.Author ?? string.Empty)) with
            {
                Missions = new[]
                {
                    new CampaignManifestMission(
                        story?.MissionId ?? _session.Document.Id,
                        _session.Document.Id,
                        story?.CampaignGroup ?? "custom",
                        story?.Act ?? "ACT I",
                        story?.Order ?? 0,
                        story?.Race ?? "earthans")
                }
            };
        }

        return manifest;
    }

    private object ImportCampaignPack(ToolArgs args)
    {
        var path = args.GetString("path") ?? args.GetString("packPath")
            ?? throw new McpToolException("import_campaign_pack requires 'path'.");
        var resolved = ResolveExistingPath(path);
        var mapId = args.GetString("mapId");
        if (string.IsNullOrWhiteSpace(mapId) && !string.IsNullOrWhiteSpace(args.GetString("missionId")))
        {
            var missionId = args.GetString("missionId");
            var manifest = _session.CampaignManifest;
            if (manifest?.Missions is not null)
            {
                mapId = manifest.Missions.FirstOrDefault(mission => mission.Id == missionId)?.MapId;
            }

            mapId ??= missionId;
        }

        var pack = _session.ImportCampaignPack(resolved, dataRoot: _dataRoot, mapId: mapId);
        var response = BaseResponse();
        response["path"] = resolved;
        response["manifest"] = SerializeCampaignManifest(pack.Manifest);
        response["map"] = BuildMapSummary(includeAscii: false);
        response["packMaps"] = pack.Maps.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();
        response["mapCount"] = pack.Maps.Count;
        response["locale"] = pack.Locale;
        response["sha256"] = pack.Sha256;
        return response;
    }

    private static string SanitizePackId(string id)
    {
        var builder = new StringBuilder(id.Length);
        foreach (var ch in id)
        {
            builder.Append(char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_');
        }

        return builder.Length == 0 ? "map" : builder.ToString();
    }
}
