"""Choir — Succession: Act 0 prologue and Act I–III race arc (8 authored missions)."""
from __future__ import annotations

from typing import Any

from .common import area, obj, outcome, prop, quiet_zone, rect_area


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
# choir.00 — Nine Flights Home (Act 0 prologue, no economy)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.00",
        "group": "choir",
        "race": "choir",
        "act": "ACT 0 - BEFORE THE SUMMONS",
        "order": 0,
        "title": "Nine Flights Home",
        "subtitle": "First Heartgrove nursery — blighted root rot",
        "briefing": (
            "Before the Rorgh come, Quiet-blighted root rot and frenzied severed-pack stragglers threaten a sleeping nursery. "
            "Lead Sable's wolfpack and foragers across the brook to wake three dormant blooms and cleanse the stragglers."
        ),
        "storyRecap": "Succession is care, not appetite: the Understory learns to ask before it prunes.",
        "levelKind": "prologue",
        "enemyRace": "choir",
        "width": 29,
        "height": 18,
        "biome": "heartgrove",
        "seed": 2000,
        "topology": "river_crossing",
        "topology_params": {"offset_x": -1, "width": 3, "bridge_rows": [6, 12]},
        "economy": False,
        "bases": [],
        "mapName": "First Heartgrove Nursery",
        "mapDescription": "Act 0 prologue — a quiet Heartgrove nursery before the Summons.",
        "startingResources": {"loam": 0, "lumen": 0},
        "startingForces": {
            "player": ["choir.chorister", "choir.mammoth", "choir.wolfpack", "choir.forager"],
            "enemy": ["choir.wolfpack", "choir.spitter", "choir.quillback"],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": False,
        "parTicks": 3200,
        "mid_tick": 560,
        "late_tick": 1500,
        "heroTag": "sable",
        "primaryAreaId": "nursery_heart",
        "areas": [
            area("nursery_heart", "Sleeping Nursery Heart", (21.6, 9.2), 2.6, "#86e08c"),
            area("bloom_cradle", "Bloom Cradle", (23.0, 12.4), 2.2, "#f5e06b"),
            area("west_thicket", "West Thicket", (6.2, 9.4), 2.3, "#55d6ff"),
        ],
        "props": [
            prop("nursery_heart_prop", "shrine", (21.6, 9.2), tag="nursery_heart_prop", label="Sleeping Nursery", scale=1.4, glow="#86e08c"),
            prop("blight_scar", "quiet_scar", (15.8, 10.4), tag="root_rot_scar", label="Quiet Root Rot", scale=1.2, glow="#9d7cff"),
            prop("broken_bough", "wreck", (13.6, 12.8), tag="severed_pack_bough", label="Severed-Pack Bough", scale=1.1),
        ],
        "quietZones": [
            quiet_zone("quiet_blight_nursery", "Quiet Root Blight", (21.4, 9.4), 3.0, effect="slow_and_mute", severity=0.36, expand_per_tick=0.0018, max_radius=5.6, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_00", 0, "choir.chorister", (4.8, 9.0), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("thistle_00", 0, "choir.mammoth", (5.8, 10.4), tag="matriarch", displayName="Mother Thistle", storyRole="guest", facingDeg=0, hpMultiplier=0.65, damageMultiplier=0.55),
            _u("pack_a", 0, "choir.wolfpack", (4.4, 10.2), tag="pack_line", displayName="Wolfpack Scout", facingDeg=0),
            _u("pack_b", 0, "choir.wolfpack", (5.2, 7.8), tag="pack_line", displayName="Wolfpack Scout", facingDeg=0),
            _u("pack_c", 0, "choir.wolfpack", (6.0, 9.3), tag="pack_line", displayName="Wolfpack Scout", facingDeg=0),
            _u("forager_a", 0, "choir.forager", (4.2, 8.2), tag="forager_crews", displayName="Forager Choir", facingDeg=0),
            _u("forager_b", 0, "choir.forager", (4.6, 10.9), tag="forager_crews", displayName="Forager Choir", facingDeg=0),
            _u("straggler_a", 1, "choir.wolfpack", (17.2, 8.2), tag="root_rot_stragglers", displayName="Frenzied Straggler", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180),
            _u("straggler_b", 1, "choir.wolfpack", (18.4, 10.8), tag="root_rot_stragglers", displayName="Frenzied Straggler", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180),
            _u("rot_spitter_a", 1, "choir.spitter", (19.6, 6.8), tag="root_rot_spitters", displayName="Root-Rot Spitter", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.85),
            _u("rot_spitter_b", 1, "choir.spitter", (20.4, 12.4), tag="root_rot_spitters", displayName="Root-Rot Spitter", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.85),
            _u("blighted_husk", 1, "choir.quillback", (18.8, 12.6), tag="blighted_husk", displayName="Blighted Husk", storyRole="quiet_anomaly", initialOrder="hold", facingDeg=180, hpMultiplier=0.75),
            _u("severed_root_far", 1, "choir.forager", (1.8, 16.4), tag="quiet_reserve", displayName="Severed Root", storyRole="quiet_anomaly", invulnerable=True, initialOrder="hold", facingDeg=180),
        ],
        "objectives": [
            obj("wake_blooms", "Hold the Nursery Heart to wake the three dormant blooms", "capture", True, areaId="nursery_heart", targetTicks=90, targetCount=1),
            obj("reach_bloom_cradle", "Bring Sable and the pack to the Bloom Cradle", "reach_area", True, targetTag="sable", targetCount=1, areaId="bloom_cradle", requires=["wake_blooms"]),
            obj("purge_stragglers", "Cleanse 4 frenzied or root-rot stragglers", "kill_enemy_units", False, targetCount=4),
        ],
        "triggers_extra": [
            {
                "id": "root_rot_flush",
                "name": "The blight flushes the nursery path",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 300},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "nursery_heart", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.wolfpack", "count": 1, "targetPosition": [17.8, 9.8], "tag": "blight_flush", "storyRole": "quiet_anomaly"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "nursery_heart"},
                ],
            }
        ],
        "lines": {
            "intro": [
                ("Sable-of-Nine-Flights", "The soil remembers us. Let the nursery wake, one bloom at a time."),
                ("Mother Thistle", "Root rot has taken the outer boughs. My packs will keep the stragglers back."),
                ("the Understory", "I can prune the blight in a breath, Sable. But you asked me to wait, so I am asking first."),
            ],
            "escalation": [
                ("Wolfpack Scout", "Frenzied stragglers by the brook! They do not know their own pack anymore."),
                ("Forager Choir", "The nursery heart is answering our song. Keep the root rot off the blooms!"),
                ("the Understory", "Tell me what you need cut, and I will cut only that. No more, no less."),
            ],
            "resolution": [
                ("Sable-of-Nine-Flights", "Three blooms wake, and the grove still has its voice. That is the victory."),
                ("Mother Thistle", "Care is not appetite. We fed the grove and took nothing it did not offer."),
            ],
            "region": [
                ("Sable-of-Nine-Flights", "The nursery heart is open to us. Listen—the whole grove is breathing again."),
            ],
        },
        "barks": [
            {
                "id": "choir_00_bark_wake",
                "eventKind": "objective_halfway",
                "speaker": "Forager Choir",
                "flipbook": "units_choir_forager",
                "text": "One bloom is awake! Keep the foragers on the roots while the next opens.",
            },
            {
                "id": "choir_00_bark_sable",
                "eventKind": "hero_low_hp",
                "speaker": "Wolfpack Scout",
                "flipbook": "units_choir_wolfpack",
                "text": "Sable is bleeding sap! Close the ring around the corvid speaker!",
            },
            {
                "id": "choir_00_bark_blight",
                "eventKind": "quiet_surge",
                "speaker": "the Understory",
                "flipbook": "buildings_choir_hearthroot",
                "text": "The Quiet is pushing back through the roots. Hold the nursery clearing!",
            },
        ],
        "outcomes": [
            outcome(
                "nine_flights_home",
                "Nine Flights Home",
                "All three blooms wake, the stragglers are cleansed, and both Foragers survive.",
                ["wake_blooms", "reach_bloom_cradle", "purge_stragglers"],
                "choir.01",
                {"choir.consent_pact": 2},
            ),
            outcome(
                "nursery_held",
                "The Nursery Holds",
                "The blooms wake and the stragglers are driven off, though the grove paid a price.",
                [],
                "choir.01",
                {"choir.consent_pact": 1},
            ),
        ],
        "roster": {"units": ["choir.forager", "choir.wolfpack"], "buildings": [], "upgrades": [], "addons": []},
    }
)

