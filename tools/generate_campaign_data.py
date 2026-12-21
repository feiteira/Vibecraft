#!/usr/bin/env python3
"""Generate the expanded original Hearthline campaign data.

Preserves the eight MVP missions/scenarios/maps while expanding each race to a
seven-mission perspective arc (Act I-III, one branching pair) plus a shared
three-mission Fifth Register finale. All maps/scenarios are deterministic and
original. Run with: python3 tools/generate_campaign_data.py --data data
"""
from __future__ import annotations

import argparse
import json
import math
import random
from pathlib import Path

import base_layout
from base_layout import (
    MAIN_BASE_PAD_RADIUS,
    base_node_layout,
    main_building_position,
    node_footprint_radius,
)
from generate_skirmish_maps import MapBuilder, resolve_biome

BASE_MISSION_IDS = [
    "earthans.01",
    "earthans.02",
    "choir.01",
    "choir.02",
    "rorgh.01",
    "rorgh.02",
    "unwritten.01",
    "unwritten.02",
]

BASE_NAME_OVERRIDES = {
    "choir.02": "Bloomhold Stand",
    "rorgh.02": "Reliquary Under Siege",
    "unwritten.02": "Open Sea Hold",
}

RACES = ["earthans", "choir", "rorgh", "unwritten"]

# Campaign maps keep their 18-tile-tall corridor but widen to 34 tiles so two
# radius-5.4 main-base pads and their 8/2 resource rings fit without compressing
# the contested center.
CAMPAIGN_WIDTH = 34
CAMPAIGN_HEIGHT = 18
# Base pad/resource-arc centers; layout_campaign_bases derives offset main-building starts.
CAMPAIGN_START_LEFT = 7.0
CAMPAIGN_START_RIGHT = 27.0

# Campaign balance pass (headless playtest tuning): every generated mission is a
# 1v1 scripted mission with a stronger starting expedition force, added economy,
# and enemy cadence tuned for a fair normal-bot playtest experience.
BALANCE_OVERRIDES = {
    "earthans.01": {"loam": 150, "units": ["earthans.banner_guard", "earthans.banner_guard", "earthans.firecart"]},
    "earthans.03": {"aiCount": 1, "difficulty": "easy", "loam": 350, "lumen": 150,
                    "units": ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart",
                              "earthans.banner_guard", "earthans.firecart", "earthans.jade_ox",
                              "earthans.artisan", "earthans.artisan", "earthans.banner_guard"]},
    "earthans.04": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                    "units": ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart",
                              "earthans.banner_guard"]},
    "earthans.05a": {"aiCount": 1, "difficulty": "easy", "loam": 500, "lumen": 200,
                     "units": ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart",
                               "earthans.artisan", "earthans.artisan", "earthans.jade_ox",
                               "earthans.artisan", "earthans.artisan", "earthans.banner_guard", "earthans.firecart"]},
    "earthans.05b": {"aiCount": 1, "difficulty": "easy", "loam": 450, "lumen": 150,
                     "units": ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart",
                               "earthans.jade_ox", "earthans.jade_ox", "earthans.dragon_cannon",
                               "earthans.dragon_cannon", "earthans.dragon_junk", "earthans.dragon_junk",
                               "earthans.sky_kite", "earthans.sky_kite", "earthans.augur", "earthans.augur",
                               "earthans.banner_guard", "earthans.banner_guard",
                               "earthans.artisan", "earthans.artisan"]},
    "earthans.06": {"aiCount": 1, "difficulty": "normal", "loam": 200, "lumen": 75,
                    "units": ["earthans.jade_ox", "earthans.repeater_crossbow",
                              "earthans.banner_guard", "earthans.banner_guard"]},
    "choir.03": {"aiCount": 1, "difficulty": "easy", "loam": 150, "lumen": 50,
                 "units": ["choir.spitter", "choir.wolfpack", "choir.quillback"]},
    "choir.04": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                 "units": ["choir.wolfpack", "choir.spitter", "choir.scythe_mantis"]},
    "choir.05a": {"aiCount": 1, "difficulty": "easy", "loam": 350, "lumen": 150,
                  "units": ["choir.wolfpack", "choir.spitter", "choir.rootweaver",
                            "choir.forager", "choir.forager", "choir.mammoth"]},
    "choir.05b": {"aiCount": 1, "difficulty": "easy", "loam": 600, "lumen": 200,
                  "units": ["choir.wolfpack", "choir.spitter", "choir.quillback",
                            "choir.mammoth", "choir.rootweaver", "choir.chorister",
                            "choir.forager", "choir.forager", "choir.mammoth",
                            "choir.scythe_mantis", "choir.rootweaver", "choir.spitter"]},
    "choir.06": {"aiCount": 1, "difficulty": "normal", "loam": 200, "lumen": 75,
                 "units": ["choir.rootweaver", "choir.scythe_mantis", "choir.mammoth"]},
    "rorgh.03": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                 "units": ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor"]},
    "rorgh.04": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                 "units": ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor"]},
    "rorgh.05a": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                  "units": ["rorgh.willbearer", "rorgh.chanter", "rorgh.censer"]},
    "rorgh.05b": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                  "units": ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor", "rorgh.herald"]},
    "rorgh.06": {"aiCount": 1, "difficulty": "easy", "loam": 300, "lumen": 125,
                 "units": ["rorgh.censer", "rorgh.herald", "rorgh.pilgrim", "rorgh.pilgrim",
                           "rorgh.seraph", "rorgh.weaver"]},
    "unwritten.03": {"aiCount": 1, "difficulty": "easy", "loam": 450, "lumen": 150,
                     "units": ["unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal",
                               "unwritten.draft_golem", "unwritten.draft_golem", "unwritten.palewing",
                               "unwritten.redactor", "unwritten.eraser", "unwritten.skirmisher"]},
    "unwritten.04": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                     "units": ["unwritten.eraser", "unwritten.skirmisher", "unwritten.marginal"]},
    "unwritten.05a": {"aiCount": 1, "difficulty": "easy", "loam": 200, "lumen": 75,
                      "units": ["unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal"]},
    "unwritten.05b": {"aiCount": 1, "difficulty": "easy", "loam": 400, "lumen": 150,
                      "units": ["unwritten.eraser", "unwritten.skirmisher", "unwritten.draft_golem",
                                "unwritten.draft_golem", "unwritten.palewing", "unwritten.palewing",
                                "unwritten.draughtsman", "unwritten.draughtsman"]},
    "unwritten.06": {"aiCount": 1, "difficulty": "normal", "loam": 200, "lumen": 75,
                     "units": ["unwritten.draft_golem", "unwritten.palewing",
                               "unwritten.draft_golem", "unwritten.skirmisher", "unwritten.eraser"]},
    "finale.01": {"aiCount": 1, "difficulty": "easy", "loam": 500, "lumen": 250,
                  "units": ["earthans.banner_guard", "earthans.firecart", "earthans.jade_ox",
                            "earthans.artisan", "earthans.artisan", "earthans.dragon_cannon",
                            "earthans.dragon_cannon", "earthans.banner_guard", "earthans.repeater_crossbow"]},
    "finale.02": {"aiCount": 1, "difficulty": "easy", "loam": 450, "lumen": 150,
                  "units": ["choir.wolfpack", "choir.spitter", "choir.chorister",
                            "choir.mammoth", "choir.rootweaver", "choir.chorister",
                            "choir.forager", "choir.forager"]},
    "finale.03": {"aiCount": 1, "difficulty": "normal", "loam": 250, "lumen": 100,
                  "units": ["unwritten.skirmisher", "unwritten.eraser", "unwritten.draft_golem"]},
}


def objective(objective_id, description, kind, primary=True, **extra):
    data = {"id": objective_id, "description": description, "kind": kind, "primary": primary}
    data.update(extra)
    return data


def capture(objective_id, description, ticks=180, primary=True, center=(15, 9), radius=3.0, requires=None):
    data = objective(
        objective_id,
        description,
        "capture",
        primary,
        targetTicks=ticks,
        targetCount=1,
        region={"center": list(center), "radius": radius},
    )
    if requires:
        data["requires"] = requires
    return data


def escort(objective_id, description, unit_type, primary=True, center=(15, 9), radius=2.5):
    return objective(
        objective_id,
        description,
        "escort",
        primary,
        unitType=unit_type,
        targetCount=1,
        region={"center": list(center), "radius": radius},
        failOnLoss=True,
    )


def boss(objective_id, description, unit_type, count=1, primary=False):
    return objective(objective_id, description, "boss", primary, unitType=unit_type, targetCount=count)


def kill(objective_id, description, count, primary=False):
    return objective(objective_id, description, "kill_enemy_units", primary, targetCount=count)


def survive(objective_id, description, ticks, primary=True):
    return objective(objective_id, description, "survive_ticks", primary, targetTicks=ticks)


def destroy_hq(objective_id, description, primary=True):
    return objective(objective_id, description, "destroy_enemy_headquarters", primary)


def destroy_all(objective_id, description, primary=True):
    return objective(objective_id, description, "destroy_all_enemy_buildings", primary)


