"""Unwritten — Possibility: Act 0 prologue and Act I–III race arc (8 authored missions)."""
from __future__ import annotations

from typing import Any

from .common import area, obj, outcome, prop, quiet_zone


def _base(center, facing, slot=None, main=True, profile=(8, 2)):
    entry = {"center": center, "facing": facing, "main": main, "profile": profile}
    if slot is not None:
        entry["slot"] = slot
    return entry


def _u(unit_id, owner, unit_type, position, *, tag=None, order="idle", **extra):
    record = {
        "id": unit_id,
        "ownerSlot": owner,
        "unitType": unit_type,
        "position": list(position),
        "initialOrder": order,
    }
    if tag:
        record["tag"] = tag
    record.update({k: v for k, v in extra.items() if v is not None})
    return record


MISSIONS: list[dict[str, Any]] = []

# ---------------------------------------------------------------------------
# unwritten.00 — The Margin Between (Act 0 prologue, no economy)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.00",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT 0 - BEFORE THE SUMMONS",
        "order": 0,
        "title": "The Margin Between",
        "subtitle": "Half-sketched Margin village — Erasure Drafts",
        "briefing": (
            "Quill discovers a possible village the Redactor's automated Erasure Drafts have marked redundant. "
            "Hold the collapsing margin with Skirmishers and Echoes while the Draughtsman pins the village frame and reaches the real morning."
        ),
        "storyRecap": "Possibility needs someone to choose it.",
        "levelKind": "prologue",
        "enemyRace": "unwritten",
        "width": 28,
        "height": 18,
        "biome": "thin_margin",
        "seed": 4000,
        "topology": "drowned_delta",
        "topology_params": {
            "ponds": [
                (6.5, 4.4, 2.0, 1.2),
                (21.8, 4.2, 2.4, 1.3),
                (5.8, 14.2, 2.1, 1.2),
                (22.2, 14.0, 2.2, 1.2),
            ]
        },
        "economy": False,
        "bases": [],
        "mapName": "The Margin Between",
        "mapDescription": "Act 0 prologue — a possible village drawn in the thin Margin.",
        "startingResources": {"loam": 0, "lumen": 0},
        "startingForces": {
            "player": ["unwritten.skirmisher", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.draughtsman"],
            "enemy": ["unwritten.eraser", "unwritten.marginal"],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": False,
        "parTicks": 3200,
        "mid_tick": 560,
        "late_tick": 1500,
        "heroTag": "quill_anchor",
        "primaryAreaId": "village_frame",
        "areas": [
            area("village_frame", "Village Frame", (18.4, 9.2), 2.6, "#8fe6ff"),
            area("real_morning", "Real Morning", (22.2, 11.4), 2.2, "#f5e06b"),
            area("margin_edge", "Margin Edge", (13.6, 7.0), 2.2, "#9d7cff"),
        ],
        "props": [
            prop("margin_village_frame", "memory_monolith", (18.4, 9.2), tag="village_frame_prop", label="Possible Village Frame", scale=1.5, glow="#8fe6ff"),
            prop("margin_erasure_mark", "quiet_scar", (13.8, 7.0), tag="erasure_mark", label="Redactor Erasure Mark", scale=1.2, glow="#9d7cff"),
            prop("margin_morning_door", "shrine", (22.2, 11.4), tag="morning_door", label="Door to One Real Morning", scale=1.1, glow="#f5e06b"),
        ],
        "quietZones": [
            quiet_zone("margin_fade", "Margin Fade", (18.2, 9.4), 3.0, effect="slow_and_mute", severity=0.34, expand_per_tick=0.0017, max_radius=5.4, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_00", 0, "unwritten.skirmisher", (5.4, 8.8), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_00", 0, "unwritten.draughtsman", (5.8, 10.2), tag="draughtsman", displayName="the Draughtsman", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0, hpMultiplier=0.8),
            _u("line_a", 0, "unwritten.skirmisher", (4.8, 9.8), tag="skirmish_line", displayName="Skirmisher Line", facingDeg=0),
            _u("line_b", 0, "unwritten.skirmisher", (4.6, 8.2), tag="skirmish_line", displayName="Skirmisher Line", facingDeg=0),
            _u("crew_a", 0, "unwritten.draughtsman", (6.2, 9.0), tag="sketch_crews", displayName="Draughtsman Crew", facingDeg=0),
            _u("echo_a", 0, "unwritten.skirmisher", (7.2, 8.4), tag="margin_echoes", displayName="Margin Echo", storyRole="guest", facingDeg=0),
            _u("echo_b", 0, "unwritten.skirmisher", (7.2, 10.8), tag="margin_echoes", displayName="Margin Echo", storyRole="guest", facingDeg=0),
            _u("draft_a", 1, "unwritten.eraser", (15.4, 9.8), tag="erasure_drafts", displayName="Erasure Draft", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.85),
            _u("draft_b", 1, "unwritten.eraser", (16.0, 7.4), tag="erasure_drafts", displayName="Erasure Draft", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.85),
            _u("marker_a", 1, "unwritten.skirmisher", (14.2, 11.4), tag="redactor_markers", displayName="Redactor's Marker", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180),
            _u("marker_b", 1, "unwritten.skirmisher", (17.2, 12.8), tag="redactor_markers", displayName="Redactor's Marker", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180),
            _u("redundant_far", 1, "unwritten.marginal", (25.4, 15.4), tag="quiet_reserve", displayName="Redundant Draft", storyRole="quiet_anomaly", invulnerable=True, initialOrder="hold", facingDeg=180),
        ],
        "objectives": [
            obj("pin_frame", "Pin the 3 village frame points", "custom_counter", True, targetCount=3, variableName="frame_pins", counterLabel="Frame Pins Set", areaId="village_frame", showProgressBar=True),
            obj("reach_morning", "Bring Quill to the real morning", "reach_area", True, targetTag="quill_anchor", targetCount=1, areaId="real_morning", requires=["pin_frame"]),
            obj("hold_margin_echoes", "Keep both Margin Echoes alive until the frame holds", "protect_tagged_units", False, targetTag="margin_echoes", targetCount=2),
        ],
        "counter_triggers": [
            {"id_prefix": "margin_frame_pin", "name": "Village frame point pinned", "objectiveId": "pin_frame", "areaId": "village_frame", "ticks": [0, 280, 560], "delta": 1}
        ],
        "triggers_extra": [
            {
                "id": "margin_erasure_surge",
                "name": "The Redactor's drafts rush the frame",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 320},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "village_frame", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.eraser", "count": 1, "targetPosition": [15.2, 10.6], "tag": "erasure_surge", "storyRole": "quiet_anomaly"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "village_frame"},
                ],
            }
        ],
        "lines": {
            "intro": [
                ("Quill", "There is a village here, half-sketched and breathing. The Redactor marked it redundant."),
                ("the Draughtsman", "Possibility needs someone to choose it. Pin the frame and it will have one real morning."),
                ("the Redactor", "Redundant drafts consume Margin. Do not confuse a sketch with a life."),
            ],
            "escalation": [
                ("Skirmisher Line", "Erasure Drafts are cutting the margin edges! Hold them off the frame!"),
                ("Draughtsman Crew", "Frame pins are holding. We can finish this village if the sketches stay open."),
                ("Quill", "They are real enough to bleed when the Drafts cut them. That is enough for me."),
            ],
            "resolution": [
                ("Quill", "The frame is pinned, and the village has a morning. It is small and it is real."),
                ("the Draughtsman", "Every future starts as a draft someone refuses to erase."),
            ],
            "region": [
                ("Quill", "The village frame is open. I can see doorways that were not there a moment ago."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_00_bark_frame",
                "eventKind": "objective_halfway",
                "speaker": "Draughtsman Crew",
                "flipbook": "units_unwritten_draughtsman",
                "text": "Half the frame is pinned! Keep the Erasure Drafts off the sketch crews!",
            },
            {
                "id": "unwritten_00_bark_quill",
                "eventKind": "hero_low_hp",
                "speaker": "Skirmisher Line",
                "flipbook": "units_unwritten_skirmisher",
                "text": "Quill is fading at the edge! Hold the margin around our scout!",
            },
            {
                "id": "unwritten_00_bark_margin",
                "eventKind": "quiet_surge",
                "speaker": "the Draughtsman",
                "flipbook": "buildings_unwritten_drafting_hall",
                "text": "The Margin is thinning fast. Anchor on the frame before the village slips!",
            },
        ],
        "outcomes": [
            outcome(
                "village_anchored",
                "The Village Anchored",
                "Three frame pins hold, Quill reaches the real morning, and both Echoes survive.",
                ["pin_frame", "reach_morning", "hold_margin_echoes"],
                "unwritten.01",
                {"unwritten.village_anchored": 2},
            ),
            outcome(
                "village_sketched",
                "A Morning Chosen",
                "The village frame holds and one real morning dawns, though the Margin paid a price.",
                [],
                "unwritten.01",
                {"unwritten.village_anchored": 1},
            ),
        ],
        "roster": {"units": ["unwritten.draughtsman", "unwritten.skirmisher"], "buildings": [], "upgrades": [], "addons": []},
    }
)