# ---------------------------------------------------------------------------
# choir.01 — A Song for the Dying (Ashfall Landing hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.01",
        "group": "choir",
        "race": "choir",
        "act": "ACT I - THE SUMMONS",
        "order": 1,
        "title": "A Song for the Dying",
        "subtitle": "Ashfall Landing — root defense against the Concord burn",
        "briefing": (
            "Earthan surveyors answer the Garden like a resource and begin burning outer roots. "
            "Root a Brood Grove on the Hearthroot's Living Canopy, hold the first Hearthroot, and drive the Concord from the grove."
        ),
        "storyRecap": "The Choir roots its first world and calls it defense; the Earthans call it ambush.",
        "levelKind": "base_establishment",
        "hingeEventId": "ashfall_landing",
        "enemyRace": "earthans",
        "width": 38,
        "height": 23,
        "biome": "heartgrove",
        "seed": 2001,
        "topology": "river_crossing",
        "topology_params": {"offset_x": 1, "width": 4, "bridge_rows": [7, 15]},
        "economy": True,
        "bases": [
            _base((7.6, 11.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((30.4, 11.5), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "A Song for the Dying",
        "mapDescription": "Hinge Event: Ashfall Landing — the Choir's root defense against Concord surveyors.",
        "startingResources": {"loam": 720, "lumen": 180},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.spitter"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow"],
        },
        "requiresMissions": ["choir.00"],
        "failOnHeadquartersLoss": True,
        "parTicks": 4400,
        "mid_tick": 760,
        "late_tick": 2200,
        "heroTag": "sable",
        "primaryAreaId": "first_hearthroot_area",
        "areas": [
            area("first_hearthroot_area", "First Hearthroot", (20.4, 7.8), 2.4, "#86e08c"),
            area("root_line", "Root Line", (15.4, 11.6), 2.6, "#55d6ff"),
            area("eastern_grove", "Eastern Grove", (26.4, 15.4), 2.6, "#ff9e5e"),
        ],
        "props": [
            prop("choir_crater_ridge", "wreck", (15.6, 8.8), tag="crater_ridge", label="Crater Ridge", scale=1.4, glow="#ff9e5e"),
            prop("choir_landing_beacon", "beacon", (20.4, 7.8), tag="landing_beacon", label="Landing Beacon", scale=1.1, glow="#55d6ff"),
            prop("choir_burned_grove", "quiet_scar", (26.4, 15.4), tag="burned_eastern_grove", label="Burned Eastern Grove", scale=1.3, glow="#ff7043"),
            prop("choir_heartroot_ring", "shrine", (10.6, 11.4), tag="hearthroot_clearing", label="First Hearthroot", scale=1.5, glow="#86e08c"),
        ],
        "quietZones": [
            quiet_zone("ash_root_rot", "Ashfall Root Rot", (25.6, 15.0), 2.8, effect="vision_blind", severity=0.25, expand_per_tick=0.0014, max_radius=5.0, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_01", 0, "choir.chorister", (9.4, 11.8), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("thistle_01", 0, "choir.mammoth", (10.8, 10.0), tag="matriarch", displayName="Mother Thistle", storyRole="guest", facingDeg=0, hpMultiplier=0.7, damageMultiplier=0.6),
        ],
        "watchtowers": [(15.4, 11.6), (26.4, 12.0)],
        "destructibles": [(13.4, 14.0), (24.6, 8.2)],
        "objectives": [
            obj("root_brood_grove", "Root a Brood Grove on the Hearthroot's Living Canopy", "produce_entity", True, buildingType="choir.brood_grove", targetCount=1),
            obj("break_earthan_chancery", "Drive the Concord from the first Hearthroot", "destroy_enemy_headquarters", True),
            obj("hold_first_heart", "Hold the First Hearthroot for 110 ticks", "capture", False, areaId="first_hearthroot_area", targetTicks=110, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "surveyor_burn_wave",
                "name": "Concord surveyors burn the outer roots",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 760},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "root_line", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.banner_guard", "count": 2, "targetPosition": [18.2, 12.4], "tag": "burn_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "root_line"},
                    {"kind": "show_dialogue", "speaker": "Sable-of-Nine-Flights", "text": "They brought fire to a living root. Show them what the grove remembers!"},
                ],
            },
            {
                "id": "burned_grove_fire",
                "name": "Fire spreads through the eastern grove",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1650}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.repeater_crossbow", "count": 2, "targetPosition": [25.8, 15.4], "tag": "burn_crossbows"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "eastern_grove"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Sable-of-Nine-Flights", "Concord surveyors have crossed the brook. They look at roots and see timber."),
                ("Mother Thistle", "They burn the eastern grove to clear a landing. My packs will not let them touch the Hearthroot."),
                ("the Understory", "Root a Brood Grove on my canopy, Sable. Let one forager become a home for many."),
            ],
            "escalation": [
                ("Forager Choir", "A forager has stepped onto the canopy. The Brood Grove is taking root!"),
                ("Wolfpack Scout", "Banner Guards on the bridge! They are trying to reach the first Hearthroot."),
                ("Mother Thistle", "Hold the roots. Every acre we lose here is a song no one will ever sing."),
            ],
            "resolution": [
                ("Sable-of-Nine-Flights", "The first world is rooted. Let the Concord call it ambush if they must."),
                ("Mother Thistle", "We grew here before they came. We will still be here when they leave."),
            ],
            "region": [
                ("Sable-of-Nine-Flights", "The first Hearthroot is awake. I can feel every root answering through the soil."),
            ],
            "conditional": [
                ("choir.consent_pact", 2, "the Understory", "You asked before I pruned in the nursery. I will ask before I cut here too."),
                ("choir.consent_pact", 1, "the Understory", "The nursery taught us to pause. I am trying to remember that lesson."),
            ],
        },
        "barks": [
            {
                "id": "choir_01_bark_grove",
                "eventKind": "first_building_built",
                "speaker": "Brood Grove",
                "flipbook": "buildings_choir_brood_grove",
                "text": "Brood Grove rooted on the canopy. Foragers have a living cradle now.",
            },
            {
                "id": "choir_01_bark_spitter",
                "eventKind": "first_unit_trained",
                "speaker": "Spitter Clutch",
                "flipbook": "units_choir_spitter",
                "text": "Spitters hatched and facing the brook. Give us a line to burn.",
            },
            {
                "id": "choir_01_bark_sable",
                "eventKind": "hero_low_hp",
                "speaker": "Wolfpack Scout",
                "flipbook": "units_choir_wolfpack",
                "text": "Sable is hurt! Keep the Concord off the speaker before the roots falter!",
            },
        ],
        "outcomes": [
            outcome(
                "first_root_awakened",
                "The First Root",
                "A Brood Grove is rooted, the Concord is driven off, and the first Hearthroot holds.",
                ["root_brood_grove", "break_earthan_chancery", "hold_first_heart"],
                "choir.02",
                {"choir.first_root_awakened": 2},
            ),
            outcome(
                "first_root_held",
                "A Root in the Ash",
                "The first world is defended, though the landing cost the grove dearly.",
                [],
                "choir.02",
                {"choir.first_root_awakened": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.02 — Bloomhold Stand (Platform Theta hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.02",
        "group": "choir",
        "race": "choir",
        "act": "ACT I - THE SUMMONS",
        "order": 2,
        "title": "Bloomhold Stand",
        "subtitle": "Tending Platform Theta survivors and the first Bloomheart",
        "briefing": (
            "The Unwritten move to unwrite the first bloom before it roots. "
            "Hold the Bloomheart through the pruning, survive until the bloom stabilizes, and raise a Hearttree as the first Canopy lesson."
        ),
        "storyRecap": "Care that cannot ask is still a kind of pruning.",
        "levelKind": "defense_capture",
        "hingeEventId": "unwriting_of_platform_theta",
        "enemyRace": "unwritten",
        "width": 42,
        "height": 26,
        "biome": "heartgrove",
        "seed": 2002,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((8.2, 13.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((33.8, 13.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "Bloomhold Stand",
        "mapDescription": "Hinge Event: Unwriting of Platform Theta — the Choir's Bloomheart hold in the drowned canopy.",
        "startingResources": {"loam": 900, "lumen": 300},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.quillback"],
            "enemy": ["unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal", "unwritten.marginal"],
        },
        "requiresMissions": ["choir.01"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5400,
        "mid_tick": 850,
        "late_tick": 2400,
        "heroTag": "sable",
        "primaryAreaId": "bloomheart_area",
        "areas": [
            area("bloomheart_area", "Bloomheart", (21.2, 13.1), 2.7, "#f5e06b"),
            area("canopy_edge", "Canopy Edge", (13.2, 10.4), 2.4, "#86e08c"),
            area("survivor_grove", "Theta Survivor Grove", (27.0, 16.2), 2.4, "#55d6ff"),
        ],
        "props": [
            prop("choir_theta_hull", "wreck", (27.0, 16.2), tag="platform_theta_hull", label="Platform Theta Hull", scale=1.6, glow="#ff9e5e"),
            prop("choir_theta_pylon", "beacon", (18.0, 16.2), tag="distress_pylon", label="Distress Pylon", scale=1.1, glow="#55d6ff"),
            prop("choir_theta_stamp", "memory_pillar", (23.2, 15.2), tag="timestamp_t_plus_04_12", label="T+04:12", scale=1.1, glow="#f5c45b"),
            prop("bloomheart_flower", "shrine", (21.2, 13.1), tag="bloomheart_prop", label="The First Bloomheart", scale=1.6, glow="#f5e06b"),
        ],
        "quietZones": [
            quiet_zone("unwritten_prune_field", "Unwritten Pruning Field", (21.4, 13.2), 3.1, effect="vision_blind", severity=0.27, expand_per_tick=0.0015, max_radius=5.2, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_02", 0, "choir.chorister", (9.8, 13.4), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("bloom_quill", 0, "choir.quillback", (10.6, 12.0), tag="bloom_guard", displayName="Bloomhold Elder", facingDeg=0),
        ],
        "watchtowers": [(15.2, 13.0), (28.0, 11.4)],
        "destructibles": [(17.0, 16.8), (26.6, 15.4)],
        "objectives": [
            obj("hold_bloomheart", "Hold the Bloomheart for 220 ticks", "capture", True, areaId="bloomheart_area", targetTicks=220, targetCount=1),
            obj("survive_pruning", "Survive the pruning for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("raise_hearttree", "Raise a Hearttree on the living canopy", "produce_entity", False, buildingType="choir.hearttree", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "pruning_marginals",
                "name": "Unwritten marginals cut the rim",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 980}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.skirmisher", "count": 2, "targetPosition": [27.8, 11.8], "tag": "prune_skirmishers", "postSpawnOrder": "attack_move", "orderTargetAreaId": "bloomheart_area"},
                    {"kind": "show_dialogue", "speaker": "Sable-of-Nine-Flights", "text": "They are cutting the bloom from the edge inward. Hold its heart!"},
                ],
            },
            {
                "id": "theta_fallout",
                "name": "Theta fallout washes the survivor grove",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1800}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.marginal", "count": 2, "targetPosition": [29.4, 15.4], "tag": "theta_marginals"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "survivor_grove"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Sable-of-Nine-Flights", "Platform Theta is burning behind us, and the Unwritten are already at the bloom."),
                ("the Understory", "Hold the Bloomheart. I can stretch canopy across the water if you give me roots to stand on."),
                ("Mother Thistle", "The survivors from Theta are in the outer grove. Do not ask them to fight for us."),
            ],
            "escalation": [
                ("Forager Choir", "The marginals are cutting the rim inward! Feed the bloom, do not chase them!"),
                ("Sable-of-Nine-Flights", "If we lose the Bloomheart, every root we planted here forgets why it grew."),
                ("the Understory", "I can feel the Unwritten edits like cold notches in the wood. Hold, hold."),
            ],
            "resolution": [
                ("Sable-of-Nine-Flights", "The bloom holds, and the survivors are breathing. The canopy held for someone else."),
                ("the Understory", "I wanted to grow the whole system at once. Today I learned to grow one root and ask who needs shade."),
            ],
            "region": [
                ("Sable-of-Nine-Flights", "The Bloomheart is glowing through the mist. Its roots remember Platform Theta."),
            ],
            "conditional": [
                ("choir.first_root_awakened", 2, "the Understory", "The first root you woke gave us a canopy to carry here. I have not forgotten."),
                ("choir.first_root_awakened", 1, "the Understory", "Even the scarred first root held enough canopy for this stand."),
            ],
        },
        "barks": [
            {
                "id": "choir_02_bark_hearttree",
                "eventKind": "first_building_built",
                "speaker": "Brood Grove",
                "flipbook": "buildings_choir_hearttree",
                "text": "Hearttree grown! Its canopy reaches farther than any grove we planted before.",
            },
            {
                "id": "choir_02_bark_quillback",
                "eventKind": "first_unit_trained",
                "speaker": "Quillback Elder",
                "flipbook": "units_choir_quillback",
                "text": "Quillbacks ready to hold the water line. The bloom will have thick shields.",
            },
            {
                "id": "choir_02_bark_sable",
                "eventKind": "hero_low_hp",
                "speaker": "Wolfpack Scout",
                "flipbook": "units_choir_wolfpack",
                "text": "Sable is fading under the edits! Keep the marginals off our speaker!",
            },
        ],
        "outcomes": [
            outcome(
                "bloomheart_held",
                "Bloomhold Held",
                "The Bloomheart roots, the pruning fails, and a Hearttree rises on the living canopy.",
                ["hold_bloomheart", "survive_pruning", "raise_hearttree"],
                "choir.03",
                {"choir.bloomheart_held": 1},
            ),
            outcome(
                "bloomhold_scarred",
                "Bloomhold Scarred",
                "The bloom survives the pruning, though its canopy is thinner than it should be.",
                [],
                "choir.03",
                {"choir.bloomheart_held": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.03 — The Culling Song (Understory Cull hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.03",
        "group": "choir",
        "race": "choir",
        "act": "ACT II - THE PRUNING",
        "order": 3,
        "title": "The Culling Song",
        "subtitle": "A rebel pack refuses the Understory's arithmetic",
        "briefing": (
            "The Understory orders a cull to save the whole system, and a rebel pack refuses. "
            "Heal the grove and hold its heart, break the rebel Scythe Mantis chorus, and hear the packs at the listening ring if you can."
        ),
        "storyRecap": "Care that overrides consent becomes arithmetic.",
        "levelKind": "control_boss",
        "hingeEventId": "understory_cull",
        "enemyRace": "choir",
        "width": 44,
        "height": 25,
        "biome": "drowned_terrace",
        "seed": 2003,
        "topology": "two_rivers",
        "topology_params": {"offset1": 0, "offset2": 1, "bridge_row1": 9, "bridge_row2": 17},
        "economy": True,
        "bases": [
            _base((8.2, 12.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((35.8, 12.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Culling Song",
        "mapDescription": "Hinge Event: The Understory Cull — a rebel chorus holds the grove heart.",
        "startingResources": {"loam": 900, "lumen": 280},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.rootweaver"],
            "enemy": ["choir.wolfpack", "choir.wolfpack", "choir.quillback", "choir.quillback"],
        },
        "requiresMissions": ["choir.02"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5400,
        "mid_tick": 900,
        "late_tick": 2600,
        "heroTag": "mother_thistle",
        "primaryAreaId": "cull_heart",
        "areas": [
            area("cull_heart", "Grove Heart", (22.2, 12.6), 2.8, "#86e08c"),
            area("rebel_pack_glade", "Rebel Pack Glade", (23.8, 16.8), 2.4, "#ff9e5e"),
            area("listening_ring", "Listening Ring", (18.4, 8.4), 2.3, "#f5e06b"),
        ],
        "props": [
            prop("cull_hearttree_03", "shrine", (22.2, 12.6), tag="hearttree_clearing", label="Hearttree Clearing", scale=1.6, glow="#86e08c"),
            prop("cull_rebel_marker", "beacon", (23.8, 16.8), tag="rebel_chorus_marker", label="Rebel Chorus Marker", scale=1.2, glow="#ff9e5e"),
            prop("cull_listening_stone", "memory_pillar", (18.4, 8.4), tag="listening_stone", label="Listening Stone", scale=1.1, glow="#f5e06b"),
        ],
        "quietZones": [
            quiet_zone("cull_miasma", "Cull Miasma", (22.6, 12.8), 3.0, effect="unhappening_dot", severity=0.22, expand_per_tick=0.0014, max_radius=5.0, anchor_tag="mother_thistle")
        ],
        "preplacedUnits": [
            _u("thistle_03", 0, "choir.mammoth", (10.2, 12.8), tag="mother_thistle", displayName="Mother Thistle", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0, hpMultiplier=0.8, damageMultiplier=0.7),
            _u("sable_03", 0, "choir.chorister", (11.4, 11.4), tag="sable_escort", displayName="Sable-of-Nine-Flights", storyRole="guest", facingDeg=0),
            _u("boss_rebel", 1, "choir.scythe_mantis", (23.8, 16.8), tag="boss_rebel", displayName="Rebel Chorus Mantis", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.25, damageMultiplier=0.85, bossPhases=[{"name": "Refusal Song", "healthPercentThreshold": 0.66}, {"name": "Last Mandible", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(18.4, 8.4), (28.8, 15.8)],
        "destructibles": [(20.2, 18.4), (31.0, 12.6)],
        "objectives": [
            obj("hold_grove_heart", "Heal the grove and hold its heart for 160 ticks", "capture", True, areaId="cull_heart", targetTicks=160, targetCount=1),
            obj("break_rebel_chorus", "Break the rebel Scythe Mantis chorus", "boss", True, unitType="choir.scythe_mantis", targetCount=1),
            obj("hear_rebel_packs", "Hold the Listening Ring for 110 ticks to hear the packs", "capture", False, areaId="listening_ring", targetTicks=110, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "rebel_pack_surge",
                "name": "Rebel packs answer the cull",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 940},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "cull_heart", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.wolfpack", "count": 2, "targetPosition": [26.0, 15.2], "tag": "rebel_surge", "postSpawnOrder": "attack_move", "orderTargetAreaId": "cull_heart"},
                    {"kind": "show_dialogue", "speaker": "Mother Thistle", "text": "They are not traitors. They are asking us to count every life, not only the many."},
                ],
            },
            {
                "id": "cull_quillbacks",
                "name": "Cull arithmetic sends its shields",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "choir.quillback", "count": 2, "targetPosition": [27.0, 17.2], "tag": "cull_quillbacks"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Mother Thistle", "The Understory says the many outweigh the few. I say ask the few first."),
                ("the Understory", "The system is bleeding, Thistle. If I do not prune now, the whole canopy dies."),
                ("Sable-of-Nine-Flights", "Then let us hold the heart and listen before anyone is cut."),
            ],
            "escalation": [
                ("Wolfpack Scout", "The rebel chorus is singing at the glade! They will not let the cull through."),
                ("Mother Thistle", "They are our kin. Do not kill them if there is a way to break the song instead."),
                ("the Understory", "Please. I am trying to save everyone. Why does everyone keep asking me to stop?"),
            ],
            "resolution": [
                ("Mother Thistle", "The heart is healed. Let the packs remember that we asked before we cut."),
                ("the Understory", "I will try to ask first. Even when the arithmetic is screaming."),
            ],
            "region": [
                ("Mother Thistle", "The Hearttree clearing is open. I can hear the rebel chorus from here."),
            ],
            "conditional": [
                ("choir.consent_pact", 2, "the Understory", "You made a pact of consent in the nursery and kept it at the pruning order. I remember."),
                ("choir.bloomheart_held", 1, "the Understory", "The Bloomheart you held taught me that one root can anchor a whole canopy."),
            ],
        },
        "barks": [
            {
                "id": "choir_03_bark_boss",
                "eventKind": "boss_spotted",
                "speaker": "Spitter Clutch",
                "flipbook": "units_choir_scythe_mantis",
                "text": "The rebel Mantis is at the glade! Its chorus is driving our packs back!",
            },
            {
                "id": "choir_03_bark_rootweaver",
                "eventKind": "first_unit_trained",
                "speaker": "Forager Choir",
                "flipbook": "units_choir_rootweaver",
                "text": "Rootweavers ready. They can bind the grove heart while we hold it.",
            },
            {
                "id": "choir_03_bark_heart",
                "eventKind": "objective_halfway",
                "speaker": "Brood Grove",
                "flipbook": "buildings_choir_brood_grove",
                "text": "Grove heart is half-healed. Keep the rebel chorus away from the roots!",
            },
        ],
        "outcomes": [
            outcome(
                "rebel_pack_spared",
                "The Packs Are Heard",
                "The grove heart holds, the rebel chorus breaks, and the Listening Ring is held.",
                ["hold_grove_heart", "break_rebel_chorus", "hear_rebel_packs"],
                "choir.04",
                {"choir.rebel_pack_spared": 1},
            ),
            outcome(
                "cull_completed",
                "The Cull Holds",
                "The grove survives, but the arithmetic chose for the packs.",
                [],
                "choir.04",
                {"choir.rebel_pack_spared": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.04 — The Pruning Order (Understory Cull hinge)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.04",
        "group": "choir",
        "race": "choir",
        "act": "ACT II - THE PRUNING",
        "order": 4,
        "title": "The Pruning Order",
        "subtitle": "Restraint or cull before the Earthans burn the bloom",
        "briefing": (
            "The Understory demands pruning before the Earthans burn the first bloom. "
            "Break the Earthan Chancery, secure the pruning edge, and spare the listening grove if Mother Thistle's way can hold."
        ),
        "storyRecap": "The Understory learns that a living root is not a number.",
        "levelKind": "branching_holdout",
        "hingeEventId": "understory_cull",
        "enemyRace": "earthans",
        "width": 40,
        "height": 25,
        "biome": "heartgrove",
        "seed": 2004,
        "topology": "river_crossing",
        "topology_params": {"offset_x": -1, "width": 4, "bridge_rows": [8, 16]},
        "economy": True,
        "bases": [
            _base((8.0, 12.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((32.0, 12.5), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Pruning Order",
        "mapDescription": "Hinge Event: The Understory Cull — restraint at the listening grove.",
        "startingResources": {"loam": 950, "lumen": 300},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.blastcap_beetle", "choir.rootweaver"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.repeater_crossbow"],
        },
        "requiresMissions": ["choir.03"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5400,
        "mid_tick": 880,
        "late_tick": 2600,
        "heroTag": "sable",
        "primaryAreaId": "listening_grove",
        "areas": [
            area("listening_grove", "Listening Grove", (29.0, 9.6), 2.7, "#86e08c"),
            area("pruning_edge", "Pruning Edge", (20.4, 16.2), 2.4, "#f5e06b"),
            area("spore_field", "Spore Field", (27.8, 16.0), 2.4, "#9ee493"),
        ],
        "props": [
            prop("prune_hearttree", "shrine", (29.0, 9.6), tag="hearttree_clearing", label="Hearttree Clearing", scale=1.5, glow="#86e08c"),
            prop("prune_rebel_marker", "beacon", (20.4, 16.2), tag="rebel_chorus_marker", label="Rebel Chorus Marker", scale=1.1, glow="#ff9e5e"),
            prop("prune_song_tree", "memory_pillar", (13.0, 8.6), tag="song_tree", label="Song Tree", scale=1.2, glow="#f5e06b"),
        ],
        "quietZones": [
            quiet_zone("pruning_pollen", "Pruning Pollen", (29.0, 9.8), 2.6, effect="slow_and_mute", severity=0.24, expand_per_tick=0.0012, max_radius=4.6, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_04", 0, "choir.chorister", (9.6, 12.8), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("thistle_04", 0, "choir.mammoth", (10.6, 11.2), tag="matriarch", displayName="Mother Thistle", storyRole="guest", facingDeg=0, hpMultiplier=0.7, damageMultiplier=0.6),
        ],
        "watchtowers": [(16.0, 14.8), (27.4, 12.4)],
        "destructibles": [(14.8, 16.6), (25.0, 17.4)],
        "objectives": [
            obj("break_earthan_chancery", "Break the Earthan Chancery at the grove edge", "destroy_enemy_headquarters", True),
            obj("secure_pruning_edge", "Secure the Pruning Edge for 100 ticks", "capture", True, areaId="pruning_edge", targetTicks=100, targetCount=1),
            obj("spare_brood_grove", "Spare the grove: hold the Listening Grove for 150 ticks", "capture", False, areaId="listening_grove", targetTicks=150, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "concord_burn_wave",
                "name": "Earthan firecarts reach the thicket",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 920},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "pruning_edge", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.repeater_crossbow", "count": 2, "targetPosition": [24.0, 15.4], "tag": "concord_volley", "postSpawnOrder": "attack_move", "orderTargetAreaId": "pruning_edge"},
                    {"kind": "show_dialogue", "speaker": "Mother Thistle", "text": "They came to burn the bloom. Hold the edge, but do not become the fire."},
                ],
            },
            {
                "id": "spore_cloud_rises",
                "name": "Blastcap beetles loose a spore cloud",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1800}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.banner_guard", "count": 2, "targetPosition": [26.8, 12.0], "tag": "concord_guard"},
                    {"kind": "spawn_vfx_cue", "state": "burst", "targetAreaId": "spore_field"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Understory", "Prune the weak branch. The whole canopy depends on it."),
                ("Mother Thistle", "I will not cut a living root to save a number."),
                ("Sable-of-Nine-Flights", "Then we hold the edge and spare the grove. Let the arithmetic watch."),
            ],
            "escalation": [
                ("Forager Choir", "Concord surveyors at the thicket! They are dragging fire oil toward the roots."),
                ("the Understory", "If you spare that grove, the Earthans will burn twice as much of the canopy."),
                ("Mother Thistle", "Then we will defend twice as hard. We do not pre-emptively kill our own."),
            ],
            "resolution": [
                ("Mother Thistle", "The grove breathes. The Understory finally asked whether it should cut."),
                ("Sable-of-Nine-Flights", "Restraint is not weakness. It is the only way the forest learns to speak."),
            ],
            "region": [
                ("Mother Thistle", "The Listening Grove is quiet. Even the buds are listening to us."),
            ],
            "conditional": [
                ("choir.rebel_pack_spared", 1, "the Understory", "The rebel packs you spared are singing beside the listening grove. I hear them now."),
                ("choir.rebel_pack_spared", 0, "the Understory", "The packs we culled cannot sing here. I carry their silence into every count."),
                ("choir.bloomheart_held", 1, "Sable-of-Nine-Flights", "The Bloomheart held because we stood together. That is what we defend today."),
            ],
        },
        "barks": [
            {
                "id": "choir_04_bark_beetle",
                "eventKind": "first_unit_trained",
                "speaker": "Spitter Clutch",
                "flipbook": "units_choir_blastcap_beetle",
                "text": "Blastcap beetles hatched. Their spores will break a Concord shield line.",
            },
            {
                "id": "choir_04_bark_chorister",
                "eventKind": "objective_halfway",
                "speaker": "Wolfpack Scout",
                "flipbook": "units_choir_chorister",
                "text": "Listening Grove is half-held. Keep the chorister singing above the fire!",
            },
            {
                "id": "choir_04_bark_hearttree",
                "eventKind": "first_building_built",
                "speaker": "Hearthroot Voice",
                "flipbook": "buildings_choir_hearttree",
                "text": "Hearttree grown. The canopy is deep enough to shelter the listening root.",
            },
        ],
        "outcomes": [
            outcome(
                "restraint",
                "Restraint",
                "The packs are heard, the listening grove is spared, and the Understory learns to ask first.",
                ["break_earthan_chancery", "secure_pruning_edge", "spare_brood_grove"],
                "choir.05a",
                {"choir.consent_pact": 2},
            ),
            outcome(
                "cull",
                "The Cull",
                "The arithmetic holds; something living is lost in the sum.",
                [],
                "choir.05b",
                {"choir.consent_pact": 0},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.05a — The Listening Grove
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.05a",
        "group": "choir",
        "race": "choir",
        "act": "ACT II - THE PRUNING",
        "order": 5,
        "title": "The Listening Grove",
        "subtitle": "Restraint branch — keep the grove alive while two peoples listen",
        "briefing": (
            "The packs have learned to speak, and the Communion arrives to welcome the grove without asking. "
            "Escort the Chorister to the Listening Grove, keep it alive through the visit, and hold the grove bloom."
        ),
        "storyRecap": "Listening is a form of defense.",
        "levelKind": "escort_defense",
        "enemyRace": "rorgh",
        "width": 46,
        "height": 27,
        "biome": "heartgrove",
        "seed": 2005,
        "topology": "drowned_delta",
        "economy": True,
        "bases": [
            _base((8.5, 13.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((37.5, 13.5), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Listening Grove",
        "mapDescription": "Restraint branch — the Listening Grove under Rorgh visitation.",
        "startingResources": {"loam": 1050, "lumen": 350},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.quillback", "choir.rootweaver", "choir.blastcap_beetle", "choir.tide_serpent"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.visitor"],
        },
        "requiresMissions": ["choir.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5800,
        "mid_tick": 1050,
        "late_tick": 2900,
        "heroTag": "sable",
        "primaryAreaId": "listening_grove_area",
        "areas": [
            area("listening_grove_area", "Listening Grove", (22.0, 13.4), 2.8, "#86e08c"),
            area("chorister_garden", "Chorister Garden", (17.2, 12.0), 2.3, "#f5e06b"),
            area("rogh_watch", "Communion Watch", (30.4, 14.0), 2.4, "#ff9e5e"),
        ],
        "props": [
            prop("listen_grove_ring", "shrine", (22.0, 13.4), tag="listening_grove_ring", label="Listening Grove Ring", scale=1.5, glow="#86e08c"),
            prop("listen_chorus_tree", "memory_pillar", (17.2, 12.0), tag="chorister_tree", label="Chorister Tree", scale=1.2, glow="#f5e06b"),
            prop("listen_rogh_lens", "beacon", (30.4, 14.0), tag="communion_lens", label="Communion Lens", scale=1.2, glow="#ff9e5e"),
        ],
        "quietZones": [
            quiet_zone("listening_mist", "Listening Mist", (22.0, 13.6), 2.7, effect="vision_blind", severity=0.24, expand_per_tick=0.0012, max_radius=4.8, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_05a", 0, "choir.chorister", (10.0, 13.8), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("thistle_05a", 0, "choir.mammoth", (11.2, 12.2), tag="matriarch", displayName="Mother Thistle", storyRole="guest", facingDeg=0, hpMultiplier=0.7, damageMultiplier=0.6),
        ],
        "watchtowers": [(17.2, 12.0), (30.4, 14.0)],
        "destructibles": [(15.0, 16.4), (27.0, 9.4)],
        "objectives": [
            obj("escort_chorister", "Escort the Chorister to the Listening Grove", "escort", True, unitType="choir.chorister", targetTag="sable", targetCount=1, areaId="listening_grove_area", failOnLoss=False),
            obj("keep_grove_alive", "Keep the Listening Grove alive for 2500 ticks", "survive_ticks", True, targetTicks=2500),
            obj("hold_grove_bloom", "Hold the Chorister Garden for 120 ticks after the Chorister arrives", "capture", False, areaId="chorister_garden", targetTicks=120, targetCount=1, requires=["escort_chorister"]),
        ],
        "triggers_extra": [
            {
                "id": "communion_arrival_wave",
                "name": "The Communion arrives singing",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 950}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [28.8, 15.4], "tag": "communion_arrival", "postSpawnOrder": "attack_move", "orderTargetAreaId": "listening_grove_area"},
                    {"kind": "show_dialogue", "speaker": "Sable-of-Nine-Flights", "text": "They came to welcome us. We came to listen. Let us see which one holds."},
                ],
            },
            {
                "id": "lens_choir_wave",
                "name": "Chanters raise the welcoming lens",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1900}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [30.0, 12.0], "tag": "lens_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.visitor", "count": 1, "targetPosition": [29.2, 16.0], "tag": "lens_visitor"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "rogh_watch"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Sable-of-Nine-Flights", "They came to welcome us. We came to listen. Let us see which one lasts."),
                ("Mother Thistle", "The Chorister carries the packs' consent. Get her to the Listening Grove."),
                ("the Understory", "I will not root a single tree here without asking the grove first."),
            ],
            "escalation": [
                ("Quillback Elder", "Rorgh Willbearers are crossing the mist! Hold the garden path!"),
                ("Sable-of-Nine-Flights", "The Communion is not attacking the grove. They are trying to fold it into their song."),
                ("the Understory", "Their chorus is beautiful and it does not know how to stop. Keep our own voice."),
            ],
            "resolution": [
                ("Sable-of-Nine-Flights", "The grove is still singing its own song. Two peoples heard each other today."),
                ("Mother Thistle", "The many listened before they chose. That is what the forest needed."),
            ],
            "region": [
                ("Sable-of-Nine-Flights", "We are at the Listening Grove. Every root here is waiting for a question."),
            ],
            "conditional": [
                ("choir.consent_pact", 2, "the Understory", "You kept the consent pact from the nursery. I am asking the grove before every root."),
                ("choir.bloomheart_held", 1, "Sable-of-Nine-Flights", "The Bloomheart held. Let this grove hold through listening instead of walls."),
            ],
        },
        "barks": [
            {
                "id": "choir_05a_bark_tide",
                "eventKind": "first_unit_trained",
                "speaker": "Forager Choir",
                "flipbook": "units_choir_tide_serpent",
                "text": "Tide Serpents hatched in the shallows. The water paths are ours.",
            },
            {
                "id": "choir_05a_bark_owl",
                "eventKind": "first_unit_trained",
                "speaker": "Spitter Clutch",
                "flipbook": "units_choir_storm_owl",
                "text": "Storm Owls winging over the mist. They can see the Communion line before we do.",
            },
            {
                "id": "choir_05a_bark_sable",
                "eventKind": "hero_low_hp",
                "speaker": "Wolfpack Scout",
                "flipbook": "units_choir_wolfpack",
                "text": "Sable is low! The Chorister must reach the Listening Grove alive!",
            },
        ],
        "outcomes": [
            outcome(
                "listening_complete",
                "The Grove Answers",
                "The Chorister reaches the grove, it stays alive, and the garden holds.",
                ["escort_chorister", "keep_grove_alive", "hold_grove_bloom"],
                "choir.05a2",
                {"choir.listening_grove_held": 2},
            ),
            outcome(
                "listening_strained",
                "The Grove Listens",
                "The many listened before they chose, though the grove carries scars.",
                [],
                "choir.05a2",
                {"choir.listening_grove_held": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.05b — The Red Harvest
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.05b",
        "group": "choir",
        "race": "choir",
        "act": "ACT II - THE PRUNING",
        "order": 6,
        "title": "The Red Harvest",
        "subtitle": "Cull branch — the arithmetic holds, and something living is lost",
        "briefing": (
            "The Understory's cull is carried out, and the Choir carries its grief into open war with the Earthans. "
            "Tear down the Earthan forward structures across the tidal crossing, hold the Red Hollow, and silence the Dragon Cannon."
        ),
        "storyRecap": "A canopy can grow over a grave and still remember the cost.",
        "levelKind": "assault_capture",
        "enemyRace": "earthans",
        "width": 48,
        "height": 29,
        "biome": "drowned_terrace",
        "seed": 2006,
        "aiDifficulty": "easy",
        "topology": "river_crossing",
        "topology_params": {"offset_x": 0, "width": 5, "bridge_rows": [8, 20]},
        "economy": True,
        "bases": [
            _base((8.8, 14.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((39.2, 14.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Red Harvest",
        "mapDescription": "Cull branch — drowned terraces and the granary road to the Earthan breadbasket.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.rootweaver", "choir.blastcap_beetle", "choir.chorister", "choir.mammoth", "choir.hornet_cloud"],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.repeater_crossbow", "earthans.firecart"],
        },
        "requiresMissions": ["choir.04"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6200,
        "mid_tick": 1000,
        "late_tick": 3100,
        "heroTag": "mother_thistle",
        "primaryAreaId": "red_hollow",
        "areas": [
            area("red_hollow", "Red Hollow", (24.4, 14.6), 2.9, "#ff8f6b"),
            area("harvest_crossing", "Harvest Crossing", (21.4, 8.4), 2.4, "#55d6ff"),
            area("granary_ruin", "Granary Ruin", (35.0, 11.2), 2.6, "#f5c45b"),
        ],
        "props": [
            prop("harvest_hollow_stone", "shrine", (24.4, 14.6), tag="red_hollow_stone", label="Red Hollow Stone", scale=1.3, glow="#ff8f6b"),
            prop("harvest_bridge_wreck", "wreck", (21.4, 8.4), tag="harvest_bridge_wreck", label="Harvest Bridge Wreck", scale=1.4, glow="#ff9e5e"),
            prop("harvest_granary", "ruined_ark", (35.0, 11.2), tag="granary_ruin_prop", label="Earthan Granary Ruin", scale=1.6),
        ],
        "quietZones": [
            quiet_zone("red_harvest_mire", "Red Harvest Mire", (23.8, 14.8), 3.0, effect="slow_and_mute", severity=0.26, expand_per_tick=0.0016, max_radius=5.2, anchor_tag="mother_thistle")
        ],
        "preplacedUnits": [
            _u("thistle_05b", 0, "choir.mammoth", (10.4, 14.8), tag="mother_thistle", displayName="Mother Thistle", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0, hpMultiplier=0.85, damageMultiplier=0.75),
            _u("sable_05b", 0, "choir.chorister", (11.8, 13.2), tag="sable_escort", displayName="Sable-of-Nine-Flights", storyRole="guest", facingDeg=0),
            _u("boss_cannon", 1, "earthans.dragon_cannon", (35.0, 11.2), tag="boss_cannon", displayName="Breadbasket Dragon Cannon", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.15, damageMultiplier=0.85, bossPhases=[{"name": "Granary Bombard", "healthPercentThreshold": 0.66}, {"name": "Last Ember", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(21.4, 8.4), (30.0, 17.6)],
        "destructibles": [(18.4, 16.8), (31.0, 15.4)],
        "objectives": [
            obj("tear_down_earthan_structures", "Tear down the Earthan forward structures", "destroy_all_enemy_buildings", True),
            obj("hold_red_hollow", "Hold the Red Hollow for 150 ticks", "capture", True, areaId="red_hollow", targetTicks=150, targetCount=1),
            obj("silence_dragon_cannon", "Silence the Breadbasket Dragon Cannon", "boss", False, unitType="earthans.dragon_cannon", targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "harvest_firecart_wave",
                "name": "Earthan firecarts roll onto the crossing",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1080},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "harvest_crossing", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.firecart", "count": 2, "targetPosition": [28.4, 10.8], "tag": "firecart_wave", "postSpawnOrder": "attack_move", "orderTargetAreaId": "harvest_crossing"},
                    {"kind": "show_dialogue", "speaker": "Mother Thistle", "text": "Remember them, even the ones we chose against. Now hold the Hollow."},
                ],
            },
            {
                "id": "granary_bombard",
                "name": "The Dragon Cannon begins its bombard",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2200}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.repeater_crossbow", "count": 2, "targetPosition": [33.0, 13.4], "tag": "granary_guard"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "red_hollow"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Understory", "The weak branch was pruned. The canopy survives, and I will carry that arithmetic forever."),
                ("Mother Thistle", "Remember them. Even the ones we chose against."),
                ("Sable-of-Nine-Flights", "The Earthans are digging in across the drowned terraces. Break their granary line."),
            ],
            "escalation": [
                ("Wolfpack Scout", "Firecarts on the crossing! The bridge is burning under our packs!"),
                ("Mother Thistle", "Hold the Red Hollow. Let the Earthans see the cost of burning a living world."),
                ("Forager Choir", "The Dragon Cannon is ranging the Hollow. We cannot hold the crossing under fire!"),
            ],
            "resolution": [
                ("Mother Thistle", "The Hollow is ours. Let the forest remember the names we could not save."),
                ("the Understory", "I asked the forest once. It answered, and I have not stopped hearing it."),
            ],
            "region": [
                ("Mother Thistle", "The Red Hollow is open. Its soil is red with more than clay."),
            ],
            "conditional": [
                ("choir.rebel_pack_spared", 0, "Mother Thistle", "We did not spare the rebel packs. I will not pretend this Hollow is clean."),
                ("choir.consent_pact", 0, "the Understory", "There was no pact of consent on the cull path. Only my arithmetic and its cost."),
            ],
        },
        "barks": [
            {
                "id": "choir_05b_bark_mammoth",
                "eventKind": "first_unit_trained",
                "speaker": "Quillback Elder",
                "flipbook": "units_choir_mammoth",
                "text": "The Mammoth herd is awake and moving. Nothing on the bridge will hold them.",
            },
            {
                "id": "choir_05b_bark_hornet",
                "eventKind": "first_unit_trained",
                "speaker": "Spitter Clutch",
                "flipbook": "units_choir_hornet_cloud",
                "text": "Hornet clouds are up. Their sting will find the Earthan crews.",
            },
            {
                "id": "choir_05b_bark_boss",
                "eventKind": "boss_spotted",
                "speaker": "Brood Grove",
                "flipbook": "buildings_choir_elder_glade",
                "text": "The Dragon Cannon is firing from the granary! It has our range!",
            },
        ],
        "outcomes": [
            outcome(
                "harvest_complete",
                "The Harvest",
                "The Earthan forward line falls, the Hollow holds, and the Dragon Cannon goes silent.",
                ["tear_down_earthan_structures", "hold_red_hollow", "silence_dragon_cannon"],
                "choir.05b2",
                {"choir.red_harvest_reckoning": 2},
            ),
            outcome(
                "harvest_paid",
                "The Harvest Paid",
                "The system lives, and the Understory remembers the cost.",
                [],
                "choir.05b2",
                {"choir.red_harvest_reckoning": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.06 — The Great Bloom (solo ending)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.06",
        "group": "choir",
        "race": "choir",
        "act": "ACT III - THE LAST DRAFT",
        "order": 7,
        "title": "The Great Bloom",
        "subtitle": "Solo ending — The Great Bloom / The Bloom's Price",
        "briefing": (
            "The Hearthline becomes one living commonwealth. Attack the last barriers to the Bloomheart, "
            "fell the Unwritten Draft Golem, and keep the Bloomheart open to choose what the living canopy inherits."
        ),
        "storyRecap": "The forest remembered everyone. It did not remember everyone's name.",
        "levelKind": "fortress_boss",
        "enemyRace": "unwritten",
        "width": 50,
        "height": 30,
        "biome": "heartgrove",
        "seed": 2007,
        "aiDifficulty": "easy",
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((9.0, 15.0), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((41.0, 15.0), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Great Bloom",
        "mapDescription": "The Great Bloom Basin — final Choir fortress around the Bloomheart island.",
        "startingResources": {"loam": 1150, "lumen": 420},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.rootweaver", "choir.chorister", "choir.blastcap_beetle", "choir.mammoth", "choir.storm_owl"],
            "enemy": ["unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal", "unwritten.marginal", "unwritten.eraser"],
        },
        "requiresMissions": [],
        "failOnHeadquartersLoss": True,
        "parTicks": 7000,
        "mid_tick": 1250,
        "late_tick": 3800,
        "heroTag": "sable",
        "primaryAreaId": "bloomheart_area",
        "areas": [
            area("bloomheart_area", "Bloomheart Basin", (25.1, 15.0), 3.1, "#f5e06b"),
            area("commonwealth_garden", "Commonwealth Garden", (27.0, 17.8), 2.4, "#86e08c"),
            area("spore_ridge", "Spore Ridge", (33.8, 19.0), 2.5, "#9ee493"),
        ],
        "props": [
            prop("great_bloom_heart", "shrine", (25.1, 15.0), tag="bloomheart_center", label="Bloomheart Center", scale=2.0, glow="#f5e06b"),
            prop("great_bloom_garden", "memory_monolith", (27.0, 17.8), tag="commonwealth_garden_prop", label="Commonwealth Garden", scale=1.4, glow="#86e08c"),
            prop("great_bloom_wreck", "wreck", (36.0, 17.0), tag="scriptorium_wreck", label="Unwritten Scriptorium Wreck", scale=1.5, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("great_bloom_quiet", "Great Bloom Quiet Veil", (33.6, 18.6), 2.8, effect="slow_and_mute", severity=0.25, expand_per_tick=0.0014, max_radius=5.2, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_06", 0, "choir.chorister", (10.4, 15.4), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("thistle_06", 0, "choir.mammoth", (11.8, 13.8), tag="matriarch", displayName="Mother Thistle", storyRole="guest", facingDeg=0, hpMultiplier=0.75, damageMultiplier=0.65),
            _u("boss_golem", 1, "unwritten.draft_golem", (33.8, 19.0), tag="boss_golem", displayName="The Draft Golem", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.3, damageMultiplier=0.85, bossPhases=[{"name": "Rough Draft", "healthPercentThreshold": 0.66}, {"name": "Erased Margin", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(19.0, 13.4), (32.0, 16.8)],
        "destructibles": [(20.4, 19.6), (30.4, 10.4)],
        "objectives": [
            obj("break_unwritten_scriptorium", "Break the Unwritten Scriptorium", "destroy_enemy_headquarters", True),
            obj("fell_draft_golem", "Fell the Unwritten Draft Golem", "boss", True, unitType="unwritten.draft_golem", targetCount=1),
            obj("keep_bloomheart_open", "Keep the Bloomheart open for 200 ticks", "capture", False, areaId="bloomheart_area", targetTicks=200, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "scriptorium_revision_wave",
                "name": "Scriptorium drafts a revision wall",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1300}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.skirmisher", "count": 2, "targetPosition": [32.8, 18.2], "tag": "revision_skirmishers", "postSpawnOrder": "attack_move", "orderTargetAreaId": "bloomheart_area"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.marginal", "count": 2, "targetPosition": [31.4, 20.0], "tag": "revision_marginals"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "spore_ridge"},
                ],
            },
            {
                "id": "golem_margin_break",
                "name": "The Golem erases a margin",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2500}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.eraser", "count": 1, "targetPosition": [29.6, 16.4], "tag": "golem_eraser", "postSpawnOrder": "attack_move", "orderTargetAreaId": "bloomheart_area"},
                    {"kind": "show_dialogue", "speaker": "Sable-of-Nine-Flights", "text": "The Golem is tearing the margin. Hold the Bloomheart and answer with roots!"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Understory", "I asked the forest. It said yes. It also said remember."),
                ("Sable-of-Nine-Flights", "The forest remembered everyone. Let us learn their names before we grow over them."),
                ("Mother Thistle", "The Unwritten are pulling the Scriptorium down around the Bloomheart. Hold the basin."),
            ],
            "escalation": [
                ("Wolfpack Scout", "Unwritten skirmishers on the ridge! Their guns are cutting the canopy open!"),
                ("the Understory", "The Draft Golem is unwriting the roots faster than I can regrow them."),
                ("Sable-of-Nine-Flights", "Then root what we can and hold the Bloomheart. The forest chooses with us or not at all."),
            ],
            "resolution": [
                ("Sable-of-Nine-Flights", "The Bloom settles over the Hearthline. Some names are already fading into the many."),
                ("the Understory", "The forest remembered everyone. It did not remember everyone's name."),
            ],
            "region": [
                ("Sable-of-Nine-Flights", "The Bloomheart basin is open. I can hear every living thing in it."),
            ],
            "conditional": [
                ("choir.consent_pact", 2, "the Understory", "You taught me to ask before I cut. I am asking the whole forest now."),
                ("choir.rebel_pack_spared", 1, "Mother Thistle", "The packs you spared are singing across the basin. That voice is part of the Bloom."),
                ("choir.listening_grove_held", 2, "Sable-of-Nine-Flights", "The Listening Grove still answers. Let the Great Bloom remember how to listen."),
                ("choir.red_harvest_reckoning", 2, "Mother Thistle", "The Red Harvest taught us the cost of plenty. Let this Bloom be worth it."),
                ("choir.asking_grove_held", 1, "Sable-of-Nine-Flights", "The Asking Grove held against the raid. We are still learning to ask before we bloom."),
                ("choir.red_canopy_taken", 1, "the Understory", "The Red Canopy carried our grief into the granary. Let the Great Bloom remember that cost."),
            ],
        },
        "barks": [
            {
                "id": "choir_06_bark_spire",
                "eventKind": "first_building_built",
                "speaker": "Brood Grove",
                "flipbook": "buildings_choir_spore_spire",
                "text": "Spore Spire grown. The canopy's reach will now cover the whole basin.",
            },
            {
                "id": "choir_06_bark_golem",
                "eventKind": "boss_spotted",
                "speaker": "Quillback Elder",
                "flipbook": "units_choir_mammoth",
                "text": "The Draft Golem is tearing through the roots! Bring it down before the Bloom closes!",
            },
            {
                "id": "choir_06_bark_heart",
                "eventKind": "objective_halfway",
                "speaker": "Sable-of-Nine-Flights",
                "flipbook": "units_choir_chorister",
                "text": "Bloomheart is half-held. Keep the canopy open for every name still here!",
            },
        ],
        "outcomes": [
            outcome(
                "great_bloom",
                "The Great Bloom",
                "The forest remembered everyone. It did not remember everyone's name.",
                ["break_unwritten_scriptorium", "fell_draft_golem", "keep_bloomheart_open"],
                None,
                {"choir.great_bloom_promise": 2},
            ),
            outcome(
                "bloom_cost",
                "The Bloom's Price",
                "The canopy grew, and some names were lost in the many.",
                [],
                None,
                {"choir.great_bloom_promise": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.05a2 — The Asking Grove (Release B branch deepening, restraint path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.05a2",
        "group": "choir",
        "race": "choir",
        "act": "ACT II - THE PRUNING",
        "order": 6,
        "title": "The Asking Grove",
        "subtitle": "Restraint branch — Choir and Rorgh hold a listening circle against the Overchorus raid",
        "briefing": (
            "The Understory practices asking. When an Overchorus raid tries to 'welcome' the grove anyway, "
            "hold the Asking Grove listening circle with Choir and Rorgh voices together, then keep the chorus relay from being forced."
        ),
        "storyRecap": "A question held open is a stronger boundary than a wall.",
        "levelKind": "control_network_defense",
        "hingeEventId": "forced_welcomes",
        "enemyRace": "rorgh",
        "width": 42,
        "height": 26,
        "biome": "heartgrove",
        "seed": 2008,
        "topology": "drowned_delta",
        "economy": True,
        "bases": [
            _base((8.6, 13.0), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((33.4, 13.0), 180.0, slot=1, main=True, profile=(8, 2)),
        ],
        "mapName": "The Asking Grove",
        "mapDescription": "Hinge Event: Forced Welcomes — the Asking Grove listening circle raided by the Overchorus.",
        "startingResources": {"loam": 1050, "lumen": 360},
        "startingForces": {
            "player": [
                "choir.forager", "choir.forager", "choir.forager", "choir.wolfpack",
                "choir.wolfpack", "choir.spitter", "choir.quillback", "choir.rootweaver",
                "choir.blastcap_beetle", "choir.chorister", "choir.tide_serpent", "choir.storm_owl",
            ],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.visitor"],
        },
        "requiresMissions": ["choir.05a"],
        "failOnHeadquartersLoss": True,
        "parTicks": 5600,
        "mid_tick": 960,
        "late_tick": 2700,
        "heroTag": "sable",
        "primaryAreaId": "asking_grove_circle",
        "areas": [
            area("asking_grove_circle", "Asking Grove Circle", (20.4, 12.6), 2.8, "#86e08c"),
            area("chorus_relay_spire", "Chorus Relay Spire", (28.6, 15.6), 2.4, "#f5c45b"),
            area("holdout_sanctuary", "Earthan Holdout Sanctuary", (29.2, 9.2), 2.4, "#55d6ff"),
        ],
        "props": [
            prop("asking_grove_ring", "shrine", (20.4, 12.6), tag="asking_grove_ring", label="Asking Grove Ring", scale=1.4, glow="#86e08c"),
            prop("choir_relay_spire_prop", "beacon", (28.6, 15.6), tag="chorus_relay_spire", label="Chorus Relay Spire", scale=1.5, glow="#f5c45b"),
            prop("choir_holdout_sanctuary", "shrine", (29.2, 9.2), tag="holdout_sanctuary", label="Earthan Holdout Sanctuary", scale=1.3, glow="#55d6ff"),
        ],
        "quietZones": [
            quiet_zone("asking_grove_quiet", "Asking Grove Listening Mist", (20.6, 12.8), 2.7, effect="vision_blind", severity=0.24, expand_per_tick=0.0012, max_radius=4.6, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_asking", 0, "choir.chorister", (10.0, 13.4), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("rorgh_listener", 0, "rorgh.cantor", (11.2, 14.6), tag="rorgh_listener", displayName="Cantor Ilun", storyRole="guest", facingDeg=0, hpMultiplier=0.8, damageMultiplier=0.7),
            _u("overchorus_herald", 1, "rorgh.chanter", (28.6, 15.6), tag="overchorus_raider_lead", displayName="Overchorus Raid Herald", storyRole="guest", initialOrder="hold", facingDeg=180),
        ],
        "watchtowers": [(15.0, 12.8), (28.6, 15.6)],
        "destructibles": [(17.0, 16.4), (30.2, 11.0)],
        "objectives": [
            obj("hold_listening_circle", "Hold the Asking Grove listening circle for 160 ticks", "capture", True, areaId="asking_grove_circle", targetTicks=160, targetCount=1),
            obj("keep_grove_defended", "Keep the Asking Grove defended for 2300 ticks", "survive_ticks", True, targetTicks=2300),
            obj("hold_chorus_relay", "Hold the Chorus Relay Spire for 110 ticks", "capture", False, areaId="chorus_relay_spire", targetTicks=110, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "overchorus_first_welcome",
                "name": "Overchorus raiders attempt a forced welcome",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 880}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetAreaId": "chorus_relay_spire", "tag": "overchorus_welcomers", "postSpawnOrder": "attack_move", "orderTargetAreaId": "asking_grove_circle"},
                    {"kind": "show_dialogue", "speaker": "Sable-of-Nine-Flights", "text": "They call it a welcome. We call it a question they never asked. Hold the circle!"},
                ],
            },
            {
                "id": "overchorus_raid_wave",
                "name": "The Overchorus raid presses the sanctuary",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1720}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetAreaId": "holdout_sanctuary", "tag": "overchorus_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.visitor", "count": 1, "targetAreaId": "chorus_relay_spire", "tag": "overchorus_visitor"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "chorus_relay_spire"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Sable-of-Nine-Flights", "The Understory practices asking here. Every root waits for an answer before it grows."),
                ("the Understory", "And the Overchorus comes to welcome us without one. Hold the listening circle open anyway."),
                ("Cantor Ilun", "The Communion stands beside the Choir. A welcome with no question is only a capture."),
            ],
            "escalation": [
                ("Wolfpack Scout", "Overchorus raiders on the relay ridge! They are singing the grove into one forced note!"),
                ("Sable-of-Nine-Flights", "Do not answer force with force. Hold the circle, keep the relay open, and make them hear a question."),
                ("Cantor Ilun", "They think silence is consent. Let the whole grove say no together."),
            ],
            "resolution": [
                ("Sable-of-Nine-Flights", "The Asking Grove held. Two peoples listened to the same no, and neither was folded into the other."),
                ("the Understory", "I asked before I acted. The forest answered with its own names."),
            ],
            "region": [
                ("Sable-of-Nine-Flights", "The Asking Grove circle is awake. I can hear Rorgh and Choir voices asking at once."),
            ],
            "conditional": [
                ("choir.listening_grove_held", 2, "Sable-of-Nine-Flights", "The Listening Grove held clean once. Now the Asking Grove must hold without a wall."),
                ("choir.listening_grove_held", 1, "Sable-of-Nine-Flights", "The Listening Grove held once. Now the Asking Grove must hold without a wall."),
                ("choir.consent_pact", 2, "the Understory", "You kept the consent pact from the nursery. I am still asking before every root."),
                ("earthans.open_gate_kept", 1, "Cantor Ilun", "The Earthans kept an open gate. Let this grove keep its question open the same way."),
            ],
        },
        "barks": [
            {
                "id": "choir_05a2_bark_owl",
                "eventKind": "first_unit_trained",
                "speaker": "Spitter Clutch",
                "flipbook": "units_choir_storm_owl",
                "text": "Storm Owls aloft over the mist. They see the Overchorus raid before it reaches the circle.",
            },
            {
                "id": "choir_05a2_bark_circle",
                "eventKind": "objective_halfway",
                "speaker": "Hearthroot Voice",
                "flipbook": "buildings_choir_hearthroot",
                "text": "The listening circle is half-held. Keep the Choir and Rorgh voices steady!",
            },
            {
                "id": "choir_05a2_bark_sable",
                "eventKind": "hero_low_hp",
                "speaker": "Wolfpack Scout",
                "flipbook": "units_choir_wolfpack",
                "text": "Sable is wounded! The ringing circle still needs a voice at its center!",
            },
        ],
        "outcomes": [
            outcome(
                "asking_grove_answered",
                "The Asking Grove Holds",
                "The circle holds, the grove survives the Overchorus raid, and the chorus relay stays open.",
                ["hold_listening_circle", "keep_grove_defended", "hold_chorus_relay"],
                "choir.06",
                {"choir.asking_grove_held": 2},
            ),
            outcome(
                "asking_grove_strained",
                "The Question Remains Open",
                "The grove withstands the forced welcome, though the relay carries a scar.",
                [],
                "choir.06",
                {"choir.asking_grove_held": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# choir.05b2 — The Red Canopy (Release B branch deepening, cull path)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "choir.05b2",
        "group": "choir",
        "race": "choir",
        "act": "ACT II - THE PRUNING",
        "order": 8,
        "title": "The Red Canopy",
        "subtitle": "Cull branch — a tidal crossing into the Earthan granary citadel",
        "briefing": (
            "On the cull path, the Choir carries its grief into the Earthan breadbasket. "
            "Cross the tidal terraces as the ford opens and closes, break the granary citadel garrison, and hold the Red Canopy."
        ),
        "storyRecap": "Grief carried into a granary can become harvest or ruin, depending on who holds the canopy.",
        "levelKind": "tidal_assault",
        "enemyRace": "earthans",
        "width": 51,
        "height": 31,
        "biome": "drowned_terrace",
        "seed": 2009,
        "topology": "horizontal_fords",
        "topology_params": {"offset_y": 0, "bridge_cols": [14, 36]},
        "economy": True,
        "bases": [
            _base((9.0, 15.5), 0.0, slot=0, main=True, profile=(8, 2)),
            _base((42.0, 15.5), 180.0, slot=1, main=True, profile=(12, 3)),
        ],
        "mapName": "The Red Canopy",
        "mapDescription": "Cull branch — dynamic tidal crossing into the Earthan granary citadel.",
        "startingResources": {"loam": 1080, "lumen": 380},
        "startingForces": {
            "player": [
                "choir.forager", "choir.forager", "choir.forager", "choir.wolfpack",
                "choir.wolfpack", "choir.spitter", "choir.spitter", "choir.quillback",
                "choir.rootweaver", "choir.blastcap_beetle", "choir.chorister",
                "choir.mammoth", "choir.hornet_cloud",
            ],
            "enemy": ["earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.repeater_crossbow", "earthans.firecart", "earthans.jade_ox"],
        },
        "requiresMissions": ["choir.05b"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6400,
        "mid_tick": 1100,
        "late_tick": 3300,
        "heroTag": "mother_thistle",
        "primaryAreaId": "red_canopy_citadel",
        "areas": [
            area("red_canopy_citadel", "Red Canopy Citadel", (31.4, 12.4), 2.8, "#ff8f6b"),
            rect_area("tidal_crossing_shallows", "Tidal Crossing Ford", (21.0, 14.0), (31.0, 17.0), "#55d6ff"),
            area("granary_storehouse", "Granary Storehouse", (38.2, 11.6), 2.4, "#f5c45b"),
            area("red_canopy_landing", "Red Canopy Landing", (16.8, 12.2), 2.3, "#86e08c"),
        ],
        "props": [
            prop("red_canopy_crown", "shrine", (31.4, 12.4), tag="red_canopy_crown", label="The Red Canopy", scale=1.6, glow="#ff8f6b"),
            prop("granary_silo_prop", "ruined_ark", (38.2, 11.6), tag="granary_storehouse_prop", label="Earthan Granary Storehouse", scale=1.5, glow="#f5c45b"),
            prop("tidal_ford_marker", "memory_pillar", (26.0, 13.4), tag="tidal_ford_marker", label="Tidal Ford Marker", scale=1.2, glow="#55d6ff"),
        ],
        "quietZones": [
            quiet_zone("red_canopy_mire", "Red Canopy Tidal Mire", (30.8, 12.6), 2.9, effect="slow_and_mute", severity=0.25, expand_per_tick=0.0015, max_radius=4.9, anchor_tag="mother_thistle")
        ],
        "preplacedUnits": [
            _u("thistle_red_canopy", 0, "choir.mammoth", (10.4, 15.8), tag="mother_thistle", displayName="Mother Thistle", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0, hpMultiplier=0.85, damageMultiplier=0.75),
            _u("sable_red_canopy", 0, "choir.chorister", (11.6, 14.2), tag="sable_escort", displayName="Sable-of-Nine-Flights", storyRole="guest", facingDeg=0),
        ],
        "watchtowers": [(16.8, 12.2), (37.0, 19.4)],
        "destructibles": [(18.2, 19.4), (34.6, 9.4)],
        "objectives": [
            obj("break_granary_citadel", "Break every Earthan structure in the granary citadel", "destroy_all_enemy_buildings", True),
            obj("hold_red_canopy", "Hold the Red Canopy Citadel for 150 ticks", "capture", True, areaId="red_canopy_citadel", targetTicks=150, targetCount=1),
            obj("hold_granary_storehouse", "Hold the Granary Storehouse for 110 ticks", "capture", False, areaId="granary_storehouse", targetTicks=110, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "tidal_ford_opens",
                "name": "The tide drops and opens the central ford",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 280}],
                "tasks": [
                    {"kind": "modify_terrain", "targetAreaId": "tidal_crossing_shallows", "state": "shallow", "killMode": "rescue"},
                    {"kind": "show_dialogue", "speaker": "Mother Thistle", "text": "The tide is falling. Cross the central ford before the granary wakes."},
                ],
            },
            {
                "id": "tidal_ford_deepens",
                "name": "The tide returns and closes the ford",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1750}],
                "tasks": [
                    {"kind": "modify_terrain", "targetAreaId": "tidal_crossing_shallows", "state": "deep", "killMode": "rescue"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "tidal_crossing_shallows"},
                ],
            },
            {
                "id": "granary_firecart_wave",
                "name": "Earthan firecarts roll from the granary",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1080},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "red_canopy_citadel", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "earthans.firecart", "count": 2, "targetAreaId": "granary_storehouse", "tag": "granary_firecarts", "postSpawnOrder": "attack_move", "orderTargetAreaId": "red_canopy_citadel"},
                    {"kind": "show_dialogue", "speaker": "Mother Thistle", "text": "Remember them, even the ones we chose against. Now hold the Red Canopy."},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Mother Thistle", "The Earthans built their breadbasket on a drowned terrace. The tide decides who can walk in."),
                ("the Understory", "We carry our grief into their granary. Do not let grief become only appetite."),
                ("Sable-of-Nine-Flights", "The ford will open when the tide falls. Cross, hold the canopy, and remember every root."),
            ],
            "escalation": [
                ("Quillback Elder", "The central ford is open! Choir packs are crossing the shallow terraces!"),
                ("Mother Thistle", "Earthan firecarts are rolling from the storehouse. Keep the canopy between them and our packs."),
                ("the Understory", "When the tide returns, the ford will close again. Hold the citadel before it does."),
            ],
            "resolution": [
                ("Mother Thistle", "The Red Canopy flies over the granary. Let the forest remember who grew it and who grieved."),
                ("the Understory", "I asked the forest before I cut. It answered with the cost."),
            ],
            "region": [
                ("Mother Thistle", "The Red Canopy Citadel is in reach. Every granary door is shut against the tide."),
            ],
            "conditional": [
                ("choir.red_harvest_reckoning", 2, "Mother Thistle", "The Red Harvest was answered cleanly. This canopy carries that memory into the granary."),
                ("choir.red_harvest_reckoning", 1, "Mother Thistle", "The Red Harvest taught us what the cull costs. This canopy carries that memory."),
                ("choir.consent_pact", 0, "the Understory", "There was no consent on the cull path. I carry that silence into the granary."),
                ("choir.rebel_pack_spared", 0, "Sable-of-Nine-Flights", "We did not spare the rebel packs. Their song is still in the roots we follow."),
            ],
        },
        "barks": [
            {
                "id": "choir_05b2_bark_tide",
                "eventKind": "objective_halfway",
                "speaker": "Spitter Clutch",
                "flipbook": "units_choir_tide_serpent",
                "text": "The tidal ford is half-crossed! Keep the packs moving before the water climbs!",
            },
            {
                "id": "choir_05b2_bark_hornet",
                "eventKind": "first_unit_trained",
                "speaker": "Forager Choir",
                "flipbook": "units_choir_hornet_cloud",
                "text": "Hornet clouds rise over the granary. Their sting will find every Earthan crew.",
            },
            {
                "id": "choir_05b2_bark_thistle",
                "eventKind": "hero_low_hp",
                "speaker": "Brood Grove",
                "flipbook": "buildings_choir_elder_glade",
                "text": "Mother Thistle is wounded! Close the canopy around her before the firecarts arrive!",
            },
        ],
        "outcomes": [
            outcome(
                "red_canopy_complete",
                "The Red Canopy",
                "Every Earthan granary structure falls, the citadel and storehouse hold, and the tide does not close on the Choir.",
                ["break_granary_citadel", "hold_red_canopy", "hold_granary_storehouse"],
                "choir.06",
                {"choir.red_canopy_taken": 2},
            ),
            outcome(
                "red_canopy_grief",
                "The Canopy Takes Root",
                "The granary citadel falls and the Red Canopy holds, though the tide took its share.",
                [],
                "choir.06",
                {"choir.red_canopy_taken": 1},
            ),
        ],
    }
)