def outcome(outcome_id, name, description, requires=None, next_mission=None):
    data = {
        "id": outcome_id,
        "name": name,
        "description": description,
        "requiresObjectives": list(requires or []),
    }
    if next_mission is not None:
        data["nextMission"] = next_mission
    return data


def standard_triggers(
    enemy_unit,
    player_unit,
    speaker,
    warning_text,
    zone_text,
    radio_text,
    dialogue_tick=800,
    wave_tick=1200,
    wave_count=2,
    reinforce_tick=1500,
    reinforce_count=1,
    ambush_count=2,
):
    return [
        {
            "id": "wave1",
            "kind": "spawn_wave",
            "atTick": wave_tick,
            "owner": "enemy",
            "unitType": enemy_unit,
            "count": wave_count,
            "spawn": "enemy_base",
        },
        {
            "id": "radio1",
            "kind": "dialogue",
            "atTick": dialogue_tick,
            "speaker": speaker,
            "text": radio_text,
        },
        {
            "id": "reinforce1",
            "kind": "spawn_wave",
            "atTick": reinforce_tick,
            "owner": "player",
            "unitType": player_unit,
            "count": reinforce_count,
            "spawn": "player_base",
        },
        {
            "id": "approach_warning",
            "kind": "region_enter",
            "atTick": 0,
            "owner": "player",
            "region": {"center": [12, 9], "radius": 2.5},
            "action": {"kind": "dialogue", "speaker": speaker, "text": warning_text},
        },
        {
            "id": "approach_ambush",
            "kind": "region_enter",
            "atTick": 0,
            "owner": "player",
            "region": {"center": [12, 9], "radius": 2.5},
            "action": {
                "kind": "spawn_wave",
                "owner": "enemy",
                "unitType": enemy_unit,
                "count": ambush_count,
                "spawn": [17, 9],
            },
        },
        {
            "id": "zone_signal",
            "kind": "region_enter",
            "atTick": 0,
            "owner": "player",
            "region": {"center": [15, 9], "radius": 2.5},
            "action": {"kind": "dialogue", "speaker": speaker, "text": zone_text},
        },
    ]


def apply_balance_override(data: dict, mission_id: str, ai_count: int) -> int:
    override = BALANCE_OVERRIDES.get(mission_id)
    if not override:
        return ai_count
    ai_count = override.get("aiCount", ai_count)
    data["enemyAiCount"] = ai_count
    if "difficulty" in override:
        data["aiDifficulty"] = override["difficulty"]
    resources = data["startingResources"]
    resources["loam"] = resources.get("loam", 0) + override.get("loam", 0)
    resources["lumen"] = resources.get("lumen", 0) + override.get("lumen", 0)
    data["startingForces"]["player"].extend(override.get("units", []))
    return ai_count


def balance_override_already_applied(data: dict, mission_id: str) -> bool:
    """True when additive override units already occupy the tail (idempotent reload)."""
    override = BALANCE_OVERRIDES.get(mission_id)
    if not override:
        return False
    extra_units = override.get("units", [])
    if not extra_units:
        return False
    player_units = data.get("startingForces", {}).get("player", [])
    return len(player_units) >= len(extra_units) and player_units[-len(extra_units):] == extra_units


def new_mission(
    mission_id,
    race,
    name,
    scenario_slug,
    scenario_name,
    enemy_race,
    ai_count,
    difficulty,
    briefing,
    objectives,
    dialogue,
    loam,
    lumen,
    player_units,
    enemy_units,
    triggers,
    fail_hq=True,
    group=None,
    requires_missions=None,
    outcomes=None,
):
    data = {
        "id": mission_id,
        "race": race,
        "name": name,
        "scenario": f"campaign_{scenario_slug}",
        "enemyRace": enemy_race,
        "enemyAiCount": ai_count,
        "aiDifficulty": difficulty,
        "briefing": briefing,
        "objectives": objectives,
        "dialogue": [{"tick": tick, "speaker": speaker, "text": text} for tick, speaker, text in dialogue],
        "startingResources": {"loam": loam, "lumen": lumen},
        "startingForces": {"player": player_units, "enemy": enemy_units},
        "triggers": triggers,
    }
    if fail_hq:
        data["failOnHeadquartersLoss"] = True
    if group:
        data["group"] = group
    if requires_missions:
        data["requiresMissions"] = requires_missions
    if outcomes:
        data["outcomes"] = outcomes
    ai_count = apply_balance_override(data, mission_id, ai_count)
    return data, {"slug": scenario_slug, "name": scenario_name, "enemy_ai_count": ai_count}


