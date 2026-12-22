#!/usr/bin/env python3
"""Rebuild the 2-player co-op campaign (*The Two-Voice Register*) for the v2 map editor.

This deterministically regenerates all ten bespoke co-op battlefields using Map Format
v3 (inline terrain/elevation, named areas, preplaced units/buildings, conditions/tasks
triggers, camera shots, choreographed story sequences, flipbook barks, props and Quiet zones) and revisits `data/campaign/coop_campaign.json` with distinct
level kinds, new objective types, and map-aware objectives/scripting. Each of the four
main bases per map follows the shared base rules with the legal 8 Loam + 2 Hearthwell
profile (pads 5.4, HQ offset toward the resource arc).

Run: python3 tools/generate_coop_campaign.py --data data
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

import base_layout
from base_layout import MAIN_BASE_PAD_RADIUS, main_building_position, node_footprint_radius

WATER_GLYPHS = {"s", "d", "#"}

# owner slots -> race in each co-op mission
MISSION_RACES = {
    "coop.01": ("earthans", "choir", "rorgh", "rorgh"),
    "coop.02": ("rorgh", "unwritten", "earthans", "earthans"),
    "coop.03": ("earthans", "rorgh", "choir", "choir"),
    "coop.04a": ("choir", "unwritten", "unwritten", "unwritten"),
    "coop.04b": ("earthans", "unwritten", "choir", "choir"),
    "coop.05": ("rorgh", "choir", "rorgh", "rorgh"),
    "coop.06": ("earthans", "unwritten", "rorgh", "unwritten"),
    "coop.07a": ("earthans", "choir", "rorgh", "unwritten"),
    "coop.07b": ("rorgh", "unwritten", "earthans", "choir"),
    "coop.08": ("earthans", "unwritten", "rorgh", "unwritten"),
}

SCENARIO_IDS = {
    "coop.01": "coop_01_drowned_oath",
    "coop.02": "coop_02_glass_theta",
    "coop.03": "coop_03_highland_quarantine",
    "coop.04a": "coop_04a_ember_root",
    "coop.04b": "coop_04b_ember_cordon",
    "coop.05": "coop_05_sanctum_chorus",
    "coop.06": "coop_06_glass_archive",
    "coop.07a": "coop_07a_highland_threshold",
    "coop.07b": "coop_07b_drowned_threshold",
    "coop.08": "coop_08_long_garden_heart",
}


COOP_RACE_LEAD = {
    "earthans": {
        "unitType": "earthans.augur",
        "name": "Chancellor Wen Sora",
        "visual": "chancellor_wen_sora",
        "flipbook": "units_earthans_banner_guard",
    },
    "choir": {
        "unitType": "choir.chorister",
        "name": "Sable-of-Nine-Flights",
        "visual": "sable_of_nine_flights",
        "flipbook": "units_choir_wolfpack",
    },
    "rorgh": {
        "unitType": "rorgh.shepherd",
        "name": "the First Voice",
        "visual": "the_first_voice",
        "flipbook": "units_rorgh_willbearer",
    },
    "unwritten": {
        "unitType": "unwritten.skirmisher",
        "name": "Quill",
        "visual": "quill",
        "flipbook": "units_unwritten_skirmisher",
    },
}

# Authored Map Format v3 story layer for each co-op chapter. The chapter IDs,
# LevelKinds, outcomes, objective mechanics, bases and layouts stay untouched.
COOP_V3_AUTHORING = {
    "coop.01": {
        "primary_area": "escort_beacon",
        "escalation_tick": 60,
        "intro": [
            "The memory-barge is aground and the river is rising. We cross together or not at all.",
            "My tide-pack holds the north bridge. Do not let the Overchorus choir fold our refugee column.",
            "Both commanders on the crossing. No one crosses alone today.",
        ],
        "choice": {
            "atTick": 24,
            "prompt": "How will the twin commanders meet the river ambush?",
            "options": [
                {"id": "hold_circle", "label": "Hold the crossing together", "description": "Steady the refugee column while both commanders hold the bridges.", "setVariable": {"variableName": "coop01_stance", "value": 1}},
                {"id": "press_forward", "label": "Press the vanguard forward", "description": "Push across the low bridge while the tide still allows it.", "setVariable": {"variableName": "coop01_stance", "value": 2}},
            ],
        },
        "escalation": [
            "Overchorus ambushers on both banks! They are singing the crossing into one forced note!",
            "Hold the floodgate and the column. Company is what keeps the Quiet back.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "General Han Rui", "flipbook": "units_earthans_banner_guard", "text": "Refugee beacon is half-secured. Keep the floodgate covered!"},
            {"eventKind": "ally_under_attack", "speaker": "Sable-of-Nine-Flights", "flipbook": "units_choir_wolfpack", "text": "The choir column is under fire near the south bridge!"},
        ],
        "props": [
            {"id": "coop_01_refugee_beacon", "propKind": "beacon", "dx": 0.0, "dy": 0.0, "scale": 1.5, "tag": "coop_refugee_beacon", "label": "Refugee Beacon", "glow": "#f5c45b"},
            {"id": "coop_01_floodgate_bulkhead", "propKind": "ark_bulkhead", "dx": 7.2, "dy": -1.0, "scale": 1.3, "tag": "coop_floodgate_wreck", "label": "Twin Floodgate Bulkhead", "glow": "#55d6ff"},
        ],
        "quiet": {"id": "coop_01_river_quiet", "name": "Drowned Crossing Quiet Drift", "dx": 6.8, "dy": 0.4, "radius": 2.6, "effect": "slow_and_mute", "severity": 0.22, "expand": 0.0011, "max_radius": 4.6},
    },
    "coop.02": {
        "primary_area": "thin_place_west",
        "escalation_tick": 360,
        "intro": [
            "Platform Theta still flickers. Half these names are holding on by a question.",
            "Then we write the question down before the mirror forgets we asked it.",
            "Cantor Ilun and I will anchor the western mirror. Keep the east gate from closing on us.",
        ],
        "escalation": [
            "Protectorate walkers are waking on the mirror deck! They heard the thin place move.",
            "Steady the western mirror and call every survivor back by name.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "Cantor Ilun", "flipbook": "units_rorgh_cantor", "text": "Western mirror is halfway anchored. Hold the flickering deck!"},
            {"eventKind": "ally_under_attack", "speaker": "Quill", "flipbook": "units_unwritten_marginal", "text": "Protectorate crossbows are closing on the Flickering Deck!"},
        ],
        "props": [
            {"id": "coop_02_thin_place_mirror", "propKind": "memory_monolith", "dx": 0.0, "dy": 0.0, "scale": 1.5, "tag": "coop_theta_mirror", "label": "Western Thin-Place Mirror", "glow": "#f5c45b"},
            {"id": "coop_02_flickering_wreck", "propKind": "wreck", "dx": 10.2, "dy": 0.0, "scale": 1.4, "tag": "coop_theta_hull", "label": "Platform Theta Wreckage", "glow": "#55d6ff"},
        ],
        "quiet": {"id": "coop_02_mirror_quiet", "name": "Mirror Deck Quiet Pull", "dx": 10.0, "dy": 0.6, "radius": 2.5, "effect": "vision_blind", "severity": 0.2, "expand": 0.0009, "max_radius": 4.2},
    },
    "coop.03": {
        "primary_area": "song_spire",
        "escalation_tick": 420,
        "intro": [
            "The Understory has ordered a cull. The refugee basin is on the wrong side of its arithmetic.",
            "Then we take the Singing Root Spire together and make the cull hear a question.",
            "My shields will hold the causeway. Your roots must reach the spire first.",
        ],
        "escalation": [
            "Cull brood on the north bridge! They are trying to cut the refugee basin off!",
            "Hold the Singing Root. If both commanders stand there, the cull can still become a choice.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "the Understory", "flipbook": "units_choir_chorister", "text": "The Singing Root Spire is half-held. Can both commanders still hear it?"},
            {"eventKind": "objective_halfway", "speaker": "General Han Rui", "flipbook": "units_earthans_banner_guard", "text": "Refugee basin is under pressure. Keep the cull off the causeway!"},
        ],
        "props": [
            {"id": "coop_03_singing_root", "propKind": "shrine", "dx": 0.0, "dy": 0.0, "scale": 1.8, "tag": "coop_singing_root", "label": "The Singing Root", "glow": "#7fe0a5"},
            {"id": "coop_03_cull_marker", "propKind": "quiet_scar", "dx": 12.2, "dy": 0.0, "scale": 1.4, "tag": "coop_cull_marker", "label": "Cull Command Marker", "glow": "#ff7568"},
        ],
        "quiet": {"id": "coop_03_root_quiet", "name": "Singing Root Quiet Hush", "dx": 0.4, "dy": 0.8, "radius": 2.6, "effect": "slow_and_mute", "severity": 0.22, "expand": 0.001, "max_radius": 4.4},
    },
    "coop.04a": {
        "primary_area": "caldera_zone",
        "escalation_tick": 360,
        "intro": [
            "The Hearttrees are alive and listening. They asked us to keep them standing through the rewrite.",
            "Then we hold the caldera rim together. No Redactor revision reaches this nursery today.",
            "The Draft Golems are already moving on the eastern shelf. Let them come.",
        ],
        "escalation": [
            "Redactor raiders at the caldera rim! The Hearttrees are answering with their own light!",
            "Keep both Hearttrees alive. Two commanders, two heartbeats, one nursery.",
        ],
        "barks": [
            {"eventKind": "quiet_surge", "speaker": "the Understory", "flipbook": "units_choir_chorister", "text": "A Quiet pulse is pressing the Hearttree roots! Hold the caldera line!"},
            {"eventKind": "boss_spotted", "speaker": "Quill", "flipbook": "units_unwritten_marginal", "text": "Draft Golems are marching from the eastern raid lane!"},
        ],
        "props": [
            {"id": "coop_04a_hearttree_shrine", "propKind": "shrine", "dx": 0.0, "dy": 0.0, "scale": 1.6, "tag": "coop_caldera_hearttree", "label": "Caldera Hearttree Shrine", "glow": "#7fe0a5"},
            {"id": "coop_04a_redactor_table", "propKind": "wreck", "dx": 13.5, "dy": 0.0, "scale": 1.4, "tag": "coop_redactor_table", "label": "Redactor Revision Table", "glow": "#ff7568"},
        ],
        "quiet": {"id": "coop_04a_root_quiet", "name": "Hearttree Quiet Veil", "dx": 0.5, "dy": 0.5, "radius": 2.7, "effect": "anchor_drain", "severity": 0.24, "expand": 0.0012, "max_radius": 4.6},
    },
    "coop.04b": {
        "primary_area": "burned_seed_vault",
        "escalation_tick": 420,
        "intro": [
            "The seed-vault is burned, but the soil under the ash still remembers how to grow.",
            "Then escort my surveyor across the lava trench and make that memory real again.",
            "Hold the Scorched Bastion until both commanders reach the vault. The Mammoths are waking.",
        ],
        "escalation": [
            "Vanguard Mammoths are charging the canyon bridges! The bastion line is shaking!",
            "Keep the trench bridges held. Quill's surveyor needs a road back to the vault.",
        ],
        "barks": [
            {"eventKind": "boss_spotted", "speaker": "General Han Rui", "flipbook": "units_earthans_banner_guard", "text": "Vanguard Mammoths on the lava bridge! Bring them down before the bastion cracks!"},
            {"eventKind": "objective_halfway", "speaker": "the Draughtsman", "flipbook": "units_unwritten_surveyor", "text": "The Seed-Vault is halfway anchored. Hold the canyon causeway open!"},
        ],
        "props": [
            {"id": "coop_04b_seed_vault", "propKind": "ruined_ark", "dx": 0.0, "dy": 0.0, "scale": 1.6, "tag": "coop_burned_seed_vault", "label": "Burned Seed-Vault", "glow": "#f5c45b"},
            {"id": "coop_04b_scorched_bastion", "propKind": "ark_bulkhead", "dx": -11.2, "dy": -3.5, "scale": 1.4, "tag": "coop_scorched_bastion_prop", "label": "Scorched Bastion", "glow": "#55d6ff"},
        ],
        "quiet": {"id": "coop_04b_ash_quiet", "name": "Ashen Canyon Quiet Haze", "dx": 0.4, "dy": 0.6, "radius": 2.8, "effect": "unhappening_dot", "severity": 0.22, "expand": 0.001, "max_radius": 4.8},
    },
    "coop.05": {
        "primary_area": "resonance_amphitheater",
        "escalation_tick": 420,
        "intro": [
            "The Overchorus has seized the Grand Reliquary. Its broadcast would make one mind of this whole world.",
            "Then my Shepherd reaches the amphitheater and we break that forced Welcome together.",
            "Shatter both Reliquaries. I will bring the Choir through the eastern causeway.",
        ],
        "escalation": [
            "Overchorus Reliquaries are singing in step! Their choir is trying to fold the plaza into one note!",
            "Hold the Resonance Amphitheater. A welcome that cannot be refused is not a welcome.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "Cantor Ilun", "flipbook": "units_rorgh_cantor", "text": "The Resonance Amphitheater is half-held. Keep the Overchorus off the dais!"},
            {"eventKind": "boss_spotted", "speaker": "Mother Thistle", "flipbook": "units_choir_mammoth", "text": "Lattice Weavers are stitching the plaza shut! Break their chorus!"},
        ],
        "props": [
            {"id": "coop_05_resonance_altar", "propKind": "shrine", "dx": 0.0, "dy": 0.0, "scale": 1.7, "tag": "coop_resonance_altar", "label": "Resonance Amphitheater", "glow": "#f5e29a"},
            {"id": "coop_05_overchorus_lens", "propKind": "beacon", "dx": 7.0, "dy": 0.0, "scale": 1.5, "tag": "coop_overchorus_lens", "label": "Overchorus Reliquary Lens", "glow": "#ff7568"},
        ],
        "quiet": {"id": "coop_05_forced_quiet", "name": "Forced-Unity Quiet Veil", "dx": 0.4, "dy": 0.4, "radius": 2.8, "effect": "anchor_drain", "severity": 0.24, "expand": 0.0011, "max_radius": 4.8},
    },
    "coop.06": {
        "primary_area": "memory_vault",
        "escalation_tick": 420,
        "intro": [
            "The archive is walled in two wings. Memory in the north, the Margin Prisons in the south.",
            "Then we split the team and hit both before the Curator seals them.",
            "Break the Archive Command Nodes. I will keep the north gate from locking behind us.",
        ],
        "escalation": [
            "Archive guards are waking in both wings! The Curator knows we are inside the page!",
            "Keep the vault and the margin lock covered. What we carry out decides which threshold awaits.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "Archivist Ye", "flipbook": "units_earthans_augur", "text": "The Memory Vault is half-secured. Keep the north gate clear!"},
            {"eventKind": "ally_under_attack", "speaker": "Quill", "flipbook": "units_unwritten_marginal", "text": "Margin Lock is under attack in the south wing!"},
        ],
        "props": [
            {"id": "coop_06_memory_vault_prop", "propKind": "memory_monolith", "dx": 0.0, "dy": 0.0, "scale": 1.6, "tag": "coop_memory_vault_prop", "label": "Northern Memory Vault", "glow": "#f5c45b"},
            {"id": "coop_06_archive_wall", "propKind": "ark_bulkhead", "dx": 0.0, "dy": 6.0, "scale": 1.5, "tag": "coop_archive_wall", "label": "Walled Archive Divider", "glow": "#55d6ff"},
        ],
        "quiet": {"id": "coop_06_archive_quiet", "name": "Archive Margin Quiet Hush", "dx": 0.5, "dy": 0.0, "radius": 2.6, "effect": "slow_and_mute", "severity": 0.22, "expand": 0.0009, "max_radius": 4.4},
    },
    "coop.07a": {
        "primary_area": "sanctum_gate",
        "escalation_tick": 480,
        "intro": [
            "The Threshold Citadels are raised and the Inner Sanctum gate is shut against every register.",
            "Then we force it together and let the Weight of Names answer.",
            "My standards will hold the western bastion. Bring the Choir roots up the terraces.",
        ],
        "escalation": [
            "Threshold Arbiter Weavers are on the inner island! They are binding the gate shut!",
            "Hold the Sanctum Gate with both commanders. The citadel must fall to a question, not a siege.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "Chancellor Wen Sora", "flipbook": "units_earthans_banner_guard", "text": "The Sanctum Gate is half-held. Keep both commanders on the inner causeway!"},
            {"eventKind": "boss_spotted", "speaker": "Sable-of-Nine-Flights", "flipbook": "units_choir_wolfpack", "text": "Threshold Arbiters are awake on the inner island!"},
        ],
        "props": [
            {"id": "coop_07a_sanctum_gate_prop", "propKind": "shrine", "dx": 0.0, "dy": 0.0, "scale": 1.8, "tag": "coop_sanctum_gate_prop", "label": "Inner Sanctum Gate", "glow": "#f5c45b"},
            {"id": "coop_07a_threshold_bastion", "propKind": "ark_bulkhead", "dx": -8.5, "dy": 0.0, "scale": 1.4, "tag": "coop_threshold_bastion_prop", "label": "Threshold Bastion", "glow": "#7fe0a5"},
        ],
        "quiet": {"id": "coop_07a_gate_quiet", "name": "Gate of Names Quiet Hush", "dx": 0.5, "dy": 0.5, "radius": 2.8, "effect": "slow_and_mute", "severity": 0.23, "expand": 0.001, "max_radius": 4.6},
    },
    "coop.07b": {
        "primary_area": "lagoon_shrine",
        "escalation_tick": 480,
        "intro": [
            "The freed timelines are surging across the threshold lagoons like a storm tide.",
            "Then keep the Procession steady while my surveyor reaches the Central Lagoon Shrine.",
            "Guide the Draughtsman across the stepping islands. The anchor bastions are waking.",
        ],
        "escalation": [
            "Tide guards on the causeways! The lagoon shrine is calling every unpruned timeline home!",
            "Hold the lagoon center. Both commanders must stand before the tide decides for us.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "Cantor Ilun", "flipbook": "units_rorgh_cantor", "text": "The Lagoon Shrine is half-held. Keep the stepping islands clear!"},
            {"eventKind": "ally_under_attack", "speaker": "the Draughtsman", "flipbook": "units_unwritten_draughtsman", "text": "Curator anchor guards are pressing the eastern island!"},
        ],
        "props": [
            {"id": "coop_07b_lagoon_shrine_prop", "propKind": "shrine", "dx": 0.0, "dy": 0.0, "scale": 1.6, "tag": "coop_lagoon_shrine_prop", "label": "Central Lagoon Shrine", "glow": "#f5c45b"},
            {"id": "coop_07b_anchor_bastion", "propKind": "beacon", "dx": 8.8, "dy": -3.4, "scale": 1.4, "tag": "coop_anchor_bastion_prop", "label": "Curator Anchor Bastion", "glow": "#ff7568"},
        ],
        "quiet": {"id": "coop_07b_tide_quiet", "name": "Tidal Lagoon Quiet Swell", "dx": 0.4, "dy": 0.6, "radius": 2.6, "effect": "slow_and_mute", "severity": 0.22, "expand": 0.0011, "max_radius": 4.4},
    },
    "coop.08": {
        "primary_area": "fifth_register_spire",
        "escalation_tick": 420,
        "intro": [
            "All four Registers are humming around the dying star. The Quiet presses against the outer glass.",
            "Then we stand on the Fifth Register Spire together and ask a better question than the Curator could.",
            "Two commanders, any peoples, one rewritten question. Let us not waste it.",
        ],
        "choice": {
            "atTick": 330,
            "prompt": "What question will the coalition bring to the Heart of the Long Garden?",
            "options": [
                {"id": "ask_the_garden", "label": "Ask the garden first", "description": "Listen to every register before rewriting the fifth.", "setVariable": {"variableName": "coop08_question", "value": 1}},
                {"id": "open_the_register", "label": "Open the register now", "description": "Write the fifth register together while the spire still holds.", "setVariable": {"variableName": "coop08_question", "value": 2}},
            ],
        },
        "escalation": [
            "Harvest Arbiters on the old bastions! They are trying to close the four Registers again!",
            "Hold the spire together. The Fifth Register belongs to everyone who chooses to ask.",
        ],
        "barks": [
            {"eventKind": "objective_halfway", "speaker": "the Curator", "flipbook": "buildings_unwritten_observatory", "text": "The Fifth Register Spire is half-held. Both commanders must remain inside the circle."},
            {"eventKind": "boss_spotted", "speaker": "Chancellor Wen Sora", "flipbook": "units_earthans_banner_guard", "text": "Harvest Arbiters are awake on the north and south bastions!"},
        ],
        "props": [
            {"id": "coop_08_fifth_register_spire_prop", "propKind": "beacon", "dx": 0.0, "dy": 0.0, "scale": 2.0, "tag": "coop_fifth_register_spire_prop", "label": "Fifth Register Spire", "glow": "#f5e29a"},
            {"id": "coop_08_old_summons_bastion", "propKind": "wreck", "dx": 8.0, "dy": -4.0, "scale": 1.5, "tag": "coop_old_summons_bastion_prop", "label": "Old-Summons Bastion", "glow": "#ff7568"},
        ],
        "quiet": {"id": "coop_08_hearth_quiet", "name": "Heart of the Long Garden Quiet Rim", "dx": 0.5, "dy": 0.5, "radius": 3.0, "effect": "anchor_drain", "severity": 0.24, "expand": 0.001, "max_radius": 5.0},
    },
}


def _coop_v3_layers(mission_id: str, biome: str, canvas: Canvas, starts: list[tuple[int, float, float]],
                    node_specs: list[tuple[float, float, float, bool]],
                    areas: list[dict], preplaced_units: list[dict]) -> tuple[list[dict], list[dict], list[dict], list[dict], list[dict]]:
    """Build the authored v3 story/camera/choreography layer for one co-op chapter."""
    authoring = COOP_V3_AUTHORING[mission_id]
    slug = mission_id.replace(".", "_")
    commander_tags = [f"{slug}_cmdr_a", f"{slug}_cmdr_b"]
    commanders: list[dict] = []
    for index in (0, 1):
        race = MISSION_RACES[mission_id][index]
        lead = COOP_RACE_LEAD[race]
        cx, cy = node_specs[index][0], node_specs[index][1]
        px = round(min(canvas.w - 1.5, max(1.5, cx + 2.4)), 3)
        py = round(min(canvas.h - 1.5, max(1.5, cy)), 3)
        canvas.clear_land(px, py, 1.2)
        preplaced_units.append({
            "id": f"{slug}_commander_{index + 1}",
            "ownerSlot": index,
            "unitType": lead["unitType"],
            "position": [px, py],
            "tag": commander_tags[index],
            "displayName": lead["name"],
            "storyRole": "hero",
            "revivePolicy": "retreat_and_recover",
            "facingDeg": 0,
            "initialOrder": "idle",
        })
        commanders.append({
            "tag": commander_tags[index],
            "name": lead["name"],
            "visual": lead["visual"],
            "flipbook": lead["flipbook"],
            "ownerSlot": index,
        })

    area_by_id = {entry["id"]: entry for entry in areas}
    primary_id = authoring["primary_area"]
    primary_area = area_by_id[primary_id]
    if primary_area["shape"] == "circle":
        ax, ay = primary_area["center"]
    else:
        ax = (primary_area["min"][0] + primary_area["max"][0]) * 0.5
        ay = (primary_area["min"][1] + primary_area["max"][1]) * 0.5

    w, h = canvas.w, canvas.h
    spline_id = f"{slug}_spline"
    pov_id = f"{slug}_pov"
    spline = {
        "id": spline_id,
        "name": f"{mission_id} — establishing spline",
        "mode": "spline",
        "keyframes": [
            {"t": 0.0, "position": [round(min(w - 1.0, max(1.0, ax - 9.5)), 2), 10.5, round(min(h - 1.0, max(1.0, ay - 7.5)), 2)], "lookAt": [round(ax, 2), 0.45, round(ay, 2)], "fov": 47.0, "roll": 0.0},
            {"t": 0.5, "position": [round(min(w - 1.0, max(1.0, ax - 3.5)), 2), 7.4, round(min(h - 1.0, max(1.0, ay - 9.0)), 2)], "lookAt": [round(ax, 2), 0.45, round(ay, 2)], "fov": 45.0, "roll": 0.0},
            {"t": 1.0, "position": [round(min(w - 1.0, max(1.0, ax + 5.0)), 2), 5.4, round(min(h - 1.0, max(1.0, ay - 4.5)), 2)], "lookAt": [round(ax + 0.6, 2), 0.5, round(ay + 0.6, 2)], "fov": 43.0, "roll": 0.0},
        ],
        "durationTicks": 164,
        "blendTicks": 18,
        "ease": "easeInOut",
        "letterbox": True,
        "suppressHud": True,
    }
    pov = {
        "id": pov_id,
        "name": f"{mission_id} — {commanders[0]['name']} point of view",
        "mode": "unitPov" if len(mission_id) % 2 == 0 else "overShoulder",
        "target": {"kind": "tag", "tag": commanders[0]["tag"]},
        "lookAt": {"kind": "area", "areaId": primary_id},
        "eyeHeightRatio": 0.84,
        "forwardOffset": 0.35,
        "fov": 56.0,
        "durationTicks": 142,
        "blendTicks": 12,
        "ease": "easeInOut",
        "follow": True,
        "letterbox": True,
        "suppressHud": True,
        "fallbackShotId": spline_id,
    }
    camera_shots = [spline, pov]

    def dialogue_step(speaker_index: int, text: str, at_tick: int, duration: int = 110) -> dict:
        commander = commanders[speaker_index % 2]
        return {
            "atTick": at_tick,
            "kind": "dialogue",
            "speaker": commander["name"],
            "text": text,
            "durationTicks": duration,
            "portraitOrFlipbookId": commander["visual"],
        }

    intro_steps: list[dict] = [
        {"atTick": 0, "kind": "letterbox", "enabled": True},
        {"atTick": 0, "kind": "musicMood", "mood": "tension"},
        {"atTick": 0, "kind": "atmosphere", "biome": biome, "quietIntensity": 0.14, "durationTicks": 60},
        {"atTick": 0, "kind": "cameraShot", "shotId": spline_id},
        {"atTick": 8, "kind": "unitFace", "targetTag": commanders[0]["tag"], "lookAtAreaId": primary_id},
        {"atTick": 12, "kind": "unitAnimate", "targetTag": commanders[0]["tag"], "clip": "cast", "durationTicks": 56},
        {"atTick": 16, "kind": "unitFace", "targetTag": commanders[1]["tag"], "lookAtAreaId": primary_id},
        {"atTick": 20, "kind": "unitAnimate", "targetTag": commanders[1]["tag"], "clip": "attack", "durationTicks": 48},
    ]
    intro_lines = authoring["intro"]
    for index, text in enumerate(intro_lines):
        intro_steps.append(dialogue_step(index, text, 20 + index * 110))
    intro_steps.append({"atTick": 150, "kind": "cameraShot", "shotId": pov_id})
    choice = authoring.get("choice")
    if choice:
        intro_steps.append({
            "atTick": int(choice.get("atTick", 150 + len(intro_lines) * 110)),
            "kind": "choice",
            "text": choice["prompt"],
            "options": choice["options"],
        })
    intro_end = 420 + len(intro_lines) * 110
    intro_steps.append({"atTick": intro_end, "kind": "endCameraShot"})
    intro_steps.append({"atTick": intro_end, "kind": "letterbox", "enabled": False})
    intro_sequence = {
        "id": "intro",
        "name": f"{mission_id} — twin-commander opening",
        "skippable": True,
        "lockInput": False,
        "holdSimulation": False,
        "pauseAi": False,
        "steps": sorted(intro_steps, key=lambda step: (step["atTick"], step["kind"])),
    }

    escalation_steps: list[dict] = [
        {"atTick": 0, "kind": "musicMood", "mood": "battle"},
        {"atTick": 4, "kind": "unitFace", "targetTag": commanders[1]["tag"], "lookAtAreaId": primary_id},
        {"atTick": 8, "kind": "unitAnimate", "targetTag": commanders[1]["tag"], "clip": "cast", "durationTicks": 48},
        {"atTick": 12, "kind": "unitFace", "targetTag": commanders[0]["tag"], "lookAtAreaId": primary_id},
        {"atTick": 16, "kind": "unitAnimate", "targetTag": commanders[0]["tag"], "clip": "attack", "durationTicks": 48},
    ]
    for index, text in enumerate(authoring["escalation"]):
        escalation_steps.append(dialogue_step(index + 1, text, index * 110))
    escalation_sequence = {
        "id": "escalation",
        "name": f"{mission_id} — escalation",
        "skippable": True,
        "lockInput": False,
        "holdSimulation": False,
        "pauseAi": False,
        "steps": sorted(escalation_steps, key=lambda step: (step["atTick"], step["kind"])),
    }

    barks: list[dict] = []
    for index, bark in enumerate(authoring["barks"]):
        barks.append({
            "id": f"{slug}_bark_{index + 1}",
            "eventKind": bark["eventKind"],
            "speaker": bark["speaker"],
            "text": bark["text"],
            "portraitOrFlipbookId": bark["flipbook"],
            "durationTicks": 140,
            "cooldownTicks": 360,
            "maxPlays": 1,
        })

    props: list[dict] = []
    for prop_spec in authoring["props"]:
        px = round(min(w - 0.5, max(0.5, ax + prop_spec["dx"])), 3)
        py = round(min(h - 0.5, max(0.5, ay + prop_spec["dy"])), 3)
        props.append({
            "id": prop_spec["id"],
            "propKind": prop_spec["propKind"],
            "position": [px, py],
            "yawDeg": 0.0,
            "scale": prop_spec["scale"],
            "blocking": False,
            "tag": prop_spec["tag"],
            "label": prop_spec["label"],
            "glowColor": prop_spec["glow"],
        })

    quiet = authoring.get("quiet")
    quiet_zones: list[dict] = []
    if quiet:
        qx = round(min(w - 1.0, max(1.0, ax + quiet["dx"])), 3)
        qy = round(min(h - 1.0, max(1.0, ay + quiet["dy"])), 3)
        quiet_zones.append({
            "id": quiet["id"],
            "name": quiet["name"],
            "shape": "circle",
            "center": [qx, qy],
            "radius": quiet["radius"],
            "enabledInitially": True,
            "effect": quiet["effect"],
            "severity": quiet["severity"],
            "expandPerTick": quiet["expand"],
            "maxRadius": quiet["max_radius"],
            "anchorTag": commander_tags[0],
        })

    story_triggers = [
        trigger(
            "story_intro", "Co-op opening transmission",
            [cond("elapsed_ticks", operator=">=", ticks=0)],
            [task("play_story_sequence", targetId="intro")],
        ),
        trigger(
            "story_escalation", "Co-op mid-mission escalation",
            [cond("elapsed_ticks", operator=">=", ticks=int(authoring["escalation_tick"]))],
            [task("play_story_sequence", targetId="escalation")],
        ),
    ]
    return camera_shots, [intro_sequence, escalation_sequence], barks, props, quiet_zones, story_triggers


class Canvas:
    def __init__(self, width: int, height: int):
        self.w = width
        self.h = height
        self.terrain = [["." for _ in range(width)] for _ in range(height)]
        self.elev = [[0 for _ in range(width)] for _ in range(height)]
        self.ramp = [[False for _ in range(width)] for _ in range(height)]

    def in_bounds(self, x: int, y: int) -> bool:
        return 0 <= x < self.w and 0 <= y < self.h

    def set(self, x: int, y: int, glyph: str) -> None:
        if self.in_bounds(x, y):
            self.terrain[y][x] = glyph

    def rect(self, x0: int, y0: int, x1: int, y1: int, glyph: str) -> None:
        for y in range(max(0, y0), min(self.h - 1, y1) + 1):
            for x in range(max(0, x0), min(self.w - 1, x1) + 1):
                self.terrain[y][x] = glyph

    def line(self, x0: int, y0: int, x1: int, y1: int, glyph: str, thickness: int = 1) -> None:
        steps = max(abs(x1 - x0), abs(y1 - y0), 1)
        for i in range(steps + 1):
            x = round(x0 + (x1 - x0) * i / steps)
            y = round(y0 + (y1 - y0) * i / steps)
            for dy in range(-(thickness // 2), thickness // 2 + 1):
                for dx in range(-(thickness // 2), thickness // 2 + 1):
                    self.set(x + dx, y + dy, glyph)

    def ellipse(self, cx: float, cy: float, rx: float, ry: float, glyph: str) -> None:
        for y in range(self.h):
            for x in range(self.w):
                px, py = x + 0.5, y + 0.5
                if ((px - cx) / rx) ** 2 + ((py - cy) / ry) ** 2 <= 1.0:
                    self.terrain[y][x] = glyph

    def circle(self, cx: float, cy: float, radius: float, glyph: str) -> None:
        for y in range(self.h):
            for x in range(self.w):
                if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= radius * radius:
                    self.terrain[y][x] = glyph

    def clear_land(self, cx: float, cy: float, radius: float) -> None:
        for y in range(self.h):
            for x in range(self.w):
                if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= radius * radius:
                    self.terrain[y][x] = "."
                    self.elev[y][x] = 0
                    self.ramp[y][x] = False

    def clear_footprint(self, cx: float, cy: float, radius: float) -> None:
        """Clear every cell touched by a circular footprint (matches validator semantics)."""
        radius_squared = radius * radius
        for y in range(self.h):
            for x in range(self.w):
                closest_x = min(max(cx, x), x + 1)
                closest_y = min(max(cy, y), y + 1)
                dx = cx - closest_x
                dy = cy - closest_y
                if dx * dx + dy * dy < radius_squared - 1e-6:
                    self.terrain[y][x] = "."
                    self.elev[y][x] = 0
                    self.ramp[y][x] = False

    def clear_rect_land(self, x0: int, y0: int, x1: int, y1: int) -> None:
        for y in range(max(0, y0), min(self.h - 1, y1) + 1):
            for x in range(max(0, x0), min(self.w - 1, x1) + 1):
                self.terrain[y][x] = "."
                self.elev[y][x] = 0
                self.ramp[y][x] = False

    def plateau(self, x0: int, y0: int, x1: int, y1: int, level: int, ramps: list[tuple[int, int]]) -> None:
        for y in range(max(0, y0), min(self.h - 1, y1) + 1):
            for x in range(max(0, x0), min(self.w - 1, x1) + 1):
                if self.terrain[y][x] == ".":
                    self.elev[y][x] = level
                    self.ramp[y][x] = False
        for x, y in ramps:
            if self.in_bounds(x, y):
                self.terrain[y][x] = "."
                self.ramp[y][x] = True

    def rows(self) -> list[str]:
        return ["".join(row) for row in self.terrain]

    def elevation_rows(self) -> list[str]:
        rows: list[str] = []
        for y in range(self.h):
            row = []
            for x in range(self.w):
                if self.ramp[y][x]:
                    row.append("r")
                else:
                    level = self.elev[y][x]
                    row.append("." if level == 0 else "^" if level == 1 else str(level))
            rows.append("".join(row))
        return rows


COOP_BASE_PROFILE = (8, 2)  # 8 Loam + 2 Hearthwells (proportional 4:1 main base).


def _split_amount(total: int, count: int) -> list[int]:
    base, remainder = divmod(int(total), count)
    return [base + (1 if index < remainder else 0) for index in range(count)]


def base_nodes(cx: float, cy: float, facing_deg: float, player_side: bool) -> list[dict]:
    """Build the legal 8/2 main-base resource cluster for one co-op base.

    Per-base total yields are preserved from the old 3/1 layouts (player-side
    9000 Loam / 2500 Lumen, enemy-side 2700 Loam / 1200 Lumen) by spreading
    them across the new 8 Loam + 2 Hearthwell profile.
    """
    n_loam, n_lumen = COOP_BASE_PROFILE
    loam_total = 9000 if player_side else 2700
    lumen_total = 2500 if player_side else 1200
    loam_amounts = _split_amount(loam_total, n_loam)
    lumen_amounts = _split_amount(lumen_total, n_lumen)
    layout = base_layout.base_node_layout(
        (cx, cy), facing_deg, n_loam, n_lumen, lumen_side=1, main_base=True)
    nodes = []
    loam_index = 0
    lumen_index = 0
    for kind, (x, y) in layout:
        if kind == "loam":
            amount = loam_amounts[loam_index]
            loam_index += 1
        else:
            amount = lumen_amounts[lumen_index]
            lumen_index += 1
        nodes.append({"kind": kind, "position": [x, y], "amount": amount})
    return nodes


def area_circle(area_id: str, name: str, cx: float, cy: float, radius: float, color: str = "#55d6ff") -> dict:
    return {
        "id": area_id,
        "name": name,
        "shape": "circle",
        "center": [cx, cy],
        "radius": radius,
        "color": color,
    }


def area_rect(area_id: str, name: str, x0: float, y0: float, x1: float, y1: float, color: str = "#55d6ff") -> dict:
    return {
        "id": area_id,
        "name": name,
        "shape": "rect",
        "min": [x0, y0],
        "max": [x1, y1],
        "color": color,
    }


def cond(kind: str, **kwargs) -> dict:
    payload = {"kind": kind}
    payload.update({k: v for k, v in kwargs.items() if v is not None})
    return payload


def task(kind: str, **kwargs) -> dict:
    payload = {"kind": kind}
    payload.update({k: v for k, v in kwargs.items() if v is not None})
    return payload


def trigger(trigger_id: str, name: str, conditions: list[dict], tasks: list[dict], repeatable: bool = False,
            cooldown: int = 0, max_executions: int = 0, logic: str = "all") -> dict:
    return {
        "id": trigger_id,
        "name": name,
        "enabled": True,
        "repeatable": repeatable,
        "cooldownTicks": cooldown,
        "maxExecutions": max_executions,
        "conditionLogic": logic,
        "conditions": conditions,
        "tasks": tasks,
    }


def players_for(mission_id: str) -> list[dict]:
    races = MISSION_RACES[mission_id]
    return [
        {"slot": 0, "defaultRace": races[0], "team": 0, "controller": "human", "spawnDefaultHeadquarters": True},
        {"slot": 1, "defaultRace": races[1], "team": 0, "controller": "human", "spawnDefaultHeadquarters": True},
        {"slot": 2, "defaultRace": races[2], "team": 1, "controller": "ai", "spawnDefaultHeadquarters": True},
        {"slot": 3, "defaultRace": races[3], "team": 1, "controller": "ai", "spawnDefaultHeadquarters": True},
    ]


def build_scenario(mission_id: str, name: str, biome: str, canvas: Canvas, starts: list[tuple[int, float, float]],
                   node_specs: list[tuple[float, float, float, bool]], watchtowers: list[dict] | None = None,
                   destructibles: list[dict] | None = None, preplaced_units: list[dict] | None = None,
                   preplaced_buildings: list[dict] | None = None, areas: list[dict] | None = None,
                   triggers: list[dict] | None = None, extra_clear: list[tuple[float, float, float]] | None = None) -> dict:
    if len(starts) != len(node_specs):
        raise ValueError(f"{mission_id}: starts/node_specs mismatch")

    v3_preplaced_units = list(preplaced_units or [])
    v3_areas = list(areas or [])
    camera_shots, story_sequences, story_barks, props, quiet_zones, story_triggers = _coop_v3_layers(
        mission_id, biome, canvas, starts, node_specs, v3_areas, v3_preplaced_units)
    preplaced_units = v3_preplaced_units
    triggers = list(triggers or []) + story_triggers

    nodes: list[dict] = []
    start_entries: list[dict] = []
    base_sites: list[dict] = []
    for start, (cx, cy, facing, player_side) in zip(starts, node_specs):
        slot, sx, sy = start
        if math.dist((sx, sy), (cx, cy)) > 0.01:
            raise ValueError(f"{mission_id}: start {slot} and node spec disagree on base center")
        # Clear the exact main-base pad footprint (r=5.4 + margin) at the base site center.
        canvas.clear_footprint(cx, cy, MAIN_BASE_PAD_RADIUS + 0.05)
        layout = base_layout.base_node_layout(
            (cx, cy), facing, COOP_BASE_PROFILE[0], COOP_BASE_PROFILE[1],
            lumen_side=1, main_base=True)
        building = main_building_position((cx, cy), facing, layout)
        start_entries.append({"slot": slot, "center": [building[0], building[1]]})
        base_sites.append({"center": [cx, cy]})
        base_members = base_nodes(cx, cy, facing, player_side)
        nodes.extend(base_members)
        for node in base_members:
            nx, ny = node["position"]
            canvas.clear_footprint(nx, ny, node_footprint_radius(node["kind"]) + 0.05)

    for cx, cy, radius in extra_clear or []:
        canvas.clear_land(cx, cy, radius)
    for building in preplaced_buildings or []:
        bx, by = building["position"]
        canvas.clear_land(bx, by, 2.6)
    for unit in preplaced_units or []:
        ux, uy = unit["position"]
        canvas.clear_land(ux, uy, 1.1)
    for area in areas or []:
        if area["shape"] == "circle":
            cx, cy = area["center"]
            if canvas.terrain[int(cy)][int(cx)] != ".":
                canvas.clear_land(cx, cy, min(1.4, max(0.8, area["radius"] - 0.3)))

    for node in nodes:
        nx, ny = node["position"]
        cell_x, cell_y = int(nx), int(ny)
        if not (0 <= cell_x < canvas.w and 0 <= cell_y < canvas.h) or canvas.terrain[cell_y][cell_x] != ".":
            raise ValueError(f"{mission_id}: node {node} sits on non-land")

    scenario = {
        "formatVersion": 3,
        "id": SCENARIO_IDS[mission_id],
        "name": name,
        "biome": biome,
        "width": canvas.w,
        "height": canvas.h,
        "terrain": canvas.rows(),
        "elevation": canvas.elevation_rows(),
        "metadata": {
            "layout": "coop",
            "symmetry": "none",
            "author": "Vibecraft Co-op Design",
            "description": f"The Two-Voice Register co-op battlefield: {name}",
        },
        "players": players_for(mission_id),
        "starts": start_entries,
        "baseSites": base_sites,
        "nodes": nodes,
        "watchtowers": watchtowers or [],
        "destructibles": destructibles or [],
        "preplacedUnits": preplaced_units or [],
        "preplacedBuildings": preplaced_buildings or [],
        "areas": v3_areas,
        "triggers": triggers,
        "props": props,
        "quietZones": quiet_zones,
        "cameraShots": camera_shots,
        "storySequences": story_sequences,
        "storyBarks": story_barks,
    }
    validate_lightweight(scenario)
    return scenario


def validate_lightweight(scenario: dict) -> None:
    """Fail fast on the common map-editor validation invariants."""
    w, h = scenario["width"], scenario["height"]
    terrain = scenario["terrain"]
    elevation = scenario["elevation"]
    if len(terrain) != h or any(len(row) != w for row in terrain):
        raise ValueError(f"{scenario['id']}: terrain dimensions are inconsistent")
    if len(elevation) != h or any(len(row) != w for row in elevation):
        raise ValueError(f"{scenario['id']}: elevation dimensions are inconsistent")
    starts = scenario["starts"]
    start_slots = {entry["slot"] for entry in starts}
    for entry in scenario["starts"]:
        cx, cy = entry["center"]
        if terrain[int(cy)][int(cx)] != ".":
            raise ValueError(f"{scenario['id']}: start {entry['slot']} not on land")
    for node in scenario["nodes"]:
        nx, ny = node["position"]
        if terrain[int(ny)][int(nx)] != ".":
            raise ValueError(f"{scenario['id']}: node {node} not on land")
    for unit in scenario["preplacedUnits"]:
        if unit["ownerSlot"] not in start_slots:
            raise ValueError(f"{scenario['id']}: preplaced unit owner slot invalid")
    for building in scenario["preplacedBuildings"]:
        if building["ownerSlot"] not in start_slots:
            raise ValueError(f"{scenario['id']}: preplaced building owner slot invalid")
        bx, by = building["position"]
        if terrain[int(by)][int(bx)] != "." or elevation[int(by)][int(bx)] not in (".", "0"):
            raise ValueError(f"{scenario['id']}: preplaced building {building['id']} not on flat land")
    for prop in scenario.get("props", []):
        px, py = prop["position"]
        if not (0 <= px < w and 0 <= py < h):
            raise ValueError(f"{scenario['id']}: prop {prop['id']} is off-map")
    for zone in scenario.get("quietZones", []):
        zx, zy = zone["center"]
        if not (1 <= zx < w - 1 and 1 <= zy < h - 1) or zone["radius"] <= 0:
            raise ValueError(f"{scenario['id']}: quiet zone {zone['id']} is invalid")
    area_ids = {area["id"] for area in scenario["areas"]}
    unit_ids = set()
    for unit in scenario["preplacedUnits"]:
        unit_ids.add(unit["id"])
    for trigger_def in scenario["triggers"]:
        for condition in trigger_def["conditions"]:
            if condition.get("areaId") and condition["areaId"] not in area_ids:
                raise ValueError(f"{scenario['id']}: missing area {condition['areaId']}")
        for task_def in trigger_def["tasks"]:
            for key in ("sourceAreaId", "targetAreaId", "orderTargetAreaId"):
                value = task_def.get(key)
                if value and value not in area_ids:
                    raise ValueError(f"{scenario['id']}: missing area {value}")


# ---------------------------------------------------------------------------
# Mission map builders
# ---------------------------------------------------------------------------

def build_coop_01() -> dict:
    c = Canvas(46, 30)
    # S-curved central river with a sanctuary island and four crossings.
    for y in range(8, 28):
        cx = 23.5 + 2.4 * math.sin((y - 10) / 4.2)
        for x in range(c.w):
            px = x + 0.5
            if abs(px - cx) <= 4.6:
                c.terrain[y][x] = "s"
            if abs(px - cx) <= 2.5:
                c.terrain[y][x] = "d"
    for y in (10, 11, 24, 25):
        cx = 23.5 + 2.4 * math.sin((y - 10) / 4.2)
        for x in range(int(cx - 5), int(cx + 5) + 1):
            c.set(x, y, "b")
    c.circle(23.5, 17.5, 4.1, ".")
    for y in (16, 17):
        for x in range(14, 20):
            c.set(x, y, "b")
        for x in range(28, 34):
            c.set(x, y, "b")
    c.ellipse(24.0, 4.2, 4.6, 1.8, "s")
    c.ellipse(24.0, 4.2, 2.8, 0.9, "d")
    c.rect(15, 4, 17, 6, "#")
    c.rect(31, 25, 33, 27, "#")
    c.clear_land(32.0, 16.5, 3.7)
    c.clear_land(21.0, 7.5, 2.6)
    c.clear_land(21.0, 27.0, 2.6)
    c.clear_land(12.5, 15.0, 2.4)
    c.plateau(20, 1, 27, 3, 1, [(23, 3), (25, 3)])

    starts = [(0, 8.5, 8.5), (1, 8.5, 21.5), (2, 37.5, 8.5), (3, 37.5, 21.5)]
    node_specs = [
        (8.5, 8.5, -90, True),
        (8.5, 21.5, 90, True),
        (37.5, 8.5, -90, False),
        (37.5, 21.5, 90, False),
    ]
    watchtowers = [{"id": "crossing_watch", "position": [23.5, 17.5], "vision": 11.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "floodgate_lock", "position": [29.5, 15.5], "radius": 0.55, "hp": 240},
        {"id": "floodgate_lock_2", "position": [29.5, 17.5], "radius": 0.55, "hp": 240},
    ]
    preplaced_units = [
        {"id": "ambush_north_1", "ownerSlot": 2, "unitType": "rorgh.chanter", "position": [20.0, 7.5], "tag": "ambush_north", "initialOrder": "hold"},
        {"id": "ambush_north_2", "ownerSlot": 3, "unitType": "rorgh.chanter", "position": [22.0, 7.5], "tag": "ambush_north", "initialOrder": "hold"},
        {"id": "ambush_south_1", "ownerSlot": 2, "unitType": "rorgh.censer", "position": [20.0, 27.0], "tag": "ambush_south", "initialOrder": "hold"},
        {"id": "ambush_south_2", "ownerSlot": 3, "unitType": "rorgh.chanter", "position": [22.0, 27.0], "tag": "ambush_south", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("escort_beacon", "Refugee Beacon", 23.5, 17.5, 3.5, "#f5c45b"),
        area_circle("floodgate_zone", "Twin Floodgate", 32.0, 16.5, 3.5, "#55d6ff"),
        area_circle("ambush_north", "North Bank Ambush", 21.0, 7.5, 3.1, "#ff7568"),
        area_circle("ambush_south", "South Bank Ambush", 21.0, 26.5, 2.5, "#ff7568"),
        area_circle("guard_zone", "Overchorus Guard Post", 32.0, 13.0, 2.5, "#f5c45b"),
        area_circle("river_spawn", "Choir Tide Landing", 12.5, 15.0, 2.4, "#7fe0a5"),
    ]
    triggers = [
        trigger(
            "ambush_on_crossing", "Crossing Ambush",
            [cond("unit_in_area", owner="ally", areaId="escort_beacon", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="ambush_north", pingKind="attack"),
                task("order_units_attack_move", owner="enemy", sourceAreaId="ambush_north", targetAreaId="escort_beacon", lockTicks=240),
                task("order_units_attack_move", owner="enemy", sourceAreaId="ambush_south", targetAreaId="escort_beacon", lockTicks=240),
            ],
        ),
        trigger(
            "floodgate_lock_breached", "Floodgate Lock Breached",
            [cond("destructible_destroyed", targetId="floodgate_lock")],
            [
                task("ping_minimap", targetAreaId="floodgate_zone", pingKind="attack"),
                task("spawn_units", owner="slot:2", unitTypeId="rorgh.chanter", count=2, targetAreaId="guard_zone", tag="floodgate_guard", postSpawnOrder="attack_move", orderTargetAreaId="escort_beacon", lockTicks=240),
                task("grant_resources", owner="ally", loam=120, lumen=40),
            ],
        ),
        trigger(
            "watchtower_overlook", "Crossing Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="crossing_watch")],
            [
                task("reveal_area", owner="ally", targetAreaId="ambush_south", radius=6, durationTicks=0),
                task("grant_resources", owner="ally", loam=80),
            ],
        ),
        trigger(
            "ally_tide_reinforcement", "Tide Reinforcements",
            [cond("trigger_fired", targetId="ambush_on_crossing")],
            [
                task("spawn_units", owner="slot:1", unitTypeId="choir.quillback", count=2, targetAreaId="river_spawn", tag="tide_reinforcements", postSpawnOrder="attack_move", orderTargetAreaId="floodgate_zone", lockTicks=240),
            ],
        ),
    ]
    return build_scenario(
        "coop.01", "The Drowned Crossing", "heartgrove", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, [], areas, triggers,
    )


def build_coop_02() -> dict:
    c = Canvas(44, 28)
    # Shattered mirror platform: a moat ring around a central deck with four bridges.
    c.ellipse(22.0, 14.0, 11.2, 9.2, "s")
    c.ellipse(22.0, 14.0, 9.6, 7.6, "d")
    c.ellipse(22.0, 14.0, 7.8, 5.4, ".")
    for y in (13, 14):
        for x in range(9, 17):
            c.set(x, y, "b")
        for x in range(27, 36):
            c.set(x, y, "b")
    for x in (21, 22):
        for y in range(4, 11):
            c.set(x, y, "b")
        for y in range(17, 24):
            c.set(x, y, "b")
    c.rect(18, 3, 19, 5, "#")
    c.rect(24, 22, 26, 24, "#")
    c.clear_land(17.0, 14.0, 2.8)
    c.clear_land(27.5, 14.0, 2.8)
    c.clear_land(12.0, 14.0, 2.4)
    c.clear_land(32.0, 14.0, 2.4)
    c.plateau(20, 12, 24, 16, 1, [(22, 12), (22, 16), (20, 14), (24, 14)])
    c.clear_land(21.0, 10.0, 1.5)
    c.clear_land(21.0, 18.0, 1.5)

    starts = [(0, 8.5, 7.5), (1, 8.5, 20.5), (2, 35.5, 7.5), (3, 35.5, 20.5)]
    node_specs = [
        (8.5, 7.5, -90, True),
        (8.5, 20.5, 90, True),
        (35.5, 7.5, -90, False),
        (35.5, 20.5, 90, False),
    ]
    watchtowers = [{"id": "mirror_watch", "position": [22.0, 14.0], "vision": 11.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "mirror_seal_w", "position": [18.5, 10.5], "radius": 0.55, "hp": 240},
        {"id": "mirror_seal_e", "position": [25.5, 17.5], "radius": 0.55, "hp": 240},
    ]
    preplaced_units = [
        {"id": "walker_north", "ownerSlot": 2, "unitType": "earthans.jade_ox", "position": [21.0, 10.0], "tag": "siege_walker", "initialOrder": "hold"},
        {"id": "walker_south", "ownerSlot": 3, "unitType": "earthans.jade_ox", "position": [21.0, 18.0], "tag": "siege_walker", "initialOrder": "hold"},
        {"id": "mirror_guard_w", "ownerSlot": 2, "unitType": "earthans.repeater_crossbow", "position": [19.0, 13.5], "tag": "mirror_guard", "initialOrder": "hold"},
        {"id": "mirror_guard_e", "ownerSlot": 3, "unitType": "earthans.repeater_crossbow", "position": [25.0, 14.5], "tag": "mirror_guard", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("thin_place_west", "Western Thin-Place Mirror", 17.0, 14.0, 3.5, "#f5c45b"),
        area_circle("flickering_deck", "Flickering Deck", 27.5, 14.0, 3.5, "#55d6ff"),
        area_circle("walker_berth", "Walker Berth", 22.0, 14.0, 4.5, "#ff7568"),
        area_circle("protectorate_gate", "Protectorate Gate", 32.0, 14.0, 2.8, "#ff7568"),
        area_circle("reinforce_west", "Mirror Causeway", 12.0, 14.0, 2.4, "#7fe0a5"),
    ]
    triggers = [
        trigger(
            "thin_place_breach", "Thin-Place Breach",
            [cond("unit_in_area", owner="ally", areaId="thin_place_west", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="protectorate_gate", pingKind="attack"),
                task("spawn_units", owner="slot:2", unitTypeId="earthans.banner_guard", count=3, targetAreaId="protectorate_gate", tag="protectorate_counter", postSpawnOrder="attack_move", orderTargetAreaId="thin_place_west", lockTicks=240),
            ],
        ),
        trigger(
            "walker_awake", "Siege Walkers Advance",
            [cond("elapsed_ticks", operator=">=", ticks=600)],
            [
                task("order_units_attack_move", owner="enemy", sourceAreaId="walker_berth", targetAreaId="thin_place_west", lockTicks=240),
                task("ping_minimap", targetAreaId="thin_place_west", pingKind="attack"),
            ],
        ),
        trigger(
            "mirror_seal_breached", "Mirror Seal Breached",
            [cond("destructible_destroyed", targetId="mirror_seal_w")],
            [
                task("grant_resources", owner="ally", loam=150, lumen=50),
                task("spawn_units", owner="slot:3", unitTypeId="earthans.repeater_crossbow", count=2, targetAreaId="protectorate_gate", tag="seal_response", postSpawnOrder="attack_move", orderTargetAreaId="flickering_deck", lockTicks=240),
            ],
        ),
        trigger(
            "mirror_watch_secured", "Mirror Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="mirror_watch")],
            [
                task("reveal_area", owner="ally", targetAreaId="protectorate_gate", radius=6, durationTicks=0),
                task("grant_resources", owner="ally", loam=100),
            ],
        ),
    ]
    return build_scenario(
        "coop.02", "Platform Theta", "thin_margin", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, [], areas, triggers,
    )


def build_coop_03() -> dict:
    c = Canvas(48, 32)
    # Highland moat ring around the Singing Root island with cardinal bridges.
    c.ellipse(24.0, 16.0, 8.8, 7.2, "s")
    c.ellipse(24.0, 16.0, 7.2, 5.8, "d")
    c.circle(24.0, 16.0, 4.8, ".")
    for y in (15, 16):
        for x in range(14, 20):
            c.set(x, y, "b")
        for x in range(28, 34):
            c.set(x, y, "b")
    for x in (23, 24):
        for y in range(7, 12):
            c.set(x, y, "b")
        for y in range(20, 25):
            c.set(x, y, "b")
    c.ellipse(24.0, 3.2, 5.0, 1.8, "s")
    c.ellipse(24.0, 3.2, 3.2, 0.8, "d")
    c.rect(14, 26, 16, 28, "#")
    c.rect(32, 4, 34, 6, "#")
    c.clear_land(24.0, 16.0, 1.0)
    c.clear_land(36.0, 16.0, 2.5)
    c.clear_land(12.0, 16.0, 2.5)
    c.plateau(18, 1, 23, 4, 1, [(20, 4), (22, 4)])
    c.plateau(25, 27, 30, 30, 1, [(27, 27), (29, 27)])

    starts = [(0, 7.5, 7.5), (1, 7.5, 24.5), (2, 40.5, 7.5), (3, 40.5, 24.5)]
    node_specs = [
        (7.5, 7.5, -90, True),
        (7.5, 24.5, 90, True),
        (40.5, 7.5, -90, False),
        (40.5, 24.5, 90, False),
    ]
    watchtowers = [{"id": "canal_watch", "position": [24.0, 16.0], "vision": 12.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "canal_sluice", "position": [34.0, 16.0], "radius": 0.55, "hp": 300},
        {"id": "canal_sluice_2", "position": [13.5, 16.0], "radius": 0.55, "hp": 300},
    ]
    preplaced_units = [
        {"id": "spire_guard_1", "ownerSlot": 2, "unitType": "choir.wolfpack", "position": [22.0, 14.5], "tag": "spire_guard", "initialOrder": "hold"},
        {"id": "spire_guard_2", "ownerSlot": 2, "unitType": "choir.wolfpack", "position": [25.5, 17.5], "tag": "spire_guard", "initialOrder": "hold"},
        {"id": "spire_guard_3", "ownerSlot": 3, "unitType": "choir.spitter", "position": [24.0, 18.5], "tag": "spire_guard", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("song_spire", "Singing Root Spire", 24.0, 16.0, 4.5, "#7fe0a5"),
        area_circle("cull_staging", "Cull Staging Ground", 36.0, 16.0, 2.8, "#ff7568"),
        area_circle("refugee_basin", "Refugee Basin", 12.0, 16.0, 2.8, "#f5c45b"),
        area_circle("bridge_north", "North Bridge", 24.0, 9.0, 2.0, "#55d6ff"),
    ]
    triggers = [
        trigger(
            "spire_entered", "Spire Entered",
            [cond("unit_in_area", owner="ally", areaId="song_spire", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="cull_staging", pingKind="attack"),
                task("spawn_units", owner="slot:2", unitTypeId="choir.wolfpack", count=4, targetAreaId="cull_staging", tag="cull_wave", postSpawnOrder="attack_move", orderTargetAreaId="song_spire", lockTicks=300),
            ],
        ),
        trigger(
            "spire_second_wave", "Cull Brood Second Wave",
            [cond("trigger_fired", targetId="spire_entered")],
            [
                task("spawn_units", owner="slot:3", unitTypeId="choir.quillback", count=2, targetAreaId="cull_staging", tag="cull_wave", postSpawnOrder="attack_move", orderTargetAreaId="song_spire", lockTicks=300),
            ],
        ),
        trigger(
            "sluice_shattered", "Canal Sluice Shattered",
            [cond("destructible_destroyed", targetId="canal_sluice", owner="any")],
            [
                task("spawn_units", owner="slot:2", unitTypeId="choir.spitter", count=3, targetAreaId="cull_staging", tag="sluice_response", postSpawnOrder="attack_move", orderTargetAreaId="refugee_basin", lockTicks=240),
                task("grant_resources", owner="ally", loam=100),
            ],
        ),
        trigger(
            "watchtower_secured", "Canal Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="canal_watch")],
            [
                task("reveal_area", owner="ally", targetAreaId="cull_staging", radius=6, durationTicks=0),
                task("grant_resources", owner="ally", lumen=40, loam=80),
            ],
        ),
    ]
    return build_scenario(
        "coop.03", "Quarantine of the Singing Root", "heartgrove", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, [], areas, triggers,
        extra_clear=[(22.0, 14.5, 1.2), (25.5, 17.5, 1.2), (24.0, 18.5, 1.2)],
    )


def build_coop_04a() -> dict:
    c = Canvas(44, 28)
    # Caldera rim moat with a central nursery shelf for two Hearttrees.
    c.ellipse(22.0, 14.0, 13.0, 10.0, "s")
    c.ellipse(22.0, 14.0, 11.0, 8.0, "d")
    c.ellipse(22.0, 14.0, 7.7, 5.6, ".")
    for y in (13, 14):
        for x in range(8, 18):
            c.set(x, y, "b")
        for x in range(26, 36):
            c.set(x, y, "b")
    for x in (21, 22):
        for y in range(4, 12):
            c.set(x, y, "b")
        for y in range(16, 24):
            c.set(x, y, "b")
    c.clear_land(15.5, 12.0, 2.6)
    c.clear_land(15.5, 16.0, 2.6)
    c.clear_land(28.5, 11.5, 1.8)
    c.clear_land(28.5, 16.5, 1.8)
    c.clear_land(31.0, 14.0, 2.3)
    c.clear_land(11.5, 14.0, 2.1)
    c.plateau(17, 1, 27, 3, 1, [(20, 3), (24, 3)])
    c.plateau(17, 24, 27, 26, 1, [(20, 24), (24, 24)])

    starts = [(0, 8.5, 8.5), (1, 8.5, 19.5), (2, 35.5, 8.5), (3, 35.5, 19.5)]
    node_specs = [
        (8.5, 8.5, -90, True),
        (8.5, 19.5, 90, True),
        (35.5, 8.5, -90, False),
        (35.5, 19.5, 90, False),
    ]
    watchtowers = [{"id": "caldera_watch", "position": [19.0, 14.0], "vision": 12.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "rim_seal", "position": [24.0, 13.0], "radius": 0.55, "hp": 260},
        {"id": "rim_seal_2", "position": [19.0, 15.0], "radius": 0.55, "hp": 260},
    ]
    preplaced_buildings = [
        {"id": "hearttree_a", "ownerSlot": 0, "buildingType": "choir.hearttree", "position": [15.5, 12.0], "isComplete": True, "tag": "caldera_hearttree"},
        {"id": "hearttree_b", "ownerSlot": 0, "buildingType": "choir.hearttree", "position": [15.5, 16.0], "isComplete": True, "tag": "caldera_hearttree"},
    ]
    preplaced_units = [
        {"id": "golem_a", "ownerSlot": 2, "unitType": "unwritten.draft_golem", "position": [28.5, 11.5], "tag": "boss_golem", "initialOrder": "hold"},
        {"id": "golem_b", "ownerSlot": 3, "unitType": "unwritten.draft_golem", "position": [28.5, 16.5], "tag": "boss_golem", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("caldera_zone", "Hearttree Caldera", 15.5, 14.0, 4.6, "#7fe0a5"),
        area_circle("raid_lane_east", "Redactor Raid Lane", 31.0, 14.0, 3.0, "#ff7568"),
        area_circle("boss_berth", "Draft Golem Berth", 28.5, 14.0, 4.2, "#f5c45b"),
        area_circle("reinforce_west", "Western Ramp", 11.5, 14.0, 2.3, "#55d6ff"),
    ]
    triggers = [
        trigger(
            "elapsed_wave1", "Redactor First Raid",
            [cond("elapsed_ticks", operator=">=", ticks=360)],
            [
                task("ping_minimap", targetAreaId="caldera_zone", pingKind="attack"),
                task("spawn_units", owner="slot:2", unitTypeId="unwritten.skirmisher", count=4, targetAreaId="raid_lane_east", tag="redactor_raid", postSpawnOrder="attack_move", orderTargetAreaId="caldera_zone", lockTicks=300),
            ],
        ),
        trigger(
            "elapsed_wave2", "Redactor Second Raid",
            [cond("elapsed_ticks", operator=">=", ticks=900)],
            [
                task("set_variable", variableName="redactor_phase", op="set", value=2),
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.revisionist", count=3, targetAreaId="raid_lane_east", tag="redactor_raid", postSpawnOrder="attack_move", orderTargetAreaId="caldera_zone", lockTicks=300),
            ],
        ),
        trigger(
            "rim_seal_breached", "Caldera Seal Breached",
            [cond("destructible_destroyed", targetId="rim_seal")],
            [
                task("spawn_units", owner="slot:2", unitTypeId="unwritten.skirmisher", count=2, targetAreaId="raid_lane_east", tag="seal_response", postSpawnOrder="attack_move", orderTargetAreaId="caldera_zone", lockTicks=240),
                task("grant_resources", owner="ally", loam=120, lumen=40),
            ],
        ),
        trigger(
            "caldera_stand", "Caldera Stand",
            [cond("unit_in_area", owner="ally", areaId="caldera_zone", operator=">=", count=1)],
            [
                task("reveal_area", owner="ally", targetAreaId="raid_lane_east", radius=5, durationTicks=0),
            ],
        ),
    ]
    return build_scenario(
        "coop.04a", "The Questioning Root", "heartgrove", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, preplaced_buildings, areas, triggers,
    )


def build_coop_04b() -> dict:
    c = Canvas(46, 30)
    # Scorched canyon: a deep east-west lava trench with three bridge lines and a vault island.
    for y in range(13, 17):
        for x in range(c.w):
            c.terrain[y][x] = "s" if y in (13, 16) else "d"
    for x in (11, 12, 22, 23, 33, 34):
        for y in range(12, 18):
            c.set(x, y, "b")
    c.circle(27.0, 15.0, 4.6, ".")
    c.clear_land(27.0, 15.0, 4.8)
    c.clear_land(15.5, 11.5, 2.5)
    c.clear_land(25.0, 11.5, 1.6)
    c.clear_land(29.0, 18.5, 1.6)
    c.clear_land(23.0, 15.0, 2.0)
    c.ellipse(38.0, 4.5, 4.5, 1.6, "s")
    c.ellipse(8.0, 26.0, 4.5, 1.6, "s")
    c.plateau(19, 1, 28, 4, 1, [(22, 4), (25, 4)])
    c.plateau(19, 25, 28, 28, 1, [(22, 25), (25, 25)])

    starts = [(0, 8.5, 7.5), (1, 8.5, 22.5), (2, 37.5, 7.5), (3, 37.5, 22.5)]
    node_specs = [
        (8.5, 7.5, -90, True),
        (8.5, 22.5, 90, True),
        (37.5, 7.5, -90, False),
        (37.5, 22.5, 90, False),
    ]
    watchtowers = [{"id": "canyon_watch", "position": [23.0, 15.0], "vision": 12.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "vault_lock", "position": [30.0, 15.0], "radius": 0.55, "hp": 300},
        {"id": "vault_lock_2", "position": [24.0, 18.0], "radius": 0.55, "hp": 300},
    ]
    preplaced_buildings = [
        {"id": "scorched_bastion", "ownerSlot": 0, "buildingType": "earthans.signal_bastion", "position": [15.5, 11.5], "isComplete": True, "tag": "scorched_bastion"},
    ]
    preplaced_units = [
        {"id": "mammoth_north", "ownerSlot": 2, "unitType": "choir.mammoth", "position": [25.0, 11.5], "tag": "vanguard_mammoth", "initialOrder": "hold"},
        {"id": "mammoth_south", "ownerSlot": 3, "unitType": "choir.mammoth", "position": [29.0, 18.5], "tag": "vanguard_mammoth", "initialOrder": "hold"},
        {"id": "vault_guard_a", "ownerSlot": 2, "unitType": "choir.spitter", "position": [26.0, 14.0], "tag": "vault_guard", "initialOrder": "hold"},
        {"id": "vault_guard_b", "ownerSlot": 3, "unitType": "choir.wolfpack", "position": [28.0, 16.0], "tag": "vault_guard", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("burned_seed_vault", "Burned Seed-Vault", 27.0, 15.0, 4.5, "#f5c45b"),
        area_circle("vault_gate", "Vault Gate", 23.0, 15.0, 2.5, "#55d6ff"),
        area_circle("mammoth_berth", "Mammoth Berth", 27.0, 12.0, 4.2, "#ff7568"),
        area_circle("canyon_south_bridge", "Southern Canyon Bridge", 33.0, 15.0, 2.3, "#7fe0a5"),
        area_circle("bastion_zone", "Scorched Bastion", 15.5, 11.5, 3.2, "#7fe0a5"),
        area_circle("enemy_raid_north", "Choir Raid North", 32.0, 9.0, 2.4, "#ff7568"),
    ]
    triggers = [
        trigger(
            "vault_escort_enter", "Escort Reaches the Vault Gate",
            [cond("unit_in_area", owner="slot:1", areaId="vault_gate", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="burned_seed_vault", pingKind="attack"),
                task("order_units_attack_move", owner="enemy", sourceAreaId="mammoth_berth", targetAreaId="burned_seed_vault", lockTicks=240),
                task("spawn_units", owner="slot:2", unitTypeId="choir.spitter", count=3, targetAreaId="canyon_south_bridge", tag="vault_response", postSpawnOrder="attack_move", orderTargetAreaId="vault_gate", lockTicks=240),
            ],
        ),
        trigger(
            "mammoth_charge", "Vanguard Mammoths Charge",
            [cond("elapsed_ticks", operator=">=", ticks=600)],
            [
                task("ping_minimap", targetAreaId="bastion_zone", pingKind="attack"),
                task("order_units_attack_move", owner="enemy", tag="vanguard_mammoth", targetAreaId="bastion_zone", lockTicks=300),
            ],
        ),
        trigger(
            "vault_lock_destroyed", "Vault Lock Destroyed",
            [cond("destructible_destroyed", targetId="vault_lock")],
            [
                task("grant_resources", owner="ally", loam=150, lumen=50),
                task("spawn_units", owner="slot:3", unitTypeId="choir.wolfpack", count=3, targetAreaId="enemy_raid_north", tag="lock_response", postSpawnOrder="attack_move", orderTargetAreaId="vault_gate", lockTicks=240),
            ],
        ),
        trigger(
            "bastion_held", "Bastion Holds",
            [cond("unit_in_area", owner="ally", areaId="bastion_zone", operator=">=", count=1)],
            [
                task("reveal_area", owner="ally", targetAreaId="mammoth_berth", radius=6, durationTicks=0),
            ],
        ),
    ]
    return build_scenario(
        "coop.04b", "Ashes of the Margin", "chorus_sanctum", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, preplaced_buildings, areas, triggers,
    )


def build_coop_05() -> dict:
    c = Canvas(48, 32)
    # Eightfold sanctum: circular lagoon around the resonance plaza and four bridges.
    c.ellipse(24.0, 16.0, 12.0, 9.0, "s")
    c.ellipse(24.0, 16.0, 10.2, 7.2, "d")
    c.circle(24.0, 16.0, 6.2, ".")
    for y in (15, 16):
        for x in range(10, 19):
            c.set(x, y, "b")
        for x in range(29, 38):
            c.set(x, y, "b")
    for x in (23, 24):
        for y in range(5, 11):
            c.set(x, y, "b")
        for y in range(21, 27):
            c.set(x, y, "b")
    c.clear_land(28.5, 13.0, 2.4)
    c.clear_land(28.5, 19.0, 2.4)
    c.clear_land(24.0, 4.5, 2.2)
    c.clear_land(24.0, 27.5, 2.2)
    c.clear_land(15.0, 16.0, 2.0)
    c.clear_land(33.0, 16.0, 2.0)
    c.plateau(19, 2, 27, 4, 1, [(22, 4), (24, 4)])
    c.plateau(19, 27, 27, 29, 1, [(22, 27), (24, 27)])

    starts = [(0, 7.5, 9.5), (1, 7.5, 22.5), (2, 40.5, 9.5), (3, 40.5, 22.5)]
    node_specs = [
        (7.5, 9.5, -90, True),
        (7.5, 22.5, 90, True),
        (40.5, 9.5, -90, False),
        (40.5, 22.5, 90, False),
    ]
    watchtowers = [{"id": "sanctum_watch", "position": [24.0, 16.0], "vision": 12.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "sanctum_seal", "position": [24.0, 20.0], "radius": 0.55, "hp": 320},
        {"id": "sanctum_seal_2", "position": [20.0, 18.0], "radius": 0.55, "hp": 320},
    ]
    preplaced_buildings = [
        {"id": "usurper_reliquary_a", "ownerSlot": 2, "buildingType": "rorgh.reliquary", "position": [28.5, 13.0], "isComplete": True, "tag": "overchorus_reliquary"},
        {"id": "usurper_reliquary_b", "ownerSlot": 3, "buildingType": "rorgh.reliquary", "position": [28.5, 19.0], "isComplete": True, "tag": "overchorus_reliquary"},
    ]
    preplaced_units = [
        {"id": "amphitheater_weaver_a", "ownerSlot": 2, "unitType": "rorgh.weaver", "position": [21.0, 14.0], "tag": "amphitheater_weaver", "initialOrder": "hold"},
        {"id": "amphitheater_weaver_b", "ownerSlot": 3, "unitType": "rorgh.weaver", "position": [26.0, 18.0], "tag": "amphitheater_weaver", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("resonance_amphitheater", "Resonance Amphitheater", 24.0, 16.0, 5.0, "#f5e29a"),
        area_circle("reliquary_east", "Overchorus Reliquaries", 28.5, 16.0, 4.0, "#ff7568"),
        area_circle("reinforce_north", "North Processional", 24.0, 4.5, 2.5, "#ffe29a"),
        area_circle("reinforce_south", "South Processional", 24.0, 27.5, 2.5, "#7fe0a5"),
        area_circle("west_causeway", "Western Causeway", 15.0, 16.0, 2.3, "#55d6ff"),
        area_circle("east_causeway", "Eastern Causeway", 33.0, 16.0, 2.3, "#55d6ff"),
    ]
    triggers = [
        trigger(
            "amphitheater_entered", "Amphitheater Entered",
            [cond("unit_in_area", owner="ally", areaId="resonance_amphitheater", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="reliquary_east", pingKind="attack"),
                task("order_units_attack_move", owner="enemy", sourceAreaId="resonance_amphitheater", targetAreaId="west_causeway", lockTicks=240),
                task("spawn_units", owner="slot:2", unitTypeId="rorgh.chanter", count=3, targetAreaId="reinforce_north", tag="amphitheater_response", postSpawnOrder="attack_move", orderTargetAreaId="resonance_amphitheater", lockTicks=300),
            ],
        ),
        trigger(
            "amphitheater_second_wave", "Second Chorus Wave",
            [cond("trigger_fired", targetId="amphitheater_entered")],
            [
                task("spawn_units", owner="slot:3", unitTypeId="rorgh.censer", count=2, targetAreaId="reinforce_south", tag="amphitheater_response", postSpawnOrder="attack_move", orderTargetAreaId="resonance_amphitheater", lockTicks=300),
            ],
        ),
        trigger(
            "sanctum_seal_breached", "Sanctum Seal Breached",
            [cond("destructible_destroyed", targetId="sanctum_seal")],
            [
                task("reveal_area", owner="ally", targetAreaId="reliquary_east", radius=6, durationTicks=0),
                task("spawn_units", owner="slot:3", unitTypeId="rorgh.chanter", count=2, targetAreaId="reinforce_north", tag="seal_response", postSpawnOrder="attack_move", orderTargetAreaId="resonance_amphitheater", lockTicks=240),
                task("grant_resources", owner="ally", loam=120, lumen=40),
            ],
        ),
        trigger(
            "sanctum_watch_secured", "Sanctum Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="sanctum_watch")],
            [
                task("grant_resources", owner="ally", loam=100, lumen=40),
            ],
        ),
    ]
    return build_scenario(
        "coop.05", "The Chorus That Refused", "chorus_sanctum", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, preplaced_buildings, areas, triggers,
        extra_clear=[(21.0, 14.0, 1.2), (26.0, 18.0, 1.2)],
    )


def build_coop_06() -> dict:
    c = Canvas(47, 30)
    # Twin-wing walled archive: a horizontal cliff wall with two gate passages.
    c.rect(0, 14, 46, 15, "#")
    for x in range(10, 14):
        c.set(x, 14, ".")
        c.set(x, 15, ".")
    for x in range(33, 37):
        c.set(x, 14, ".")
        c.set(x, 15, ".")
    c.ellipse(23.0, 4.0, 4.6, 1.7, "s")
    c.ellipse(23.0, 4.0, 2.8, 0.8, "d")
    c.ellipse(23.0, 26.0, 4.6, 1.7, "s")
    c.ellipse(23.0, 26.0, 2.8, 0.8, "d")
    c.clear_land(23.5, 8.5, 4.4)
    c.clear_land(23.5, 21.5, 4.4)
    c.clear_land(32.5, 8.5, 2.4)
    c.clear_land(32.5, 21.5, 2.4)
    c.clear_land(23.5, 11.5, 2.2)
    c.clear_land(23.5, 18.0, 2.2)
    c.plateau(15, 10, 17, 12, 1, [(16, 12)])
    c.plateau(15, 17, 17, 19, 1, [(16, 17)])

    starts = [(0, 8.5, 7.5), (1, 8.5, 22.5), (2, 38.5, 7.5), (3, 38.5, 22.5)]
    node_specs = [
        (8.5, 7.5, -90, True),
        (8.5, 22.5, 90, True),
        (38.5, 7.5, -90, False),
        (38.5, 22.5, 90, False),
    ]
    watchtowers = [{"id": "archive_watch", "position": [23.5, 11.5], "vision": 12.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "north_lock", "position": [19.0, 11.5], "radius": 0.55, "hp": 300},
        {"id": "south_lock", "position": [19.0, 18.0], "radius": 0.55, "hp": 300},
    ]
    preplaced_buildings = [
        {"id": "archive_node_north", "ownerSlot": 2, "buildingType": "rorgh.nexus_beacon", "position": [32.5, 8.5], "isComplete": True, "tag": "archive_node"},
        {"id": "archive_node_south", "ownerSlot": 3, "buildingType": "unwritten.observatory", "position": [32.5, 21.5], "isComplete": True, "tag": "archive_node"},
    ]
    preplaced_units = [
        {"id": "vault_guard_north", "ownerSlot": 2, "unitType": "rorgh.weaver", "position": [24.5, 8.5], "tag": "archive_guard", "initialOrder": "hold"},
        {"id": "vault_guard_south", "ownerSlot": 3, "unitType": "unwritten.skirmisher", "position": [24.5, 21.5], "tag": "archive_guard", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("memory_vault", "Northern Memory Vault", 23.5, 8.5, 3.5, "#f5c45b"),
        area_circle("margin_lock", "Southern Margin Lock", 23.5, 21.5, 3.5, "#55d6ff"),
        area_circle("archive_node_north", "North Archive Node", 32.5, 8.5, 3.0, "#ff7568"),
        area_circle("archive_node_south", "South Archive Node", 32.5, 21.5, 3.0, "#ff7568"),
        area_circle("north_reinforce", "North Processional", 23.5, 11.5, 2.4, "#f5c45b"),
        area_circle("south_reinforce", "South Processional", 23.5, 18.0, 2.4, "#7fe0a5"),
        area_circle("north_gate", "North Gate", 12.0, 15.0, 1.8, "#55d6ff"),
        area_circle("south_gate", "South Gate", 34.5, 15.0, 1.8, "#55d6ff"),
    ]
    triggers = [
        trigger(
            "north_vault_entered", "Memory Vault Entered",
            [cond("unit_in_area", owner="ally", areaId="memory_vault", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="archive_node_north", pingKind="attack"),
                task("spawn_units", owner="slot:2", unitTypeId="rorgh.chanter", count=3, targetAreaId="north_reinforce", tag="archive_response", postSpawnOrder="attack_move", orderTargetAreaId="memory_vault", lockTicks=240),
            ],
        ),
        trigger(
            "south_margin_entered", "Margin Lock Entered",
            [cond("unit_in_area", owner="ally", areaId="margin_lock", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="archive_node_south", pingKind="attack"),
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.skirmisher", count=3, targetAreaId="south_reinforce", tag="margin_response", postSpawnOrder="attack_move", orderTargetAreaId="margin_lock", lockTicks=240),
            ],
        ),
        trigger(
            "north_lock_opened", "North Lock Opened",
            [cond("destructible_destroyed", targetId="north_lock")],
            [
                task("reveal_area", owner="ally", targetAreaId="archive_node_north", radius=6, durationTicks=0),
                task("grant_resources", owner="ally", loam=150, lumen=50),
            ],
        ),
        trigger(
            "south_lock_opened", "South Lock Opened",
            [cond("destructible_destroyed", targetId="south_lock")],
            [
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.revisionist", count=2, targetAreaId="south_reinforce", tag="lock_response", postSpawnOrder="attack_move", orderTargetAreaId="margin_lock", lockTicks=240),
                task("grant_resources", owner="ally", lumen=60),
            ],
        ),
        trigger(
            "archive_watch_secured", "Archive Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="archive_watch")],
            [
                task("reveal_area", owner="ally", targetAreaId="archive_node_north", radius=6, durationTicks=0),
                task("grant_resources", owner="ally", loam=80),
            ],
        ),
    ]
    return build_scenario(
        "coop.06", "The Walled Archive", "thin_margin", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, preplaced_buildings, areas, triggers,
        extra_clear=[(24.5, 8.5, 1.2), (24.5, 21.5, 1.2), (19.0, 11.5, 1.0), (19.0, 18.0, 1.0)],
    )


def build_coop_07a() -> dict:
    c = Canvas(48, 32)
    # Highland threshold citadel: lagoon ring, four causeways and terraced approaches.
    c.ellipse(24.0, 16.0, 12.2, 9.0, "s")
    c.ellipse(24.0, 16.0, 10.4, 7.2, "d")
    c.circle(24.0, 16.0, 6.2, ".")
    for y in (15, 16):
        for x in range(10, 19):
            c.set(x, y, "b")
        for x in range(29, 38):
            c.set(x, y, "b")
    for x in (23, 24):
        for y in range(5, 11):
            c.set(x, y, "b")
        for y in range(21, 27):
            c.set(x, y, "b")
    c.clear_land(15.5, 16.0, 2.6)
    c.clear_land(40.5, 16.0, 2.3)
    c.clear_land(24.0, 5.0, 2.2)
    c.clear_land(24.0, 27.0, 2.2)
    c.plateau(17, 2, 22, 5, 1, [(19, 5), (21, 5)])
    c.plateau(26, 2, 31, 5, 1, [(27, 5), (29, 5)])
    c.plateau(17, 26, 22, 29, 1, [(19, 26), (21, 26)])
    c.plateau(26, 26, 31, 29, 1, [(27, 26), (29, 26)])

    starts = [(0, 7.5, 8.5), (1, 7.5, 23.5), (2, 40.5, 8.5), (3, 40.5, 23.5)]
    node_specs = [
        (7.5, 8.5, -90, True),
        (7.5, 23.5, 90, True),
        (40.5, 8.5, -90, False),
        (40.5, 23.5, 90, False),
    ]
    watchtowers = [{"id": "highland_watch", "position": [24.0, 16.0], "vision": 12.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "citadel_seal", "position": [24.0, 20.0], "radius": 0.55, "hp": 320},
        {"id": "citadel_seal_2", "position": [19.5, 16.0], "radius": 0.55, "hp": 320},
    ]
    preplaced_buildings = [
        {"id": "threshold_bastion", "ownerSlot": 0, "buildingType": "earthans.standards_hall", "position": [15.5, 16.0], "isComplete": True, "tag": "threshold_bastion"},
    ]
    preplaced_units = [
        {"id": "threshold_arbiter_a", "ownerSlot": 2, "unitType": "rorgh.weaver", "position": [21.5, 14.5], "tag": "threshold_arbiter", "initialOrder": "hold"},
        {"id": "threshold_arbiter_b", "ownerSlot": 2, "unitType": "rorgh.weaver", "position": [26.5, 17.5], "tag": "threshold_arbiter", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("sanctum_gate", "Inner Sanctum Gate", 24.0, 16.0, 5.0, "#f5c45b"),
        area_circle("bastion_zone", "Threshold Bastion", 15.5, 16.0, 3.2, "#7fe0a5"),
        area_circle("reinforce_north", "North Terrace", 24.0, 5.0, 2.5, "#ff7568"),
        area_circle("reinforce_south", "South Terrace", 24.0, 27.0, 2.5, "#7fe0a5"),
        area_circle("reinforce_east", "Threshold East Gate", 40.5, 16.0, 2.5, "#ff7568"),
        area_circle("west_causeway", "Western Causeway", 15.5, 16.0, 2.2, "#55d6ff"),
    ]
    triggers = [
        trigger(
            "gate_directive", "Gate Directive",
            [cond("unit_in_area", owner="ally", areaId="sanctum_gate", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="bastion_zone", pingKind="attack"),
                task("order_units_attack_move", owner="enemy", sourceAreaId="sanctum_gate", targetAreaId="bastion_zone", lockTicks=240),
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.revisionist", count=3, targetAreaId="reinforce_north", tag="threshold_response", postSpawnOrder="attack_move", orderTargetAreaId="sanctum_gate", lockTicks=300),
            ],
        ),
        trigger(
            "gate_under_attack", "Gate Under Attack",
            [cond("elapsed_ticks", operator=">=", ticks=700)],
            [
                task("ping_minimap", targetAreaId="sanctum_gate", pingKind="attack"),
                task("spawn_units", owner="slot:2", unitTypeId="rorgh.hymn", count=2, targetAreaId="reinforce_south", tag="threshold_response", postSpawnOrder="attack_move", orderTargetAreaId="sanctum_gate", lockTicks=300),
            ],
        ),
        trigger(
            "citadel_seal_breached", "Citadel Seal Breached",
            [cond("destructible_destroyed", targetId="citadel_seal")],
            [
                task("grant_resources", owner="ally", loam=150, lumen=50),
                task("spawn_units", owner="slot:2", unitTypeId="rorgh.chanter", count=3, targetAreaId="reinforce_east", tag="seal_response", postSpawnOrder="attack_move", orderTargetAreaId="sanctum_gate", lockTicks=240),
            ],
        ),
        trigger(
            "highland_watch_secured", "Highland Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="highland_watch")],
            [
                task("reveal_area", owner="ally", targetAreaId="reinforce_east", radius=6, durationTicks=0),
                task("grant_resources", owner="ally", lumen=40),
            ],
        ),
        trigger(
            "gate_second_stage", "Gate Second Stage",
            [cond("trigger_fired", targetId="gate_directive"), cond("elapsed_ticks", operator=">=", ticks=1100)],
            [
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.skirmisher", count=3, targetAreaId="reinforce_south", tag="threshold_response", postSpawnOrder="attack_move", orderTargetAreaId="sanctum_gate", lockTicks=300),
            ],
        ),
    ]
    return build_scenario(
        "coop.07a", "The Weight of Names", "origin_land", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, preplaced_buildings, areas, triggers,
        extra_clear=[(21.5, 14.5, 1.2), (26.5, 17.5, 1.2)],
    )


def build_coop_07b() -> dict:
    c = Canvas(46, 30)
    # Drowned archipelago: a broad lagoon with stepping islands and a shrine island.
    c.ellipse(23.0, 15.0, 14.2, 10.4, "s")
    c.ellipse(23.0, 15.0, 12.4, 8.6, "d")
    c.circle(23.0, 15.0, 4.8, ".")
    for y in (14, 15):
        for x in range(8, 19):
            c.set(x, y, "b")
        for x in range(27, 38):
            c.set(x, y, "b")
    c.clear_land(14.0, 15.0, 2.2)
    c.clear_land(32.0, 15.0, 2.2)
    c.clear_land(23.0, 15.0, 4.8)
    c.clear_land(30.5, 11.5, 2.4)
    c.clear_land(30.5, 18.5, 2.4)
    c.clear_land(23.0, 2.0, 2.2)
    c.clear_land(23.0, 28.0, 2.2)
    c.plateau(21, 11, 25, 13, 1, [(23, 11), (23, 13)])

    starts = [(0, 8.5, 7.5), (1, 8.5, 22.5), (2, 37.5, 7.5), (3, 37.5, 22.5)]
    node_specs = [
        (8.5, 7.5, -90, True),
        (8.5, 22.5, 90, True),
        (37.5, 7.5, -90, False),
        (37.5, 22.5, 90, False),
    ]
    watchtowers = [{"id": "lagoon_watch", "position": [20.0, 15.0], "vision": 12.0, "captureRadius": 3.0}]
    destructibles = [
        {"id": "lagoon_lock", "position": [26.5, 15.0], "radius": 0.55, "hp": 300},
        {"id": "lagoon_lock_2", "position": [23.0, 17.5], "radius": 0.55, "hp": 300},
    ]
    preplaced_buildings = [
        {"id": "archive_anchor_north", "ownerSlot": 2, "buildingType": "earthans.signal_bastion", "position": [30.5, 11.5], "isComplete": True, "tag": "archive_anchor"},
        {"id": "archive_anchor_south", "ownerSlot": 3, "buildingType": "choir.spore_spire", "position": [30.5, 18.5], "isComplete": True, "tag": "archive_anchor"},
    ]
    preplaced_units = [
        {"id": "tide_guard_1", "ownerSlot": 2, "unitType": "earthans.banner_guard", "position": [21.5, 14.5], "tag": "tide_guard", "initialOrder": "hold"},
        {"id": "tide_guard_2", "ownerSlot": 2, "unitType": "earthans.repeater_crossbow", "position": [24.5, 14.5], "tag": "tide_guard", "initialOrder": "hold"},
        {"id": "tide_guard_3", "ownerSlot": 3, "unitType": "choir.wolfpack", "position": [23.0, 17.5], "tag": "tide_guard", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("lagoon_shrine", "Central Lagoon Shrine", 23.0, 15.0, 4.5, "#f5c45b"),
        area_circle("tidal_crossing", "Tidal Crossing", 14.0, 15.0, 2.5, "#55d6ff"),
        area_circle("lagoon_east_island", "Eastern Lagoon Island", 32.0, 15.0, 2.5, "#55d6ff"),
        area_circle("reinforce_north", "North Tidal Shelf", 23.0, 2.6, 2.3, "#ff7568"),
        area_circle("reinforce_south", "South Tidal Shelf", 23.0, 27.4, 2.3, "#7fe0a5"),
    ]
    triggers = [
        trigger(
            "tidal_crossing_entered", "Tidal Crossing Entered",
            [cond("unit_in_area", owner="ally", areaId="tidal_crossing", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="lagoon_shrine", pingKind="attack"),
                task("order_units_attack_move", owner="enemy", sourceAreaId="lagoon_shrine", targetAreaId="tidal_crossing", lockTicks=240),
                task("spawn_units", owner="slot:2", unitTypeId="earthans.banner_guard", count=3, targetAreaId="lagoon_east_island", tag="tide_response", postSpawnOrder="attack_move", orderTargetAreaId="lagoon_shrine", lockTicks=300),
            ],
        ),
        trigger(
            "shrine_guard_awake", "Shrine Guard Awake",
            [cond("unit_in_area", owner="ally", areaId="lagoon_shrine", operator=">=", count=1)],
            [
                task("reveal_area", owner="ally", targetAreaId="lagoon_east_island", radius=6, durationTicks=0),
                task("spawn_units", owner="slot:3", unitTypeId="choir.wolfpack", count=3, targetAreaId="lagoon_east_island", tag="shrine_response", postSpawnOrder="attack_move", orderTargetAreaId="lagoon_shrine", lockTicks=300),
            ],
        ),
        trigger(
            "lagoon_lock_breached", "Lagoon Lock Breached",
            [cond("destructible_destroyed", targetId="lagoon_lock")],
            [
                task("spawn_units", owner="slot:2", unitTypeId="earthans.repeater_crossbow", count=2, targetAreaId="lagoon_east_island", tag="lock_response", postSpawnOrder="attack_move", orderTargetAreaId="lagoon_shrine", lockTicks=240),
                task("grant_resources", owner="ally", loam=150, lumen=50),
            ],
        ),
        trigger(
            "lagoon_watch_secured", "Lagoon Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="lagoon_watch")],
            [
                task("reveal_area", owner="ally", targetAreaId="lagoon_east_island", radius=5, durationTicks=0),
                task("grant_resources", owner="ally", loam=100, lumen=50),
            ],
        ),
    ]
    return build_scenario(
        "coop.07b", "The Unpruned Tide", "heartgrove", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, preplaced_buildings, areas, triggers,
        extra_clear=[(21.5, 14.5, 1.1), (24.5, 14.5, 1.1), (23.0, 17.5, 1.1)],
    )


def build_coop_08() -> dict:
    c = Canvas(48, 32)
    # Grand circular Heart of the Long Garden with a central spire plaza and four bridges.
    c.ellipse(24.0, 16.0, 14.0, 10.5, "s")
    c.ellipse(24.0, 16.0, 12.0, 8.5, "d")
    c.circle(24.0, 16.0, 6.5, ".")
    for y in (15, 16):
        for x in range(8, 20):
            c.set(x, y, "b")
        for x in range(28, 40):
            c.set(x, y, "b")
    for x in (23, 24):
        for y in range(4, 11):
            c.set(x, y, "b")
        for y in range(21, 28):
            c.set(x, y, "b")
    c.clear_land(24.0, 4.0, 2.5)
    c.clear_land(24.0, 28.0, 2.5)
    c.clear_land(32.0, 12.0, 3.0)
    c.clear_land(32.0, 20.0, 3.0)
    c.clear_land(31.0, 10.0, 1.6)
    c.clear_land(31.0, 22.0, 1.6)
    c.plateau(18, 2, 22, 5, 1, [(20, 5)])
    c.plateau(26, 2, 30, 5, 1, [(28, 5)])
    c.plateau(18, 26, 22, 29, 1, [(20, 26)])
    c.plateau(26, 26, 30, 29, 1, [(28, 26)])

    starts = [(0, 7.5, 8.5), (1, 7.5, 23.5), (2, 40.5, 8.5), (3, 40.5, 23.5)]
    node_specs = [
        (7.5, 8.5, -90, True),
        (7.5, 23.5, 90, True),
        (40.5, 8.5, -90, False),
        (40.5, 23.5, 90, False),
    ]
    watchtowers = [{"id": "heart_watch", "position": [24.0, 16.0], "vision": 13.0, "captureRadius": 3.5}]
    destructibles = [
        {"id": "north_seal", "position": [29.5, 14.0], "radius": 0.55, "hp": 340},
        {"id": "south_seal", "position": [29.5, 18.0], "radius": 0.55, "hp": 340},
    ]
    preplaced_buildings = [
        {"id": "old_summons_bastion_north", "ownerSlot": 2, "buildingType": "rorgh.reliquary", "position": [32.0, 12.0], "isComplete": True, "tag": "old_summons_bastion"},
        {"id": "old_summons_bastion_south", "ownerSlot": 3, "buildingType": "unwritten.scriptorium", "position": [32.0, 20.0], "isComplete": True, "tag": "old_summons_bastion"},
    ]
    preplaced_units = [
        {"id": "harvest_arbiter_a", "ownerSlot": 2, "unitType": "rorgh.weaver", "position": [31.0, 10.0], "tag": "harvest_arbiter", "initialOrder": "hold"},
        {"id": "harvest_arbiter_b", "ownerSlot": 2, "unitType": "rorgh.weaver", "position": [31.0, 22.0], "tag": "harvest_arbiter", "initialOrder": "hold"},
    ]
    areas = [
        area_circle("fifth_register_spire", "Fifth Register Spire", 24.0, 16.0, 5.0, "#f5e29a"),
        area_circle("bastion_north", "North Old-Summons Bastion", 32.0, 12.0, 3.0, "#ff7568"),
        area_circle("bastion_south", "South Old-Summons Bastion", 32.0, 20.0, 3.0, "#ff7568"),
        area_circle("reinforce_north", "North Spire Approach", 24.0, 4.0, 2.5, "#f5c45b"),
        area_circle("reinforce_south", "South Spire Approach", 24.0, 28.0, 2.5, "#7fe0a5"),
        area_circle("harvest_guard", "Harvest Arbiter Guard", 31.0, 16.0, 6.5, "#ff7568"),
        area_circle("spire_west_gate", "West Spire Causeway", 18.0, 16.0, 2.2, "#55d6ff"),
    ]
    triggers = [
        trigger(
            "spire_entered", "Fifth Register Spire Entered",
            [cond("unit_in_area", owner="ally", areaId="fifth_register_spire", operator=">=", count=1)],
            [
                task("ping_minimap", targetAreaId="bastion_north", pingKind="attack"),
                task("ping_minimap", targetAreaId="bastion_south", pingKind="attack"),
                task("spawn_units", owner="slot:2", unitTypeId="rorgh.chanter", count=3, targetAreaId="reinforce_north", tag="finale_response", postSpawnOrder="attack_move", orderTargetAreaId="fifth_register_spire", lockTicks=300),
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.skirmisher", count=3, targetAreaId="reinforce_south", tag="finale_response", postSpawnOrder="attack_move", orderTargetAreaId="fifth_register_spire", lockTicks=300),
                task("set_variable", variableName="finale_phase", op="set", value=1),
            ],
        ),
        trigger(
            "harvest_arbiters_awake", "Harvest Arbiters Awaken",
            [cond("trigger_fired", targetId="spire_entered")],
            [
                task("order_units_attack_move", owner="enemy", tag="harvest_arbiter", targetAreaId="fifth_register_spire", lockTicks=300),
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.draft_golem", count=1, targetAreaId="bastion_south", tag="finale_guardian", postSpawnOrder="attack_move", orderTargetAreaId="fifth_register_spire", lockTicks=300),
            ],
        ),
        trigger(
            "north_seal_destroyed", "North Seal Destroyed",
            [cond("destructible_destroyed", targetId="north_seal")],
            [
                task("reveal_area", owner="ally", targetAreaId="harvest_guard", radius=7, durationTicks=0),
                task("grant_resources", owner="ally", loam=200, lumen=80),
            ],
        ),
        trigger(
            "south_seal_destroyed", "South Seal Destroyed",
            [cond("destructible_destroyed", targetId="south_seal")],
            [
                task("spawn_units", owner="slot:3", unitTypeId="unwritten.revisionist", count=2, targetAreaId="reinforce_south", tag="seal_response", postSpawnOrder="attack_move", orderTargetAreaId="fifth_register_spire", lockTicks=240),
                task("grant_resources", owner="ally", lumen=60),
            ],
        ),
        trigger(
            "finale_phase_two", "Finale Phase Two",
            [cond("trigger_fired", targetId="spire_entered"), cond("elapsed_ticks", operator=">=", ticks=900)],
            [
                task("spawn_units", owner="slot:2", unitTypeId="rorgh.hymn", count=2, targetAreaId="reinforce_north", tag="finale_response", postSpawnOrder="attack_move", orderTargetAreaId="fifth_register_spire", lockTicks=300),
                task("set_variable", variableName="finale_phase", op="set", value=2),
            ],
        ),
        trigger(
            "heart_watch_secured", "Heart Watch Secured",
            [cond("watchtower_controlled", owner="ally", targetId="heart_watch")],
            [
                task("grant_resources", owner="ally", loam=120, lumen=60),
            ],
        ),
    ]
    return build_scenario(
        "coop.08", "The Long Garden Heart", "ninefold_sanctum", c, starts, node_specs,
        watchtowers, destructibles, preplaced_units, preplaced_buildings, areas, triggers,
        extra_clear=[(31.0, 10.0, 1.1), (31.0, 22.0, 1.1)],
    )


MAP_BUILDERS = {
    "coop.01": build_coop_01,
    "coop.02": build_coop_02,
    "coop.03": build_coop_03,
    "coop.04a": build_coop_04a,
    "coop.04b": build_coop_04b,
    "coop.05": build_coop_05,
    "coop.06": build_coop_06,
    "coop.07a": build_coop_07a,
    "coop.07b": build_coop_07b,
    "coop.08": build_coop_08,
}


MISSION_PATCHES = {
    "coop.01": {
        "levelKind": "Escort Convoy",
        "briefing": "An Earthan memory-barge from the River of Stars has run aground in a Choir wetland nursery. General Han Rui must escort Archivist Ye across the Drowned Crossing while Sable-of-Nine-Flights holds the flooded shallows, but an Overchorus vanguard descends to 'welcome' both crews. Cross the north and south bridges, weather the river ambush, then hold the Twin Floodgate together to break the Overchorus jammer and destroy their Reliquaries.",
        "storyRecap": "Act I opens in the drowned terraces of the third ring world. Two peoples still raw from Ashfall Landing must share a single river crossing at high water while an Overchorus fleet tries to make peace by erasing every separate name. The level is a multi-stage escort convoy across a bridged river, with ambush posts on both banks and a joint floodgate control point.",
        "commander1Role": "General Han Rui & Archivist Ye — Northern causeway escort and beacon defense",
        "commander2Role": "Sable-of-Nine-Flights & Mother Thistle — Flooded shallows, tide reinforcements and flank guard",
    },
    "coop.02": {
        "levelKind": "Control Network",
        "briefing": "Weeks after Quill unwrote Platform Theta, half the mirror deck still flickers in a thin place. Cantor Ilun must descend to the Flickering Deck while the Draughtsman anchors the Western Mirror; the Concord Protectorate is closing from the eastern gate with Siege Walkers. Stabilize both thin-place mirrors, call the survivors back by name, and disable the Protectorate's command posts and heavy walkers on the shattered causeways.",
        "storyRecap": "On the glass-flat platform above Platform Theta, memory and possibility fight to hold a half-erased place in existence. The level is a control-network battle across a moated but bridged deck: two capture anchors, a mirror watchtower, pre-placed Protectorate Jade Oxen that wake when the thin-place breach is touched, and timed counterattacks from the east gate.",
        "commander1Role": "the First Voice & Cantor Ilun — Procession shield wall and Flickering Deck escort",
        "commander2Role": "Quill & the Draughtsman — Thin-place anchoring, Echo flanking and mirror defense",
    },
    "coop.03": {
        "levelKind": "Branching Holdout",
        "briefing": "The Quiet turns the third ring world to colorless dust, and the Understory triggers an emergency cull aimed at an Earthan and Rorgh refugee basin. Break the Cull Command Hearthroots before the basin falls. Hold the Singing Root Spire with both commanders and the cull may be halted without fire — but the choice at the spire will decide which road leads into Act II.",
        "storyRecap": "At the highland canals, Han Rui and Cantor Ilun face a grieving machine that believes pruning is mercy. This is the first branching holdout: a moated Singing Root island with contested guards, flooded refugee basin and twin cull staging grounds. Capturing the Spire before the brood closes changes the campaign's path.",
        "commander1Role": "General Han Rui & Archivist Ye — High-ground canal defense and refugee basin protection",
        "commander2Role": "Cantor Ilun & the First Voice — Song Spire hold and negotiation under fire",
    },
    "coop.04a": {
        "levelKind": "Fortress Defense",
        "briefing": "Shaken by the Accord of Salt and Soil, the Understory asks its first true question. The Redactor answers by sending Revision teams and Draft Golems against the Hearttree Caldera before the AI can finish rewriting its consent protocols. Keep both Hearttrees of the cavern nursery alive while the caldera timers run, shatter the Draft Golems, and burn the Redactor's Scriptoriums.",
        "storyRecap": "Under the Accord branch, the co-op campaign becomes a true fortress defense. The caldera rim is a moated stronghold with two pre-placed Hearttrees that must survive the full protocol countdown. Redactor raids arrive along the eastern lava causeway while the Redactor's Draft Golems hold the far rim; losing a Hearttree fails the defense.",
        "commander1Role": "Sable-of-Nine-Flights & Mother Thistle — Caldera Hearttree defense and rim counterattacks",
        "commander2Role": "Quill & the Draughtsman — Rift flank, golem hunting and counter-Revision",
    },
    "coop.04b": {
        "levelKind": "Siege Escort",
        "briefing": "After the scorched-earth Cordon, Mother Thistle brings the full fury of the Choir against the Earthan bastion. Hold the Scorched Bastion while Quill's Surveyor crosses the lava trench to the burned Seed-Vault. Escort Quill to the vault, then anchor the Memory Well together to revise ash back into living seed while Mother Thistle's Vanguard Mammoths charge the bastion.",
        "storyRecap": "Under the Iron Cordon branch, the co-op campaign becomes a siege-escort through a scorched canyon. A deep lava trench splits the map into north and south lanes, crossed by narrow bridge lines. A pre-placed Earthan Signal Bastion marks the defense line, two Vanguard Mammoths guard the burned Seed-Vault, and reaching the Vault Gate wakes the Choir's counterattack.",
        "commander1Role": "General Han Rui & Chancellor Wen Sora — Scorched Bastion line and bridge defense",
        "commander2Role": "Quill & the Draughtsman — Seed-Vault escort, revision and air reconnaissance",
    },
    "coop.05": {
        "levelKind": "Escort Assault",
        "briefing": "The Overchorus seizes the Grand Reliquary and broadcasts a planet-wide Forced Welcome that will erase every separate mind. Escort the First Voice's Shepherd to the Resonance Amphitheater, shatter both Overchorus Reliquaries to break the broadcast, and defeat the Lattice Weavers guarding the plaza. Mother Thistle brings the Choir through the eastern causeway to answer the First Voice's call.",
        "storyRecap": "At the sanctum lagoon, former enemies become allies against a mercy that cannot be refused. This escort-assault level is built around a central resonance plaza surrounded by a moated ring with four processional bridges. Two pre-placed Overchorus Reliquaries hold the eastern plaza, Amphitheater Weavers guard the circle, and entering the shrine calls waves from both processional gates.",
        "commander1Role": "the First Voice & Cantor Ilun — Shepherd escort and Procession shield line",
        "commander2Role": "Mother Thistle & Sable-of-Nine-Flights — Canopy flank and eastern causeway assault",
    },
    "coop.06": {
        "levelKind": "Split Heist",
        "briefing": "The coalition breaches the Outer Ring of the Long Garden and finds two locked wings: a living Memory Vault of pre-Quiet Earth in the north, and the Margin Prisons in the south. Break both pre-placed Archive Command Nodes, and split or coordinate to secure the Memory Vault and crack the Margin Lock before the Curator seals them. What you carry out decides which Threshold awaits.",
        "storyRecap": "Act II's second branching fork is a split-team heist inside a walled archive. A cliff wall divides the map into north and south wings with only two gate passages. Each wing has a capture vault, a pre-placed Archive Command Node, a destructible lock and its own reinforcement script. Securing neither, one or both vaults unlocks different Act III variants.",
        "commander1Role": "Chancellor Wen Sora & Archivist Ye — Northern Memory Vault and gate control",
        "commander2Role": "the Draughtsman & Quill — Southern Margin Lock, night locks and Archive Nodes",
    },
    "coop.07a": {
        "levelKind": "Citadel Siege",
        "briefing": "Before the Long Garden's Inner Sanctum, the Curator raises twin citadels around a highland causeway. Han Rui's siege line and Mother Thistle's living tide must force the Gate of Sanctum together: shatter the Threshold Citadels, hold the inner gate with both commanders, and destroy the Threshold Arbiter Weavers that guard the terraces. A pre-placed Earthan Standards Hall anchors the western bastion.",
        "storyRecap": "On the Weight of Names branch, Act III begins with a citadel siege. The highland threshold is a lagoon-ringed gate plaza with four raised terrace approaches, two pre-placed Threshold Arbiter Weavers on the inner island and a forward Standards Hall bastion. Taking the gate together triggers staged relief waves from the terraces and eastern gate.",
        "commander1Role": "General Han Rui & Archivist Ye — Siege line, Standards Hall bastion and gate breach",
        "commander2Role": "Mother Thistle & the Understory — Terrace flank and canopy surge",
    },
    "coop.07b": {
        "levelKind": "Tidal Crossing",
        "briefing": "The freed Margin timelines surge across the Threshold lagoons like a storm tide. Cantor Ilun must keep Procession fields steady while Quill's Surveyor crosses the stepping islands to the Central Lagoon Shrine. Guide the Draughtsman's Surveyor to the shrine, hold the lagoon together to stabilize the timelines, and shatter both Curator anchor bastions on the eastern islands.",
        "storyRecap": "On the Unpruned Tide branch, Act III becomes a tidal-crossing escort across a drowned archipelago. Bridges and stepping islands link a central shrine island with a raised dais to two eastern anchor bastions. Pre-placed Earthan and Choir guards hold the lagoon center, and crossing the tidal shelf wakes the shrine's twin response waves.",
        "commander1Role": "Cantor Ilun & the First Voice — Procession anchors, shield line and bridge wardens",
        "commander2Role": "Quill & the Draughtsman — Surveyor escort, Echo flank and shrine stabilization",
    },
    "coop.08": {
        "levelKind": "Boss Finale",
        "briefing": "The Heart of the Long Garden. All four Registers hum around the dying star Hearth while the Quiet presses against the outer glass. Choose your coalition pair and storm the central spire: hold the Fifth Register Spire together, shatter both Old-Summons Bastions guarding it, and defeat the Curator's Harvest Arbiter Weavers. Two commanders, any peoples, one rewritten question.",
        "storyRecap": "The Grand Co-op Finale is a multi-phase boss arena in four concentric rings: moat, bridges, spire plaza and outer terraces. The Fifth Register Spire demands both commanders inside the central circle. Pre-placed Old-Summons Bastions hold the north and south wings of the plaza, two Harvest Arbiter Weavers guard the approaches, and entering the spire wakes a duel-stage response from the terraces.",
        "commander1Role": "Coalition Commander 1 — Choose any people; spire hold and bastion breach",
        "commander2Role": "Coalition Commander 2 — Choose any people; arbiter hunt and flank defense",
    },
}


def update_campaign(data_root: Path) -> None:
    campaign_path = data_root / "campaign" / "coop_campaign.json"
    campaign = json.loads(campaign_path.read_text(encoding="utf-8"))
    for mission in campaign["missions"]:
        mission_id = mission["id"]
        patch = MISSION_PATCHES[mission_id]
        mission.update(patch)
        if mission_id == "coop.01":
            objectives = mission["objectives"]
            for obj in objectives:
                if obj["id"] == "escort_ye":
                    obj["region"] = {"center": [23.5, 17.5], "radius": 3.5}
                elif obj["id"] == "hold_floodgate":
                    obj["region"] = {"center": [32.0, 16.5], "radius": 3.5}
            _patch_campaign_triggers(mission, {
                "crossing_ambush": (23.5, 17.5, 3.5),
                "floodgate_ally_tide": (32.0, 16.5, 3.5),
            })
        elif mission_id == "coop.02":
            for obj in mission["objectives"]:
                if obj["id"] == "anchor_west":
                    obj["region"] = {"center": [17.0, 14.0], "radius": 3.5}
                elif obj["id"] == "escort_ilun":
                    obj["region"] = {"center": [27.5, 14.0], "radius": 3.5}
            _patch_campaign_triggers(mission, {
                "mirror_contact": (17.0, 14.0, 3.5),
                "ally_flank": (27.5, 14.0, 3.5),
            })
        elif mission_id == "coop.03":
            for obj in mission["objectives"]:
                if obj["id"] == "hold_song_spire":
                    obj["region"] = {"center": [24.0, 16.0], "radius": 4.5}
            _patch_campaign_triggers(mission, {"spire_hold": (24.0, 16.0, 4.5)})
        elif mission_id == "coop.04a":
            objectives = mission["objectives"]
            for obj in objectives:
                if obj["id"] == "defend_caldera":
                    obj.update({
                        "kind": "defend_tagged_buildings",
                        "description": "Keep both Hearttrees of the Caldera nursery alive while the Understory rewrites its consent protocols",
                        "targetTicks": 2400,
                        "targetCount": 2,
                        "targetTag": "caldera_hearttree",
                        "primary": True,
                        "failOnLoss": True,
                    })
                    obj.pop("region", None)
            _patch_campaign_triggers(mission, {"rift_flank": (15.5, 14.0, 4.5)})
        elif mission_id == "coop.04b":
            for obj in mission["objectives"]:
                if obj["id"] == "survive_siege":
                    obj["targetTicks"] = 2400
                elif obj["id"] == "escort_quill":
                    obj["region"] = {"center": [27.0, 15.0], "radius": 4.5}
                elif obj["id"] == "hold_vault":
                    obj["region"] = {"center": [27.0, 15.0], "radius": 4.5}
            _patch_campaign_triggers(mission, {"vault_arrival": (27.0, 15.0, 4.5)})
        elif mission_id == "coop.05":
            objectives = mission["objectives"]
            for obj in objectives:
                if obj["id"] == "escort_shepherd":
                    obj["region"] = {"center": [24.0, 16.0], "radius": 5.0}
                elif obj["id"] == "break_usurpers":
                    obj.update({
                        "kind": "destroy_tagged_buildings",
                        "description": "Shatter both pre-placed Overchorus Reliquaries",
                        "targetCount": 2,
                        "targetTag": "overchorus_reliquary",
                        "primary": True,
                    })
            _patch_campaign_triggers(mission, {"amphitheater": (24.0, 16.0, 5.0)})
        elif mission_id == "coop.06":
            objectives = mission["objectives"]
            for obj in objectives:
                if obj["id"] == "break_sentinels":
                    obj.update({
                        "kind": "destroy_tagged_buildings",
                        "description": "Destroy both pre-placed Archive Command Nodes",
                        "targetCount": 2,
                        "targetTag": "archive_node",
                        "primary": True,
                    })
                elif obj["id"] == "anchor_memory":
                    obj["region"] = {"center": [23.5, 8.5], "radius": 3.5}
                elif obj["id"] == "anchor_margin":
                    obj["region"] = {"center": [23.5, 21.5], "radius": 3.5}
            _patch_campaign_triggers(mission, {
                "north_vault": (23.5, 8.5, 3.5),
                "south_prism": (23.5, 21.5, 3.5),
            })
        elif mission_id == "coop.07a":
            for obj in mission["objectives"]:
                if obj["id"] == "hold_gate":
                    obj["region"] = {"center": [24.0, 16.0], "radius": 5.0}
            _patch_campaign_triggers(mission, {
                "gate_open": (24.0, 16.0, 5.0),
                "canopy_surge": (24.0, 16.0, 5.0),
            })
        elif mission_id == "coop.07b":
            for obj in mission["objectives"]:
                if obj["id"] == "escort_draughtsman":
                    obj["region"] = {"center": [23.0, 15.0], "radius": 4.5}
                elif obj["id"] == "hold_lagoon":
                    obj["region"] = {"center": [23.0, 15.0], "radius": 4.5}
            _patch_campaign_triggers(mission, {"lagoon_shrine": (23.0, 15.0, 4.5)})
        elif mission_id == "coop.08":
            objectives = mission["objectives"]
            for obj in objectives:
                if obj["id"] == "fifth_register_spire":
                    obj["region"] = {"center": [24.0, 16.0], "radius": 5.0}
                elif obj["id"] == "break_old_summons":
                    obj.update({
                        "kind": "destroy_tagged_buildings",
                        "description": "Shatter both pre-placed Old-Summons Bastions locking the four Registers apart",
                        "targetCount": 2,
                        "targetTag": "old_summons_bastion",
                        "primary": True,
                    })
            _patch_campaign_triggers(mission, {"spire_join": (24.0, 16.0, 5.0)})
        else:
            raise ValueError(mission_id)
    campaign_path.write_text(json.dumps(campaign, indent=2) + "\n", encoding="utf-8")


def _patch_campaign_triggers(mission: dict, regions: dict[str, tuple[float, float, float]]) -> None:
    for trigger_def in mission.get("triggers", []):
        if trigger_def["id"] in regions:
            cx, cy, radius = regions[trigger_def["id"]]
            if "region" in trigger_def:
                trigger_def["region"] = {"center": [cx, cy], "radius": radius}
            if isinstance(trigger_def.get("action"), dict) and "region" in trigger_def["action"]:
                trigger_def["action"]["region"] = {"center": [cx, cy], "radius": radius}
    # Also keep timed/region dialogue triggers inside passable terrain if they carry regions.
    for trigger_def in mission.get("dialogue_triggers", []):
        _ = trigger_def


def main() -> None:
    parser = argparse.ArgumentParser(description="Regenerate the v2 co-op campaign maps and mission data.")
    parser.add_argument("--data", default=str(Path(__file__).resolve().parent.parent / "data"))
    args = parser.parse_args()
    data_root = Path(args.data).resolve()
    scenario_dir = data_root / "campaign" / "coop_scenarios"
    scenario_dir.mkdir(parents=True, exist_ok=True)

    for mission_id, builder in MAP_BUILDERS.items():
        scenario = builder()
        path = scenario_dir / f"{SCENARIO_IDS[mission_id]}.json"
        path.write_text(json.dumps(scenario, indent=2) + "\n", encoding="utf-8")
        print(f"wrote {path.name}: {scenario['width']}x{scenario['height']} "
              f"triggers={len(scenario['triggers'])} areas={len(scenario['areas'])} "
              f"preplaced={len(scenario['preplacedUnits'])}+{len(scenario['preplacedBuildings'])}")

    update_campaign(data_root)
    print("updated data/campaign/coop_campaign.json")


if __name__ == "__main__":
    main()