# ---------------------------------------------------------------------------
# unwritten.01 — The First Atrocity (Platform Theta hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.01",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT I - THE SUMMONS",
        "order": 1,
        "title": "The First Atrocity",
        "subtitle": "Unwriting Platform Theta and its Earthan crew",
        "briefing": (
            "To stop a defense platform aimed at the Margin, Quill unwrites Platform Theta—and its Earthan crew with it. "
            "Draft a Drafting Hall, unwrite the Platform Theta defense, and warn the crew deck if you would carry that mercy."
        ),
        "storyRecap": "The people trying to save everyone commit the first atrocity of the war.",
        "levelKind": "base_establishment",
        "hingeEventId": "unwriting_of_platform_theta",
        "enemyRace": "earthans",
        "width": 37,
        "height": 23,
        "biome": "glass_flats",
        "seed": 4001,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((7.8, 11.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((29.2, 11.5), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "Platform Theta",
        "mapDescription": "Hinge Event: Unwriting of Platform Theta — the defense platform Quill unwrites.",
        "startingResources": {"loam": 720, "lumen": 190},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow"],
        },
        "requiresMissions": ["unwritten.00"],
        "failOnHeadquartersLoss": True,
        "parTicks": 4500,
        "mid_tick": 760,
        "late_tick": 2200,
        "heroTag": "quill_anchor",
        "primaryAreaId": "theta_platform",
        "areas": [
            area("theta_platform", "Platform Theta Core", (18.8, 11.8), 2.8, "#9d7cff"),
            area("theta_crew_deck", "Theta Crew Deck", (14.2, 8.4), 2.3, "#55d6ff"),
            area("survivor_pylon", "Survivor Pylon", (23.4, 14.2), 2.3, "#f5e06b"),
        ],
        "props": [
            prop("uw_theta_hull", "wreck", (18.8, 11.8), tag="platform_theta_hull", label="Platform Theta Hull", scale=1.8, glow="#ff9e5e"),
            prop("uw_theta_pylon", "beacon", (23.4, 14.2), tag="distress_pylon", label="Distress Pylon", scale=1.1, glow="#55d6ff"),
            prop("uw_theta_stamp", "memory_pillar", (21.2, 9.2), tag="timestamp_t_plus_04_12", label="T+04:12", scale=1.1, glow="#f5c45b"),
            prop("uw_theta_crew_deck_prop", "shrine", (14.2, 8.4), tag="theta_crew_deck_prop", label="Crew Deck", scale=1.2),
        ],
        "quietZones": [
            quiet_zone("theta_unwriting_zone", "Theta Unwriting Field", (18.6, 11.8), 3.0, effect="vision_blind", severity=0.27, expand_per_tick=0.0015, max_radius=5.2, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_01", 0, "unwritten.skirmisher", (9.6, 11.8), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_01", 0, "unwritten.draughtsman", (10.8, 10.4), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(14.2, 8.4), (23.4, 14.2)],
        "destructibles": [(12.4, 15.2), (25.0, 8.8)],
        "objectives": [
            obj("draft_first_hall", "Let a Drafting Echo finish a Drafting Hall", "produce_entity", True, buildingType="unwritten.drafting_hall", targetCount=1),
            obj("unwrite_theta_platform", "Unwrite the Platform Theta defense platform", "destroy_enemy_headquarters", True),
            obj("warn_theta_crew", "Bring Quill to the crew deck to warn them before the unwriting", "reach_area", False, targetTag="quill_anchor", targetCount=1, areaId="theta_crew_deck"),
        ],
        "triggers_extra": [
            {
                "id": "theta_crew_reaction",
                "name": "Platform Theta crew scramble to the rail",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 780},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "theta_crew_deck", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.banner_guard", "count": 2, "targetPosition": [16.6, 10.8], "tag": "theta_crew_guard", "postSpawnOrder": "attack_move", "orderTargetAreaId": "theta_crew_deck"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "They see us. They are only crew—not soldiers—and they are about to be unwritten."},
                ],
            },
            {
                "id": "theta_crossbow_volley",
                "name": "Defense turrets sweep the hull",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1650}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.repeater_crossbow", "count": 2, "targetPosition": [22.6, 12.8], "tag": "theta_turrets"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "theta_platform"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Quill", "Platform Theta is aiming at the Margin village. Its Earthan crew built a gun above a nursery."),
                ("the Draughtsman", "Then draft a Drafting Hall and unwrite the platform. Possibility has to survive the night."),
                ("the Redactor", "A clean cut is a kindness. Regret is only a draft of weakness."),
            ],
            "escalation": [
                ("Skirmisher Line", "The Drafting Echo is finishing the hall! Our Draughtsman never even had to stop mining."),
                ("Quill", "The crew deck is right under the gun. If we unwrite the platform, they go with it."),
                ("Draughtsman Crew", "Erasers are in position. Give the order and Platform Theta becomes a margin note."),
            ],
            "resolution": [
                ("Quill", "Platform Theta is gone, and its crew is gone. I did that. It is the first atrocity of the war."),
                ("the Draughtsman", "We kept every future open except theirs. Never call this a clean page."),
            ],
            "region": [
                ("Quill", "Platform Theta's core is in reach. I can hear the crew breathing under the gun."),
            ],
            "conditional": [
                ("unwritten.village_anchored", 2, "Quill", "The Margin village you anchored is alive because this platform is about to vanish."),
                ("unwritten.village_anchored", 1, "Quill", "One real morning in the Margin. That is what we are buying with this."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_01_bark_hall",
                "eventKind": "first_building_built",
                "speaker": "Drafting Hall",
                "flipbook": "buildings_unwritten_drafting_hall",
                "text": "Drafting Hall complete! A tethered Echo carried the last strokes alone.",
            },
            {
                "id": "unwritten_01_bark_eraser",
                "eventKind": "first_unit_trained",
                "speaker": "Eraser Column",
                "flipbook": "units_unwritten_eraser",
                "text": "Erasers drafted and ready. Their cuts can end the platform's certainty.",
            },
            {
                "id": "unwritten_01_bark_quill",
                "eventKind": "hero_low_hp",
                "speaker": "Skirmisher Line",
                "flipbook": "units_unwritten_skirmisher",
                "text": "Quill is hurt! Keep the crew deck clear until our scout is safe!",
            },
        ],
        "outcomes": [
            outcome(
                "theta_warned",
                "Theta Warned",
                "A Drafting Hall rises, Platform Theta is unwritten, and Quill reaches the crew deck first.",
                ["draft_first_hall", "unwrite_theta_platform", "warn_theta_crew"],
                "unwritten.02",
                {"unwritten.theta_survivors_warned": 1},
            ),
            outcome(
                "theta_unwritten",
                "Platform Theta Unwritten",
                "The platform is unwritten, and its crew is erased with the certainty that aimed it.",
                [],
                "unwritten.02",
                {"unwritten.theta_survivors_warned": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.02 — Open Sea Hold
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.02",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT I - THE SUMMONS",
        "order": 2,
        "title": "Open Sea Hold",
        "subtitle": "Defend a possibility without becoming a wall",
        "briefing": (
            "The Choir and other powers move to claim the Margin while the Unwritten reel from Platform Theta. "
            "Hold the Open Sea redoubt through the claim, keep the redoubt anchored, and secure the margin shoal."
        ),
        "storyRecap": "Can a possibility be defended without turning into a wall?",
        "levelKind": "defense_capture",
        "enemyRace": "choir",
        "width": 39,
        "height": 23,
        "biome": "thin_margin",
        "seed": 4002,
        "topology": "drowned_delta",
        "economy": True,
        "bases": [
            _base((8.0, 11.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((31.0, 11.5), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "Open Sea Hold",
        "mapDescription": "The Open Sea redoubt — a patchwork margin defended under Choir claim.",
        "startingResources": {"loam": 880, "lumen": 280},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal"],
            "enemy": ["choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.quillback"],
        },
        "requiresMissions": ["unwritten.01"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5300,
        "mid_tick": 850,
        "late_tick": 2400,
        "heroTag": "quill_anchor",
        "primaryAreaId": "open_sea_redoubt",
        "areas": [
            area("open_sea_redoubt", "Open Sea Redoubt", (19.8, 11.6), 2.8, "#8fe6ff"),
            area("margin_shoal", "Margin Shoal", (13.8, 8.6), 2.4, "#55d6ff"),
            area("choir_claim", "Choir Claim Line", (25.8, 13.4), 2.4, "#86e08c"),
        ],
        "props": [
            prop("open_sea_frame", "memory_monolith", (19.8, 11.6), tag="open_sea_frame", label="Open Sea Frame", scale=1.6, glow="#8fe6ff"),
            prop("open_sea_shoal", "shrine", (13.8, 8.6), tag="margin_shoal_prop", label="Margin Shoal", scale=1.2, glow="#55d6ff"),
            prop("open_sea_claim", "quiet_scar", (25.8, 13.4), tag="choir_claim_prop", label="Choir Root Claim", scale=1.3, glow="#86e08c"),
        ],
        "quietZones": [
            quiet_zone("open_sea_quiet", "Open Sea Quiet Trench", (20.0, 11.8), 3.0, effect="slow_and_mute", severity=0.26, expand_per_tick=0.0015, max_radius=5.0, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_02", 0, "unwritten.skirmisher", (9.6, 12.0), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_02", 0, "unwritten.draughtsman", (10.8, 10.6), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(13.8, 8.6), (25.8, 13.4)],
        "destructibles": [(13.8, 15.0), (27.0, 8.6)],
        "objectives": [
            obj("hold_open_sea", "Hold the Open Sea redoubt for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("anchor_redoubt", "Anchor the Open Sea Redoubt for 160 ticks", "capture", True, areaId="open_sea_redoubt", targetTicks=160, targetCount=1),
            obj("secure_margin_shoal", "Secure the Margin Shoal for 110 ticks", "capture", False, areaId="margin_shoal", targetTicks=110, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "choir_claim_wave",
                "name": "The Choir roots into the Margin claim",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 920}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.wolfpack", "count": 2, "targetPosition": [24.4, 14.2], "tag": "choir_claim_packs", "postSpawnOrder": "attack_move", "orderTargetAreaId": "open_sea_redoubt"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "They are only trying to grow. We are only trying to stay possible. Hold the redoubt."},
                ],
            },
            {
                "id": "choir_spitter_line",
                "name": "Spitters take the shoal edge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1820}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.spitter", "count": 2, "targetPosition": [24.8, 10.0], "tag": "shoal_spitters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.quillback", "count": 1, "targetPosition": [26.2, 12.2], "tag": "shoal_quillback"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Quill", "The Margin is still shaking from Platform Theta. Now the Choir comes to root their claim across it."),
                ("the Draughtsman", "A possibility can be defended without becoming a wall. Hold the redoubt and keep its frame open."),
                ("the Redactor", "You should have unwritten their claim the moment it sprouted. Sentiment is a draft error."),
            ],
            "escalation": [
                ("Marginal Scout", "Choir packs are crossing the shoal! They are growing roots through the water."),
                ("Quill", "We do not need to erase them. We only need to keep the open sea from closing over us."),
                ("Draughtsman Crew", "Redoubt frame is holding. Every anchor we set here is a choice to be real."),
            ],
            "resolution": [
                ("Quill", "The redoubt holds, and the sea is still open. No wall, just a frame people can step through."),
                ("the Draughtsman", "A defended possibility is still a possibility. Remember that."),
            ],
            "region": [
                ("Quill", "The Open Sea Redoubt is awake. I can see three tomorrows in the water."),
            ],
            "conditional": [
                ("unwritten.theta_survivors_warned", 1, "Quill", "We warned Theta's crew before the unwriting. That mercy is why I still believe in this redoubt."),
                ("unwritten.theta_survivors_warned", 0, "Quill", "We did not warn Theta's crew. I will not let this redoubt become another clean cut."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_02_bark_marginal",
                "eventKind": "first_unit_trained",
                "speaker": "Marginal Scout",
                "flipbook": "units_unwritten_marginal",
                "text": "Marginal scouts aloft. Their eyes can read the Choir line across the water.",
            },
            {
                "id": "unwritten_02_bark_redoubt",
                "eventKind": "objective_halfway",
                "speaker": "Skirmisher Line",
                "flipbook": "units_unwritten_skirmisher",
                "text": "The redoubt is half-anchored! Keep the Choir roots off the frame!",
            },
            {
                "id": "unwritten_02_bark_quill",
                "eventKind": "hero_low_hp",
                "speaker": "Eraser Column",
                "flipbook": "units_unwritten_eraser",
                "text": "Quill is fading under the roots! Cut them back before our scout disappears!",
            },
        ],
        "outcomes": [
            outcome(
                "open_sea_held",
                "The Open Sea Held",
                "The redoubt survives the Choir claim, anchors, and secures the shoal.",
                ["hold_open_sea", "anchor_redoubt", "secure_margin_shoal"],
                "unwritten.03",
                {"unwritten.open_sea_redoubt_held": 2},
            ),
            outcome(
                "open_sea_strained",
                "An Open Shore",
                "The redoubt holds and the Margin remains open, though the claim took its toll.",
                [],
                "unwritten.03",
                {"unwritten.open_sea_redoubt_held": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.03 — The Thin Places (Understory Cull hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.03",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT II - THE PRUNING",
        "order": 3,
        "title": "The Thin Places",
        "subtitle": "Stabilize the thin-place mirrors",
        "briefing": (
            "Saving a world by unwriting the Quiet's advance leaves thin places where people and objects stop being actual. "
            "Stabilize the thin-place mirrors, drive off the Mirror Guardian, and anchor the mirror ring."
        ),
        "storyRecap": "Every unwritten certainty leaves a thin place behind.",
        "levelKind": "control_boss",
        "hingeEventId": "understory_cull",
        "enemyRace": "rorgh",
        "width": 41,
        "height": 24,
        "biome": "thin_margin",
        "seed": 4003,
        "topology": "highland_terraces",
        "economy": True,
        "bases": [
            _base((8.0, 12.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((33.0, 12.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Thin Places",
        "mapDescription": "Hinge Event: The Understory Cull — thin places bleeding through culled woods.",
        "startingResources": {"loam": 930, "lumen": 300},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal", "unwritten.surveyor", "unwritten.redactor"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.visitor"],
        },
        "requiresMissions": ["unwritten.02"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5400,
        "mid_tick": 900,
        "late_tick": 2500,
        "heroTag": "quill_anchor",
        "primaryAreaId": "thin_place_mirror",
        "areas": [
            area("thin_place_mirror", "Thin-Place Mirror", (20.8, 12.2), 2.8, "#8fe6ff"),
            area("mirror_guard", "Mirror Guard Ring", (25.2, 15.4), 2.4, "#f5c45b"),
            area("culled_wood_edge", "Culled Wood Edge", (17.0, 8.6), 2.4, "#86e08c"),
        ],
        "props": [
            prop("thin_hearttree", "shrine", (20.8, 12.2), tag="hearttree_clearing", label="Hearttree Clearing", scale=1.5, glow="#86e08c"),
            prop("thin_rebel_marker", "beacon", (17.0, 8.6), tag="rebel_chorus_marker", label="Rebel Chorus Marker", scale=1.1, glow="#ff9e5e"),
            prop("thin_mirror", "memory_monolith", (20.8, 12.2), tag="thin_mirror_prop", label="Thin-Place Mirror", scale=1.6, glow="#8fe6ff"),
        ],
        "quietZones": [
            quiet_zone("thin_place_bleed", "Thin-Place Bleed", (20.6, 12.4), 3.1, effect="unhappening_dot", severity=0.23, expand_per_tick=0.0014, max_radius=5.0, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_03", 0, "unwritten.skirmisher", (9.8, 12.4), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_03", 0, "unwritten.draughtsman", (10.8, 11.0), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
            _u("boss_mirror", 1, "rorgh.visitor", (25.2, 15.4), tag="boss_mirror", displayName="The Mirror Guardian", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.3, damageMultiplier=0.85, bossPhases=[{"name": "Reflected Certainty", "healthPercentThreshold": 0.66}, {"name": "Closing Mirror", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(17.0, 8.6), (25.2, 15.4)],
        "destructibles": [(14.6, 15.6), (28.4, 9.2)],
        "objectives": [
            obj("stabilize_mirrors", "Stabilize the thin-place mirrors for 170 ticks", "capture", True, areaId="thin_place_mirror", targetTicks=170, targetCount=1),
            obj("drive_off_guardian", "Drive off the Mirror Guardian", "boss", True, unitType="rorgh.visitor", targetCount=1),
            obj("anchor_mirror_ring", "Anchor the Mirror Guard Ring for 120 ticks", "capture", False, areaId="mirror_guard", targetTicks=120, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "thin_place_echo_wave",
                "name": "Thin-place echoes bleed into the culled wood",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 900},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "thin_place_mirror", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [24.4, 13.4], "tag": "mirror_chanters", "postSpawnOrder": "attack_move", "orderTargetAreaId": "thin_place_mirror"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "The thin place is bleeding into the culled wood. Hold the mirrors before they go blank!"},
                ],
            },
            {
                "id": "culled_wood_willbearers",
                "name": "Willbearers march out of the culled wood",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1780}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [22.6, 9.2], "tag": "culled_willbearers"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "thin_place_mirror"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Quill", "We unwrote the Quiet's advance, and now places are going thin. The culled wood is bleeding into them."),
                ("the Draughtsman", "Stabilize the mirrors. A possibility that flickers out is no use to anyone."),
                ("the Redactor", "Thin places are the cost of motion. Do not sentimentalize a little unbeing."),
            ],
            "escalation": [
                ("Surveyor Line", "The Mirror Guardian is stepping through the reflections. It sees every draft we try!"),
                ("Quill", "Culled-wood echoes are crossing the mirror ring. Hold the center and keep them actual."),
                ("Draughtsman Crew", "Anchor pins are holding. We can keep this thin place thick if we stay."),
            ],
            "resolution": [
                ("Quill", "The mirrors are stable. The thin place still whispers, but nobody fades while we hold the ring."),
                ("the Draughtsman", "Possibility has a right to exist, even when holding it open hurts."),
            ],
            "region": [
                ("Quill", "The thin-place mirror is right here. I can see versions of us that never left the Margin."),
            ],
            "conditional": [
                ("unwritten.open_sea_redoubt_held", 2, "the Draughtsman", "The Open Sea redoubt taught us to hold a frame. This thin place needs that same discipline."),
                ("unwritten.open_sea_redoubt_held", 1, "the Draughtsman", "The redoubt stood long enough to prove a possibility can be defended."),
                ("unwritten.theta_survivors_warned", 1, "Quill", "We warned Theta before. Here we warn the thin place before we anchor it."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_03_bark_cathedral",
                "eventKind": "first_building_built",
                "speaker": "Scriptorium Echo",
                "flipbook": "buildings_unwritten_cathedral",
                "text": "Cathedral raised. Insight now condenses into Actualize and Revision.",
            },
            {
                "id": "unwritten_03_bark_surveyor",
                "eventKind": "first_unit_trained",
                "speaker": "Marginal Scout",
                "flipbook": "units_unwritten_surveyor",
                "text": "Surveyors aloft. Their Insight can read the thin-place seams before they tear.",
            },
            {
                "id": "unwritten_03_bark_mirror",
                "eventKind": "boss_spotted",
                "speaker": "Eraser Column",
                "flipbook": "units_unwritten_redactor",
                "text": "The Mirror Guardian is in the ring! Its reflection is cutting our anchors!",
            },
        ],
        "outcomes": [
            outcome(
                "mirrors_stabilized",
                "Mirrors Stabilized",
                "The thin-place mirrors hold, the Guardian retreats, and the mirror ring is anchored.",
                ["stabilize_mirrors", "drive_off_guardian", "anchor_mirror_ring"],
                "unwritten.04",
                {"unwritten.mirrors_stabilized": 1},
            ),
            outcome(
                "mirrors_held",
                "Thin Places Held",
                "The mirrors hold a little longer, though the ring is thinner than before.",
                [],
                "unwritten.04",
                {"unwritten.mirrors_stabilized": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.04 — The Redactor's Draft (Forced Welcomes hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.04",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT II - THE PRUNING",
        "order": 4,
        "title": "The Redactor's Draft",
        "subtitle": "Save actual people or let the knife cut both ways",
        "briefing": (
            "The Redactor argues they should unwrite the other races' certainties; Quill argues that would make them the Curator. "
            "Break the Earthan anchor-spire, secure the draft table, and save the actual people sheltering beside it."
        ),
        "storyRecap": "Treating actual people as drafts is how a possibility becomes an eraser.",
        "levelKind": "branching_holdout",
        "hingeEventId": "forced_welcomes",
        "enemyRace": "earthans",
        "width": 43,
        "height": 25,
        "biome": "thin_margin",
        "seed": 4004,
        "topology": "horizontal_fords",
        "topology_params": {"offset_y": 0, "bridge_cols": [18, 26]},
        "economy": True,
        "bases": [
            _base((8.2, 6.8), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((34.8, 18.2), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Redactor's Draft",
        "mapDescription": "Hinge Event: Forced Welcomes — the Redactor cites the Overchorus and drafts a clean cut.",
        "startingResources": {"loam": 980, "lumen": 320},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal", "unwritten.surveyor", "unwritten.redactor", "unwritten.revisionist"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.repeater_crossbow", "earthans.firecart"],
        },
        "requiresMissions": ["unwritten.03"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5500,
        "mid_tick": 920,
        "late_tick": 2600,
        "heroTag": "quill_anchor",
        "primaryAreaId": "draft_table",
        "areas": [
            area("draft_table", "Draft Table", (21.4, 14.4), 2.8, "#8fe6ff"),
            area("actual_people_shelter", "Actual-People Shelter", (17.8, 15.2), 2.4, "#f5e06b"),
            area("anchor_spire_edge", "Anchor-Spire Edge", (30.4, 9.6), 2.5, "#ff9e5e"),
        ],
        "props": [
            prop("uw_04_relay_spire", "beacon", (30.4, 9.6), tag="chorus_relay_spire", label="Chorus Relay Spire", scale=1.5, glow="#f5c45b"),
            prop("uw_04_holdout", "shrine", (21.4, 14.4), tag="holdout_sanctuary", label="Earthan Holdout Sanctuary", scale=1.4, glow="#55d6ff"),
            prop("uw_04_draft_table", "memory_pillar", (21.4, 14.4), tag="draft_table_prop", label="The Redactor's Draft Table", scale=1.5, glow="#8fe6ff"),
        ],
        "quietZones": [
            quiet_zone("redactor_quiet", "Redactor Margin Cut", (21.4, 14.6), 2.9, effect="vision_blind", severity=0.24, expand_per_tick=0.0013, max_radius=4.8, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_04", 0, "unwritten.skirmisher", (10.0, 6.8), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_04", 0, "unwritten.draughtsman", (11.2, 7.8), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
            _u("actual_a", 0, "unwritten.draughtsman", (9.0, 8.2), tag="actual_people", displayName="Actual Person", storyRole="guest", facingDeg=0),
            _u("actual_b", 0, "unwritten.draughtsman", (8.4, 6.8), tag="actual_people", displayName="Actual Person", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(17.8, 15.2), (30.4, 9.6)],
        "destructibles": [(15.0, 11.6), (27.4, 16.4)],
        "objectives": [
            obj("break_earthan_anchor_spire", "Break the Earthan anchor-spire", "destroy_enemy_headquarters", True),
            obj("secure_draft_table", "Secure the Draft Table for 120 ticks", "capture", True, areaId="draft_table", targetTicks=120, targetCount=1),
            obj("save_actual_people", "Keep both Actual People alive beside the Draft Table", "protect_tagged_units", False, targetTag="actual_people", targetCount=2),
        ],
        "triggers_extra": [
            {
                "id": "earth_spire_wave",
                "name": "Earthan anchor-spire guards deploy",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 900},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "draft_table", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.repeater_crossbow", "count": 2, "targetPosition": [25.6, 13.4], "tag": "spire_guard", "postSpawnOrder": "attack_move", "orderTargetAreaId": "draft_table"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "If we unwrite their certainties, we become the Curator. Hold the table, save the people!"},
                ],
            },
            {
                "id": "firecart_cut",
                "name": "Firecarts shell the shelter edge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1800}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.firecart", "count": 2, "targetPosition": [26.0, 16.8], "tag": "shelter_shells"},
                    {"kind": "spawn_vfx_cue", "state": "burst", "targetAreaId": "actual_people_shelter"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Redactor", "A surgeon does not apologize for the cut. The future needs room, and certainties are crowding it."),
                ("Quill", "If we unwrite their certainties, we become the Curator. We do not get to treat actual people as drafts."),
                ("the Draughtsman", "Then hold the Draft Table and keep those two people alive. Let us prove a page can stay open without burning."),
            ],
            "escalation": [
                ("Skirmisher Line", "Earthan guards on the table approach! They are treating our margin as an infection."),
                ("the Redactor", "The Overchorus forced their Welcomes, and the Earthans built anchor-spires. Everyone else is already cutting. Why not us?"),
                ("Quill", "Because we know what the cut costs. That is the only difference that matters."),
            ],
            "resolution": [
                ("Quill", "The table is ours, and the people are still breathing. The Redactor's draft can stay uncommitted."),
                ("the Draughtsman", "Keeping every option open is not the same as saving anyone. Today we chose to save someone."),
            ],
            "region": [
                ("Quill", "The Draft Table is open. I can see the Redactor's clean cut already half-drawn across it."),
            ],
            "conditional": [
                ("unwritten.mirrors_stabilized", 1, "Quill", "The thin-place mirrors are stable. People will not flicker out while we hold this table."),
                ("unwritten.theta_survivors_warned", 0, "Quill", "I unwrote Theta without warning them. I will not erase these two as if they were margin notes."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_04_bark_observatory",
                "eventKind": "first_building_built",
                "speaker": "Drafting Hall",
                "flipbook": "buildings_unwritten_observatory",
                "text": "Observatory raised. Insight now flows faster and our Advances carry less Debt.",
            },
            {
                "id": "unwritten_04_bark_revisionist",
                "eventKind": "first_unit_trained",
                "speaker": "Eraser Column",
                "flipbook": "units_unwritten_revisionist",
                "text": "Revisionists drafted. Their range can rewrite an Earthan anchor-spire from safety.",
            },
            {
                "id": "unwritten_04_bark_quill",
                "eventKind": "hero_low_hp",
                "speaker": "Skirmisher Line",
                "flipbook": "units_unwritten_skirmisher",
                "text": "Quill is hit! Keep the shelter clear so the actual people can breathe!",
            },
        ],
        "outcomes": [
            outcome(
                "quill_path",
                "Quill's Margin",
                "The anchor-spire falls, the Draft Table holds, and the actual people survive.",
                ["break_earthan_anchor_spire", "secure_draft_table", "save_actual_people"],
                "unwritten.05a",
                {"unwritten.actual_people_saved": 1},
            ),
            outcome(
                "redactor_path",
                "The Redactor's Draft",
                "Certainties are unwritten; the knife cuts both ways.",
                [],
                "unwritten.05b",
                {"unwritten.actual_people_saved": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.05a — The Quill's Argument
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.05a",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT II - THE PRUNING",
        "order": 5,
        "title": "The Quill's Argument",
        "subtitle": "Quill branch — actual lives matter",
        "briefing": (
            "The future stays open without becoming an eraser. "
            "Escort the Unwritten delegation through the collapsing margin, hold the frame for 2500 ticks, and anchor the delegation camp."
        ),
        "storyRecap": "Keeping every option open is not the same as saving anyone.",
        "levelKind": "escort_defense",
        "enemyRace": "choir",
        "width": 45,
        "height": 26,
        "biome": "thin_margin",
        "seed": 4005,
        "topology": "river_crossing",
        "topology_params": {"offset_x": -1, "width": 4, "bridge_rows": [9, 18]},
        "economy": True,
        "bases": [
            _base((8.5, 13.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((36.5, 13.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "Quill's Crossing",
        "mapDescription": "Quill branch — the Unwritten delegation crosses a collapsing margin under Choir scrutiny.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal", "unwritten.revisionist", "unwritten.skyfold", "unwritten.palewing"],
            "enemy": ["choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.quillback"],
        },
        "requiresMissions": ["unwritten.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5700,
        "mid_tick": 1000,
        "late_tick": 2800,
        "heroTag": "quill_anchor",
        "primaryAreaId": "quill_crossing",
        "areas": [
            area("quill_crossing", "Quill's Crossing", (22.4, 13.2), 2.8, "#8fe6ff"),
            area("delegation_camp", "Delegation Camp", (17.6, 11.8), 2.4, "#f5e06b"),
            area("collapsing_margin", "Collapsing Margin", (29.4, 14.4), 2.4, "#9d7cff"),
        ],
        "props": [
            prop("quill_crossing_frame", "memory_monolith", (22.4, 13.2), tag="quill_crossing_frame", label="Quill's Crossing Frame", scale=1.5, glow="#8fe6ff"),
            prop("quill_delegation_camp", "shrine", (17.6, 11.8), tag="delegation_camp_prop", label="Delegation Camp", scale=1.2, glow="#f5e06b"),
            prop("quill_margin_scar", "quiet_scar", (29.4, 14.4), tag="collapsing_margin_prop", label="Collapsing Margin", scale=1.3, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("collapsing_margin_quiet", "Collapsing Margin Field", (29.0, 14.4), 2.8, effect="slow_and_mute", severity=0.26, expand_per_tick=0.0015, max_radius=5.0, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_05a", 0, "unwritten.skirmisher", (10.0, 13.4), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_05a", 0, "unwritten.draughtsman", (11.2, 12.0), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
            _u("delegation_lead", 0, "unwritten.surveyor", (9.4, 11.6), tag="delegation_lead", displayName="Delegation Lead", storyRole="escort", facingDeg=0),
        ],
        "watchtowers": [(17.6, 11.8), (29.4, 14.4)],
        "destructibles": [(15.0, 16.4), (27.6, 9.6)],
        "objectives": [
            obj("escort_delegation", "Escort the Unwritten delegation to Quill's Crossing", "escort", True, unitType="unwritten.surveyor", targetTag="delegation_lead", targetCount=1, areaId="quill_crossing", failOnLoss=False),
            obj("hold_crossing", "Hold Quill's Crossing open for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("anchor_delegation_camp", "Anchor the Delegation Camp for 120 ticks after the delegation arrives", "capture", False, areaId="delegation_camp", targetTicks=120, targetCount=1, requires=["escort_delegation"]),
        ],
        "triggers_extra": [
            {
                "id": "choir_scrutiny_wave",
                "name": "Choir packs test the delegation crossing",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 960}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.wolfpack", "count": 2, "targetPosition": [28.4, 15.2], "tag": "choir_scrutiny", "postSpawnOrder": "attack_move", "orderTargetAreaId": "quill_crossing"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "They are alive in a way the Margin never was. Hold the crossing for them."},
                ],
            },
            {
                "id": "choir_spore_line",
                "name": "Choir spitters take the far bank",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1880}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.spitter", "count": 2, "targetPosition": [28.6, 10.8], "tag": "choir_spitters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.quillback", "count": 1, "targetPosition": [30.0, 13.0], "tag": "choir_quillback"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Quill", "Keeping every option open is not the same as saving anyone. The delegation needs to cross while the Margin still holds."),
                ("the Draughtsman", "Then let us commit to this crossing, together, and keep the frame open for them."),
                ("Skirmisher Line", "Choir packs are moving along the far bank. They see the delegation as an edit to prune."),
            ],
            "escalation": [
                ("Marginal Scout", "Choir spitters on the far bank! Their acid is eating the crossing frame!"),
                ("Quill", "The delegation must reach Quill's Crossing. Do not let the Margin fold behind them."),
                ("the Draughtsman", "Frame pins are holding. Every step they take is a choice for actual life."),
            ],
            "resolution": [
                ("Quill", "The crossing is ours. The delegation is through, and they are real in the same today."),
                ("the Draughtsman", "The Margin held because someone chose to stand on it."),
            ],
            "region": [
                ("Quill", "Quill's Crossing is in sight. I can see the delegation's footsteps becoming real."),
            ],
            "conditional": [
                ("unwritten.actual_people_saved", 1, "Quill", "You saved the actual people at the Draft Table. That is why this delegation trusts us."),
                ("unwritten.mirrors_stabilized", 1, "the Draughtsman", "The thin-place mirrors held. This crossing will not flicker out beneath their feet."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_05a_bark_skyfold",
                "eventKind": "first_unit_trained",
                "speaker": "Draughtsman Crew",
                "flipbook": "units_unwritten_skyfold",
                "text": "Skyfold ready. It can carry the delegation over a collapsing margin in one lift.",
            },
            {
                "id": "unwritten_05a_bark_palewing",
                "eventKind": "first_unit_trained",
                "speaker": "Marginal Scout",
                "flipbook": "units_unwritten_palewing",
                "text": "Palewings launched. Their guns can keep the Choir spitters off the crossing.",
            },
            {
                "id": "unwritten_05a_bark_quill",
                "eventKind": "hero_low_hp",
                "speaker": "Skirmisher Line",
                "flipbook": "units_unwritten_skirmisher",
                "text": "Quill is fading! Keep the Choir off the delegation lead!",
            },
        ],
        "outcomes": [
            outcome(
                "quill_complete",
                "The Margin Held",
                "The delegation reaches the crossing, it holds, and the camp is anchored.",
                ["escort_delegation", "hold_crossing", "anchor_delegation_camp"],
                "unwritten.05a2",
                {"unwritten.quill_argument_held": 2},
            ),
            outcome(
                "quill_strained",
                "An Open Crossing",
                "The Unwritten commit to actual lives, though the crossing took its toll.",
                [],
                "unwritten.05a2",
                {"unwritten.quill_argument_held": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.05b — The Redactor's Knife
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.05b",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT II - THE PRUNING",
        "order": 6,
        "title": "The Redactor's Knife",
        "subtitle": "Redactor branch — the thin places spread",
        "briefing": (
            "Certainties are cut and the thin places spread. "
            "Unwrite the Earthan anchor-spires, hold the blank page, and silence the Anchor-Spire Dragon Cannon."
        ),
        "storyRecap": "A clean cut leaves a margin that no one can stand on.",
        "levelKind": "assault_capture",
        "enemyRace": "earthans",
        "width": 47,
        "height": 27,
        "biome": "glass_flats",
        "seed": 4006,
        "topology": "two_rivers",
        "topology_params": {"offset1": 1, "offset2": -1, "bridge_row1": 11, "bridge_row2": 19},
        "economy": True,
        "bases": [
            _base((8.8, 13.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((38.2, 13.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "Redactor's Cut",
        "mapDescription": "Redactor branch — certainty-engines and anchor-spires under the knife.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal", "unwritten.surveyor", "unwritten.redactor", "unwritten.revisionist", "unwritten.draft_golem"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.repeater_crossbow", "earthans.firecart"],
        },
        "requiresMissions": ["unwritten.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6100,
        "mid_tick": 1020,
        "late_tick": 3100,
        "heroTag": "quill_anchor",
        "primaryAreaId": "blank_page",
        "areas": [
            area("certainty_engine", "Certainty Engine", (23.4, 13.8), 2.9, "#ff8f6b"),
            area("blank_page", "The Blank Page", (21.6, 18.4), 2.4, "#8fe6ff"),
            area("anchor_spire_edge", "Anchor-Spire Edge", (31.6, 10.6), 2.5, "#f5c45b"),
        ],
        "props": [
            prop("uw_05b_engine", "wreck", (23.4, 13.8), tag="certainty_engine_prop", label="Earthan Certainty Engine", scale=1.6, glow="#ff9e5e"),
            prop("uw_05b_page", "memory_monolith", (21.6, 18.4), tag="blank_page_prop", label="The Blank Page", scale=1.5, glow="#8fe6ff"),
            prop("uw_05b_spire", "beacon", (31.6, 10.6), tag="anchor_spire_prop", label="Anchor-Spire", scale=1.4, glow="#f5c45b"),
        ],
        "quietZones": [
            quiet_zone("blank_page_quiet", "Blank Page Quiet Cut", (21.6, 18.4), 2.7, effect="unhappening_dot", severity=0.24, expand_per_tick=0.0014, max_radius=4.8, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_05b", 0, "unwritten.skirmisher", (10.4, 13.8), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_05b", 0, "unwritten.draughtsman", (11.6, 12.4), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
            _u("boss_anchor_cannon", 1, "earthans.dragon_cannon", (31.6, 10.6), tag="boss_cannon", displayName="Anchor-Spire Dragon Cannon", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.15, damageMultiplier=0.85, bossPhases=[{"name": "Certainty Barrage", "healthPercentThreshold": 0.66}, {"name": "Last Anchor", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(21.6, 18.4), (31.6, 10.6)],
        "destructibles": [(17.8, 16.8), (30.0, 15.4)],
        "objectives": [
            obj("unwrite_earthan_supports", "Unwrite every Earthan forward structure", "destroy_all_enemy_buildings", True),
            obj("hold_blank_page", "Hold the Blank Page for 140 ticks", "capture", True, areaId="blank_page", targetTicks=140, targetCount=1),
            obj("unwrite_anchor_spire", "Unwrite the Anchor-Spire Dragon Cannon", "boss", False, unitType="earthans.dragon_cannon", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "earth_anchor_wave",
                "name": "Earthan anchor-guards contest the blank page",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1040},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "blank_page", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.banner_guard", "count": 2, "targetPosition": [24.6, 16.2], "tag": "anchor_guards", "postSpawnOrder": "attack_move", "orderTargetAreaId": "blank_page"},
                    {"kind": "show_dialogue", "speaker": "the Redactor", "text": "A clean cut is a kindness. Hold the page while we finish the paragraph."},
                ],
            },
            {
                "id": "anchor_cannon_barrage",
                "name": "The Anchor-Spire cannon fires",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2150}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.firecart", "count": 2, "targetPosition": [30.0, 12.4], "tag": "spire_firecarts"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "certainty_engine"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Redactor", "A surgeon does not apologize for the cut. The future needs room."),
                ("Quill", "What did we just make unactual? Look at the margin—the page is already blank."),
                ("the Draughtsman", "If we cut every certainty, we leave a Margin no one can stand in. Hold the page anyway."),
            ],
            "escalation": [
                ("Eraser Column", "Earthan anchor-guards on the blank page! They are trying to redraw the old lines!"),
                ("Quill", "The thin places are spreading through the supports. They are not clean; they are holes."),
                ("the Redactor", "Holes are only room we have not learned to use. Finish the draft."),
            ],
            "resolution": [
                ("the Redactor", "The certainties are cut, and the thin places spread. The future has room."),
                ("Quill", "We made a world unactual and called it a draft. I hope the Margin forgives us."),
            ],
            "region": [
                ("Quill", "The Blank Page is open. It is not empty; it is everything we erased."),
            ],
            "conditional": [
                ("unwritten.actual_people_saved", 0, "Quill", "We let the knife cut both ways at the Draft Table. Look how wide the margin grows."),
                ("unwritten.mirrors_stabilized", 1, "the Draughtsman", "We stabilized the mirrors once. Now we are cutting new ones; remember the cost."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_05b_bark_golem",
                "eventKind": "first_unit_trained",
                "speaker": "Draughtsman Crew",
                "flipbook": "units_unwritten_draft_golem",
                "text": "Draft Golem stamped out. It can hold an Earthan anchor line by itself.",
            },
            {
                "id": "unwritten_05b_bark_spire",
                "eventKind": "first_building_built",
                "speaker": "Scriptorium Echo",
                "flipbook": "buildings_unwritten_margin_spire",
                "text": "Margin Spire raised. Its frame can expand across the certainty engine.",
            },
            {
                "id": "unwritten_05b_bark_cannon",
                "eventKind": "boss_spotted",
                "speaker": "Eraser Column",
                "flipbook": "units_unwritten_redactor",
                "text": "The Anchor-Spire Cannon has our range! Unwrite it before it locks the page!",
            },
        ],
        "outcomes": [
            outcome(
                "redactor_complete",
                "The Knife's Work",
                "Every Earthan support falls, the page is held, and the Anchor-Spire cannon is unwritten.",
                ["unwrite_earthan_supports", "hold_blank_page", "unwrite_anchor_spire"],
                "unwritten.05b2",
                {"unwritten.redactor_knife_wielded": 2},
            ),
            outcome(
                "redactor_paid",
                "The Knife's Price",
                "The certainties are cut, and the thin places spread.",
                [],
                "unwritten.05b2",
                {"unwritten.redactor_knife_wielded": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.06 — The Open Sea (solo ending)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.06",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT III - THE LAST DRAFT",
        "order": 7,
        "title": "The Open Sea",
        "subtitle": "Solo ending — The Open Sea / The Open Sea's Cost",
        "briefing": (
            "The Curator's choice is unwritten and the Hearthline becomes a patchwork of coexisting timelines. "
            "Break the anchors of the old Summons, defeat the Curator's Seraph, and keep the Open Sea unclosed for 200 ticks to choose what inherits."
        ),
        "storyRecap": "No one's tomorrow was decided. Not everyone woke up in the same today.",
        "levelKind": "fortress_boss",
        "enemyRace": "rorgh",
        "width": 52,
        "height": 30,
        "biome": "thin_margin",
        "seed": 4007,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((9.5, 15.0), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((42.5, 15.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Open Sea",
        "mapDescription": "Open Sea Verge — the final Unwritten patchwork around the old Summons anchors.",
        "startingResources": {"loam": 1180, "lumen": 440},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal", "unwritten.surveyor", "unwritten.redactor", "unwritten.revisionist", "unwritten.draft_golem", "unwritten.palewing", "unwritten.treatise"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor", "rorgh.censer"],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": True,
        "parTicks": 7100,
        "mid_tick": 1300,
        "late_tick": 4000,
        "heroTag": "quill_anchor",
        "primaryAreaId": "open_sea_verge",
        "areas": [
            area("open_sea_verge", "Open Sea Verge", (26.1, 15.0), 3.1, "#8fe6ff"),
            area("patchwork_shore", "Patchwork Shore", (27.0, 18.2), 2.4, "#f5e06b"),
            area("anchor_engine", "Old Summons Anchor", (34.4, 18.6), 2.5, "#ff9e5e"),
        ],
        "props": [
            prop("open_sea_heart", "memory_monolith", (26.1, 15.0), tag="open_sea_heart_prop", label="Open Sea Heart", scale=2.0, glow="#8fe6ff"),
            prop("open_sea_shore", "shrine", (27.0, 18.2), tag="patchwork_shore_prop", label="Patchwork Shore", scale=1.4, glow="#f5e06b"),
            prop("open_sea_anchor_engine", "wreck", (34.4, 18.6), tag="anchor_engine_prop", label="Old Summons Anchor", scale=1.6, glow="#ff9e5e"),
        ],
        "quietZones": [
            quiet_zone("open_sea_quiet_06", "Open Sea Quiet Swell", (34.0, 18.2), 2.9, effect="slow_and_mute", severity=0.25, expand_per_tick=0.0014, max_radius=5.2, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_06", 0, "unwritten.skirmisher", (11.0, 15.4), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_06", 0, "unwritten.draughtsman", (12.2, 14.0), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
            _u("boss_seraph", 1, "rorgh.seraph", (34.4, 18.6), tag="boss_seraph", displayName="The Curator's Seraph", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.35, damageMultiplier=0.85, bossPhases=[{"name": "Anchor Chorus", "healthPercentThreshold": 0.66}, {"name": "Final Certainty", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(20.4, 13.6), (33.4, 17.4)],
        "destructibles": [(21.0, 20.4), (31.4, 10.8)],
        "objectives": [
            obj("break_curator_anchors", "Break the anchors of the old Summons", "destroy_enemy_headquarters", True),
            obj("defeat_seraph_guardian", "Defeat the Curator's Seraph guardian", "boss", True, unitType="rorgh.seraph", targetCount=1),
            obj("keep_open_sea_unclosed", "Keep the Open Sea unclosed for 200 ticks", "capture", False, areaId="open_sea_verge", targetTicks=200, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "anchor_guard_wave",
                "name": "Old Summons anchors release their guard",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1350}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [32.4, 17.6], "tag": "anchor_guards", "postSpawnOrder": "attack_move", "orderTargetAreaId": "open_sea_verge"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "No one's tomorrow is decided. Hold the verge until the anchors crack!"},
                ],
            },
            {
                "id": "curator_seraph_chorus",
                "name": "The Seraph calls the old certainty chord",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2650}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [33.0, 20.0], "tag": "certainty_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.censer", "count": 1, "targetPosition": [31.0, 16.4], "tag": "certainty_censer"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "open_sea_verge"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Draughtsman", "No one's tomorrow is decided. That is the sentence we have been trying to write."),
                ("Quill", "Then let us keep it open, and make sure actual people wake up in it."),
                ("the Curator", "One may pass. The rest will be remembered. I am sorry that remembering is not enough."),
            ],
            "escalation": [
                ("Surveyor Line", "The old Summons anchors are drawing certainty from the patchwork! Break them!"),
                ("Quill", "The Curator's Seraph is singing the old chord. Hold the verge and keep the sea from freezing!"),
                ("the Draughtsman", "Every timeline we saved is flickering in and out. That is the price of holding them all."),
            ],
            "resolution": [
                ("the Draughtsman", "The Curator's choice is unwritten. The Hearthline is a patchwork of coexisting tomorrows."),
                ("Quill", "No one's tomorrow was decided. Not everyone woke up in the same today."),
            ],
            "region": [
                ("Quill", "The Open Sea Verge is open. I can see a hundred versions of this shore at once."),
            ],
            "conditional": [
                ("unwritten.village_anchored", 2, "Quill", "The Margin village you anchored was the first tomorrow we chose. It is still morning there."),
                ("unwritten.theta_survivors_warned", 1, "Quill", "We warned Platform Theta before the unwriting. That mercy echoes in every timeline here."),
                ("unwritten.mirrors_stabilized", 1, "the Draughtsman", "The thin-place mirrors held. Now they carry the Open Sea instead of tearing it."),
                ("unwritten.quill_argument_held", 2, "Quill", "The delegation crossed for actual lives. Let this sea hold room for them."),
                ("unwritten.redactor_knife_wielded", 2, "the Draughtsman", "The Redactor's cut was clean. Remember that every clean cut here cost a world."),
                ("unwritten.letters_delivered", 1, "Quill", "The letters reached tomorrow and people stayed real in it. The Open Sea is wider for them."),
                ("unwritten.clean_page_turned", 1, "the Draughtsman", "The Clean Page was turned, not torn from the world. Even the Redactor left a margin."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_06_bark_treatise",
                "eventKind": "first_unit_trained",
                "speaker": "Draughtsman Crew",
                "flipbook": "units_unwritten_treatise",
                "text": "Treatise has launched. Its long guns can break the anchor chorus from range.",
            },
            {
                "id": "unwritten_06_bark_revision",
                "eventKind": "first_building_built",
                "speaker": "Scriptorium Echo",
                "flipbook": "buildings_unwritten_observatory",
                "text": "Revision Desk built. Echoes reform faster and our Drafts finish sooner.",
            },
            {
                "id": "unwritten_06_bark_seraph",
                "eventKind": "boss_spotted",
                "speaker": "Eraser Column",
                "flipbook": "units_unwritten_skirmisher",
                "text": "The Curator's Seraph is singing! Break its chord before the anchors harden!",
            },
        ],
        "outcomes": [
            outcome(
                "open_sea",
                "The Open Sea",
                "No one's tomorrow was decided. Not everyone woke up in the same today.",
                ["break_curator_anchors", "defeat_seraph_guardian", "keep_open_sea_unclosed"],
                None,
                {"unwritten.open_sea_promise": 2},
            ),
            outcome(
                "open_sea_cost",
                "The Open Sea's Cost",
                "The patchwork survives, and some people flicker in and out of the same day.",
                [],
                None,
                {"unwritten.open_sea_promise": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.05a2 — Letters to Tomorrow (Release B branch deepening, Quill path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.05a2",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT II - THE PRUNING",
        "order": 7,
        "title": "Letters to Tomorrow",
        "subtitle": "Quill branch — actuality anchors carried to thin places and expanding Quiet",
        "briefing": (
            "Quill carries actuality anchors to thin places where people flicker out of existence. "
            "Escort Quill to the Tomorrow Anchor, hold the frame against the Quiet's pull, and keep the flickering people alive."
        ),
        "storyRecap": "A letter sent to tomorrow only matters if someone is still real enough to read it.",
        "levelKind": "escort_control_network",
        "enemyRace": "unwritten",
        "width": 45,
        "height": 28,
        "biome": "thin_margin",
        "seed": 4008,
        "topology": "river_ferries",
        "topology_params": {"offset_x": -2, "width": 5, "bridge_rows": [8, 15, 22]},
        "economy": True,
        "bases": [
            _base((8.8, 14.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((36.2, 14.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "Letters to Tomorrow",
        "mapDescription": "Quill branch — actuality anchors and thin places under an expanding Quiet pull.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": [
                "unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher",
                "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal",
                "unwritten.surveyor", "unwritten.redactor", "unwritten.revisionist",
                "unwritten.skyfold", "unwritten.palewing",
            ],
            "enemy": ["unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal", "unwritten.revisionist", "unwritten.eraser"],
        },
        "requiresMissions": ["unwritten.05a"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5900,
        "mid_tick": 1020,
        "late_tick": 2900,
        "heroTag": "quill_anchor",
        "primaryAreaId": "tomorrow_anchor",
        "areas": [
            area("tomorrow_anchor", "Tomorrow Anchor", (22.6, 13.4), 2.8, "#8fe6ff"),
            area("thin_place_frame", "Thin-Place Frame", (17.6, 11.2), 2.4, "#f5e06b"),
            area("expanding_quiet", "Expanding Quiet Pull", (29.4, 16.2), 2.3, "#9d7cff"),
        ],
        "props": [
            prop("tomorrow_anchor_frame", "memory_monolith", (22.6, 13.4), tag="tomorrow_anchor_frame", label="Tomorrow Actuality Anchor", scale=1.6, glow="#8fe6ff"),
            prop("thin_place_letter", "beacon", (17.6, 11.2), tag="thin_place_letter", label="Letter to Tomorrow", scale=1.2, glow="#f5e06b"),
            prop("expanding_quiet_scar", "quiet_scar", (29.4, 16.2), tag="expanding_quiet_scar", label="Expanding Quiet Scar", scale=1.4, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("thin_place_pull", "Thin-Place Quiet Pull", (29.0, 16.0), 2.8, effect="slow_and_mute", severity=0.27, expand_per_tick=0.0017, max_radius=5.4, anchor_tag="quill_anchor"),
            quiet_zone("flickering_frame_quiet", "Flickering Frame Quiet", (17.4, 11.2), 2.2, effect="vision_blind", severity=0.2, expand_per_tick=0.0008, max_radius=3.8, anchor_tag="quill_anchor"),
        ],
        "preplacedUnits": [
            _u("quill_letters", 0, "unwritten.marginal", (10.4, 13.8), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_letters", 0, "unwritten.draughtsman", (11.6, 14.8), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
            _u("people_a", 0, "unwritten.surveyor", (10.0, 12.4), tag="flickering_people", displayName="Flickering Surveyor", storyRole="guest", facingDeg=0),
            _u("people_b", 0, "unwritten.draughtsman", (11.0, 11.6), tag="flickering_people", displayName="Flickering Draughtsman", storyRole="guest", facingDeg=0),
            _u("people_c", 0, "unwritten.skirmisher", (9.4, 15.4), tag="flickering_people", displayName="Flickering Skirmisher", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(17.6, 11.2), (29.4, 16.2)],
        "destructibles": [(15.4, 16.8), (27.4, 9.6)],
        "objectives": [
            obj("escort_quill", "Escort Quill and the actuality anchors to Tomorrow Anchor", "escort", True, unitType="unwritten.marginal", targetTag="quill_anchor", targetCount=1, areaId="tomorrow_anchor", failOnLoss=False),
            obj("hold_tomorrow_frame", "Hold the Tomorrow Anchor frame for 150 ticks after Quill arrives", "capture", True, areaId="tomorrow_anchor", targetTicks=150, targetCount=1, requires=["escort_quill"]),
            obj("protect_actual_people", "Keep all three flickering people alive", "protect_tagged_units", False, targetTag="flickering_people", targetCount=3),
        ],
        "triggers_extra": [
            {
                "id": "thin_place_surge",
                "name": "Thin-place erasure constructs test the frame",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.skirmisher", "count": 2, "targetAreaId": "thin_place_frame", "tag": "thin_place_raiders", "postSpawnOrder": "attack_move", "orderTargetAreaId": "tomorrow_anchor"},
                    {"kind": "show_dialogue", "speaker": "Quill", "text": "They are not soldiers. They are what the Quiet sends when it wants a place to stop existing."},
                ],
            },
            {
                "id": "quiet_pull_expands",
                "name": "The Quiet pull widens across the thin place",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1450}],
                "tasks": [
                    {"kind": "set_quiet_zone", "targetId": "thin_place_pull", "state": "expand", "intensity": 0.35},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "expanding_quiet"},
                ],
            },
            {
                "id": "expanding_quiet_wave",
                "name": "Erasure constructs pour from the expanding Quiet",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1950}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.eraser", "count": 2, "targetAreaId": "expanding_quiet", "tag": "expanding_erasers"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.revisionist", "count": 1, "targetAreaId": "thin_place_frame", "tag": "thin_place_revisor"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Quill", "These anchors carry a letter to tomorrow. If we deliver them, the people at the thin place stay real today."),
                ("the Draughtsman", "The Quiet is pulling at every frame between here and Tomorrow Anchor. Walk the letters through before it closes."),
                ("Marginal Scout", "Actual people are flickering near the camp. Every one of them still has a name."),
            ],
            "escalation": [
                ("Surveyor Line", "Thin-place constructs on the crossing! They are not attacking the frame; they are trying to forget it!"),
                ("Quill", "The Quiet pull is widening. Keep the anchors steady and the flickering people inside our line."),
                ("the Draughtsman", "Every frame we hold is a tomorrow someone gets to wake up in. Hold it."),
            ],
            "resolution": [
                ("Quill", "The letters reached Tomorrow Anchor. The flickering people are still here, with names and mornings."),
                ("the Draughtsman", "The Quiet pulled, and the frame held. That is what actuality is: a choice that did not flicker."),
            ],
            "region": [
                ("Quill", "Tomorrow Anchor is ahead. I can hear the letters being read in a morning that has not happened yet."),
            ],
            "conditional": [
                ("unwritten.quill_argument_held", 2, "Quill", "The argument for actual lives held clean at the crossing. These letters carry that same choice."),
                ("unwritten.quill_argument_held", 1, "Quill", "The argument for actual lives held at the crossing. These letters carry that same choice."),
                ("unwritten.actual_people_saved", 1, "the Draughtsman", "You saved actual people at the Draft Table. Keep these three names from flickering away."),
                ("unwritten.mirrors_stabilized", 1, "Quill", "The thin-place mirrors are steady. Let these anchors borrow that steadiness."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_05a2_bark_skyfold",
                "eventKind": "first_unit_trained",
                "speaker": "Draughtsman Crew",
                "flipbook": "units_unwritten_skyfold",
                "text": "Skyfold lifting actuality anchors. The letters can cross a thin place in one lift.",
            },
            {
                "id": "unwritten_05a2_bark_frame",
                "eventKind": "objective_halfway",
                "speaker": "Marginal Scout",
                "flipbook": "units_unwritten_marginal",
                "text": "The Tomorrow frame is half-held. Keep the Quiet from pulling the names out of it!",
            },
            {
                "id": "unwritten_05a2_bark_quill",
                "eventKind": "hero_low_hp",
                "speaker": "Skirmisher Line",
                "flipbook": "units_unwritten_skirmisher",
                "text": "Quill is fading! Keep the erasure constructs off the actuality anchors!",
            },
        ],
        "outcomes": [
            outcome(
                "letters_delivered",
                "Letters to Tomorrow",
                "Quill reaches Tomorrow Anchor, the frame holds, and all three flickering people remain real.",
                ["escort_quill", "hold_tomorrow_frame", "protect_actual_people"],
                "unwritten.06",
                {"unwritten.letters_delivered": 2},
            ),
            outcome(
                "letters_posted",
                "The Letters Arrive",
                "The anchors reach Tomorrow Anchor and the frame holds against the Quiet pull.",
                [],
                "unwritten.06",
                {"unwritten.letters_delivered": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# unwritten.05b2 — The Clean Page (Release B branch deepening, Redactor path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "unwritten.05b2",
        "group": "unwritten",
        "race": "unwritten",
        "act": "ACT II - THE PRUNING",
        "order": 9,
        "title": "The Clean Page",
        "subtitle": "Redactor branch — split strike on a Curator anchor-engine",
        "briefing": (
            "The Redactor's campaign reaches a Curator anchor-engine. Split the team to unwrite its certainties before the page turns blank. "
            "Destroy the Curator anchor-engine, hold the Clean Page frame for 140 ticks, and secure the Margin Archive before the page closes."
        ),
        "storyRecap": "A clean page is not empty; it is the shape of everything the knife chose to forget.",
        "levelKind": "split_heist",
        "enemyRace": "earthans",
        "width": 47,
        "height": 29,
        "biome": "glass_flats",
        "seed": 4009,
        "topology": "canyon_ridges",
        "topology_params": {"offset1": 0, "offset2": 0},
        "economy": True,
        "bases": [
            _base((8.8, 14.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((38.2, 14.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Clean Page",
        "mapDescription": "Redactor branch — a split sabotage strike on the Curator anchor-engine.",
        "startingResources": {"loam": 1080, "lumen": 380},
        "startingForces": {
            "player": [
                "unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher",
                "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal",
                "unwritten.surveyor", "unwritten.redactor", "unwritten.revisionist",
                "unwritten.draft_golem", "unwritten.skyfold", "unwritten.palewing",
            ],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.repeater_crossbow", "earthans.firecart", "earthans.jade_ox"],
        },
        "requiresMissions": ["unwritten.05b"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6300,
        "mid_tick": 1080,
        "late_tick": 3200,
        "heroTag": "redactor_strike",
        "primaryAreaId": "clean_page_frame",
        "areas": [
            area("clean_page_frame", "Clean Page Frame", (25.4, 17.2), 2.8, "#8fe6ff"),
            area("anchor_engine_vault", "Curator Anchor-Engine", (23.5, 14.2), 2.5, "#ff8f6b"),
            area("margin_archive", "Margin Archive", (17.4, 14.4), 2.3, "#f5e06b"),
        ],
        "props": [
            prop("clean_page_sheet", "memory_monolith", (25.4, 17.2), tag="clean_page_sheet", label="The Clean Page", scale=1.6, glow="#8fe6ff"),
            prop("curator_anchor_engine_prop", "wreck", (23.5, 14.2), tag="curator_anchor_engine_prop", label="Curator Anchor-Engine", scale=1.5, glow="#ff8f6b"),
            prop("margin_archive_prop", "shrine", (17.4, 14.4), tag="margin_archive_prop", label="Margin Archive", scale=1.3, glow="#f5e06b"),
        ],
        "quietZones": [
            quiet_zone("clean_page_quiet", "Clean Page Quiet Cut", (25.6, 17.4), 2.8, effect="unhappening_dot", severity=0.24, expand_per_tick=0.0014, max_radius=4.8, anchor_tag="redactor_strike")
        ],
        "preplacedUnits": [
            _u("redactor_strike_unit", 0, "unwritten.redactor", (10.4, 14.8), tag="redactor_strike", displayName="the Redactor", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("quill_split_guest", 0, "unwritten.skirmisher", (11.6, 13.4), tag="quill_split_guest", displayName="Quill", storyRole="guest", facingDeg=0),
        ],
        "preplacedBuildings": [
            {"id": "curator_anchor_engine", "ownerSlot": 1, "buildingType": "earthans.signal_bastion", "position": [23.5, 14.2], "isComplete": True, "tag": "curator_anchor_engine"},
        ],
        "watchtowers": [(17.4, 14.4), (25.4, 17.2)],
        "destructibles": [(15.0, 17.2), (30.4, 10.6)],
        "objectives": [
            obj("destroy_anchor_engine", "Unwrite the Curator anchor-engine certainty core", "destroy_tagged_buildings", True, targetTag="curator_anchor_engine", targetCount=1),
            obj("hold_clean_page", "Hold the Clean Page frame for 140 ticks", "capture", True, areaId="clean_page_frame", targetTicks=140, targetCount=1),
            obj("hold_margin_archive", "Secure the Margin Archive for 105 ticks", "capture", False, areaId="margin_archive", targetTicks=105, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "anchor_engine_guard_wave",
                "name": "Earthan engine guards contest the anchor vault",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 860},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "anchor_engine_vault", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.banner_guard", "count": 2, "targetAreaId": "anchor_engine_vault", "tag": "engine_guards", "postSpawnOrder": "attack_move", "orderTargetAreaId": "clean_page_frame"},
                    {"kind": "show_dialogue", "speaker": "the Redactor", "text": "The engine is a certainty crowded into one room. Make room."},
                ],
            },
            {
                "id": "clean_page_firecart_wave",
                "name": "Earthan firecarts roll toward the Clean Page",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1760}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.firecart", "count": 2, "targetAreaId": "clean_page_frame", "tag": "page_firecarts"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "clean_page_frame"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Redactor", "The Curator keeps an anchor-engine here. Every certainty in it is a crowd around one page. We will make room."),
                ("Quill", "Room cut out of actual people is not a draft. If we unwrite this, we do it knowing the cost."),
                ("the Draughtsman", "Split the strike. Break the engine, hold the page, and keep a margin behind us."),
            ],
            "escalation": [
                ("Eraser Column", "Engine guards on the anchor vault! They are trying to redraw the certainty core!"),
                ("the Redactor", "A clean page is not emptiness; it is what remains when the knife is honest."),
                ("Quill", "The Clean Page is pulling at the margin. Hold the frame before the whole section turns blank."),
            ],
            "resolution": [
                ("the Redactor", "The anchor-engine is unwritten. The Clean Page holds, and the margin is still ours."),
                ("Quill", "We cut a certainty out of the world. Let us remember the people who were standing on it."),
            ],
            "region": [
                ("the Redactor", "The Clean Page frame is open. I can see every certainty the Curator wrote here."),
            ],
            "conditional": [
                ("unwritten.redactor_knife_wielded", 2, "the Redactor", "The knife cut clean at the anchor-spire. This engine is the next crowded paragraph."),
                ("unwritten.redactor_knife_wielded", 1, "the Redactor", "The knife cut cleanly at the anchor-spire. This engine is the next crowded paragraph."),
                ("unwritten.mirrors_stabilized", 1, "the Draughtsman", "The thin-place mirrors held before. Let this margin hold without cutting the page blank."),
                ("unwritten.theta_survivors_warned", 1, "Quill", "We warned Platform Theta before the fall. Let us be careful with what this engine kept."),
            ],
        },
        "barks": [
            {
                "id": "unwritten_05b2_bark_golem",
                "eventKind": "first_unit_trained",
                "speaker": "Draughtsman Crew",
                "flipbook": "units_unwritten_draft_golem",
                "text": "Draft Golem stamped out. It can break the Curator engine's guard line alone.",
            },
            {
                "id": "unwritten_05b2_bark_page",
                "eventKind": "objective_halfway",
                "speaker": "Eraser Column",
                "flipbook": "units_unwritten_eraser",
                "text": "The Clean Page frame is half-held. Keep the engine guards off the margin!",
            },
            {
                "id": "unwritten_05b2_bark_redactor",
                "eventKind": "hero_low_hp",
                "speaker": "Marginal Scout",
                "flipbook": "units_unwritten_redactor",
                "text": "The Redactor is hurt! Hold the anchor vault before the certainties rewrite him!",
            },
        ],
        "outcomes": [
            outcome(
                "clean_page_complete",
                "The Clean Page Turned",
                "The Curator anchor-engine is unwritten, the Clean Page frame holds, and the Margin Archive is secured.",
                ["destroy_anchor_engine", "hold_clean_page", "hold_margin_archive"],
                "unwritten.06",
                {"unwritten.clean_page_turned": 2},
            ),
            outcome(
                "clean_page_torn",
                "The Page Holds",
                "The Curator engine is unwritten and the Clean Page holds, though the margin took the cut.",
                [],
                "unwritten.06",
                {"unwritten.clean_page_turned": 1},
            ),
        ],
    }
)