def build_new_missions():
    missions = []
    scenarios = []

    def add(*args, **kwargs):
        mission, scenario = new_mission(*args, **kwargs)
        missions.append(mission)
        scenarios.append(scenario)

    # ---------------- Earthans ----------------
    add(
        "earthans.03", "earthans", "The Memory Vault", "earthans_03", "Vault of Years",
        "unwritten", 1, "normal",
        "Archivist Ye finds a Garden archive that remembers Earth's dead. The Unwritten move to edit it before the Concord can read it.",
        [
            capture("seize_archive", "Seize the Memory Vault at the crossing for 180 ticks", 180, True),
            boss("erase_surveyor", "Drive off the Unwritten Surveyor", "unwritten.surveyor", 1, False),
            kill("bonus_kills", "Destroy 6 enemy units", 6, False),
        ],
        [(0, "Archivist Ye", "The Garden remembers our dead. We will not let them be edited."),
         (900, "Chancellor Wen Sora", "Hold the vault. Memory is the one thing we owe the living.")],
        450, 100,
        ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.augur"],
        ["unwritten.skirmisher", "unwritten.marginal"],
        standard_triggers("unwritten.skirmisher", "earthans.banner_guard", "Archivist Ye",
                          "Unwritten signatures at the vault gate!", "The archive is open. Hold the crossing!",
                          "They are editing the margins. Keep them off the archive."),
    )
    add(
        "earthans.04", "earthans", "The Protectorate Question", "earthans_04", "Protectorate Line",
        "choir", 2, "normal",
        "A restored world was promised to the Choir. Hardliners demand a Protectorate roundup; a quieter path offers protected passage.",
        [
            destroy_hq("primary", "Break the Choir Hearthroot"),
            capture("bonus_mercy", "Offer protected passage: hold the open grove for 150 ticks", 150, False),
            kill("bonus_kills", "Destroy 7 enemy units", 7, False),
        ],
        [(0, "General Han Rui", "Order or mercy, Chancellor? Choose before the fleet arrives."),
         (1000, "Chancellor Wen Sora", "We kept our promise to the dead. Let us see what we can keep to the living.")],
        500, 125,
        ["earthans.banner_guard", "earthans.firecart", "earthans.augur"],
        ["choir.wolfpack", "choir.spitter"],
        standard_triggers("choir.wolfpack", "earthans.repeater_crossbow", "General Han Rui",
                          "The grove is moving. Choir packs at the crossing!", "This is the line. Hold it for the living!",
                          "They are asking for passage. Keep the corridor open."),
        outcomes=[
            outcome("open_sanctuary", "Open Sanctuary", "Protected passage offered; the Concord keeps its word to the living.",
                    requires=["bonus_mercy"], next_mission="earthans.05a"),
            outcome("protectorate_line", "Protectorate Line", "The fleet seals the border first; safety before trust.",
                    next_mission="earthans.05b"),
        ],
    )
    add(
        "earthans.05a", "earthans", "The Open Gate", "earthans_05a", "Open Gate Crossing",
        "rorgh", 2, "normal",
        "The Concord opens its gates to refugees while the Communion insists on welcoming everyone first.",
        [
            escort("escort_archivist", "Escort Archivist Ye to the open gate", "earthans.augur", True),
            survive("hold_gate", "Keep the gate open for 4200 ticks", 4200, True),
            capture("bonus_corridor", "After the gate opens, hold the corridor for 120 ticks", 120, False, requires="escort_archivist"),
        ],
        [(0, "Archivist Ye", "The gate is open. Let them choose whether to enter."),
         (2000, "General Han Rui", "The Communion is testing our line. Hold the corridor!")],
        550, 150,
        ["earthans.banner_guard", "earthans.firecart", "earthans.augur"],
        ["rorgh.willbearer", "rorgh.chanter"],
        standard_triggers("rorgh.willbearer", "earthans.repeater_crossbow", "Archivist Ye",
                          "Communion pilgrims at the crossing!", "Archivist Ye has reached the gate. Keep it open!",
                          "They ask to be welcomed. Hold the gate steady."),
        outcomes=[outcome("open_gate_complete", "Gate Held Open", "The refugees pass through unbroken.", next_mission="earthans.06")],
    )
    add(
        "earthans.05b", "earthans", "Protectorate Line", "earthans_05b", "Ashen Protectorate",
        "choir", 2, "normal",
        "The Protectorate moves to clear the feral grove and secure the road to the Concord's final sanctuary.",
        [
            destroy_all("clear_protectorate", "Clear every feral Choir structure in the Protectorate"),
            capture("hold_crossing", "Hold the Protectorate crossing for 160 ticks", 160, True),
            boss("break_brood", "Break the Choir Mammoth line", "choir.mammoth", 1, False),
        ],
        [(0, "Chancellor Wen Sora", "Seal the road. No feral brood crosses the Protectorate."),
         (1100, "General Han Rui", "Mammoth tracks ahead. Keep the crossing.")],
        550, 125,
        ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart"],
        ["choir.wolfpack", "choir.quillback"],
        standard_triggers("choir.quillback", "earthans.banner_guard", "General Han Rui",
                          "Quillbacks at the crossing. Hold the line!", "The crossing is ours. Clear the nests!",
                          "Mammoth line is moving. Watch the center."),
        outcomes=[outcome("protectorate_complete", "Protectorate Sealed", "The road is safe; some doors stay closed.", next_mission="earthans.06")],
    )
    add(
        "earthans.06", "earthans", "The Sanctuary", "earthans_06", "Sanctuary Bastion",
        "rorgh", 2, "hard",
        "The Concord raises the Sanctuary from Memory. Hold the last gate and decide what promise the living inherit.",
        [
            destroy_hq("primary", "Break the Communion siege at the Sanctuary"),
            boss("break_herald", "Defeat the Communion Herald", "rorgh.herald", 1, False),
            capture("bonus", "Keep the Sanctuary gates open for 200 ticks", 200, False),
        ],
        [(0, "Chancellor Wen Sora", "We kept our promise to the dead. Now we keep one to the living."),
         (2600, "Archivist Ye", "The Sanctuary remembers everyone. Make room for every name.")],
        650, 200,
        ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart", "earthans.augur", "earthans.dragon_cannon"],
        ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor"],
        standard_triggers("rorgh.willbearer", "earthans.banner_guard", "Archivist Ye",
                          "Communion forces at the outer gate!", "Hold the inner gate. The Sanctuary stands!",
                          "They are singing the old names. Do not let them merge us."),
        outcomes=[
            outcome("sanctuary_restored", "The Sanctuary Restored", "We kept our promise to the dead, and every promise we could to the living.", requires=["bonus"]),
            outcome("sanctuary_cost", "The Sanctuary Cost", "We kept our promise to the dead. We could not keep every promise to the living."),
        ],
    )

    # ---------------- Choir ----------------
    add(
        "choir.03", "choir", "The Culling Song", "choir_03", "Culling Grove",
        "choir", 1, "normal",
        "The Understory orders a cull to save the whole system, and individual packs revolt against its arithmetic.",
        [
            capture("hold_grove", "Heal the grove and hold its heart for 180 ticks", 180, True),
            boss("quiet_ferals", "Break the rebel Scythe Mantis chorus", "choir.scythe_mantis", 1, False),
            kill("bonus_kills", "Destroy 6 enemy units", 6, False),
        ],
        [(0, "Mother Thistle", "The Understory says the many outweigh the few. I say ask the few first."),
         (900, "the Understory", "The system is bleeding. Please, let me save it.")],
        400, 75,
        ["choir.forager", "choir.wolfpack", "choir.spitter"],
        ["choir.wolfpack", "choir.quillback"],
        standard_triggers("choir.wolfpack", "choir.wolfpack", "Sable-of-Nine-Flights",
                          "Rebel packs at the crossing! They will not listen.", "The grove remembers us. Hold it!",
                          "The cull must stop. Let the packs speak."),
    )
    add(
        "choir.04", "choir", "The Pruning Order", "choir_04", "Pruning Thicket",
        "earthans", 2, "normal",
        "The Understory demands pruning before the Earthans burn the bloom. Mother Thistle offers another way.",
        [
            destroy_hq("primary", "Break the Earthan Chancery"),
            capture("bonus_restraint", "Spare the brood grove: hold the listening grove for 150 ticks", 150, False),
            kill("bonus_kills", "Destroy 7 enemy units", 7, False),
        ],
        [(0, "the Understory", "Prune the weak branch. The whole canopy depends on it."),
         (1000, "Mother Thistle", "I will not cut a living root to save a number.")],
        450, 100,
        ["choir.wolfpack", "choir.spitter", "choir.rootweaver"],
        ["earthans.banner_guard", "earthans.repeater_crossbow"],
        standard_triggers("earthans.repeater_crossbow", "choir.wolfpack", "Sable-of-Nine-Flights",
                          "Concord surveyors at the thicket!", "The listening grove is ours. Hold it gently!",
                          "The Understory is counting again. Keep the grove open."),
        outcomes=[
            outcome("restraint", "Restraint", "The packs are heard; the Understory learns to ask first.",
                    requires=["bonus_restraint"], next_mission="choir.05a"),
            outcome("cull", "The Cull", "The arithmetic holds; something living is lost in the sum.",
                    next_mission="choir.05b"),
        ],
    )
    add(
        "choir.05a", "choir", "The Listening Grove", "choir_05a", "Listening Grove",
        "rorgh", 2, "normal",
        "The packs have learned to speak. The Communion arrives to welcome the grove without asking.",
        [
            escort("escort_chorister", "Escort the Chorister to the listening grove", "choir.chorister", True),
            survive("hold_grove", "Keep the grove alive for 4200 ticks", 4200, True),
            capture("bonus_bloom", "After the Chorister arrives, hold the grove for 120 ticks", 120, False, requires="escort_chorister"),
        ],
        [(0, "Sable-of-Nine-Flights", "They came to welcome us. We came to listen."),
         (1800, "Mother Thistle", "The grove is singing. Let them hear it.")],
        500, 125,
        ["choir.wolfpack", "choir.spitter", "choir.chorister"],
        ["rorgh.willbearer", "rorgh.chanter"],
        standard_triggers("rorgh.willbearer", "choir.wolfpack", "Sable-of-Nine-Flights",
                          "Communion Shepherds at the crossing!", "The Chorister is at the grove. Keep it alive!",
                          "They are singing a Welcome. Our packs are answering."),
        outcomes=[outcome("listening_complete", "The Grove Answers", "The many listen before they choose.", next_mission="choir.06")],
    )
    add(
        "choir.05b", "choir", "The Red Harvest", "choir_05b", "Red Harvest Hollow",
        "earthans", 2, "normal",
        "The Understory's cull is carried out. The Choir wins the system, and the forest remembers a cost.",
        [
            destroy_all("harvest_pruned", "Tear down the Earthan forward structures"),
            capture("hold_hollow", "Hold the hollow for 160 ticks", 160, True),
            boss("break_cannon", "Silence the Earthan Dragon Cannon", "earthans.dragon_cannon", 1, False),
        ],
        [(0, "the Understory", "The weak branch is pruned. The canopy survives."),
         (1200, "Mother Thistle", "Remember them. Even the ones we chose against.")],
        500, 100,
        ["choir.wolfpack", "choir.spitter", "choir.blastcap_beetle", "choir.scythe_mantis"],
        ["earthans.banner_guard", "earthans.firecart"],
        standard_triggers("earthans.firecart", "choir.wolfpack", "Mother Thistle",
                          "Earthan firecarts at the hollow!", "The hollow is ours. Finish the pruning!",
                          "They are burning the outer roots. Hold the center."),
        outcomes=[outcome("harvest_complete", "The Harvest", "The system lives, and the Understory remembers the cost.", next_mission="choir.06")],
    )
    add(
        "choir.06", "choir", "The Great Bloom", "choir_06", "Great Bloom Basin",
        "unwritten", 2, "hard",
        "The Hearthline becomes one living commonwealth. The Unwritten arrive to keep every extinct possibility open.",
        [
            destroy_hq("primary", "Break the Unwritten Scriptorium"),
            boss("break_golem", "Fell the Unwritten Draft Golem", "unwritten.draft_golem", 1, False),
            capture("bonus", "Keep the Bloomheart open for 200 ticks", 200, False),
        ],
        [(0, "the Understory", "I asked the forest. It said yes. It also said remember."),
         (2600, "Sable-of-Nine-Flights", "The forest remembered everyone. Let us learn their names.")],
        600, 175,
        ["choir.wolfpack", "choir.spitter", "choir.rootweaver", "choir.chorister", "choir.mammoth"],
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal"],
        standard_triggers("unwritten.skirmisher", "choir.wolfpack", "Sable-of-Nine-Flights",
                          "Unwritten blank pages at the crossing!", "The Bloomheart is open. Hold it with everything!",
                          "They are erasing the edges again. Keep the center alive."),
        outcomes=[
            outcome("great_bloom", "The Great Bloom", "The forest remembered everyone. It did not remember everyone's name.", requires=["bonus"]),
            outcome("bloom_cost", "The Bloom's Price", "The canopy grew, and some names were lost in the many."),
        ],
    )

    # ---------------- Rorgh ----------------
    add(
        "rorgh.03", "rorgh", "The Overchorus", "rorgh_03", "Overchorus Terrace",
        "earthans", 1, "normal",
        "A holdout fleet refuses Welcome. The Overchorus moves to force communion before the First Voice can speak.",
        [
            destroy_hq("primary", "Break the holdout Earthan Chancery"),
            capture("hold_terrace", "Hold the Overchorus terrace for 160 ticks", 160, False),
            boss("break_guard", "Break the Earthan Banner Guard", "earthans.banner_guard", 3, False),
        ],
        [(0, "Cantor Ilun", "They call our mercy an invasion. I remember being called a traitor."),
         (900, "the First Voice", "The Overchorus speaks too loudly. Make room for refusal.")],
        450, 100,
        ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor"],
        ["earthans.banner_guard", "earthans.repeater_crossbow"],
        standard_triggers("earthans.banner_guard", "rorgh.willbearer", "Cantor Ilun",
                          "Holdout banners at the terrace!", "The terrace is ours. Lower the Overchorus!" ,
                          "They are digging in. Welcome is not conquest."),
    )
    add(
        "rorgh.04", "rorgh", "The First Voice", "rorgh_04", "First Voice Terrace",
        "rorgh", 2, "normal",
        "The Overchorus faction demands total Welcome. The First Voice must decide whether the Communion can tolerate refusal.",
        [
            survive("hold_synod", "Hold the First Voice's synod for 4200 ticks", 4200, True),
            capture("bonus_toleration", "Tolerate refusal: hold the silent terrace for 150 ticks", 150, False),
            kill("bonus_kills", "Destroy 7 enemy units", 7, False),
        ],
        [(0, "the First Voice", "Can we be many without making everyone the same?"),
         (1500, "Cantor Ilun", "The Overchorus is coming to force the Welcome.")],
        500, 125,
        ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor"],
        ["rorgh.willbearer", "rorgh.chanter"],
        standard_triggers("rorgh.willbearer", "rorgh.willbearer", "Cantor Ilun",
                          "Overchorus pilgrims at the crossing!", "Hold the terrace. Let them choose silence!",
                          "They are trying to force the Welcome. Stand firm."),
        outcomes=[
            outcome("tolerate_refusal", "Toleration", "The Communion learns to hear a no.",
                    requires=["bonus_toleration"], next_mission="rorgh.05a"),
            outcome("overchorus_line", "The Overchorus Line", "Unity is preserved by force; some voices are folded in.",
                    next_mission="rorgh.05b"),
        ],
    )
    add(
        "rorgh.05a", "rorgh", "The Open Hand", "rorgh_05a", "Open Hand Procession",
        "unwritten", 2, "normal",
        "The First Voice offers the Unwritten a place in the Chorus without erasing their difference.",
        [
            escort("escort_cantor", "Escort Cantor Ilun to the open hand terrace", "rorgh.cantor", True),
            survive("hold_terrace", "Keep the open hand extended for 4200 ticks", 4200, True),
            capture("bonus_chorus", "After Cantor Ilun arrives, hold the terrace for 120 ticks", 120, False, requires="escort_cantor"),
        ],
        [(0, "Cantor Ilun", "We offer welcome without erasure. Let us see if they believe us."),
         (1800, "the First Voice", "An open hand is not a gate. Hold it steady.")],
        550, 150,
        ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor"],
        ["unwritten.skirmisher", "unwritten.eraser"],
        standard_triggers("unwritten.skirmisher", "rorgh.willbearer", "Cantor Ilun",
                          "Unwritten skirmishers at the terrace!", "Cantor Ilun has arrived. Keep the hand open!",
                          "They are testing whether Welcome means erasure. Prove it does not."),
        outcomes=[outcome("open_hand_complete", "The Open Hand", "Difference is welcomed without being erased.", next_mission="rorgh.06")],
    )
    add(
        "rorgh.05b", "rorgh", "The Overchorus Ascendant", "rorgh_05b", "Overchorus Spire",
        "rorgh", 2, "normal",
        "The Overchorus forces the Welcome. The First Voice must bring the spire back into the Chorus.",
        [
            destroy_all("fold_spire", "Unmake every Overchorus spire"),
            capture("hold_spire", "Hold the spire base for 160 ticks", 160, True),
            boss("break_weaver", "Break the Overchorus Weaver", "rorgh.weaver", 2, False),
        ],
        [(0, "the First Voice", "Even a chorus can go wrong when it stops listening."),
         (1200, "Cantor Ilun", "Break the Overchorus cohesion. Bring them home.")],
        500, 125,
        ["rorgh.willbearer", "rorgh.chanter", "rorgh.weaver"],
        ["rorgh.willbearer", "rorgh.chanter"],
        standard_triggers("rorgh.willbearer", "rorgh.willbearer", "Cantor Ilun",
                          "Overchorus spires at the crossing!", "The spire base is ours. Fold them gently!",
                          "They are singing your name. Remember yours."),
        outcomes=[outcome("overchorus_complete", "The Chorus Repaired", "Unity survives, though some voices are folded in.", next_mission="rorgh.06")],
    )
    add(
        "rorgh.06", "rorgh", "The One Choir", "rorgh_06", "One Choir Sanctum",
        "unwritten", 2, "hard",
        "The Harvest ends because there is no one left outside to prune. The Unwritten make their last argument.",
        [
            destroy_hq("primary", "Break the Unwritten Scriptorium"),
            boss("break_redactor", "Defeat the Unwritten Redactor", "unwritten.redactor", 1, False),
            capture("bonus", "Keep the Sanctum open to the willing for 200 ticks", 200, False),
        ],
        [(0, "the First Voice", "No one is alone. No one is only themselves."),
         (2600, "Cantor Ilun", "The Unwritten say we have closed every door. Hold one open.")],
        600, 175,
        ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor", "rorgh.weaver", "rorgh.seraph"],
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal"],
        standard_triggers("unwritten.skirmisher", "rorgh.willbearer", "Cantor Ilun",
                          "Unwritten pages at the Sanctum gate!", "The Sanctum is open. Hold it for the willing!",
                          "They are unwriting the Chorus. Keep your own name."),
        outcomes=[
            outcome("one_choir", "The One Choir", "No one was alone. No one was only themselves.", requires=["bonus"]),
            outcome("one_choir_cost", "The Chorus's Cost", "No one was alone, and some possible voices were never sung."),
        ],
    )

    # ---------------- Unwritten ----------------
    add(
        "unwritten.03", "unwritten", "The Thin Places", "unwritten_03", "Thin Place Breach",
        "rorgh", 1, "normal",
        "The Unwritten save a world by unwriting the Quiet's advance. Places begin to thin, and the Communion comes to settle them.",
        [
            capture("seal_breach", "Seal the thin place at the crossing for 180 ticks", 180, True),
            boss("erase_visitor", "Drive off the Rorgh Visitor", "rorgh.visitor", 1, False),
            kill("bonus_kills", "Destroy 6 enemy units", 6, False),
        ],
        [(0, "the Draughtsman", "Possibility has a right to exist. Even when it hurts to hold."),
         (900, "Quill", "The edges are going soft. We can still hold the center.")],
        450, 100,
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal"],
        ["rorgh.willbearer", "rorgh.chanter"],
        standard_triggers("rorgh.willbearer", "unwritten.skirmisher", "Quill",
                          "Rorgh visitors at the thin place!", "The breach is holding. Seal it from the center!",
                          "They want to make us actual. I am not sure we are ready."),
    )
    add(
        "unwritten.04", "unwritten", "The Redactor's Draft", "unwritten_04", "Redactor's Desk",
        "earthans", 2, "normal",
        "The Redactor argues the Unwritten should unwrite the other races' certainties. Quill warns that this would make them the Curator.",
        [
            destroy_hq("primary", "Break the Earthan Chancery"),
            capture("bonus_quill", "Keep Quill's margin open: hold the draft table for 150 ticks", 150, False),
            kill("bonus_kills", "Destroy 7 enemy units", 7, False),
        ],
        [(0, "the Redactor", "A surgeon does not apologize for the cut. The future needs room."),
         (1000, "Quill", "If we unwrite their certainties, we become the Curator.")],
        500, 125,
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.surveyor"],
        ["earthans.banner_guard", "earthans.repeater_crossbow"],
        standard_triggers("earthans.banner_guard", "unwritten.skirmisher", "Quill",
                          "Earthan columns at the draft table!", "The table is ours. Hold the margin open!",
                          "The Redactor is drafting a new certainty. Do not let it harden."),
        outcomes=[
            outcome("quill_path", "Quill's Margin", "The future stays open without becoming an eraser.",
                    requires=["bonus_quill"], next_mission="unwritten.05a"),
            outcome("redactor_path", "The Redactor's Draft", "Certainties are unwritten; the knife cuts both ways.",
                    next_mission="unwritten.05b"),
        ],
    )
    add(
        "unwritten.05a", "unwritten", "The Quill's Argument", "unwritten_05a", "Quill's Crossing",
        "choir", 2, "normal",
        "Quill argues that actuality matters. The Choir arrives to test whether the Unwritten will commit to saving the living.",
        [
            escort("escort_surveyor", "Escort the Surveyor to Quill's crossing", "unwritten.surveyor", True),
            survive("hold_crossing", "Hold the crossing open for 4200 ticks", 4200, True),
            capture("bonus_margin", "After the Surveyor arrives, hold the margin for 120 ticks", 120, False, requires="escort_surveyor"),
        ],
        [(0, "Quill", "Keeping every option open is not the same as saving anyone."),
         (1800, "the Draughtsman", "Then let us commit to this crossing, together.")],
        550, 150,
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.surveyor"],
        ["choir.wolfpack", "choir.spitter"],
        standard_triggers("choir.wolfpack", "unwritten.skirmisher", "Quill",
                          "Choir packs at the crossing!", "The Surveyor is here. Commit to the crossing!",
                          "They are alive in a way the Margin never was. Hold it."),
        outcomes=[outcome("quill_complete", "The Margin Held", "The Unwritten commit to actual lives.", next_mission="unwritten.06")],
    )
    add(
        "unwritten.05b", "unwritten", "The Redactor's Knife", "unwritten_05b", "Redactor's Cut",
        "earthans", 2, "normal",
        "The Redactor unwrites Earthan certainties. The Unwritten win a world, and leave thin places behind.",
        [
            destroy_all("cut_supports", "Unwrite every Earthan forward structure"),
            capture("hold_page", "Hold the blank page for 160 ticks", 160, True),
            boss("break_cannon", "Unwrite the Earthan Dragon Cannon", "earthans.dragon_cannon", 1, False),
        ],
        [(0, "the Redactor", "A clean cut is a kindness. Regret is a draft."),
         (1200, "Quill", "What did we just make unactual? Look at the margin.")],
        500, 125,
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.revisionist"],
        ["earthans.banner_guard", "earthans.firecart"],
        standard_triggers("earthans.firecart", "unwritten.skirmisher", "the Redactor",
                          "Earthan firecarts at the blank page!", "The page is blank. Hold it while we finish!",
                          "They are resisting the edit. Expected."),
        outcomes=[outcome("redactor_complete", "The Knife's Work", "The certainties are cut; the thin places spread.", next_mission="unwritten.06")],
    )
    add(
        "unwritten.06", "unwritten", "The Open Sea", "unwritten_06", "Open Sea Verge",
        "rorgh", 2, "hard",
        "The Curator's choice is unwritten. The Hearthline becomes a patchwork of coexisting timelines; hold the open sea.",
        [
            destroy_hq("primary", "Break the Rorgh Reliquary"),
            boss("break_seraph", "Defeat the Rorgh Seraph", "rorgh.seraph", 1, False),
            capture("bonus", "Keep the open sea unclosed for 200 ticks", 200, False),
        ],
        [(0, "the Draughtsman", "No one's tomorrow is decided."),
         (2600, "Quill", "Not everyone wakes in the same today. Make room for them anyway.")],
        600, 175,
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.surveyor", "unwritten.marginal", "unwritten.draft_golem"],
        ["rorgh.willbearer", "rorgh.chanter", "rorgh.cantor"],
        standard_triggers("rorgh.willbearer", "unwritten.skirmisher", "Quill",
                          "Communion forces at the open sea!", "The sea is open. Hold the horizon!",
                          "They are singing one tomorrow. Keep many."),
        outcomes=[
            outcome("open_sea", "The Open Sea", "No one's tomorrow was decided. Not everyone woke up in the same today.", requires=["bonus"]),
            outcome("open_sea_cost", "The Open Sea's Cost", "Many tomorrows survive, and some people are unactual on some days."),
        ],
    )

    # ---------------- Finale: The Fifth Register ----------------
    add(
        "finale.01", "earthans", "The Long Garden", "finale_01", "Long Garden Vault",
        "rorgh", 2, "hard",
        "Four registers answer the Curator's Summons. Memory opens the Long Garden while the Communion tries to force one final Welcome.",
        [
            capture("seize_garden", "Open the Memory Register at the Long Garden for 240 ticks", 240, True),
            boss("break_seraph", "Defeat the Garden's Rorgh Seraph guardian", "rorgh.seraph", 1, False),
            kill("bonus", "Destroy 10 enemy units", 10, False),
        ],
        [(0, "the Curator", "One may pass. The rest will be remembered."),
         (1400, "Chancellor Wen Sora", "We did not come to be remembered. We came to answer together.")],
        650, 200,
        ["earthans.banner_guard", "earthans.repeater_crossbow", "earthans.augur"],
        ["rorgh.willbearer", "rorgh.chanter"],
        standard_triggers("rorgh.willbearer", "earthans.banner_guard", "Chancellor Wen Sora",
                          "Garden guardians at the outer vault!", "The Memory Register is open. Hold the vault!",
                          "The Curator is listening. Hold the question open."),
        group="finale",
        requires_missions=["earthans.06", "choir.06", "rorgh.06", "unwritten.06"],
        outcomes=[
            outcome("registers_aligned", "Registers Aligned", "Memory, Succession, Communion, and Possibility begin to answer together.",
                    requires=["bonus"], next_mission="finale.02"),
            outcome("registers_fractured", "Registers Fractured", "The registers meet, but old habits pull them apart.",
                    next_mission="finale.02"),
        ],
    )
    add(
        "finale.02", "choir", "The Unwritten Page", "finale_02", "Fifth Register Archive",
        "unwritten", 2, "hard",
        "Succession tends what grows while Possibility argues over every edit. Hold the page long enough for all four voices to write.",
        [
            capture("align_succession", "Align the Succession Register for 220 ticks", 220, True),
            boss("break_redactor", "Defeat the Redactor's archive echo", "unwritten.redactor", 1, False),
            kill("bonus", "Destroy 10 enemy units", 10, False),
        ],
        [(0, "the Understory", "I will ask before I cut. That is the change I can offer."),
         (1600, "Quill", "Write it together, or it will only be another draft.")],
        650, 200,
        ["choir.wolfpack", "choir.spitter", "choir.chorister"],
        ["unwritten.skirmisher", "unwritten.eraser"],
        standard_triggers("unwritten.skirmisher", "choir.wolfpack", "the Understory",
                          "Archive echoes at the fifth page!", "The page is holding. Keep all four voices on it!",
                          "They are trying to edit us into one line. Hold the page open."),
        group="finale",
        outcomes=[
            outcome("page_aligned", "The Page Holds", "All four registers have a line on the page.",
                    requires=["bonus"], next_mission="finale.03"),
            outcome("page_frayed", "The Page Frays", "The page holds, though some lines are barely legible.",
                    next_mission="finale.03"),
        ],
    )
    add(
        "finale.03", "unwritten", "What Shall We Try Next?", "finale_03", "Fifth Register Threshold",
        "rorgh", 2, "hard",
        "The four registers rewrite the Curator instead of destroying it. The Quiet remains as uncertainty without annihilation.",
        [
            destroy_hq("primary", "Break the last Rorgh reliquary holding the old Summons"),
            capture("fifth_register", "Complete the Fifth Register at the threshold for 220 ticks", 220, True),
            kill("bonus", "Hold the coalition together: destroy 10 guardian units", 10, False),
        ],
        [(0, "the Curator", "One may pass. Which?"),
         (2000, "Quill", "What shall we try next?"),
         (2400, "the Curator", "What shall we try next?")],
        700, 225,
        ["unwritten.skirmisher", "unwritten.eraser", "unwritten.surveyor", "unwritten.marginal"],
        ["rorgh.willbearer", "rorgh.chanter"],
        standard_triggers("rorgh.willbearer", "unwritten.skirmisher", "the Curator",
                          "Guardians of the old Summons at the threshold!", "The Fifth Register is almost complete. Hold the question open!",
                          "All four registers are speaking. Do not let them stop."),
        group="finale",
        outcomes=[
            outcome("fifth_register", "The Fifth Register", "No one gets a perfect ending; the Hearthline becomes a permanent negotiation.",
                    requires=["bonus"]),
            outcome("costly_dawn", "A Costly Dawn", "The old Summons are broken; the Quiet remains, and the negotiation has only begun."),
        ],
    )
    return missions, scenarios


