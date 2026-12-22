"""Finale — The Fifth Register: four coalition perspectives including the new finale.00."""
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
# finale.00 — The First Refusal (NEW: Rorgh primary + allied coalition)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "finale.00",
        "group": "finale",
        "race": "rorgh",
        "act": "FINALE - THE FIFTH REGISTER",
        "order": 0,
        "title": "The First Refusal",
        "subtitle": "The Threshold of Refusal — Rorgh perspective",
        "briefing": (
            "Before the Long Garden opens, the First Voice returns carrying the Overchorus's shame. "
            "Hold the Threshold of Refusal with the allied Earthan, Choir, and Unwritten commanders against the Curator's forced-unity echo and Overchorus remnant."
        ),
        "storyRecap": "The Communion's gift to the coalition is not another Welcome: it is the sacred right to refuse.",
        "levelKind": "finale_coalition",
        "enemyRace": "rorgh",
        "alliedAi": ["earthans", "choir", "unwritten"],
        "width": 50,
        "height": 28,
        "biome": "ninefold_sanctum",
        "seed": 5000,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((9.5, 14.0), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((40.5, 14.0), 180.0, slot=4, main=True, profile=(12, 3)),
        ],
        "mapName": "The First Refusal",
        "mapDescription": "Finale 00 — the Threshold of Refusal before the Long Garden opens.",
        "startingResources": {"loam": 1150, "lumen": 440},
        "startingForces": {
            "player": ["rorgh.pilgrim", "rorgh.pilgrim", "rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.cantor", "rorgh.censer", "rorgh.shepherd", "rorgh.herald", "rorgh.seraph", "rorgh.weaver", "rorgh.hymn"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor", "rorgh.censer"],
        },
        "requiresMissions": ["earthans.06", "choir.06", "rorgh.06", "unwritten.06"],
        "failOnHeadquartersLoss": True,
        "parTicks": 6800,
        "mid_tick": 1250,
        "late_tick": 3500,
        "heroTag": "first_voice",
        "primaryAreaId": "threshold_refusal",
        "areas": [
            area("threshold_refusal", "Threshold of Refusal", (25.0, 14.0), 3.0, "#f5c45b"),
            area("refusal_bell", "Refusal Bell", (25.8, 17.4), 2.4, "#8fe6ff"),
            area("overchorus_echo", "Overchorus Echo", (34.0, 10.4), 2.5, "#ff8f6b"),
        ],
        "props": [
            prop("refusal_threshold", "shrine", (25.0, 14.0), tag="threshold_of_refusal", label="Threshold of Refusal", scale=1.9, glow="#f5c45b"),
            prop("refusal_bell_prop", "beacon", (25.8, 17.4), tag="refusal_bell_prop", label="Bell of Refusal", scale=1.3, glow="#8fe6ff"),
            prop("overchorus_echo_prop", "quiet_scar", (34.0, 10.4), tag="overchorus_echo_prop", label="Overchorus Forced-Unity Echo", scale=1.5, glow="#ff7043"),
        ],
        "quietZones": [
            quiet_zone("forced_unity_echo", "Forced-Unity Echo", (33.8, 10.4), 2.8, effect="anchor_drain", severity=0.28, expand_per_tick=0.0015, max_radius=5.0, anchor_tag="first_voice")
        ],
        "preplacedUnits": [
            _u("first_voice_f0", 0, "rorgh.shepherd", (11.0, 14.4), tag="first_voice", displayName="the First Voice", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("ilun_f0", 0, "rorgh.cantor", (12.2, 13.0), tag="cantor_ilun", displayName="Cantor Ilun", storyRole="guest", facingDeg=0),
            _u("ally_earthans_ye", 1, "earthans.augur", (12.0, 15.0), tag="ally_earthans_ye", displayName="Archivist Ye", storyRole="guest", facingDeg=0),
            _u("ally_earthans_a", 1, "earthans.banner_guard", (13.0, 14.6), tag="ally_earthans", displayName="Coalition Banner Guard", facingDeg=0),
            _u("ally_earthans_b", 1, "earthans.repeater_crossbow", (13.0, 13.6), tag="ally_earthans", displayName="Coalition Crossbow", facingDeg=0),
            _u("ally_choir_sable", 2, "choir.chorister", (11.6, 12.4), tag="ally_choir_sable", displayName="Sable-of-Nine-Flights", storyRole="guest", facingDeg=0),
            _u("ally_choir_a", 2, "choir.wolfpack", (12.8, 12.2), tag="ally_choir", displayName="Coalition Wolfpack", facingDeg=0),
            _u("ally_choir_b", 2, "choir.spitter", (13.2, 11.4), tag="ally_choir", displayName="Coalition Spitter", facingDeg=0),
            _u("ally_unwritten_quill", 3, "unwritten.skirmisher", (11.2, 15.8), tag="ally_unwritten_quill", displayName="Quill", storyRole="guest", facingDeg=0),
            _u("ally_unwritten_a", 3, "unwritten.eraser", (12.4, 16.2), tag="ally_unwritten", displayName="Coalition Eraser", facingDeg=0),
            _u("ally_unwritten_b", 3, "unwritten.marginal", (13.4, 15.7), tag="ally_unwritten", displayName="Coalition Marginal", facingDeg=0),
            _u("boss_overchorus_f0", 4, "rorgh.weaver", (34.0, 10.4), tag="boss_overchorus_echo", displayName="The Overchorus Remnant", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.3, damageMultiplier=0.85, bossPhases=[{"name": "Forced Chorus", "healthPercentThreshold": 0.66}, {"name": "No Door Left", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(19.4, 13.6), (31.6, 16.6)],
        "destructibles": [(18.0, 18.4), (32.2, 10.0)],
        "objectives": [
            obj("hold_threshold_refusal", "Hold the Threshold of Refusal for 150 ticks", "capture", True, areaId="threshold_refusal", targetTicks=150, targetCount=1),
            obj("defeat_overchorus_remnant", "Defeat the Overchorus Remnant", "boss", True, unitType="rorgh.weaver", targetCount=1),
            obj("ring_refusal_bell", "Hold the Refusal Bell for 120 ticks", "capture", False, areaId="refusal_bell", targetTicks=120, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "forced_unity_wave",
                "name": "The Curator's echo presses the threshold",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [
                    {"kind": "elapsed_ticks", "operator": ">=", "ticks": 1280},
                    {"kind": "unit_in_area", "owner": "player", "areaId": "threshold_refusal", "count": 1},
                ],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [31.4, 13.0], "tag": "forced_unity_guard", "postSpawnOrder": "attack_move", "orderTargetAreaId": "threshold_refusal"},
                    {"kind": "show_dialogue", "speaker": "the First Voice", "text": "The echo wants every door closed. Hold the Threshold open with all four voices!"},
                ],
            },
            {
                "id": "overchorus_chant_wave",
                "name": "Overchorus remnant raises a compulsion chord",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2450}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [31.8, 12.0], "tag": "remnant_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.censer", "count": 1, "targetPosition": [33.2, 14.2], "tag": "remnant_censer"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "threshold_refusal"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the First Voice", "Before the Long Garden opens, let the Communion give one gift that costs us everything: the right to say no."),
                ("Cantor Ilun", "The Overchorus remnant and the Curator's echo are coming to close every door. Hold the Threshold."),
                ("Archivist Ye", "Earthan banners stand with you. We have seen what happens when a garden decides for everyone."),
            ],
            "escalation": [
                ("Willbearer Line", "The Overchorus Remnant is binding the echo into one forced chord! Hold the Threshold!"),
                ("the First Voice", "I did not come to make another Welcome. I came to build a door that opens from both sides."),
                ("Sable-of-Nine-Flights", "The Choir's roots will hold the bell. Do not let the echo fold us together."),
            ],
            "resolution": [
                ("Cantor Ilun", "The Threshold holds. The Curator's echo is quiet; the Overchorus remnant is answered."),
                ("the First Voice", "The coalition has its refusal. Now let us carry it into the Long Garden."),
            ],
            "region": [
                ("the First Voice", "The Threshold of Refusal is awake. Every ally here is standing on their own two feet."),
            ],
            "conditional": [
                ("rorgh.first_refusal_honored", 2, "Cantor Ilun", "You let refusal stand at the synod. That is the door we are defending now."),
                ("rorgh.first_refusal_honored", 1, "Cantor Ilun", "You honored the first refusal on the Mercy of Tides. It grew into this Threshold."),
                ("rorgh.one_choir_promise", 2, "the First Voice", "The One Choir you built kept a door open. Let it stand here beside three other peoples."),
                ("rorgh.one_choir_promise", 1, "the First Voice", "The One Choir cost more than we admitted. This Threshold must cost us less."),
            ],
        },
        "barks": [
            {
                "id": "finale_00_bark_echo",
                "eventKind": "boss_spotted",
                "speaker": "Reliquary Bell",
                "flipbook": "units_rorgh_weaver",
                "text": "The Overchorus Remnant is in the echo! Break it before it closes the Threshold!",
            },
            {
                "id": "finale_00_bark_threshold",
                "eventKind": "objective_halfway",
                "speaker": "Willbearer Line",
                "flipbook": "units_rorgh_willbearer",
                "text": "Threshold is half-held! Coalition lines are answering the bell!",
            },
            {
                "id": "finale_00_bark_voice",
                "eventKind": "hero_low_hp",
                "speaker": "Pilgrim Choir",
                "flipbook": "units_rorgh_pilgrim",
                "text": "The First Voice is faltering! Ring the bell around our speaker!",
            },
        ],
        "outcomes": [
            outcome(
                "refusal_honored",
                "The First Refusal Honored",
                "The Threshold holds, the Overchorus Remnant falls, and the Refusal Bell rings.",
                ["hold_threshold_refusal", "defeat_overchorus_remnant", "ring_refusal_bell"],
                "finale.01",
                {"finale.first_refusal_pact": 2},
            ),
            outcome(
                "refusal_strained",
                "The Refusal Stands",
                "The Threshold holds against the forced-unity echo, though the bell did not ring clean.",
                [],
                "finale.01",
                {"finale.first_refusal_pact": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# finale.01 — The Long Garden (Earthans primary + allied coalition)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "finale.01",
        "group": "finale",
        "race": "earthans",
        "act": "FINALE - THE FIFTH REGISTER",
        "order": 1,
        "title": "The Long Garden",
        "subtitle": "The Memory Register — Earthan perspective",
        "briefing": (
            "At the Long Garden, Wen Sora refuses to claim Memory alone: the Concord opens the gate for all four peoples. "
            "Open the Memory Register while allied Choir, Rorgh, and Unwritten commanders hold the flanks against the Curator's guardians."
        ),
        "storyRecap": "Memory only becomes a Fifth Register when it makes room for the other three.",
        "levelKind": "finale_coalition",
        "enemyRace": "unwritten",
        "alliedAi": ["choir", "rorgh", "unwritten"],
        "width": 50,
        "height": 29,
        "biome": "ninefold_sanctum",
        "seed": 5001,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((9.5, 14.5), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((40.5, 14.5), 180.0, slot=4, main=True, profile=(12, 3)),
        ],
        "mapName": "The Long Garden",
        "mapDescription": "Finale 01 — the Long Garden's Memory Register held by a four-people coalition.",
        "startingResources": {"loam": 1180, "lumen": 450},
        "startingForces": {
            "player": ["earthans.artisan", "earthans.artisan", "earthans.banner_guard", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart", "earthans.dragon_cannon", "earthans.jade_ox", "earthans.augur", "earthans.dragon_junk", "earthans.sky_lantern", "earthans.censor"],
            "enemy": ["unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal", "unwritten.marginal", "unwritten.eraser", "unwritten.redactor"],
        },
        "requiresMissions": ["finale.00"],
        "failOnHeadquartersLoss": True,
        "parTicks": 7000,
        "mid_tick": 1300,
        "late_tick": 3700,
        "heroTag": "archivist_ye",
        "primaryAreaId": "memory_register",
        "areas": [
            area("memory_register", "Memory Register", (25.0, 14.5), 3.0, "#f5c45b"),
            area("garden_gate", "Long Garden Gate", (25.8, 18.0), 2.4, "#55d6ff"),
            area("curator_flank", "Curator Flank", (34.4, 11.2), 2.5, "#9d7cff"),
        ],
        "props": [
            prop("long_garden_memory", "memory_monolith", (25.0, 14.5), tag="memory_register_prop", label="Memory Register", scale=2.0, glow="#f5c45b"),
            prop("long_garden_gate", "shrine", (25.8, 18.0), tag="long_garden_gate", label="Long Garden Gate", scale=1.4, glow="#55d6ff"),
            prop("long_garden_wreck", "wreck", (36.0, 17.4), tag="curator_guardian_wreck", label="Curator Guardian Wreck", scale=1.5, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("long_garden_quiet", "Long Garden Quiet Veil", (34.2, 17.4), 2.9, effect="vision_blind", severity=0.24, expand_per_tick=0.0014, max_radius=5.0, anchor_tag="archivist_ye")
        ],
        "preplacedUnits": [
            _u("ye_f1", 0, "earthans.augur", (10.8, 14.8), tag="archivist_ye", displayName="Archivist Ye", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("han_f1", 0, "earthans.banner_guard", (12.0, 13.4), tag="han_rui", displayName="General Han Rui", storyRole="guest", facingDeg=0),
            _u("ally_choir_sable_f1", 1, "choir.chorister", (11.8, 15.4), tag="ally_choir_sable", displayName="Sable-of-Nine-Flights", storyRole="guest", facingDeg=0),
            _u("ally_choir_a", 1, "choir.wolfpack", (13.0, 15.0), tag="ally_choir", displayName="Coalition Wolfpack", facingDeg=0),
            _u("ally_choir_b", 1, "choir.spitter", (13.0, 14.0), tag="ally_choir", displayName="Coalition Spitter", facingDeg=0),
            _u("ally_rorgh_voice_f1", 2, "rorgh.shepherd", (11.4, 12.8), tag="ally_rorgh_voice", displayName="the First Voice", storyRole="guest", facingDeg=0),
            _u("ally_rorgh_a", 2, "rorgh.willbearer", (12.6, 12.6), tag="ally_rorgh", displayName="Coalition Willbearer", facingDeg=0),
            _u("ally_rorgh_b", 2, "rorgh.chanter", (13.0, 11.8), tag="ally_rorgh", displayName="Coalition Chanter", facingDeg=0),
            _u("ally_unwritten_quill_f1", 3, "unwritten.skirmisher", (11.0, 16.2), tag="ally_unwritten_quill", displayName="Quill", storyRole="guest", facingDeg=0),
            _u("ally_unwritten_a", 3, "unwritten.eraser", (12.2, 16.6), tag="ally_unwritten", displayName="Coalition Eraser", facingDeg=0),
            _u("ally_unwritten_b", 3, "unwritten.marginal", (13.2, 16.0), tag="ally_unwritten", displayName="Coalition Marginal", facingDeg=0),
        ],
        "watchtowers": [(19.4, 14.0), (31.6, 17.0)],
        "destructibles": [(18.0, 18.8), (32.2, 10.4)],
        "objectives": [
            obj("open_memory_register", "Open the Memory Register for 180 ticks", "capture", True, areaId="memory_register", targetTicks=180, targetCount=1),
            obj("break_curator_guardians", "Break the Curator's Scriptorium guardians", "destroy_enemy_headquarters", True),
            obj("hold_garden_gate", "Hold the Long Garden Gate for 140 ticks", "capture", False, areaId="garden_gate", targetTicks=140, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "curator_guardian_wave",
                "name": "Curator guardians answer the Memory Register",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1320}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.skirmisher", "count": 2, "targetPosition": [31.6, 16.6], "tag": "guardian_skirmishers", "postSpawnOrder": "attack_move", "orderTargetAreaId": "memory_register"},
                    {"kind": "show_dialogue", "speaker": "Chancellor Wen Sora", "text": "The gate is open for every people. Hold the register while they come through!"},
                ],
            },
            {
                "id": "guardian_marginal_wave",
                "name": "Curator marginals cut the garden flank",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2500}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.marginal", "count": 2, "targetPosition": [30.4, 10.2], "tag": "guardian_marginals"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.eraser", "count": 1, "targetPosition": [32.4, 12.4], "tag": "guardian_eraser"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "memory_register"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("Chancellor Wen Sora", "We did not come to the Long Garden to claim Memory alone. Open the gate for all four peoples."),
                ("Archivist Ye", "The Memory Register is here. It will hold every name we bring to it—not only Earth's."),
                ("the Curator", "You would open the one pass to everyone? That is not survival. That is a crowd."),
            ],
            "escalation": [
                ("Banner Guard", "Curator guardians on the flank! They are trying to close the register before we finish opening it!"),
                ("Sable-of-Nine-Flights", "Our roots are holding the eastern gate. Keep the Garden open, Wen Sora!"),
                ("Chancellor Wen Sora", "Let the other registers speak. Memory is not a wall; it is a doorway with names on both sides."),
            ],
            "resolution": [
                ("Archivist Ye", "The Memory Register is open, and the gate held. The Long Garden has room for four."),
                ("Chancellor Wen Sora", "We kept our promise to the dead. Now we make one to everyone still living."),
            ],
            "region": [
                ("Archivist Ye", "The Memory Register is open. I can hear Earth's dead and a thousand other futures in the same chord."),
            ],
            "conditional": [
                ("finale.first_refusal_pact", 2, "Chancellor Wen Sora", "The First Refusal was honored. That door is why our gate can open without swallowing anyone."),
                ("finale.first_refusal_pact", 1, "Chancellor Wen Sora", "The Threshold of Refusal held. Even a strained refusal teaches a gate how to stay open."),
                ("earthans.sanctuary_promise", 2, "Archivist Ye", "You built the Sanctuary Restored. Now let it become a doorway instead of a wall."),
                ("earthans.sanctuary_promise", 1, "Archivist Ye", "The Sanctuary Cost us more than we said aloud. Let the Long Garden cost less."),
            ],
        },
        "barks": [
            {
                "id": "finale_01_bark_junk",
                "eventKind": "first_unit_trained",
                "speaker": "Chancery Clerk",
                "flipbook": "units_earthans_dragon_junk",
                "text": "Dragon Junk has cleared the Garden orbit. The Concord can hold the whole gate.",
            },
            {
                "id": "finale_01_bark_ye",
                "eventKind": "hero_low_hp",
                "speaker": "Banner Guard",
                "flipbook": "units_earthans_augur",
                "text": "Archivist Ye is hurt! Shield the register before the names scatter!",
            },
            {
                "id": "finale_01_bark_gate",
                "eventKind": "objective_halfway",
                "speaker": "Drill Master",
                "flipbook": "buildings_earthans_chancery",
                "text": "Memory Register is half-open. Coalition banners are holding the gate!",
            },
        ],
        "outcomes": [
            outcome(
                "registers_aligned",
                "The Registers Aligned",
                "The Memory Register opens, the gate is held, and the Curator's guardians fall back.",
                ["open_memory_register", "break_curator_guardians", "hold_garden_gate"],
                "finale.02",
                {"finale.memory_register_opened": 2},
            ),
            outcome(
                "registers_strained",
                "The Register Opens",
                "The Long Garden admits all four peoples, though the gate took a battering.",
                [],
                "finale.02",
                {"finale.memory_register_opened": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# finale.02 — The Unwritten Page (Choir primary + allied coalition)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "finale.02",
        "group": "finale",
        "race": "choir",
        "act": "FINALE - THE FIFTH REGISTER",
        "order": 2,
        "title": "The Unwritten Page",
        "subtitle": "The Succession Register — Choir perspective",
        "briefing": (
            "The Understory tells the Curator: 'I will ask before I cut.' "
            "Hold the Unwritten Page long enough for all four registers to write, keep the grove alive for 2600 ticks, and keep the page margin clear."
        ),
        "storyRecap": "Succession is care, not appetite—even at the end of the world.",
        "levelKind": "finale_coalition",
        "enemyRace": "unwritten",
        "alliedAi": ["earthans", "rorgh", "unwritten"],
        "width": 48,
        "height": 32,
        "biome": "heartgrove",
        "seed": 5002,
        "topology": "two_rivers",
        "topology_params": {"offset1": 0, "offset2": 1, "bridge_row1": 11, "bridge_row2": 20},
        "economy": True,
        "bases": [
            _base((9.2, 16.0), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((38.8, 16.0), 180.0, slot=4, main=True, profile=(12, 3)),
        ],
        "mapName": "The Unwritten Page",
        "mapDescription": "Finale 02 — the Unwritten Page held by a coalition while all four registers write.",
        "startingResources": {"loam": 1180, "lumen": 450},
        "startingForces": {
            "player": ["choir.forager", "choir.forager", "choir.wolfpack", "choir.wolfpack", "choir.spitter", "choir.quillback", "choir.rootweaver", "choir.chorister", "choir.blastcap_beetle", "choir.mammoth", "choir.storm_owl", "choir.skyherd"],
            "enemy": ["unwritten.skirmisher", "unwritten.skirmisher", "unwritten.marginal", "unwritten.marginal", "unwritten.eraser", "unwritten.surveyor"],
        },
        "requiresMissions": ["finale.01"],
        "failOnHeadquartersLoss": True,
        "parTicks": 7100,
        "mid_tick": 1320,
        "late_tick": 3800,
        "heroTag": "sable",
        "primaryAreaId": "unwritten_page",
        "areas": [
            area("unwritten_page", "The Unwritten Page", (24.0, 16.0), 3.0, "#f5e06b"),
            area("page_margin", "Page Margin", (24.8, 20.0), 2.4, "#8fe6ff"),
            area("curator_scriptorium", "Curator Scriptorium", (33.4, 12.0), 2.5, "#9d7cff"),
        ],
        "props": [
            prop("unwritten_page_prop", "memory_monolith", (24.0, 16.0), tag="unwritten_page_prop", label="The Unwritten Page", scale=2.0, glow="#f5e06b"),
            prop("page_margin_prop", "shrine", (24.8, 20.0), tag="page_margin_prop", label="Page Margin", scale=1.3, glow="#8fe6ff"),
            prop("curator_scriptorium_wreck", "wreck", (35.0, 17.8), tag="curator_scriptorium_wreck", label="Curator Scriptorium Wreck", scale=1.5, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("unwritten_page_quiet", "Unwritten Page Quiet Veil", (33.2, 17.8), 2.9, effect="vision_blind", severity=0.24, expand_per_tick=0.0014, max_radius=5.0, anchor_tag="sable")
        ],
        "preplacedUnits": [
            _u("sable_f2", 0, "choir.chorister", (10.8, 16.4), tag="sable", displayName="Sable-of-Nine-Flights", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("thistle_f2", 0, "choir.mammoth", (12.0, 15.0), tag="matriarch", displayName="Mother Thistle", storyRole="guest", facingDeg=0, hpMultiplier=0.8, damageMultiplier=0.7),
            _u("ally_earthans_ye_f2", 1, "earthans.augur", (11.8, 17.0), tag="ally_earthans_ye", displayName="Archivist Ye", storyRole="guest", facingDeg=0),
            _u("ally_earthans_a", 1, "earthans.dragon_cannon", (13.0, 16.6), tag="ally_earthans", displayName="Coalition Dragon Cannon", facingDeg=0),
            _u("ally_earthans_b", 1, "earthans.banner_guard", (13.0, 15.6), tag="ally_earthans", displayName="Coalition Banner Guard", facingDeg=0),
            _u("ally_rorgh_voice_f2", 2, "rorgh.shepherd", (11.4, 14.4), tag="ally_rorgh_voice", displayName="the First Voice", storyRole="guest", facingDeg=0),
            _u("ally_rorgh_a", 2, "rorgh.willbearer", (12.6, 14.2), tag="ally_rorgh", displayName="Coalition Willbearer", facingDeg=0),
            _u("ally_rorgh_b", 2, "rorgh.chanter", (13.0, 13.4), tag="ally_rorgh", displayName="Coalition Chanter", facingDeg=0),
            _u("ally_unwritten_quill_f2", 3, "unwritten.skirmisher", (11.0, 17.8), tag="ally_unwritten_quill", displayName="Quill", storyRole="guest", facingDeg=0),
            _u("ally_unwritten_a", 3, "unwritten.eraser", (12.2, 18.2), tag="ally_unwritten", displayName="Coalition Eraser", facingDeg=0),
            _u("ally_unwritten_b", 3, "unwritten.marginal", (13.2, 17.6), tag="ally_unwritten", displayName="Coalition Marginal", facingDeg=0),
        ],
        "watchtowers": [(18.6, 15.4), (29.4, 17.2)],
        "destructibles": [(17.4, 20.0), (30.6, 12.4)],
        "objectives": [
            obj("hold_unwritten_page", "Hold the Unwritten Page for 180 ticks", "capture", True, areaId="unwritten_page", targetTicks=180, targetCount=1),
            obj("keep_grove_alive", "Keep the living page alive for 2600 ticks", "survive_ticks", True, targetTicks=2600),
            obj("keep_page_margin_clear", "Keep the Page Margin clear for 120 ticks", "capture", False, areaId="page_margin", targetTicks=120, targetCount=1),
        ],
        "triggers_extra": [
            {
                "id": "page_erasure_wave",
                "name": "Curator scriptorium erases the page edge",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1350}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.skirmisher", "count": 2, "targetPosition": [31.4, 15.2], "tag": "page_erasure", "postSpawnOrder": "attack_move", "orderTargetAreaId": "unwritten_page"},
                    {"kind": "show_dialogue", "speaker": "the Understory", "text": "I will ask before I cut. So I am asking all of you: hold this page with me!"},
                ],
            },
            {
                "id": "page_marginals_wave",
                "name": "Marginals bleed out of the Scriptorium",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2550}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.marginal", "count": 2, "targetPosition": [30.6, 11.4], "tag": "page_marginals"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "unwritten.surveyor", "count": 1, "targetPosition": [32.4, 13.4], "tag": "page_surveyor"},
                    {"kind": "spawn_vfx_cue", "state": "rift_pulse", "targetAreaId": "unwritten_page"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Understory", "I will ask before I cut. So I am asking all four peoples to write beside me."),
                ("Sable-of-Nine-Flights", "Hold the Unwritten Page while the registers wake. No one gets edited out of this grove."),
                ("the Curator", "A page that everyone writes becomes a palimpsest. Nothing can be read for certain."),
            ],
            "escalation": [
                ("Wolfpack Scout", "Curator skirmishers at the page edge! They are erasing the margin as we write!"),
                ("Archivist Ye", "The Memory Register is speaking through the page. Hold it steady, Sable!"),
                ("Mother Thistle", "The forest remembered everyone. Let this page remember everyone's name."),
            ],
            "resolution": [
                ("the Understory", "The page is held, and the grove is alive. All four registers wrote in the same ink."),
                ("Sable-of-Nine-Flights", "The forest remembered everyone. Let us learn every name before the story closes."),
            ],
            "region": [
                ("Sable-of-Nine-Flights", "The Unwritten Page is open. Every register is writing at once, and none is erasing."),
            ],
            "conditional": [
                ("finale.memory_register_opened", 2, "Archivist Ye", "The Memory Register opened cleanly. Its names are already settling into this page."),
                ("finale.memory_register_opened", 1, "Archivist Ye", "The Memory Register opened under fire. Its names are rough, but they are written."),
                ("choir.great_bloom_promise", 2, "the Understory", "The Great Bloom remembered everyone. Let this page carry their names into the Fifth Register."),
                ("choir.great_bloom_promise", 1, "the Understory", "The Great Bloom cost us names we could not keep. Let this page keep them."),
            ],
        },
        "barks": [
            {
                "id": "finale_02_bark_hearttree",
                "eventKind": "first_building_built",
                "speaker": "Brood Grove",
                "flipbook": "buildings_choir_hearttree",
                "text": "Hearttree grown at the Garden. Its canopy shelters the whole Unwritten Page.",
            },
            {
                "id": "finale_02_bark_sable",
                "eventKind": "hero_low_hp",
                "speaker": "Wolfpack Scout",
                "flipbook": "units_choir_chorister",
                "text": "Sable is low! Keep the page margin clear until the Chorister recovers!",
            },
            {
                "id": "finale_02_bark_mammoth",
                "eventKind": "objective_halfway",
                "speaker": "Quillback Elder",
                "flipbook": "units_choir_mammoth",
                "text": "Unwritten Page is half-held! The coalition is holding the bridges!",
            },
        ],
        "outcomes": [
            outcome(
                "page_aligned",
                "The Page Aligned",
                "All four registers write on the Unwritten Page while the living grove holds.",
                ["hold_unwritten_page", "keep_grove_alive", "keep_page_margin_clear"],
                "finale.03",
                {"finale.succession_register_tended": 2},
            ),
            outcome(
                "page_frayed",
                "The Page Holds",
                "The page holds long enough for all four registers to write, though its margin frays.",
                [],
                "finale.03",
                {"finale.succession_register_tended": 1},
            ),
        ],
    }
)

# ---------------------------------------------------------------------------
# finale.03 — What Shall We Try Next? (Unwritten primary + 3 endings)
# ---------------------------------------------------------------------------
MISSIONS.append(
    {
        "id": "finale.03",
        "group": "finale",
        "race": "unwritten",
        "act": "FINALE - THE FIFTH REGISTER",
        "order": 3,
        "title": "What Shall We Try Next?",
        "subtitle": "The Fifth Register — three endings",
        "briefing": (
            "The four registers rewrite the Curator instead of destroying it. "
            "Break the final threshold, open the Fifth Register, and complete both optional rites to earn The Fifth Register; "
            "one bonus earns The Unfinished Accord; primary alone leads to A Costly Dawn."
        ),
        "storyRecap": "The Curator's question changes from 'One may pass. Which?' to 'What shall we try next?'",
        "levelKind": "finale_coalition",
        "enemyRace": "rorgh",
        "alliedAi": ["earthans", "choir", "rorgh"],
        "width": 52,
        "height": 32,
        "biome": "ninefold_sanctum",
        "seed": 5003,
        "topology": "central_moat",
        "economy": True,
        "bases": [
            _base((10.0, 16.0), 0.0, slot=0, main=True, profile=(12, 3)),
            _base((42.0, 16.0), 180.0, slot=4, main=True, profile=(12, 3)),
        ],
        "mapName": "What Shall We Try Next?",
        "mapDescription": "Finale 03 — the Heart of the Long Garden and the three ending outcomes.",
        "startingResources": {"loam": 1250, "lumen": 480},
        "startingForces": {
            "player": ["unwritten.draughtsman", "unwritten.draughtsman", "unwritten.skirmisher", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal", "unwritten.surveyor", "unwritten.redactor", "unwritten.revisionist", "unwritten.draft_golem", "unwritten.palewing", "unwritten.treatise"],
            "enemy": ["rorgh.willbearer", "rorgh.willbearer", "rorgh.chanter", "rorgh.chanter", "rorgh.cantor", "rorgh.censer"],
        },
        "requiresMissions": ["finale.02"],
        "failOnHeadquartersLoss": True,
        "parTicks": 7600,
        "mid_tick": 1400,
        "late_tick": 4100,
        "heroTag": "quill_anchor",
        "primaryAreaId": "final_threshold",
        "areas": [
            area("final_threshold", "Final Threshold", (26.1, 16.0), 3.2, "#f5e06b"),
            area("fifth_register_altar", "Fifth Register Altar", (27.0, 20.0), 2.4, "#8fe6ff"),
            area("curator_heart", "Curator's Heart", (35.0, 19.4), 2.6, "#f5c45b"),
        ],
        "props": [
            prop("fifth_register_heart", "memory_monolith", (26.1, 16.0), tag="fifth_register_heart", label="Heart of the Long Garden", scale=2.2, glow="#f5e06b"),
            prop("fifth_register_altar_prop", "shrine", (27.0, 20.0), tag="fifth_register_altar", label="Altar of the Fifth Register", scale=1.6, glow="#8fe6ff"),
            prop("curator_heart_wreck", "wreck", (35.0, 19.4), tag="curator_heart_prop", label="Curator's Heart", scale=1.8, glow="#9d7cff"),
        ],
        "quietZones": [
            quiet_zone("final_quiet", "Curator's Last Quiet", (35.0, 19.2), 3.0, effect="slow_and_mute", severity=0.26, expand_per_tick=0.0014, max_radius=5.2, anchor_tag="quill_anchor")
        ],
        "preplacedUnits": [
            _u("quill_f3", 0, "unwritten.skirmisher", (11.4, 16.4), tag="quill_anchor", displayName="Quill", storyRole="hero", revivePolicy="retreat_and_recover", facingDeg=0),
            _u("draughtsman_f3", 0, "unwritten.draughtsman", (12.6, 15.0), tag="draughtsman_guest", displayName="the Draughtsman", storyRole="guest", facingDeg=0),
            _u("ally_earthans_ye_f3", 1, "earthans.augur", (12.2, 17.0), tag="ally_earthans_ye", displayName="Archivist Ye", storyRole="guest", facingDeg=0),
            _u("ally_earthans_a", 1, "earthans.banner_guard", (13.4, 16.6), tag="ally_earthans", displayName="Coalition Banner Guard", facingDeg=0),
            _u("ally_earthans_b", 1, "earthans.dragon_junk", (13.6, 15.6), tag="ally_earthans", displayName="Coalition Dragon Junk", facingDeg=0),
            _u("ally_choir_sable_f3", 2, "choir.chorister", (11.8, 14.4), tag="ally_choir_sable", displayName="Sable-of-Nine-Flights", storyRole="guest", facingDeg=0),
            _u("ally_choir_a", 2, "choir.mammoth", (13.0, 14.2), tag="ally_choir", displayName="Coalition Mammoth", facingDeg=0),
            _u("ally_choir_b", 2, "choir.spitter", (13.2, 13.4), tag="ally_choir", displayName="Coalition Spitter", facingDeg=0),
            _u("ally_rorgh_voice_f3", 3, "rorgh.shepherd", (11.2, 17.8), tag="ally_rorgh_voice", displayName="the First Voice", storyRole="guest", facingDeg=0),
            _u("ally_rorgh_a", 3, "rorgh.willbearer", (12.4, 18.2), tag="ally_rorgh", displayName="Coalition Willbearer", facingDeg=0),
            _u("ally_rorgh_b", 3, "rorgh.chanter", (13.4, 17.6), tag="ally_rorgh", displayName="Coalition Chanter", facingDeg=0),
            _u("boss_guarantor", 4, "rorgh.weaver", (35.0, 19.4), tag="boss_guarantor", displayName="The Curator's Last Guarantor", storyRole="boss", initialOrder="hold", facingDeg=180, hpMultiplier=1.4, damageMultiplier=0.85, bossPhases=[{"name": "One May Pass", "healthPercentThreshold": 0.66}, {"name": "The Last Refusal", "healthPercentThreshold": 0.33}]),
        ],
        "watchtowers": [(20.4, 14.4), (32.4, 18.4)],
        "destructibles": [(19.6, 20.8), (32.0, 11.4)],
        "objectives": [
            obj("break_final_threshold", "Break the Curator's last threshold guardians", "destroy_enemy_headquarters", True),
            obj("open_fifth_register", "Open the Fifth Register for 200 ticks", "capture", True, areaId="final_threshold", targetTicks=200, targetCount=1),
            obj("keep_fifth_register_open", "Hold the Altar of the Fifth Register for 150 ticks", "capture", False, areaId="fifth_register_altar", targetTicks=150, targetCount=1),
            obj("stabilize_curator_heart", "Stabilize the Curator's Heart for 150 ticks", "capture", False, areaId="curator_heart", targetTicks=150, targetCount=1, requires=["keep_fifth_register_open"]),
        ],
        "triggers_extra": [
            {
                "id": "curator_question_wave",
                "name": "The Curator asks its last question in force",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 1450}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.willbearer", "count": 2, "targetPosition": [33.4, 17.4], "tag": "curator_guard", "postSpawnOrder": "attack_move", "orderTargetAreaId": "final_threshold"},
                    {"kind": "show_dialogue", "speaker": "the Curator", "text": "One may pass. Which? I have asked it for so long that I forgot it was a choice."},
                ],
            },
            {
                "id": "curator_chorus_wave",
                "name": "The old Summons sings one final certainty",
                "enabled": True,
                "repeatable": False,
                "maxExecutions": 1,
                "conditions": [{"kind": "elapsed_ticks", "operator": ">=", "ticks": 2750}],
                "tasks": [
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.chanter", "count": 2, "targetPosition": [32.4, 20.4], "tag": "final_chanters"},
                    {"kind": "spawn_units", "owner": "enemy", "unitTypeId": "rorgh.censer", "count": 1, "targetPosition": [33.6, 18.2], "tag": "final_censer"},
                    {"kind": "spawn_vfx_cue", "state": "beam", "targetAreaId": "final_threshold"},
                ],
            },
        ],
        "lines": {
            "intro": [
                ("the Curator", "One may pass. Which? I have asked that question for ten thousand years and still feared the answer."),
                ("Quill", "We are not here to pass alone, Curator. We are here to rewrite the question."),
                ("Chancellor Wen Sora", "Memory, Succession, Communion, Possibility—all four registers stand together. Let us find out what we can build."),
            ],
            "escalation": [
                ("Draughtsman Crew", "The Curator's Last Guarantor is holding the heart! Break it before the old Summons closes!"),
                ("Sable-of-Nine-Flights", "Succession is holding the page. Keep the altar open for the Fifth Register!"),
                ("the First Voice", "Communion is holding the threshold. No one is outside this time unless they choose to be."),
            ],
            "resolution": [
                ("the Curator", "What shall we try next?"),
                ("Quill", "Something none of us could write alone. Keep the page open, and let us try again tomorrow."),
            ],
            "region": [
                ("Quill", "The Final Threshold is open. I can see four registers writing in the same garden."),
            ],
            "conditional": [
                ("finale.succession_register_tended", 2, "Sable-of-Nine-Flights", "The Succession Register was tended cleanly. Its roots are holding this threshold."),
                ("finale.succession_register_tended", 1, "Sable-of-Nine-Flights", "The Succession Register held, though its margin frayed. It is enough."),
                ("earthans.sanctuary_promise", 2, "Chancellor Wen Sora", "The Sanctuary Restored taught us to keep our promises to the living. Here is the largest one."),
                ("choir.great_bloom_promise", 2, "the Understory", "The forest remembered everyone. Let this Fifth Register remember every name."),
                ("rorgh.one_choir_promise", 2, "the First Voice", "No one was only themselves. Here, at last, no one is only one register."),
                ("unwritten.open_sea_promise", 2, "the Draughtsman", "No one's tomorrow was decided. Let us decide this one together."),
            ],
        },
        "barks": [
            {
                "id": "finale_03_bark_treatise",
                "eventKind": "first_unit_trained",
                "speaker": "Draughtsman Crew",
                "flipbook": "units_unwritten_treatise",
                "text": "Treatise has launched. Its long guns can crack the Guarantor's chorus.",
            },
            {
                "id": "finale_03_bark_revision",
                "eventKind": "first_building_built",
                "speaker": "Scriptorium Echo",
                "flipbook": "buildings_unwritten_observatory",
                "text": "Revision Desk built. The final Drafts can finish while the coalition holds.",
            },
            {
                "id": "finale_03_bark_quill",
                "eventKind": "hero_low_hp",
                "speaker": "Skirmisher Line",
                "flipbook": "units_unwritten_skirmisher",
                "text": "Quill is failing! Keep the Guarantor away from the Final Threshold!",
            },
        ],
        "outcomes": [
            outcome(
                "fifth_register",
                "The Fifth Register",
                "All four registers rewrite the Curator; the Quiet remains as uncertainty without annihilation.",
                ["break_final_threshold", "open_fifth_register", "keep_fifth_register_open", "stabilize_curator_heart"],
                None,
                {"finale.fifth_register": 1},
            ),
            outcome(
                "unfinished_accord",
                "The Unfinished Accord",
                "The coalition rewrites the Curator enough to open the garden, and leaves the rest for another day.",
                ["break_final_threshold", "open_fifth_register", "keep_fifth_register_open"],
                None,
                {"finale.unfinished_accord": 1},
            ),
            outcome(
                "costly_dawn",
                "A Costly Dawn",
                "The old Summons is broken and the Hearthline survives, though the cost falls on the living.",
                [],
                None,
                {"finale.costly_dawn": 1},
            ),
        ],
    }
)