def build_map(slug: str, title: str, stream: int, used: set[str]) -> str:
    width, height = CAMPAIGN_WIDTH, CAMPAIGN_HEIGHT
    seed = int.from_bytes(__import__("hashlib").sha256(slug.encode("utf-8")).digest()[:8], "big")
    style = (seed + stream) % 6
    attempt = 0
    while True:
        rng = random.Random(seed + attempt * 7919)
        grid = [["." for _ in range(width)] for _ in range(height)]

        def put(x, y, ch):
            if 7 <= x <= 22 and (1 <= y <= 8 or 10 <= y <= 16):
                grid[y][x] = ch

        if style == 0:
            # Winding river split by the central ford.
            center = 12 + rng.randrange(0, 3)
            for y in list(range(1, 9)) + list(range(10, 17)):
                for x in (center, center + 1):
                    put(x, y, "s" if y % 4 in (0, 1) else "d")
                put(center + 2, y, "s")
            for _ in range(3 + rng.randrange(2)):
                cx, cy = rng.randrange(8, 22), rng.choice([2, 3, 4, 5, 6, 11, 12, 13, 14, 15])
                for dx in range(rng.randrange(1, 3)):
                    for dy in range(rng.randrange(1, 3)):
                        put(cx + dx, cy + dy, "#")
        elif style == 1:
            # Twin lakes north and south of the central road.
            cx = 14 + rng.randrange(0, 3)
            rx = 3 + rng.randrange(0, 2)
            ry = 2 + rng.randrange(0, 2)
            for y in list(range(1, 9)) + list(range(10, 17)):
                for x in range(7, 23):
                    dy = (y - (4 if y < 9 else 14)) / max(1, ry)
                    dx = (x - cx) / max(1, rx)
                    d = dx * dx + dy * dy
                    if d < 0.55:
                        put(x, y, "d")
                    elif d < 1.0:
                        put(x, y, "s")
            for _ in range(2):
                cx, cy = rng.randrange(8, 21), rng.choice([2, 5, 12, 15])
                for dx in range(2):
                    for dy in range(2):
                        put(cx + dx, cy + dy, "#")
        elif style == 2:
            # Cliff ridges with alternating gaps.
            ridge_x = 9 + rng.randrange(0, 2)
            for y in range(1, 9):
                if y not in (3, 4, 7):
                    for x in (ridge_x, ridge_x + 1):
                        put(x, y, "#")
            for y in range(10, 17):
                if y not in (11, 14, 15):
                    for x in (ridge_x + 4, ridge_x + 5):
                        put(x, y, "#")
            for y in range(1, 9):
                if y not in (2, 3, 6):
                    put(20, y, "#")
                    put(21, y, "s" if y in (4, 5) else "#")
            for y in range(10, 17):
                if y not in (12, 13, 16):
                    put(20, y, "#")
            for _ in range(2 + rng.randrange(2)):
                put(rng.randrange(11, 19), rng.choice([3, 5, 12, 14]), "d")
        elif style == 3:
            # Marshland with deep pools and cliff islets.
            for y in list(range(1, 9)) + list(range(10, 17)):
                for x in range(7, 23):
                    roll = rng.random()
                    if roll < 0.18:
                        put(x, y, "s")
                    elif roll < 0.24:
                        put(x, y, "d")
                    elif roll < 0.28:
                        put(x, y, "#")
            for _ in range(3):
                cx, cy = rng.randrange(8, 22), rng.choice([2, 4, 11, 15])
                for dx in range(2):
                    for dy in range(2):
                        put(cx + dx, cy + dy, "#")
        elif style == 4:
            # Crossed canals with island redoubts.
            bend = 12 + rng.randrange(0, 3)
            for y in list(range(1, 9)) + list(range(10, 17)):
                for x in (bend, bend + 1, bend + 2):
                    put(x, y, "s" if y % 3 else "d")
            for x in range(8, 23):
                if x % 5 != 0:
                    put(x, 4, "s")
                    put(x, 14, "s")
            for cx, cy in ((bend - 3, 2), (bend + 4, 6), (bend - 3, 12), (bend + 4, 15)):
                for dx in range(2):
                    for dy in range(2):
                        put(cx + dx, cy + dy, "#")
            for _ in range(3):
                put(rng.randrange(15, 21), rng.choice([3, 5, 12, 15]), "d")
        else:
            # Terraced canyon lake around an open central causeway.
            for y in list(range(1, 9)) + list(range(10, 17)):
                for x in range(7, 23):
                    distance = abs(x - 15) + abs(y - (4 if y < 9 else 14))
                    if 3 <= distance <= 5:
                        put(x, y, "s")
                    elif distance < 3:
                        put(x, y, "d")
                    elif distance == 6 and (x + y) % 2 == 0:
                        put(x, y, "#")
            for _ in range(2 + rng.randrange(2)):
                put(rng.randrange(8, 22), rng.choice([2, 6, 12, 15]), "#")

        # Central road and base approaches always stay passable.
        for x in range(width):
            grid[9][x] = "."
        for y in range(height):
            for x in range(0, 7):
                grid[y][x] = "."
            for x in range(23, width):
                grid[y][x] = "."
        # Keep objectives/spawn points clear.
        for y in range(8, 11):
            for x in range(11, 19):
                grid[y][x] = "."

        text = f"; Campaign mission map: {title}\n" + "\n".join("".join(row) for row in grid) + "\n"
        if text not in used:
            used.add(text)
            return text
        attempt += 1
        style = (style + 1) % 6


def footprint_cells(center: tuple[float, float], radius: float, width: int, height: int) -> list[tuple[int, int]]:
    cx, cy = center
    cells: list[tuple[int, int]] = []
    radius_squared = radius * radius
    for y in range(int(math.floor(cy - radius)), int(math.floor(cy + radius)) + 1):
        for x in range(int(math.floor(cx - radius)), int(math.floor(cx + radius)) + 1):
            if not (0 <= x < width and 0 <= y < height):
                continue
            closest_x = min(max(cx, x), x + 1)
            closest_y = min(max(cy, y), y + 1)
            dx = cx - closest_x
            dy = cy - closest_y
            if dx * dx + dy * dy < radius_squared - 1e-6:
                cells.append((x, y))
    return cells


def canonical_starts(starts: list[dict]) -> list[dict]:
    if len(starts) == 1:
        return [{"slot": 0, "center": [CAMPAIGN_START_LEFT, 9.0]}]
    if len(starts) in (2, 3):
        # All campaign missions are 1v1; the legacy 3-start base-mission
        # scenarios only ever spawn one enemy base and normalize onto two
        # main-base sites that fit the 5.4-radius pads.
        return [
            {"slot": 0, "center": [CAMPAIGN_START_LEFT, 9.0]},
            {"slot": 1, "center": [CAMPAIGN_START_RIGHT, 9.0]},
        ]
    raise ValueError(f"Unsupported campaign start count {len(starts)}")


CAMPAIGN_BASE_PROFILE = (8, 2)  # 8 Loam + 2 Hearthwells, compact 8/2 main base on 34x18 maps.


def _split_amount(total: int, count: int) -> list[int]:
    """Split an integer node budget as evenly as possible while preserving the total."""
    base, remainder = divmod(int(total), count)
    return [base + (1 if index < remainder else 0) for index in range(count)]


def layout_campaign_bases(
        starts: list[dict],
        cluster_specs: list[list[dict]],
        width: int = CAMPAIGN_WIDTH,
        height: int = CAMPAIGN_HEIGHT):
    nodes: list[dict] = []
    base_sites: list[dict] = []
    n_loam, n_lumen = CAMPAIGN_BASE_PROFILE
    for index, start in enumerate(starts):
        cx, cy = float(start["center"][0]), float(start["center"][1])
        center = (round(cx, 3), round(cy, 3))
        # Bases angle outward toward their top/bottom corners (180-degree
        # rotational pair) so the 8/2 resource arc stays inside the 34x18 map
        # and leaves the x=12 crossing/trigger region clear of the starting camp.
        facing = -120.0 if cx <= width / 2.0 else 60.0
        specs = cluster_specs[index]
        loams = [node for node in specs if node["kind"] == "loam"]
        lumens = [node for node in specs if node["kind"] == "lumen"]
        if not loams or not lumens:
            raise ValueError(f"Campaign base slot {index} needs Loam and Lumen nodes")
        loam_total = sum(int(node["amount"]) for node in loams)
        lumen_total = sum(int(node["amount"]) for node in lumens)
        loam_amounts = _split_amount(loam_total, n_loam)
        lumen_amounts = _split_amount(lumen_total, n_lumen)
        layout = base_node_layout(
            center, facing, n_loam, n_lumen, main_base=True)
        building = main_building_position(center, facing, layout)
        start["center"] = [building[0], building[1]]
        loam_index = 0
        lumen_index = 0
        for kind, position in layout:
            amount = loam_amounts[loam_index] if kind == "loam" else lumen_amounts[lumen_index]
            if kind == "loam":
                loam_index += 1
            else:
                lumen_index += 1
            nodes.append({"kind": kind, "position": [position[0], position[1]], "amount": amount})
        base_sites.append({"center": [center[0], center[1]]})
    return nodes, base_sites


def normalize_campaign_scenario(scenario: dict) -> dict:
    old_starts = scenario.get("starts", [])
    starts = canonical_starts(old_starts)
    old_nodes = scenario.get("nodes", [])
    clusters: list[list[dict]] = [[] for _ in old_starts]
    for node in old_nodes:
        if old_starts:
            owner = min(
                range(len(old_starts)),
                key=lambda i: math.dist(node["position"], old_starts[i]["center"]))
            clusters[owner].append(node)
    if len(starts) > len(clusters):
        raise ValueError("Campaign scenario has more starts than node clusters")
    # For canonical 3-start scenarios with only 6 nodes, duplicate the enemy cluster layout.
    while len(clusters) < len(starts):
        clusters.append([dict(node) for node in clusters[-1]])
    nodes, base_sites = layout_campaign_bases(starts, clusters)
    scenario["starts"] = starts
    scenario["nodes"] = nodes
    scenario["baseSites"] = base_sites
    return scenario


def clear_campaign_base_terrain(map_text: str, scenario: dict) -> str:
    lines = map_text.replace("\r\n", "\n").split("\n")
    header = lines[0] if lines and lines[0].startswith(";") else ""
    map_lines = [line for line in lines if line and not line.startswith(";")]
    height = len(map_lines)
    width = max(len(map_lines[0]), CAMPAIGN_WIDTH)
    grid = [list(line.ljust(width, ".")) for line in map_lines]
    cells: set[tuple[int, int]] = set()
    base_sites = scenario.get("baseSites") or [
        {"center": start["center"]} for start in scenario.get("starts", [])]
    for site in base_sites:
        centers = site["center"]
        cells.update(footprint_cells((centers[0], centers[1]), MAIN_BASE_PAD_RADIUS + 0.05, width, height))
    for node in scenario.get("nodes", []):
        pos = node["position"]
        cells.update(footprint_cells(
            (pos[0], pos[1]), node_footprint_radius(node["kind"]) + 0.05, width, height))
    for x, y in cells:
        if grid[y][x] != ".":
            grid[y][x] = "."
    prefix = (header + "\n") if header else ""
    return prefix + "\n".join("".join(row) for row in grid) + "\n"


def build_scenario(slug: str, name: str, enemy_ai_count: int):
    starts = [{"slot": 0, "center": [CAMPAIGN_START_LEFT, 9.0]}]
    if enemy_ai_count == 1:
        starts.append({"slot": 1, "center": [CAMPAIGN_START_RIGHT, 9.0]})
        enemy_node_sets = [[
            ("loam", [27.5, 8.0], 900),
            ("loam", [27.5, 10.0], 900),
            ("lumen", [26.5, 11.5], 1200),
        ]]
    else:
        starts.append({"slot": 1, "center": [CAMPAIGN_START_RIGHT, 4.5]})
        starts.append({"slot": 2, "center": [CAMPAIGN_START_RIGHT, 13.5]})
        enemy_node_sets = [
            [
                ("loam", [27.5, 4.5], 900),
                ("loam", [27.5, 6.0], 900),
                ("lumen", [26.5, 2.5], 1200),
            ],
            [
                ("loam", [27.5, 12.5], 900),
                ("loam", [27.5, 14.0], 900),
                ("lumen", [26.5, 15.5], 1200),
            ],
        ]

    cluster_specs: list[list[dict]] = [[
        {"kind": "loam", "position": [2.5, 8.0], "amount": 3000},
        {"kind": "loam", "position": [2.5, 10.0], "amount": 3000},
        {"kind": "lumen", "position": [3.5, 6.5], "amount": 2500},
    ]]
    for node_set in enemy_node_sets:
        cluster_specs.append([
            {"kind": kind, "position": pos, "amount": amount}
            for kind, pos, amount in node_set
        ])
    nodes, base_sites = layout_campaign_bases(starts, cluster_specs)
    return {
        "id": f"campaign_{slug}",
        "name": name,
        "mapFile": f"maps/campaign_{slug}.txt",
        "starts": starts,
        "nodes": nodes,
        "baseSites": base_sites,
    }


ELEVATION_TEMPLATES = [
    "highland_siege",
    "river_valley_ambush",
    "stepped_citadel",
    "island_sanctuary",
    "canyon_escort",
]


# Campaign bases must cover the full main-base build pad (radius 5.4 around
# starts at x=5.5 / 28.5 on a 34-wide map): cells x 0..10 and x 23..33.
CAMPAIGN_BASE_LEFT_EDGE = 10
CAMPAIGN_BASE_RIGHT_EDGE = 19


def _template_level(template: str, x: int, y: int, width: int, height: int) -> int:
    left_base = x <= CAMPAIGN_BASE_LEFT_EDGE
    right_base = x >= width - (CAMPAIGN_BASE_LEFT_EDGE + 1)
    if template == "highland_siege":
        # Keep the widened 8/2 resource apron on tier 1 so one-cell ramps still
        # bridge cleanly into the low central corridor and river crossings.
        if left_base or right_base:
            return 1
        if x <= 12 or x >= width - 13:
            return 1
        return 0
    if template == "river_valley_ambush":
        if left_base or right_base:
            return 1
        if y <= 5 or y >= 12:
            return 1
        return 0
    if template == "stepped_citadel":
        if left_base or right_base:
            return 2
        if x <= 12 or x >= width - 13:
            return 1
        if 7 <= y <= 11 and 12 <= x <= 17:
            return 1
        return 0
    if template == "island_sanctuary":
        if left_base or right_base:
            return 1
        if x <= 12 or x >= width - 13:
            return 0
        # Inner sanctuary high shelf (kept away from bridge crossings on row 8/9).
        if 12 <= x <= 17 and 2 <= y <= 5:
            return 2
        return 1
    if template == "canyon_escort":
        if left_base or right_base:
            return 0
        if 7 <= y <= 10:
            return 0
        return 1
    raise ValueError(f"Unknown campaign elevation template {template}")


def _effective_levels(elevation: list[list[str]], grid: list[list[str]]) -> list[list[int]]:
    height = len(grid)
    width = len(grid[0])
    def plain(g: str) -> int:
        return {".": 0, "0": 0, "^": 1, "1": 1, "2": 2, "3": 3}.get(g, 0)
    levels = [[plain(elevation[y][x]) for x in range(width)] for y in range(height)]
    for y in range(height):
        for x in range(width):
            if elevation[y][x] != "r":
                continue
            lowest = 3
            found = False
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if not (0 <= nx < width and 0 <= ny < height):
                    continue
                if grid[ny][nx] != ".":
                    continue
                if elevation[ny][nx] == "r":
                    continue
                lowest = min(lowest, plain(elevation[ny][nx]))
                found = True
            levels[y][x] = lowest if found else 0
    return levels


def _connectivity_ok(grid: list[list[str]], elevation: list[list[str]], start: tuple[int, int], targets: list[tuple[int, int]]) -> bool:
    from collections import deque
    height = len(grid)
    width = len(grid[0])
    levels = _effective_levels(elevation, grid)
    seen = {start}
    queue = deque([start])
    while queue:
        x, y = queue.popleft()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if not (0 <= nx < width and 0 <= ny < height) or (nx, ny) in seen:
                continue
            if grid[ny][nx] not in (".", "b"):
                continue
            if levels[y][x] != levels[ny][nx]:
                ramp = elevation[y][x] == "r" or elevation[ny][nx] == "r"
                if not (ramp and abs(levels[y][x] - levels[ny][nx]) == 1):
                    continue
            seen.add((nx, ny))
            queue.append((nx, ny))
    return all(cell in seen for cell in targets)


def apply_campaign_elevation(map_text: str, scenario: dict, template: str) -> tuple[str, str]:
    rows = [list(line) for line in map_text.splitlines() if line and not line.startswith(";")]
    height = len(rows)
    width = len(rows[0])
    grid = [row[:] for row in rows]
    levels = [[0 for _ in range(width)] for _ in range(height)]
    for y in range(height):
        for x in range(width):
            if grid[y][x] == ".":
                levels[y][x] = _template_level(template, x, y, width, height)
    # Bridge cells are always elevation 0; keep their land approaches at level 0.
    for y in range(height):
        for x in range(width):
            if grid[y][x] == "b":
                levels[y][x] = 0
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if (0 <= nx < width and 0 <= ny < height and grid[ny][nx] == "." and
                            not (nx <= CAMPAIGN_BASE_LEFT_EDGE or
                                 nx >= width - (CAMPAIGN_BASE_LEFT_EDGE + 1))):
                        levels[ny][nx] = 0
    # Smooth away any >1 tier adjacency caused by terrain holes (outside protected base bands).
    changed = True
    while changed:
        changed = False
        for y in range(height):
            for x in range(width):
                if (grid[y][x] != "." or x <= CAMPAIGN_BASE_LEFT_EDGE or
                        x >= width - (CAMPAIGN_BASE_LEFT_EDGE + 1)):
                    continue
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < width and 0 <= ny < height and grid[ny][nx] == ".":
                        if levels[y][x] > levels[ny][nx] + 1:
                            levels[y][x] = levels[ny][nx] + 1
                            changed = True
    glyph_for = {0: ".", 1: "^", 2: "2", 3: "3"}
    elevation = [[glyph_for[levels[y][x]] if grid[y][x] == "." else "." for x in range(width)] for y in range(height)]

    def convert_ramp(x: int, y: int) -> bool:
        if not (0 <= x < width and 0 <= y < height) or grid[y][x] != "." or elevation[y][x] == "r":
            return False
        elevation[y][x] = "r"
        return True

    # Carve wide ramps across key central rows and a few flanking rows on every
    # tier boundary so the road corridor, bases and expansions stay connected.
    for y in (9, 8, 10, 7, 11, 5, 12, 3, 14):
        for x in range(1, width - 1):
            if grid[y][x] != ".":
                continue
            here = levels[y][x]
            for nx, ny in ((x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)):
                if not (0 <= nx < width and 0 <= ny < height) or grid[ny][nx] != ".":
                    continue
                other = levels[ny][nx]
                if abs(here - other) != 1:
                    continue
                if here < other:
                    convert_ramp(x, y)
                    # Widen the ramp tangentially when possible.
                    if nx != x:
                        convert_ramp(x, y - 1 if y > 0 and levels[y - 1][x] == here else y + 1)
                    else:
                        convert_ramp(x - 1 if x > 0 and levels[y][x - 1] == here else x + 1, y)
                    break
    # Convert ramps that cannot bridge anything (e.g. isolated by water edits) back to plain cells.
    levels_eff = _effective_levels(elevation, grid)
    for y in range(height):
        for x in range(width):
            if elevation[y][x] != "r":
                continue
            bridges = False
            for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                if 0 <= nx < width and 0 <= ny < height and abs(levels_eff[ny][nx] - levels_eff[y][x]) == 1:
                    bridges = True
                    break
            if not bridges:
                elevation[y][x] = glyph_for[levels[y][x]]

    # Verify connectivity from player start to all starts/nodes. Add boundary ramps
    # on any still-blocked tier edge (defensive fallback for unusual water layouts).
    start0 = (int(scenario["starts"][0]["center"][0]), int(scenario["starts"][0]["center"][1]))
    targets = [(int(s["center"][0]), int(s["center"][1])) for s in scenario["starts"][1:]]
    targets += [(int(n["position"][0]), int(n["position"][1])) for n in scenario.get("nodes", [])]
    for _ in range(8):
        if _connectivity_ok(grid, elevation, start0, targets):
            break
        added = False
        for y in range(height):
            for x in range(width):
                if grid[y][x] != "." or elevation[y][x] == "r":
                    continue
                for nx, ny in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if 0 <= nx < width and 0 <= ny < height and grid[ny][nx] == "." and elevation[ny][nx] != "r":
                        if abs(levels[y][x] - levels[ny][nx]) == 1:
                            elevation[y][x] = "r"
                            added = True
                            break
                if added and _connectivity_ok(grid, elevation, start0, targets):
                    break
            if added and _connectivity_ok(grid, elevation, start0, targets):
                break
        if not added:
            break

    # Flatten main base pads/nodes and repair ramps/connectivity with shared rules.
    builder = MapBuilder(width, height, tuple(scenario["starts"][0]["center"]), symmetry_order=1)
    builder.grid = grid
    builder.elevation = elevation
    builder.starts = scenario["starts"]
    glyph_level = {".": 0, "0": 0, "^": 1, "1": 1, "2": 2, "3": 3}
    level_glyph = {0: ".", 1: "^", 2: "2", 3: "3"}
    protected: set[tuple[int, int]] = set()
    base_cells: list[tuple[int, int, str]] = []
    base_sites = scenario.get("baseSites") or [
        {"center": start["center"]} for start in scenario.get("starts", [])]
    for site in base_sites:
        center = (float(site["center"][0]), float(site["center"][1]))
        start_cell = (int(math.floor(center[0])), int(math.floor(center[1])))
        level = glyph_level.get(elevation[start_cell[1]][start_cell[0]], 0)
        glyph = level_glyph[level]
        for x, y in footprint_cells(center, MAIN_BASE_PAD_RADIUS + 0.05, width, height):
            grid[y][x] = "."
            base_cells.append((x, y, glyph))
            protected.add((x, y))
    for node in scenario.get("nodes", []):
        pos = node["position"]
        for x, y in footprint_cells(
                (pos[0], pos[1]), node_footprint_radius(node["kind"]) + 0.05, width, height):
            grid[y][x] = "."
            base_cells.append((x, y, glyph))
            protected.add((x, y))
    for x, y, glyph in base_cells:
        builder.elevation[y][x] = glyph
    builder.protected_footprint = protected
    builder.repair_elevation_connectivity(scenario["nodes"])

    header = f"; Campaign mission elevation template: {template} (0 low, ^ tier1, 2 tier2, r ramp)\n"
    elev_text = header + "\n".join("".join(row) for row in builder.elevation) + "\n"
    return elev_text, template


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--data", default="data")
    args = parser.parse_args()
    data_root = Path(args.data).resolve()
    campaign_path = data_root / "campaign" / "poc_campaign.json"
    existing = json.loads(campaign_path.read_text(encoding="utf-8"))
    base_by_id = {mission["id"]: mission for mission in existing["missions"] if mission["id"] in BASE_MISSION_IDS}
    missing = [mission_id for mission_id in BASE_MISSION_IDS if mission_id not in base_by_id]
    if missing:
        raise SystemExit(f"missing base campaign missions: {missing}")
    for mission_id, name in BASE_NAME_OVERRIDES.items():
        base_by_id[mission_id]["name"] = name
    for mission_id, mission in base_by_id.items():
        if mission_id in BALANCE_OVERRIDES and not balance_override_already_applied(mission, mission_id):
            apply_balance_override(mission, mission_id, mission.get("enemyAiCount", 1))
    # Base-mission balance nudge: the new multi-tier elevation layer made choir.02's
    # starting line slightly fragile; swap one spitter for a second mammoth anchor.
    if "choir.02" in base_by_id:
        choir_force = base_by_id["choir.02"].get("startingForces", {}).get("player", [])
        for i in range(14, min(16, len(choir_force))):
            if choir_force[i] == "choir.spitter":
                choir_force[i] = "choir.mammoth"
                break

    new_missions, new_scenarios = build_new_missions()
    by_id = dict(base_by_id)
    for mission in new_missions:
        by_id[mission["id"]] = mission
    ordered_ids = [f"{race}.{suffix}" for race in RACES for suffix in ("01", "02", "03", "04", "05a", "05b", "06")]
    ordered_ids += ["finale.01", "finale.02", "finale.03"]
    if set(ordered_ids) != set(by_id):
        raise SystemExit(f"campaign mission mismatch: expected {len(ordered_ids)}, got {len(by_id)}")
    campaign = {"schemaVersion": existing.get("schemaVersion", 1), "missions": [by_id[mid] for mid in ordered_ids]}
    campaign_path.write_text(json.dumps(campaign, indent=2) + "\n", encoding="utf-8")

    used_maps = set()
    scenario_dir = data_root / "match" / "scenarios"

    # Base-mission terrain now lives inline in the existing v2 scenarios.
    base_terrain_by_scenario: dict[str, str] = {}
    scenario_data_by_id: dict[str, dict] = {}
    for mission in campaign["missions"]:
        scenario_id = mission["scenario"]
        scenario_path = scenario_dir / f"{scenario_id}.json"
        if not scenario_path.exists():
            continue
        data = json.loads(scenario_path.read_text(encoding="utf-8"))
        if "terrain" not in data:
            continue
        scenario_data_by_id[scenario_id] = data
        text = "; Campaign mission map: base\n" + "\n".join(data["terrain"]) + "\n"
        base_terrain_by_scenario[scenario_id] = text
        used_maps.add(text)

    # Build fresh scenario data + terrain for the new missions.
    new_terrain: dict[str, str] = {}
    for index, scenario in enumerate(new_scenarios):
        slug = scenario["slug"]
        title = scenario["name"]
        scenario_id = f"campaign_{slug}"
        scenario_data_by_id[scenario_id] = build_scenario(slug, title, scenario["enemy_ai_count"])
        new_terrain[scenario_id] = build_map(slug, title, index, used_maps)

    # Normalize, clear base footprints, apply an elevation template and write v2.
    for mission_index, mission in enumerate(campaign["missions"]):
        scenario_id = mission["scenario"]
        if scenario_id not in scenario_data_by_id:
            continue
        scenario_data = normalize_campaign_scenario(scenario_data_by_id[scenario_id])
        map_text = new_terrain.get(scenario_id) or base_terrain_by_scenario.get(scenario_id)
        if map_text is None:
            continue
        cleared = clear_campaign_base_terrain(map_text, scenario_data)
        template = ELEVATION_TEMPLATES[mission_index % len(ELEVATION_TEMPLATES)]
        elev_text, _ = apply_campaign_elevation(cleared, scenario_data, template)
        terrain_rows = [line for line in cleared.splitlines() if line and not line.startswith(";")]
        elev_rows = [line for line in elev_text.splitlines() if line and not line.startswith(";")]
        v2 = {
            "formatVersion": 2,
            "id": scenario_id,
            "name": scenario_data.get("name", scenario_id),
            "biome": resolve_biome(scenario_id),
            "width": len(terrain_rows[0]),
            "height": len(terrain_rows),
            "terrain": terrain_rows,
            "elevation": elev_rows,
            "starts": scenario_data["starts"],
            "nodes": scenario_data["nodes"],
            "baseSites": scenario_data["baseSites"],
        }
        (scenario_dir / f"{scenario_id}.json").write_text(json.dumps(v2, indent=2) + "\n", encoding="utf-8")

    print(
        f"generated campaign: missions={len(campaign['missions'])} "
        f"new_scenarios={len(new_scenarios)} v2_scenarios={len(scenario_data_by_id)}"
    )


if __name__ == "__main__":
    main()
