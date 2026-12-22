#!/usr/bin/env python3
"""Compile & audit the Release B 'Branches' solo campaign (44 v3 maps + manifest v2).

Usage:
  python3 tools/build_campaign_content.py --audit
"""
from __future__ import annotations

import argparse
import json
import math
import sys
from collections import defaultdict
from pathlib import Path
from typing import Any

ROOT = Path(__file__).resolve().parents[1]
TOOLS = Path(__file__).resolve().parent
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import base_layout  # noqa: E402
from campaign_data import choir, earthans, finale, rorgh, unwritten  # noqa: E402
from campaign_data.builder import build_map  # noqa: E402
from campaign_data.common import (  # noqa: E402
    RACES,
    ROSTER_UNLOCKS,
    SPEAKER_VISUALS,
    asset_manifest,
    catalog_by_race,
    match_catalog,
    roster_for,
)

MISSION_MODULES = [earthans, choir, rorgh, unwritten, finale]
RACE_SUFFIX_ORDER = ("00", "01", "02", "03", "04", "05a", "05a2", "05b", "05b2", "06")
RACE_MISSION_ORDER = {
    race: [f"{race}.{suffix}" for suffix in RACE_SUFFIX_ORDER]
    for race in RACES
}
FINALI_ORDER = ["finale.00", "finale.01", "finale.02", "finale.03"]
ALL_MISSION_IDS = (
    RACE_MISSION_ORDER["earthans"]
    + RACE_MISSION_ORDER["choir"]
    + RACE_MISSION_ORDER["rorgh"]
    + RACE_MISSION_ORDER["unwritten"]
    + FINALI_ORDER
)
OPENING_PAIRS = {
    "earthans": ["earthans.artisan", "earthans.banner_guard"],
    "choir": ["choir.forager", "choir.wolfpack"],
    "rorgh": ["rorgh.pilgrim", "rorgh.willbearer"],
    "unwritten": ["unwritten.draughtsman", "unwritten.skirmisher"],
}
CANONICAL_LEDGER_FLAGS = [
    "earthans.cores_saved",
    "earthans.civilians_evacuated",
    "earthans.memory_choice",
    "earthans.grove_spared",
    "choir.consent_pact",
    "choir.bloomheart_held",
    "choir.rebel_pack_spared",
    "rorgh.first_refusal_honored",
    "rorgh.survivors_escorted",
    "rorgh.overchorus_broadcast_broken",
    "unwritten.village_anchored",
    "unwritten.theta_survivors_warned",
    "unwritten.mirrors_stabilized",
    "unwritten.actual_people_saved",
]

HINGE_EVENTS = [
    {
        "id": "ashfall_landing",
        "name": "Ashfall Landing",
        "description": "The first landing on the Hearthline: Earthan beachhead, Choir root defense, and Rorgh rescue fleet misread as invasion.",
        "perspectives": [
            {"missionId": "earthans.01", "race": "earthans", "label": "Beachhead under the first Choir defense"},
            {"missionId": "choir.01", "race": "choir", "label": "Root defense against the Concord burn"},
            {"missionId": "rorgh.01", "race": "rorgh", "label": "Plague-ark rescue misread as invasion"},
        ],
        "sharedAnchors": ["crater_ridge", "landing_beacon", "burned_eastern_grove"],
    },
    {
        "id": "unwriting_of_platform_theta",
        "name": "Unwriting of Platform Theta",
        "description": "Platform Theta's defense platform is unwritten with its Earthan crew aboard, while every other people answers the same fall.",
        "perspectives": [
            {"missionId": "earthans.02", "race": "earthans", "label": "Evacuation under breach"},
            {"missionId": "earthans.03", "race": "earthans", "label": "The Memory Vault remembers the lost"},
            {"missionId": "choir.02", "race": "choir", "label": "Tending survivors and grove fallout"},
            {"missionId": "rorgh.02", "race": "rorgh", "label": "Welcoming the stranded crew"},
            {"missionId": "unwritten.01", "race": "unwritten", "label": "Quill's first atrocity"},
        ],
        "sharedAnchors": ["platform_theta_hull", "distress_pylon", "timestamp_t_plus_04_12"],
    },
    {
        "id": "understory_cull",
        "name": "The Understory Cull",
        "description": "The Understory orders a cull to save the whole grove, and rebel packs refuse its arithmetic.",
        "perspectives": [
            {"missionId": "earthans.04", "race": "earthans", "label": "The Protectorate sees a feral surge"},
            {"missionId": "choir.03", "race": "choir", "label": "Rebel packs refuse the cull"},
            {"missionId": "choir.04", "race": "choir", "label": "Restraint or cull before the burn"},
            {"missionId": "rorgh.05a", "race": "rorgh", "label": "Listening-grove mediation"},
            {"missionId": "unwritten.03", "race": "unwritten", "label": "Thin-place bleed into the culled woods"},
        ],
        "sharedAnchors": ["hearttree_clearing", "rebel_chorus_marker"],
    },
    {
        "id": "forced_welcomes",
        "name": "Forced Welcomes (Overchorus)",
        "description": "The Overchorus forces Welcomes on holdouts while the First Voice and other peoples insist that communion must still ask.",
        "perspectives": [
            {"missionId": "earthans.05a", "race": "earthans", "label": "The open gate"},
            {"missionId": "earthans.05b", "race": "earthans", "label": "The sealed border"},
            {"missionId": "choir.05a2", "race": "choir", "label": "The Asking Grove raid"},
            {"missionId": "rorgh.03", "race": "rorgh", "label": "Breaking the Overchorus broadcast"},
            {"missionId": "rorgh.04", "race": "rorgh", "label": "The First Voice chooses toleration"},
            {"missionId": "rorgh.05b", "race": "rorgh", "label": "The Overchorus Ascendant"},
            {"missionId": "unwritten.04", "race": "unwritten", "label": "The Redactor cites the Overchorus"},
        ],
        "sharedAnchors": ["chorus_relay_spire", "holdout_sanctuary"],
    },
]

DIFFICULTY_PRESETS = [
    {
        "id": "story",
        "name": "Story",
        "waveIntervalMultiplier": 1.3,
        "enemyHpMultiplier": 0.8,
        "enemyDamageMultiplier": 0.75,
        "bonusTimerMultiplier": 1.25,
        "heroDurabilityMultiplier": 1.25,
    },
    {
        "id": "standard",
        "name": "Standard",
        "waveIntervalMultiplier": 1.0,
        "enemyHpMultiplier": 1.0,
        "enemyDamageMultiplier": 1.0,
        "bonusTimerMultiplier": 1.0,
        "heroDurabilityMultiplier": 1.0,
    },
    {
        "id": "veteran",
        "name": "Veteran",
        "waveIntervalMultiplier": 0.86,
        "enemyHpMultiplier": 1.15,
        "enemyDamageMultiplier": 1.15,
        "bonusTimerMultiplier": 0.9,
        "heroDurabilityMultiplier": 1.0,
    },
    {
        "id": "master",
        "name": "Master",
        "waveIntervalMultiplier": 0.7,
        "enemyHpMultiplier": 1.35,
        "enemyDamageMultiplier": 1.35,
        "bonusTimerMultiplier": 0.75,
        "heroDurabilityMultiplier": 1.0,
    },
]


def _doctrine(doctrine_id, race, tier, name, description, options) -> dict[str, Any]:
    return {
        "id": doctrine_id,
        "raceId": race,
        "tier": tier,
        "name": name,
        "description": description,
        "options": [
            {
                "id": option_id,
                "name": option_name,
                "description": option_desc,
                "modifiers": modifiers,
            }
            for option_id, option_name, option_desc, modifiers in options
        ],
        "unlockCriteria": f"Complete {race}.04 or earn a bonus objective in {race}.",
    }


DOCTRINES = [
    _doctrine(
        "earthans.memory.oathbound", "earthans", 1,
        "Memory Doctrines — Oathbound Stand", "Standards and banners shelter the line.",
        [
            ("earthans.memory.oathbound_standards", "Oathbound Standards", "Banner auras reach farther and grant sturdier armor.",
             {"standard_aura_radius_multiplier": 1.25, "standard_hp_multiplier": 1.15}),
            ("earthans.memory.swift_decamp", "Swift Decamp", "Earthan structures relocate and assemble faster.",
             {"building_relocation_speed_multiplier": 1.35, "build_speed_multiplier": 1.12}),
        ],
    ),
    _doctrine(
        "earthans.memory.archive", "earthans", 2,
        "Memory Doctrines — Archive", "Choose what the archive illuminates.",
        [
            ("earthans.memory.archive_optics", "Archive Optics", "Augurs see farther and uncover more Insight.",
             {"vision_multiplier": 1.15, "insight_gain_multiplier": 1.2}),
            ("earthans.memory.bastion_masonry", "Bastion Masonry", "Structures endure longer under siege.",
             {"building_hp_multiplier": 1.15, "building_armor_bonus": 1.0}),
        ],
    ),
    _doctrine(
        "earthans.memory.living", "earthans", 3,
        "Memory Doctrines — Living Memory", "The Ark calls its people home.",
        [
            ("earthans.memory.living_memory", "Living Memory", "Artisans mend and construct with practiced speed.",
             {"worker_repair_multiplier": 1.4, "worker_build_multiplier": 1.1}),
            ("earthans.memory.call_of_the_ark", "Call of the Ark", "Every muster answers with extra militia.",
             {"militia_grant_bonus": 4.0, "production_speed_multiplier": 1.08}),
        ],
    ),
    _doctrine(
        "choir.succession.rootbound", "choir", 1,
        "Succession Doctrines — Rootbound", "The grove decides how it grows.",
        [
            ("choir.succession.deep_roots", "Deep Roots", "Canopy networks spread farther and heal faster.",
             {"canopy_radius_multiplier": 1.15, "regen_multiplier": 1.2}),
            ("choir.succession.wild_flight", "Wild Flight", "Packs move with quicker, leaner stride.",
             {"pack_speed_multiplier": 1.12, "morph_speed_multiplier": 1.15}),
        ],
    ),
    _doctrine(
        "choir.succession.bloom", "choir", 2,
        "Succession Doctrines — Bloom", "Abundance and appetite in balance.",
        [
            ("choir.succession.molting_bloom", "Molting Bloom", "Morphs and broods come faster.",
             {"brood_speed_multiplier": 1.2, "upgrade_speed_multiplier": 1.1}),
            ("choir.succession.thornwall", "Thornwall", "Living structures bristle with defense.",
             {"building_hp_multiplier": 1.12, "lattice_armor_bonus": 1.0}),
        ],
    ),
    _doctrine(
        "choir.succession.commonwealth", "choir", 3,
        "Succession Doctrines — Commonwealth", "The forest speaks as one.",
        [
            ("choir.succession.understory_counsel", "Understory Counsel", "Succession changes cost less and finish sooner.",
             {"succession_cost_multiplier": 0.8, "succession_speed_multiplier": 1.2}),
            ("choir.succession.spore_communion", "Spore Communion", "Seed charges recover faster and hit harder.",
             {"seed_regen_multiplier": 0.75, "ability_damage_multiplier": 1.08}),
        ],
    ),
    _doctrine(
        "rorgh.communion.open_hand", "rorgh", 1,
        "Communion Doctrines — Open Hand", "Welcome is a discipline of consent.",
        [
            ("rorgh.communion.open_welcome", "Open Welcome", "Welcomes last longer and teach more.",
             {"welcome_duration_multiplier": 1.25, "testimony_gain_multiplier": 1.15}),
            ("rorgh.communion.processional_industry", "Processional Industry", "Relay lattices extend farther and build faster.",
             {"procession_radius_multiplier": 1.15, "build_speed_multiplier": 1.12}),
        ],
    ),
    _doctrine(
        "rorgh.communion.liturgy", "rorgh", 2,
        "Communion Doctrines — Liturgy", "Choose the shape of the chorus.",
        [
            ("rorgh.communion.radiance_doctrine", "Radiance Doctrine", "Hymns and censers burn brighter.",
             {"ability_damage_multiplier": 1.12, "vision_multiplier": 1.1}),
            ("rorgh.communion.chorus_ward", "Chorus Ward", "The lattice shields its members more tightly.",
             {"lattice_armor_bonus": 1.0, "shield_regen_multiplier": 1.2}),
        ],
    ),
    _doctrine(
        "rorgh.communion.one_choir", "rorgh", 3,
        "Communion Doctrines — One Choir", "Unity must still ask.",
        [
            ("rorgh.communion.shepherds_grace", "Shepherd's Grace", "Shepherds and heralds move with purpose.",
             {"hero_durability_multiplier": 1.2, "production_speed_multiplier": 1.08}),
            ("rorgh.communion.reliquary_bounty", "Reliquary Bounty", "The Reliquary yields deeper reserves and raises its works faster.",
             {"resource_gain_multiplier": 1.12, "build_speed_multiplier": 1.06}),
        ],
    ),
    _doctrine(
        "unwritten.margin.draft", "unwritten", 1,
        "Possibility Doctrines — Draft", "The page can be redrawn.",
        [
            ("unwritten.margin.echo_drafting", "Echo Drafting", "Drafts complete faster and echoes endure.",
             {"build_speed_multiplier": 1.15, "echo_durability_multiplier": 1.25}),
            ("unwritten.margin.frame_anchors", "Frame Anchors", "Frames reach farther and steady the advance.",
             {"frame_radius_multiplier": 1.2, "frame_speed_multiplier": 1.1}),
        ],
    ),
    _doctrine(
        "unwritten.margin.redline", "unwritten", 2,
        "Possibility Doctrines — Redline", "What is written can be unwritten.",
        [
            ("unwritten.margin.editorial_cycle", "Editorial Cycle", "Revisions recover faster and reveal more.",
             {"revision_cooldown_multiplier": 0.8, "insight_gain_multiplier": 1.15}),
            ("unwritten.margin.advance_grace", "Advance Grace", "Debt accumulates more slowly and with less surcharge.",
             {"max_debt_multiplier": 1.25, "advance_surcharge_multiplier": 0.85}),
        ],
    ),
    _doctrine(
        "unwritten.margin.fifth_register", "unwritten", 3,
        "Possibility Doctrines — Fifth Register", "A future chosen, not merely kept open.",
        [
            ("unwritten.margin.unfinished_accord", "Unfinished Accord", "Duality strengthens as forces cooperate.",
             {"echo_damage_ratio_multiplier": 1.2, "production_speed_multiplier": 1.08}),
            ("unwritten.margin.erasure_arts", "Erasure Arts", "Erasers and skirmishers strike with precision.",
             {"ability_damage_multiplier": 1.12, "pack_speed_multiplier": 1.06}),
        ],
    ),
]

INTERMISSION_CONVERSATIONS = {
    "earthans.deck.after_00": {
        "title": "The Chancery Deck — First Watch",
        "lines": [
            ("Chancellor Wen Sora", "A seed vault, a Quiet breach, and a signal from a garden that should not exist."),
            ("Archivist Ye", "Whatever we found in the dark, it knows how to remember. That is either an invitation or a warning."),
        ],
    },
    "earthans.deck.after_04": {
        "title": "The Chancery Deck — The Protectorate Question",
        "lines": [
            ("General Han Rui", "The fleet wants a border. The refugees want a gate. I want to know who we are when nobody is watching."),
            ("Chancellor Wen Sora", "We are the people who kept their promise to the dead. Let us find out what that means for the living."),
        ],
    },
    "earthans.deck.grove_spared": {
        "title": "The Chancery Deck — The Open Grove",
        "lines": [
            ("Archivist Ye", "You held the open grove at the Protectorate crossing. The refugees heard that mercy and came to the gate."),
            ("Chancellor Wen Sora", "Then let us keep that gate open, and let mercy be policy instead of accident."),
        ],
    },
    "earthans.deck.after_06": {
        "title": "The Chancery Deck — The Sanctuary",
        "lines": [
            ("Archivist Ye", "The Sanctuary remembers every name, and still the living have to choose what to do with them."),
            ("Chancellor Wen Sora", "Then we choose with our eyes open. No false promise is worth the wall that keeps it."),
        ],
    },
    "choir.deck.after_00": {
        "title": "The Heartgrove Canopy — Nursery Watch",
        "lines": [
            ("Sable-of-Nine-Flights", "Three blooms woke and the grove is still singing. The Understory asked before it cut."),
            ("the Understory", "I am learning that caring for the whole begins with listening to one root."),
        ],
    },
    "choir.deck.after_00_consent": {
        "title": "The Heartgrove Canopy — Consent Pact",
        "lines": [
            ("Mother Thistle", "The packs heard the Understory ask. That is a sound the canopy has never made before."),
            ("Sable-of-Nine-Flights", "Let it become a habit, not a single mercy."),
        ],
    },
    "choir.deck.after_06": {
        "title": "The Heartgrove Canopy — The Great Bloom",
        "lines": [
            ("the Understory", "I asked the forest and it answered yes. I am still learning how to hear its names."),
            ("Sable-of-Nine-Flights", "Then keep listening. A commonwealth that forgets names is only a bigger appetite."),
        ],
    },
    "rorgh.deck.after_00": {
        "title": "The Chorus Sanctum — Mercy of Tides",
        "lines": [
            ("Cantor Ilun", "We brought the dying to the lens, and one refused. The First Voice let them walk."),
            ("the First Voice", "A welcome with a locked door is only a capture. We will do better."),
        ],
    },
    "rorgh.deck.after_04": {
        "title": "The Chorus Sanctum — The First Voice",
        "lines": [
            ("the First Voice", "I heard a no in the synod terrace, and I did not die from hearing it."),
            ("Cantor Ilun", "That is the first lesson of consent. The second is learning to keep asking."),
        ],
    },
    "rorgh.deck.after_06": {
        "title": "The Chorus Sanctum — The One Choir",
        "lines": [
            ("the First Voice", "The Harvest is over, and no one is outside to prune. Let us make sure there is still a door."),
            ("Cantor Ilun", "No one was alone. Let no one be only themselves either."),
        ],
    },
    "unwritten.deck.after_00": {
        "title": "The Drafting Margin — The Margin Between",
        "lines": [
            ("Quill", "The village had one real morning. It was small, and it was enough to know it existed."),
            ("the Draughtsman", "A possibility becomes real when someone chooses it. Remember that before the next red pen falls."),
        ],
    },
    "unwritten.deck.after_04": {
        "title": "The Drafting Margin — The Redactor's Draft",
        "lines": [
            ("the Redactor", "The Earthan anchors were a certainty crowding the margin. I made room."),
            ("Quill", "Room made out of actual people is not a draft. It is an erasure."),
        ],
    },
    "unwritten.deck.after_06": {
        "title": "The Drafting Margin — The Open Sea",
        "lines": [
            ("the Draughtsman", "No one's tomorrow was decided. The sea is open, and it is full of people waking up in different todays."),
            ("Quill", "Then let us make sure every one of those todays has room for someone else."),
        ],
    },
    "finale.epilogue.fifth_register": {
        "title": "The Long Garden — The Fifth Register",
        "lines": [
            ("the Curator", "What shall we try next?"),
            ("Quill", "Something none of us could write alone. Let us keep trying."),
        ],
    },
    "finale.epilogue.unfinished_accord": {
        "title": "The Long Garden — The Unfinished Accord",
        "lines": [
            ("Chancellor Wen Sora", "We opened the garden enough to breathe. The rest is still a draft."),
            ("the First Voice", "An unfinished accord is still an accord. Let us not mistake it for a wall."),
        ],
    },
    "finale.epilogue.costly_dawn": {
        "title": "The Long Garden — A Costly Dawn",
        "lines": [
            ("Sable-of-Nine-Flights", "The old Summons is broken. The dawn came at a price the living are still counting."),
            ("Quill", "We survived. Now let us remember what we could not save."),
        ],
    },
}


def _intermission(inter_id, race, title, condition, conversations):
    return {
        "id": inter_id,
        "raceId": race,
        "title": title,
        "condition": condition,
        "conversationIds": conversations,
    }


def _if_completed(mission_id: str) -> dict[str, Any]:
    return {
        "kind": "ifVariable",
        "variableName": f"campaign.completed.{mission_id}",
        "value": 1,
    }


def _if_flag(flag: str, value: int = 1) -> dict[str, Any]:
    return {"kind": "ifCampaignFlag", "flagName": flag, "value": value}


INTERMISSIONS = [
    _intermission("intermission.earthans.after_00", "earthans", "The Chancery Deck — First Watch", _if_completed("earthans.00"), ["earthans.deck.after_00"]),
    _intermission("intermission.earthans.after_04", "earthans", "The Chancery Deck — The Protectorate Question", _if_completed("earthans.04"), ["earthans.deck.after_04"]),
    _intermission("intermission.earthans.after_06", "earthans", "The Chancery Deck — The Sanctuary", _if_completed("earthans.06"), ["earthans.deck.after_06"]),
    _intermission("intermission.earthans.grove_spared", "earthans", "The Chancery Deck — The Open Grove", _if_flag("earthans.grove_spared", 1), ["earthans.deck.grove_spared"]),
    _intermission("intermission.choir.after_00", "choir", "The Heartgrove Canopy — Nursery Watch", _if_completed("choir.00"), ["choir.deck.after_00"]),
    _intermission("intermission.choir.consent_pact", "choir", "The Heartgrove Canopy — Consent Pact", _if_flag("choir.consent_pact", 2), ["choir.deck.after_00_consent"]),
    _intermission("intermission.choir.after_06", "choir", "The Heartgrove Canopy — The Great Bloom", _if_flag("choir.great_bloom_promise", 2), ["choir.deck.after_06"]),
    _intermission("intermission.rorgh.after_00", "rorgh", "The Chorus Sanctum — Mercy of Tides", _if_completed("rorgh.00"), ["rorgh.deck.after_00"]),
    _intermission("intermission.rorgh.after_04", "rorgh", "The Chorus Sanctum — The First Voice", _if_flag("rorgh.first_refusal_honored", 2), ["rorgh.deck.after_04"]),
    _intermission("intermission.rorgh.after_06", "rorgh", "The Chorus Sanctum — The One Choir", _if_flag("rorgh.one_choir_promise", 2), ["rorgh.deck.after_06"]),
    _intermission("intermission.unwritten.after_00", "unwritten", "The Drafting Margin — The Margin Between", _if_completed("unwritten.00"), ["unwritten.deck.after_00"]),
    _intermission("intermission.unwritten.after_04", "unwritten", "The Drafting Margin — The Redactor's Draft", _if_flag("unwritten.actual_people_saved", 1), ["unwritten.deck.after_04"]),
    _intermission("intermission.unwritten.after_06", "unwritten", "The Drafting Margin — The Open Sea", _if_flag("unwritten.open_sea_promise", 2), ["unwritten.deck.after_06"]),
    _intermission("intermission.finale.fifth_register", "finale", "The Long Garden — The Fifth Register", _if_flag("finale.fifth_register", 1), ["finale.epilogue.fifth_register"]),
    _intermission("intermission.finale.unfinished_accord", "finale", "The Long Garden — The Unfinished Accord", _if_flag("finale.unfinished_accord", 1), ["finale.epilogue.unfinished_accord"]),
    _intermission("intermission.finale.costly_dawn", "finale", "The Long Garden — A Costly Dawn", _if_flag("finale.costly_dawn", 1), ["finale.epilogue.costly_dawn"]),
]

TRIALS = [
    {
        "id": "accelerating_quiet",
        "name": "Accelerating Quiet",
        "description": "Creeping Quiet rifts expand faster and cut deeper across every campaign map.",
        "unlockRequirement": "Complete any race arc (earthans.06, choir.06, rorgh.06 or unwritten.06).",
        "mutators": [
            {"kind": "quiet_expand_multiplier", "amount": 1.75},
            {"kind": "quiet_severity_multiplier", "amount": 1.25},
        ],
    },
    {
        "id": "one_draft",
        "name": "One Draft",
        "description": "No hero revives, and every campaign launch starts with half its resources.",
        "unlockRequirement": "Complete rorgh.06.",
        "mutators": [
            {"kind": "hero_revive_disabled", "amount": 1.0},
            {"kind": "starting_resources_multiplier", "amount": 0.5},
        ],
    },
    {
        "id": "inverted_register",
        "name": "Inverted Register",
        "description": "Play a campaign mission using another faction's army and register.",
        "unlockRequirement": "Complete all four race arcs.",
        "mutators": [{"kind": "inverted_roster", "amount": 1.0}],
    },
    {
        "id": "speed_of_the_hearth",
        "name": "Speed of the Hearth",
        "description": "Enemy waves arrive 20% faster while production answers slightly quicker.",
        "unlockRequirement": "Complete finale.00.",
        "mutators": [
            {"kind": "wave_interval_multiplier", "amount": 0.8},
            {"kind": "production_speed_multiplier", "amount": 1.1},
        ],
    },
]

GROUPS = [
    {"id": "earthans", "name": "Earthans — Memory", "race": "earthans", "raceId": "earthans", "act": "ACT 0-III", "description": "The Concord answers the Summons in search of a sanctuary for its billions."},
    {"id": "choir", "name": "Choir — Succession", "race": "choir", "raceId": "choir", "act": "ACT 0-III", "description": "The Heartgrove roots the first world and learns that care must ask."},
    {"id": "rorgh", "name": "Rorgh — Communion", "race": "rorgh", "raceId": "rorgh", "act": "ACT 0-III", "description": "The Communion arrives as rescuers and discovers the cost of forced Welcome."},
    {"id": "unwritten", "name": "Unwritten — Possibility", "race": "unwritten", "raceId": "unwritten", "act": "ACT 0-III", "description": "The Margin's pruned possibilities fight to stay actual without becoming the Curator."},
    {"id": "finale", "name": "Finale — The Fifth Register", "race": "finale", "raceId": "finale", "act": "FINALE", "description": "All four registers rewrite the Curator instead of destroying it."},
]


def collect_specs() -> list[dict[str, Any]]:
    specs: list[dict[str, Any]] = []
    for module in MISSION_MODULES:
        specs.extend(module.MISSIONS)
    by_id = {spec["id"]: spec for spec in specs}
    missing = [mid for mid in ALL_MISSION_IDS if mid not in by_id]
    extra = [mid for mid in by_id if mid not in ALL_MISSION_IDS]
    if missing or extra:
        raise RuntimeError(f"Mission ids mismatch: missing={missing} extra={extra}")
    # Canonical progression order: 00..04, then a branch (05a -> 05a2), the b
    # branch (05b -> 05b2), and the ending 06; the Finale keeps its own 0..3 order.
    for race in RACES:
        for index, suffix in enumerate(RACE_SUFFIX_ORDER):
            by_id[f"{race}.{suffix}"]["order"] = index
    for index, mission_id in enumerate(FINALI_ORDER):
        by_id[mission_id]["order"] = index
    return [by_id[mid] for mid in ALL_MISSION_IDS]


def _legacy_dialogue(spec: dict[str, Any]) -> list[dict[str, Any]]:
    lines = []
    tick = 0
    for group in ("intro", "escalation", "resolution", "region"):
        for speaker, text in spec["lines"].get(group, []):
            lines.append({"tick": tick, "speaker": speaker, "text": text})
            tick += 180
    return lines


def build_manifest(specs_by_id: dict[str, dict[str, Any]], maps_by_id: dict[str, dict[str, Any]]) -> dict[str, Any]:
    branch_outcome = {
        "earthans": ("open_sanctuary", "protectorate_line"),
        "choir": ("restraint", "cull"),
        "rorgh": ("tolerate_refusal", "overchorus_line"),
        "unwritten": ("quill_path", "redactor_path"),
    }
    branch_done = {
        "earthans": ("open_gate_complete", "protectorate_complete"),
        "choir": ("listening_complete", "harvest_complete"),
        "rorgh": ("open_hand_complete", "overchorus_complete"),
        "unwritten": ("quill_complete", "redactor_complete"),
    }
    branch_deep_done = {
        "earthans": ("long_table_kept", "walled_road_complete"),
        "choir": ("asking_grove_answered", "red_canopy_complete"),
        "rorgh": ("second_voice_kept", "silent_choir_complete"),
        "unwritten": ("letters_delivered", "clean_page_complete"),
    }
    missions: list[dict[str, Any]] = []
    for mission_id in ALL_MISSION_IDS:
        spec = specs_by_id[mission_id]
        map_doc = maps_by_id[mission_id]
        story = map_doc["story"]
        entry: dict[str, Any] = {
            "id": mission_id,
            "mapId": map_doc["id"],
            "scenario": map_doc["id"],
            "group": spec["group"],
            "act": story["act"],
            "order": story["order"],
            "race": story["race"],
            "name": story["title"],
            "title": story["title"],
            "enemyRace": story["enemyRace"],
            "enemyAiCount": story["enemyAiCount"],
            "aiDifficulty": story["aiDifficulty"],
            "briefing": story["briefing"],
            "storyRecap": story["storyRecap"],
            "levelKind": story["levelKind"],
            "parTicks": story["parTicks"],
            "startingResources": story["startingResources"],
            "startingForces": story["startingForces"],
            "failOnHeadquartersLoss": story["failOnHeadquartersLoss"],
            "requiresMissions": list(story.get("requiresMissions", [])),
            "unlockedByDefault": mission_id in {f"{race}.00" for race in RACES},
            "dialogue": _legacy_dialogue(spec),
            "difficultyScaling": story["difficultyScaling"],
        }
        if story.get("hingeEventId"):
            entry["hingeEventId"] = story["hingeEventId"]
        if story.get("alliedAi"):
            entry["alliedAi"] = list(story["alliedAi"])
        if mission_id.endswith(".05a"):
            race = mission_id.split(".")[0]
            entry["requiresOutcomes"] = [{"missionId": f"{race}.04", "outcomeId": branch_outcome[race][0]}]
        elif mission_id.endswith(".05b"):
            race = mission_id.split(".")[0]
            entry["requiresOutcomes"] = [{"missionId": f"{race}.04", "outcomeId": branch_outcome[race][1]}]
        elif mission_id.endswith(".05a2"):
            race = mission_id.split(".")[0]
            entry["requiresOutcomes"] = [{"missionId": f"{race}.05a", "outcomeId": branch_done[race][0]}]
        elif mission_id.endswith(".05b2"):
            race = mission_id.split(".")[0]
            entry["requiresOutcomes"] = [{"missionId": f"{race}.05b", "outcomeId": branch_done[race][1]}]
        elif mission_id.endswith(".06"):
            race = mission_id.split(".")[0]
            entry["requiresOutcomes"] = [
                {"missionId": f"{race}.05a2", "outcomeId": branch_deep_done[race][0]},
                {"missionId": f"{race}.05b2", "outcomeId": branch_deep_done[race][1]},
            ]
        missions.append(entry)
    return {
        "schemaVersion": 2,
        "title": "Vibecraft — The Hearthline: Voices",
        "author": "Vibecraft",
        "version": "1.0.0",
        "description": "Release B solo campaign: four Act 0 prologues, four ten-mission branch-deepening race arcs, and the four-mission Fifth Register finale.",
        "coverArtId": "keyart_bg_hearthline_default",
        "groups": GROUPS,
        "missions": missions,
        "hingeEvents": HINGE_EVENTS,
        "difficulties": DIFFICULTY_PRESETS,
        "doctrines": DOCTRINES,
        "intermissions": INTERMISSIONS,
        "intermissionConversations": INTERMISSION_CONVERSATIONS,
        "trials": TRIALS,
    }


def compile_content(data_root: Path, write: bool = True) -> tuple[dict[str, dict[str, Any]], dict[str, Any]]:
    specs = collect_specs()
    specs_by_id = {spec["id"]: spec for spec in specs}
    maps_by_id: dict[str, dict[str, Any]] = {}
    scenario_dir = data_root / "match" / "scenarios"
    for spec in specs:
        document = build_map(spec)
        maps_by_id[spec["id"]] = document
        if write:
            target = scenario_dir / f"{document['id']}.json"
            target.write_text(json.dumps(document, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    manifest = build_manifest(specs_by_id, maps_by_id)
    if write:
        campaign_path = data_root / "campaign" / "poc_campaign.json"
        campaign_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    return maps_by_id, manifest


class Audit:
    def __init__(self) -> None:
        self.errors: list[str] = []
        self.warnings: list[str] = []
        self.stats: dict[str, Any] = defaultdict(int)
        self.info: dict[str, Any] = {}

    def error(self, message: str) -> None:
        self.errors.append(message)

    def warn(self, message: str) -> None:
        self.warnings.append(message)

    def check(self, condition: bool, message: str) -> None:
        if not condition:
            self.error(message)


def _map_asset_ids() -> tuple[set[str], set[str], set[str]]:
    manifest = asset_manifest()
    all_ids: set[str] = set()
    video_ids: set[str] = set()
    audio_ids: set[str] = set()
    for portrait in manifest.get("portraits", []):
        for key in ("id", "gameId", "file"):
            value = portrait.get(key)
            if isinstance(value, str) and value:
                all_ids.add(value)
                all_ids.add(Path(value).stem)
                if key == "id" and "video" in portrait:
                    video_ids.add(value)
                if "video" in portrait and key == "file":
                    video_ids.add(value)
                    video_ids.add(Path(value).stem)
    for audio in manifest.get("audio", []):
        for key in ("id", "file"):
            value = audio.get(key)
            if isinstance(value, str) and value:
                audio_ids.add(value)
                audio_ids.add(Path(value).stem)
    return all_ids, video_ids, audio_ids


def run_audits(data_root: Path, maps_by_id: dict[str, dict[str, Any]], manifest: dict[str, Any]) -> Audit:
    audit = Audit()
    catalog = match_catalog()
    catalog_race = catalog_by_race()
    catalog_units = set(catalog["unitStats"].keys())
    catalog_buildings = {entry["id"]: entry for entry in catalog["buildings"]}
    catalog_upgrades = {entry["id"] for entry in catalog["upgrades"]}
    catalog_addons = {entry["id"] for entry in catalog["addons"]}
    asset_ids, video_ids, audio_ids = _map_asset_ids()
    specs_by_id = {spec["id"]: spec for spec in collect_specs()}

    # Basic mission counts / files.
    audit.stats["missions"] = len(maps_by_id)
    for race in RACES:
        count = sum(1 for mid in maps_by_id if mid.startswith(race + "."))
        audit.stats[f"missions_{race}"] = count
        audit.check(count == 10, f"Race '{race}' has {count} missions, expected 10")
    finale_count = sum(1 for mid in maps_by_id if mid.startswith("finale."))
    audit.stats["missions_finale"] = finale_count
    audit.check(finale_count == 4, f"Finale has {finale_count} missions, expected 4")
    audit.check(set(maps_by_id) == set(ALL_MISSION_IDS), "Mission ID set does not match the 44 Release B IDs")

    scenario_refs = {entry["scenario"] for entry in manifest["missions"]}
    audit.check(len(manifest["missions"]) == 44, "Manifest must list 44 missions")
    for mission in manifest["missions"]:
        map_doc = maps_by_id[mission["id"]]
        audit.check(map_doc["id"] == mission["mapId"] == mission["scenario"], f"Manifest mapId mismatch for {mission['id']}")
        audit.check(mission["mapId"] in scenario_refs, f"Manifest scenario mismatch for {mission['id']}")
        scenario_path = data_root / "match" / "scenarios" / f"{mission['mapId']}.json"
        audit.check(scenario_path.exists(), f"Missing scenario JSON for {mission['id']}: {scenario_path}")
        if scenario_path.exists():
            try:
                json.loads(scenario_path.read_text(encoding="utf-8"))
            except Exception as exc:  # noqa: BLE001
                audit.error(f"Invalid JSON for {scenario_path}: {exc}")

    # Base layout audit whenever economy exists.
    for mid, doc in maps_by_id.items():
        spec = specs_by_id[mid]
        if spec.get("economy", True):
            base_sites = doc.get("baseSites", [])
            audit.check(bool(base_sites), f"{mid}: economy mission missing baseSites")
            starts = [entry["center"] for entry in doc.get("starts", [])]
            nodes = [{"kind": n["kind"], "position": n["position"], "amount": n["amount"]} for n in doc.get("nodes", [])]
            issues = base_layout.validate_base_clusters(base_sites, starts, nodes, doc["terrain"], doc["elevation"])
            if issues:
                for issue in issues:
                    audit.error(f"{mid}: base layout: {issue}")
            audit.stats["base_sites"] += len(base_sites)
            audit.check(all(len(doc["starts"]) >= 2 for _ in [0]), f"{mid}: economy mission needs at least two starts")
        else:
            audit.check(not doc.get("starts"), f"{mid}: no-economy mission must have starts: []")
            audit.check(not doc.get("nodes"), f"{mid}: no-economy mission must have nodes: []")
            audit.check(not doc.get("baseSites"), f"{mid}: no-economy mission must not declare baseSites")
            audit.check(all(not slot.get("spawnDefaultHeadquarters", True) for slot in doc["players"]), f"{mid}: no-economy mission still spawns an HQ")

    # Roster reveal audit.
    reveal_by_race: dict[str, dict[str, set[str]]] = {race: {kind: set() for kind in ("units", "buildings", "upgrades", "addons")} for race in RACES}
    roster_reveal_events: list[tuple[str, str, str]] = []
    for mid in ALL_MISSION_IDS:
        doc = maps_by_id[mid]
        spec = specs_by_id[mid]
        if mid.startswith("finale."):
            race = doc["story"]["race"]
            expected = roster_for(race, "finale")
            suffix = "finale"
        else:
            race = mid.split(".")[0]
            suffix = mid.split(".", 1)[1]
            expected = roster_for(race, suffix)
        slot0 = doc["players"][0]
        roster = slot0.get("roster")
        audit.check(roster is not None, f"{mid}: player slot 0 must have an explicit roster allowlist")
        if roster is None:
            continue
        for kind in ("units", "buildings", "upgrades", "addons"):
            actual = list(roster.get(kind, []))
            exp = list(expected[kind])
            audit.check(set(actual) == set(exp), f"{mid}: {kind} roster {sorted(actual)} != expected cumulative {sorted(exp)}")
            audit.check(len(actual) == len(set(actual)), f"{mid}: duplicate {kind} roster entries")
            for entry in actual:
                reveal_by_race[race][kind].add(entry)
        if mid.endswith(".00") and not mid.startswith("finale."):
            audit.check(set(roster["units"]) == set(OPENING_PAIRS[race]), f"{mid}: Act 0 roster must be the opening pair")
            audit.check(roster.get("buildings", []) == [] and roster.get("upgrades", []) == [] and roster.get("addons", []) == [], f"{mid}: Act 0 roster must have no buildings/upgrades/addons")
        if mid.endswith(".06") or mid.startswith("finale."):
            for kind, all_ids in (
                ("units", catalog_units),
                ("buildings", set(catalog_buildings)),
                ("upgrades", catalog_upgrades),
                ("addons", catalog_addons),
            ):
                own = {entry for entry in all_ids if entry.startswith(race + ".")}
                audit.check(own.issubset(set(roster.get(kind, []))), f"{mid}: full roster missing {sorted(own - set(roster.get(kind, [])))}")
        # RequiresCanopy / RequiresProcessionPower sources.
        allowed_buildings = set(roster.get("buildings", []))
        preplaced_buildings = {
            entry["buildingType"]
            for entry in doc.get("preplacedBuildings", [])
            if entry.get("ownerSlot") == 0
        }
        for building_id in allowed_buildings:
            definition = catalog_buildings.get(building_id)
            if not definition:
                continue
            if definition.get("requiresCanopy"):
                has_canopy = any(
                    other != building_id
                    and (
                        (catalog_buildings.get(other, {}).get("canopyRadius") or 0) >= 5.0
                        or catalog_buildings.get(other, {}).get("role") == "headquarters"
                    )
                    for other in allowed_buildings
                ) or any(
                    (catalog_buildings.get(other, {}).get("canopyRadius") or 0) >= 5.0
                    for other in preplaced_buildings
                )
                audit.check(has_canopy, f"{mid}: roster building {building_id} requires Living Canopy with no canopy source")
            if definition.get("requiresProcessionPower"):
                has_relay = any(
                    (catalog_buildings.get(other, {}).get("processionRadius") or 0) >= 7.0
                    for other in allowed_buildings | preplaced_buildings
                )
                audit.check(has_relay, f"{mid}: roster building {building_id} requires Procession power with no Relay/Reliquary")
    for race in RACES:
        for kind, all_ids in (
            ("units", catalog_units),
            ("buildings", set(catalog_buildings)),
            ("upgrades", catalog_upgrades),
            ("addons", catalog_addons),
        ):
            own = {entry for entry in all_ids if entry.startswith(race + ".")}
            missing = own - reveal_by_race[race][kind]
            audit.check(not missing, f"Roster audit: race {race} {kind} never revealed: {sorted(missing)}")
            audit.stats[f"roster_{race}_{kind}"] = len(own)
    audit.info["roster_checks"] = "cumulative schedule matches catalog by 06/finale; no premature reveals"

    # Dialogue, bark, cast, sequence/camera, objectives, triggers audit.
    all_dialogue_texts: dict[str, str] = {}
    total_lines = 0
    total_barks = 0
    total_sequences = 0
    total_shots = 0
    for mid in ALL_MISSION_IDS:
        doc = maps_by_id[mid]
        spec = specs_by_id[mid]
        story = doc["story"]
        # Cast validity.
        cast_names: dict[str, str] = {}
        for member in story.get("cast", []):
            display = member.get("displayName")
            visual = member.get("portraitId") or member.get("flipbookId")
            audit.check(bool(display and visual), f"{mid}: cast member missing displayName or visual id")
            if visual:
                audit.check(visual in asset_ids, f"{mid}: cast visual '{visual}' not found in asset manifest")
            if display:
                cast_names[display] = visual
        # Dialogue lines in story sequences.
        mission_texts: list[str] = []
        seen_mission_texts: set[str] = set()
        dialogue_count = 0
        for sequence in doc.get("storySequences", []):
            for step in sequence.get("steps", []):
                if step.get("kind") != "dialogue":
                    continue
                text = step.get("text", "")
                speaker = step.get("speaker", "")
                visual = step.get("portraitOrFlipbookId")
                audit.check(0 < len(text) <= 220, f"{mid}: dialogue text length {len(text)} out of range: {text!r}")
                audit.check(len(speaker) <= 40, f"{mid}: speaker '{speaker}' over 40 chars")
                audit.check(speaker in cast_names, f"{mid}: speaker '{speaker}' missing from cast")
                audit.check(bool(visual) and visual in asset_ids, f"{mid}: dialogue visual '{visual}' not found in asset manifest")
                if text in seen_mission_texts:
                    audit.error(f"{mid}: duplicate dialogue line inside mission: {text!r}")
                seen_mission_texts.add(text)
                if text in all_dialogue_texts and all_dialogue_texts[text] != mid:
                    audit.error(f"Duplicate dialogue text across missions {all_dialogue_texts[text]} and {mid}: {text!r}")
                else:
                    all_dialogue_texts[text] = mid
                mission_texts.append(text)
                dialogue_count += 1
        # Also count trigger show_dialogue tasks as unique authored beats.
        trigger_extra_lines = 0
        for trigger in doc.get("triggers", []):
            for task in trigger.get("tasks", []):
                if task.get("kind") == "show_dialogue":
                    text = task.get("text", "")
                    speaker = task.get("speaker", "")
                    audit.check(0 < len(text) <= 220, f"{mid}: trigger dialogue length {len(text)} out of range")
                    audit.check(speaker in cast_names or speaker in SPEAKER_VISUALS, f"{mid}: trigger speaker '{speaker}' unknown")
                    if text in all_dialogue_texts and all_dialogue_texts[text] != mid:
                        audit.error(f"Duplicate trigger dialogue text across missions {all_dialogue_texts[text]} and {mid}: {text!r}")
                    else:
                        all_dialogue_texts[text] = mid
                    trigger_extra_lines += 1
        audit.check(dialogue_count >= 8, f"{mid}: only {dialogue_count} sequence dialogue lines (need >=8)")
        total_lines += dialogue_count + trigger_extra_lines
        audit.stats["sequence_dialogue_lines"] += dialogue_count
        audit.stats["trigger_dialogue_lines"] += trigger_extra_lines
        # Barks.
        barks = doc.get("storyBarks", [])
        audit.check(len(barks) >= 2, f"{mid}: only {len(barks)} storyBarks (need >=2)")
        bark_ids = set()
        video_barks = 0
        for bark in barks:
            audit.check(bark["id"] not in bark_ids, f"{mid}: duplicate bark id {bark['id']}")
            bark_ids.add(bark["id"])
            visual = bark.get("portraitOrFlipbookId")
            audit.check(visual in asset_ids, f"{mid}: bark visual '{visual}' not found in asset manifest")
            if visual in video_ids:
                video_barks += 1
            audit.check(0 < len(bark.get("text", "")) <= 220, f"{mid}: bark text length invalid for {bark['id']}")
            audit.check(bark.get("eventKind") in {
                "first_unit_trained", "first_building_built", "hero_low_hp", "objective_halfway",
                "boss_spotted", "quiet_surge", "ally_under_attack", "idle_nudge",
            }, f"{mid}: invalid bark eventKind {bark.get('eventKind')}")
        audit.check(video_barks >= 2, f"{mid}: needs >=2 flipbook barks referencing animated portraits/videos")
        total_barks += len(barks)
        # Camera & sequences.
        shots = doc.get("cameraShots", [])
        sequences = doc.get("storySequences", [])
        total_shots += len(shots)
        total_sequences += len(sequences)
        audit.check(len(sequences) >= 1, f"{mid}: missing storySequences")
        audit.check(len(shots) >= 2, f"{mid}: fewer than 2 camera shots")
        shot_by_id = {shot["id"]: shot for shot in shots}
        has_spline = False
        has_pov = False
        for shot in shots:
            mode = shot.get("mode")
            if mode in ("spline", "establishing"):
                has_spline = True
            if mode == "spline":
                audit.check(len(shot.get("keyframes", [])) >= 2, f"{mid}: spline shot {shot['id']} needs >=2 keyframes")
            if mode in ("unitPov", "overShoulder"):
                has_pov = True
                audit.check("eyeHeightRatio" in shot, f"{mid}: {mode} shot {shot['id']} missing eyeHeightRatio")
                fallback = shot.get("fallbackShotId")
                audit.check(bool(fallback) and fallback in shot_by_id, f"{mid}: {mode} shot {shot['id']} missing valid fallbackShotId")
                target = shot.get("target") or {}
                audit.check(target.get("kind") in ("tag", "unit") and bool(target.get("tag") or target.get("unitId")), f"{mid}: {mode} shot missing unit/tag target")
                if target.get("kind") == "tag":
                    tags = {u.get("tag") for u in doc.get("preplacedUnits", []) if u.get("tag")}
                    audit.check(target.get("tag") in tags, f"{mid}: camera tag target '{target.get('tag')}' not on a preplaced unit")
        audit.check(has_spline, f"{mid}: missing establishing/spline camera shot")
        audit.check(has_pov, f"{mid}: missing unitPov/overShoulder camera shot")
        tag_set = {u.get("tag") for u in doc.get("preplacedUnits", []) if u.get("tag")}
        area_ids = {a["id"] for a in doc.get("areas", [])}
        for sequence in sequences:
            shot_steps = [s for s in sequence.get("steps", []) if s.get("kind") == "cameraShot"]
            if shot_steps:
                audit.check(len(shot_steps) >= 1, f"{mid}: sequence {sequence['id']} camera steps invalid")
            for step in sequence.get("steps", []):
                if step.get("kind") in ("unitFace", "unitAnimate"):
                    tag = step.get("targetTag")
                    audit.check(tag in tag_set, f"{mid}: choreography step targets unknown tag {tag}")
                if step.get("kind") == "unitFace" and step.get("lookAtAreaId"):
                    audit.check(step["lookAtAreaId"] in area_ids, f"{mid}: unitFace area {step['lookAtAreaId']} missing")
                if step.get("kind") in ("cameraShot",):
                    audit.check(step.get("shotId") in shot_by_id, f"{mid}: sequence references unknown shot {step.get('shotId')}")
                if step.get("kind") == "dialogue" and step.get("condition", {}).get("kind") == "ifCampaignFlag":
                    flag = step["condition"].get("flagName") or step["condition"].get("variableName")
                    audit.check(bool(flag), f"{mid}: ifCampaignFlag condition missing flag")
        has_two_shot_sequence = any(
            sum(1 for s in seq.get("steps", []) if s.get("kind") == "cameraShot") >= 2 for seq in sequences
        )
        audit.check(has_two_shot_sequence, f"{mid}: no story sequence contains >=2 cameraShots")
        has_unit_face = any(s.get("kind") == "unitFace" for seq in sequences for s in seq.get("steps", []))
        has_unit_anim = any(s.get("kind") == "unitAnimate" for seq in sequences for s in seq.get("steps", []))
        audit.check(has_unit_face and has_unit_anim, f"{mid}: missing unitFace/unitAnimate actor choreography")
        # Objectives & outcomes.
        objectives = doc.get("objectives", [])
        audit.check(len(objectives) >= 2, f"{mid}: needs primary + bonus objectives")
        aux = [o for o in objectives if not o.get("primary", True)]
        audit.check(len(aux) >= 1, f"{mid}: missing optional bonus objective")
        objective_ids = [o["id"] for o in objectives]
        audit.check(len(objective_ids) == len(set(objective_ids)), f"{mid}: duplicate objective ids")
        for idx, objective in enumerate(objectives):
            audit.check(bool(objective.get("description")), f"{mid}: objective {objective.get('id')} missing description")
            for req in objective.get("requires", []):
                audit.check(req in objective_ids[:idx], f"{mid}: objective {objective['id']} requires later/missing {req}")
            if objective.get("areaId"):
                audit.check(objective["areaId"] in area_ids, f"{mid}: objective {objective['id']} unknown area {objective['areaId']}")
            if objective.get("unitType"):
                audit.check(objective["unitType"] in catalog_units, f"{mid}: objective {objective['id']} unknown unit {objective['unitType']}")
            if objective.get("buildingType"):
                audit.check(objective["buildingType"] in catalog_buildings, f"{mid}: objective {objective['id']} unknown building {objective['buildingType']}")
            if objective.get("upgradeId"):
                audit.check(objective["upgradeId"] in catalog_upgrades, f"{mid}: objective {objective['id']} unknown upgrade {objective['upgradeId']}")
        outcomes = story.get("outcomes", [])
        audit.check(len(outcomes) >= 2, f"{mid}: needs at least two outcomes")
        audit.check(any(not o.get("requiresObjectives") for o in outcomes), f"{mid}: outcomes need fallback with empty requiresObjectives")
        audit.check(any(o.get("grantLedgerFlags") for o in outcomes), f"{mid}: outcomes must grant at least one Ledger flag")
        for outcome_entry in outcomes:
            for req in outcome_entry.get("requiresObjectives", []):
                audit.check(req in objective_ids, f"{mid}: outcome {outcome_entry['id']} requires unknown objective {req}")
            if outcome_entry.get("nextMission"):
                audit.check(ALL_MISSION_IDS.index(outcome_entry["nextMission"]) > ALL_MISSION_IDS.index(mid), f"{mid}: outcome nextMission {outcome_entry['nextMission']} must be later")
        # Difficulty tiers / par ticks / mastery.
        scaling = story.get("difficultyScaling", {})
        for tier in ("story", "standard", "veteran", "master"):
            audit.check(tier in scaling, f"{mid}: missing difficulty scaling tier '{tier}'")
        audit.check(story.get("parTicks", 0) > 0, f"{mid}: parTicks missing")
        audit.check(story.get("mastery", {}).get("parTicks") == story.get("parTicks"), f"{mid}: mastery parTicks mismatch")
        # Trigger/area validation basics.
        trigger_ids = [t["id"] for t in doc.get("triggers", [])]
        audit.check(len(trigger_ids) == len(set(trigger_ids)), f"{mid}: duplicate trigger ids")
        for trigger in doc.get("triggers", []):
            for task in trigger.get("tasks", []):
                if task.get("kind") == "play_story_sequence":
                    seq_ids = {s["id"] for s in sequences}
                    audit.check(task.get("targetId") in seq_ids, f"{mid}: trigger {trigger['id']} unknown sequence {task.get('targetId')}")
                if task.get("kind") == "spawn_units" and task.get("targetPosition"):
                    x, y = task["targetPosition"]
                    audit.check(0 <= x <= doc["width"] and 0 <= y <= doc["height"], f"{mid}: trigger {trigger['id']} spawn out of bounds")
                if task.get("kind") == "show_dialogue":
                    visual = task.get("portraitOrFlipbookId")
                    audit.check(visual is None or visual in asset_ids, f"{mid}: trigger {trigger['id']} dialogue visual '{visual}' unknown")
        # Manifest backward compatible mission dialogue lines should be present.
    audit.stats["camera_shots"] = total_shots
    audit.stats["story_sequences"] = total_sequences
    audit.stats["story_barks"] = total_barks
    audit.stats["dialogue_beats"] = total_lines

    # Coordinate uniqueness audit.
    old_centers = {(15, 9), (12, 9)}
    primary_centers: dict[tuple[int, int], str] = {}
    all_trigger_points: dict[tuple[int, int], str] = {}
    for mid, doc in maps_by_id.items():
        areas = {a["id"]: a for a in doc.get("areas", [])}
        for objective in doc.get("objectives", []):
            center = None
            if objective.get("areaId") in areas and areas[objective["areaId"]].get("shape") == "circle":
                center = areas[objective["areaId"]]["center"]
            elif isinstance(objective.get("region"), dict):
                center = objective["region"].get("center")
            if center:
                key = (round(float(center[0]), 1), round(float(center[1]), 1))
                int_key = (int(round(center[0])), int(round(center[1])))
                audit.check(int_key not in old_centers, f"{mid}: objective {objective['id']} reuses forbidden cloned coordinate {int_key}")
                if objective.get("primary", True):
                    if key in primary_centers and primary_centers[key] != mid:
                        audit.error(f"Coordinate reuse: primary objective center {key} in {mid} also used in {primary_centers.get(key)}")
                    primary_centers[key] = mid
        for trigger in doc.get("triggers", []):
            for task in trigger.get("tasks", []):
                pos = task.get("targetPosition")
                if pos:
                    key = (round(float(pos[0]), 1), round(float(pos[1]), 1))
                    int_key = (int(round(pos[0])), int(round(pos[1])))
                    audit.check(int_key not in old_centers, f"{mid}: trigger {trigger['id']} reuses forbidden cloned coordinate {int_key}")
                    audit.check(key not in all_trigger_points, f"Coordinate reuse: trigger point {key} in {mid} also used in {all_trigger_points.get(key)}")
                    all_trigger_points[key] = mid
    audit.stats["unique_primary_objective_coords"] = len(primary_centers)

    # Act 0 canon audit.
    for race in RACES:
        mid = f"{race}.00"
        doc = maps_by_id[mid]
        spec = specs_by_id[mid]
        story = doc["story"]
        audit.check(spec.get("economy") is False, f"{mid}: Act 0 must be no-economy")
        audit.check(not story.get("failOnHeadquartersLoss"), f"{mid}: Act 0 must not fail on HQ loss")
        audit.check(doc["starts"] == [] and doc["nodes"] == [], f"{mid}: Act 0 must have zero starts/nodes")
        audit.check(not doc.get("baseSites"), f"{mid}: Act 0 must not declare baseSites")
        slot0 = doc["players"][0]
        audit.check(set(slot0["roster"]["units"]) == set(OPENING_PAIRS[race]), f"{mid}: Act 0 opening pair mismatch")
        audit.check(slot0["roster"]["buildings"] == [] and slot0["roster"]["upgrades"] == [] and slot0["roster"]["addons"] == [], f"{mid}: Act 0 roster must be empty outside opening pair")
        audit.check(all(u.get("storyRole") == "quiet_anomaly" for u in doc["preplacedUnits"] if u["ownerSlot"] == 1), f"{mid}: Act 0 enemies must be canon quiet_anomaly threats")
        audit.check(not any(b for b in doc.get("preplacedBuildings", [])), f"{mid}: Act 0 should not preplace base buildings")
        audit.check(any(o.get("kind") in ("custom_counter", "reach_area", "protect_tagged_units", "escort") for o in doc["objectives"]), f"{mid}: Act 0 needs a signature squad objective")
        audit.check(len(spec.get("quietZones", [])) >= 1, f"{mid}: Act 0 needs a dynamic Quiet zone")
        audit.check(len(doc.get("props", [])) >= 2, f"{mid}: Act 0 needs narrative props")

    # Finale audit.
    finale_00 = maps_by_id["finale.00"]["story"]
    audit.check(finale_00["race"] == "rorgh", "finale.00 must be Rorgh primary")
    audit.check(set(finale_00.get("alliedAi", [])) == {"earthans", "choir", "unwritten"}, "finale.00 must have Earthan/Choir/Unwritten allied AI")
    audit.check(set(finale_00.get("requiresMissions", [])) == {"earthans.06", "choir.06", "rorgh.06", "unwritten.06"}, "finale.00 must require all four *.06 missions")
    audit.check(maps_by_id["finale.01"]["story"].get("requiresMissions") == ["finale.00"], "finale.01 must require finale.00")
    audit.check(maps_by_id["finale.02"]["story"].get("requiresMissions") == ["finale.01"], "finale.02 must require finale.01")
    audit.check(maps_by_id["finale.03"]["story"].get("requiresMissions") == ["finale.02"], "finale.03 must require finale.02")
    expected_finale_races = {"finale.00": "rorgh", "finale.01": "earthans", "finale.02": "choir", "finale.03": "unwritten"}
    for mid, race in expected_finale_races.items():
        doc = maps_by_id[mid]
        story = doc["story"]
        audit.check(story["race"] == race, f"{mid}: primary race must be {race}")
        allies = set(story.get("alliedAi", []))
        audit.check(allies == set(RACES) - {race}, f"{mid}: alliedAi must be the other three races")
        slot_races = {slot.get("defaultRace") for slot in doc["players"] if slot.get("team") == 0 and slot["slot"] != 0}
        audit.check(allies.issubset(slot_races), f"{mid}: allied AI slots missing from scenario players")
        audit.check(any(slot.get("spawnDefaultHeadquarters") is False and slot.get("defaultRace") in allies for slot in doc["players"]), f"{mid}: allied AI slots should be preplaced non-HQ slots")
    finale03_outcomes = maps_by_id["finale.03"]["story"]["outcomes"]
    audit.check([o["id"] for o in finale03_outcomes] == ["fifth_register", "unfinished_accord", "costly_dawn"], "finale.03 outcomes must be fifth_register, unfinished_accord, costly_dawn in order")
    audit.check([o["name"] for o in finale03_outcomes] == ["The Fifth Register", "The Unfinished Accord", "A Costly Dawn"], "finale.03 ending names mismatch")
    audit.check(not finale03_outcomes[-1]["requiresObjectives"], "finale.03 fallback outcome must have empty requiresObjectives")

    # Release B branch-deepening outcome chain audit.
    for race in RACES:
        for branch_suffix, deep_suffix in (("05a", "05a2"), ("05b", "05b2")):
            branch_story = maps_by_id[f"{race}.{branch_suffix}"]["story"]
            deep_story = maps_by_id[f"{race}.{deep_suffix}"]["story"]
            audit.check(
                bool(branch_story.get("outcomes"))
                and all(o.get("nextMission") == f"{race}.{deep_suffix}" for o in branch_story["outcomes"]),
                f"{race}.{branch_suffix} outcomes must all lead to {race}.{deep_suffix}",
            )
            audit.check(
                bool(deep_story.get("outcomes"))
                and all(o.get("nextMission") == f"{race}.06" for o in deep_story["outcomes"]),
                f"{race}.{deep_suffix} outcomes must all lead to {race}.06",
            )

    # Hearthline Ledger consequences audit: every downstream (non-prologue)
    # mission must react with conditional dialogue and a tangible payoff trigger.
    for mid in ALL_MISSION_IDS:
        if mid.startswith("finale.") or not mid.endswith(".00"):
            doc = maps_by_id[mid]
            has_conditional_dialogue = any(
                step.get("kind") == "dialogue"
                and (step.get("condition") or {}).get("kind") == "ifCampaignFlag"
                for sequence in doc.get("storySequences", [])
                for step in sequence.get("steps", [])
            )
            has_payoff_trigger = any(
                condition.get("kind") == "campaign_flag_compare"
                for trigger in doc.get("triggers", [])
                for condition in trigger.get("conditions", [])
            )
            audit.check(has_conditional_dialogue, f"{mid}: missing conditional Hearthline Ledger dialogue beat")
            audit.check(has_payoff_trigger, f"{mid}: missing tangible campaign_flag_compare Ledger payoff trigger")

    # Mission 01 construction ritual audit.
    ritual_buildings = {
        "earthans": "earthans.drill_hall",
        "choir": "choir.brood_grove",
        "rorgh": "rorgh.relay",
        "unwritten": "unwritten.drafting_hall",
    }
    for race, building_id in ritual_buildings.items():
        mid = f"{race}.01"
        doc = maps_by_id[mid]
        produce = [o for o in doc["objectives"] if o.get("kind") == "produce_entity" and o.get("buildingType") == building_id]
        audit.check(bool(produce), f"{mid}: missing construction-ritual produce_entity objective for {building_id}")
        audit.check(building_id in doc["players"][0]["roster"]["buildings"], f"{mid}: construction ritual building {building_id} not in roster")
        relevant_bark = any(
            catalog.get("flipbookId", "").startswith("buildings_") or b.get("eventKind") == "first_building_built"
            for b in doc.get("storyBarks", [])
        )
        audit.check(relevant_bark, f"{mid}: missing construction ritual flipbook bark")

    # Hinge event landmark consistency audit.
    audit.check([h["id"] for h in manifest["hingeEvents"]] == [h["id"] for h in HINGE_EVENTS], "Manifest hingeEvents must contain the 4 canonical events")
    declared_hinges = {hinge["id"] for hinge in manifest["hingeEvents"]}
    for hinge in manifest["hingeEvents"]:
        anchors = hinge.get("sharedAnchors", [])
        audit.check(bool(hinge.get("perspectives")), f"Hinge {hinge['id']} has no perspectives")
        for perspective in hinge.get("perspectives", []):
            mid = perspective["missionId"]
            if mid not in maps_by_id:
                audit.error(f"Hinge {hinge['id']} references missing mission {mid}")
                continue
            doc = maps_by_id[mid]
            audit.check(doc["story"].get("hingeEventId") == hinge["id"], f"Hinge mismatch: {mid} story hinge is {doc['story'].get('hingeEventId')}, expected {hinge['id']}")
            for anchor in anchors:
                found_prop = any(
                    anchor in {p.get("id"), p.get("tag"), p.get("label")}
                    for p in doc.get("props", [])
                )
                found_area = any(anchor in {a.get("id"), a.get("name")} for a in doc.get("areas", []))
                audit.check(found_prop or found_area, f"Hinge anchor '{anchor}' missing from {mid} (event {hinge['id']})")
    for mid, doc in maps_by_id.items():
        hinge = doc["story"].get("hingeEventId")
        if hinge:
            audit.check(hinge in declared_hinges, f"{mid}: references undeclared hingeEventId {hinge}")

    # Ledger flag producer/consumer audit.
    producers: dict[str, set[str]] = defaultdict(set)
    consumers: dict[str, set[str]] = defaultdict(set)
    for mid, doc in maps_by_id.items():
        for outcome_entry in doc["story"].get("outcomes", []):
            for flag in (outcome_entry.get("grantLedgerFlags") or {}).keys():
                producers[flag].add(f"{mid}:outcome:{outcome_entry['id']}")
        for sequence in doc.get("storySequences", []):
            for step in sequence.get("steps", []):
                condition = step.get("condition")
                if condition and condition.get("kind") == "ifCampaignFlag":
                    flag = condition.get("flagName") or condition.get("variableName")
                    if flag:
                        consumers[flag].add(f"{mid}:sequence:{sequence['id']}")
                if step.get("kind") == "setCampaignFlag":
                    flag = step.get("flagName") or step.get("variableName")
                    if flag:
                        producers[flag].add(f"{mid}:sequence:{sequence['id']}")
                for option in step.get("options", []) or []:
                    if option.get("setCampaignFlag"):
                        producers[option["setCampaignFlag"]["flagName"]].add(f"{mid}:choice:{option['id']}")
        for bark in doc.get("storyBarks", []):
            condition = bark.get("condition")
            if condition and condition.get("kind") == "ifCampaignFlag":
                flag = condition.get("flagName") or condition.get("variableName")
                if flag:
                    consumers[flag].add(f"{mid}:bark:{bark['id']}")
        for trigger in doc.get("triggers", []):
            for condition in trigger.get("conditions", []):
                if condition.get("kind") == "campaign_flag_compare":
                    flag = condition.get("variableName") or condition.get("targetId")
                    if flag:
                        consumers[flag].add(f"{mid}:trigger:{trigger['id']}")
            for task in trigger.get("tasks", []):
                if task.get("kind") == "set_campaign_flag":
                    flag = task.get("variableName") or task.get("targetId") or task.get("text")
                    if flag:
                        producers[flag].add(f"{mid}:trigger:{trigger['id']}")
    for intermission in manifest.get("intermissions", []):
        condition = intermission.get("condition") or {}
        if condition.get("kind") == "ifCampaignFlag":
            flag = condition.get("flagName") or condition.get("variableName")
            if flag:
                consumers[flag].add(f"manifest:intermission:{intermission['id']}")
    all_flags = sorted(set(producers) | set(consumers))
    for flag in all_flags:
        audit.check(bool(producers.get(flag)), f"Ledger consumer orphan: flag '{flag}' read by {sorted(consumers[flag])} but never written")
        audit.check(bool(consumers.get(flag)), f"Ledger producer orphan: flag '{flag}' written by {sorted(producers[flag])} but never read")
    for flag in CANONICAL_LEDGER_FLAGS:
        audit.check(flag in producers and flag in consumers, f"Canonical Hearthline Ledger flag '{flag}' missing producer or consumer")
    audit.stats["ledger_flags"] = len(all_flags)
    audit.stats["canonical_ledger_flags"] = len(CANONICAL_LEDGER_FLAGS)
    audit.info["ledger_flags"] = all_flags

    # Manifest v2 blocks audit.
    audit.check(manifest.get("schemaVersion") == 2, "Manifest schemaVersion must be 2")
    audit.check(len(manifest.get("groups", [])) == 5, "Manifest needs 5 groups")
    audit.check({g["id"] for g in manifest.get("groups", [])} == set(RACES) | {"finale"}, "Manifest groups must be earthans/choir/rorgh/unwritten/finale")
    audit.check(len(manifest.get("hingeEvents", [])) == 4, "Manifest needs 4 Hinge Events")
    audit.check(len(manifest.get("difficulties", [])) == 4, "Manifest needs 4 difficulty presets")
    audit.check([d["id"] for d in manifest.get("difficulties", [])] == ["story", "standard", "veteran", "master"], "Difficulty preset ids mismatch")
    doctrines = manifest.get("doctrines", [])
    option_count = sum(len(d.get("options", [])) for d in doctrines)
    audit.stats["doctrine_options"] = option_count
    audit.check(len(doctrines) == 12 and option_count == 24, f"Manifest doctrines need 12 doctrines/24 options, got {len(doctrines)}/{option_count}")
    for race in RACES:
        race_doctrines = [d for d in doctrines if d.get("raceId") == race]
        audit.check(len(race_doctrines) == 3, f"Doctrines for {race} must have 3 tiers")
        audit.check(all(len(d.get("options", [])) == 2 for d in race_doctrines), f"Doctrines for {race} need 2 options each")
    intermissions = manifest.get("intermissions", [])
    audit.stats["intermissions"] = len(intermissions)
    inter_races = {i["raceId"] for i in intermissions}
    audit.check(set(RACES).issubset(inter_races), "Intermissions must cover all four races")
    conv_map = manifest.get("intermissionConversations", {})
    for intermission in intermissions:
        audit.check(bool(intermission.get("condition")), f"Intermission {intermission['id']} missing condition")
        for conv_id in intermission.get("conversationIds", []):
            audit.check(conv_id in conv_map, f"Intermission {intermission['id']} references missing conversation {conv_id}")
            audit.check(len(conv_map[conv_id].get("lines", [])) >= 2, f"Conversation {conv_id} needs at least two authored lines")
    trials = manifest.get("trials", [])
    audit.check({t["id"] for t in trials} == {"accelerating_quiet", "one_draft", "inverted_register", "speed_of_the_hearth"}, "Trials must include the 4 Curator's Trials")
    audit.check(all(len(t.get("mutators", [])) >= 1 for t in trials), "Every trial needs at least one mutator")

    # Every mission must be reachable from roots/outcome edges.
    reachable = {f"{race}.00" for race in RACES}
    outcomes_next: dict[str, set[str]] = defaultdict(set)
    requires_map: dict[str, set[str]] = {}
    for mission in manifest["missions"]:
        requires_map[mission["id"]] = set(mission.get("requiresMissions", []))
        for oc in outcomes_next[mission["id"]]:
            pass
    for mid, doc in maps_by_id.items():
        for outcome_entry in doc["story"].get("outcomes", []):
            if outcome_entry.get("nextMission"):
                outcomes_next[mid].add(outcome_entry["nextMission"])
    # Propagate completion reachability: a mission is reachable if any root, any
    # outcome edge from a reachable mission, or all requirements reachable.
    changed = True
    while changed:
        changed = False
        for mid in ALL_MISSION_IDS:
            if mid in reachable:
                continue
            via_outcome = any(mid in outcomes_next[src] for src in reachable)
            reqs = requires_map.get(mid, set())
            via_reqs = bool(reqs) and reqs.issubset(reachable)
            if via_outcome or via_reqs or (not reqs and not any(mid in outcomes_next[src] for src in maps_by_id)):
                reachable.add(mid)
                changed = True
    missing_reach = [mid for mid in ALL_MISSION_IDS if mid not in reachable]
    audit.check(not missing_reach, f"Unreachable campaign missions: {missing_reach}")

    audit.info["mission_ids"] = list(ALL_MISSION_IDS)
    return audit


def print_summary(audit: Audit, manifest: dict[str, Any]) -> None:
    print("Built 44 Release B missions and Campaign Manifest v2.")
    print("Missions:")
    for race in RACES:
        ids = [mid for mid in ALL_MISSION_IDS if mid.startswith(race + ".")]
        print(f"  {race}: {', '.join(ids)}")
    print(f"  finale: {', '.join(FINALI_ORDER)}")
    print("Stats:")
    for key in sorted(audit.stats):
        print(f"  {key}: {audit.stats[key]}")
    print("Ledger flags covered:", ", ".join(audit.info.get("ledger_flags", [])))
    print(f"Audit: {len(audit.errors)} error(s), {len(audit.warnings)} warning(s)")
    for error in audit.errors:
        print(f"ERROR: {error}")
    for warning in audit.warnings:
        print(f"WARN: {warning}")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--data", default=str(ROOT / "data"), help="Data root (default: ./data)")
    parser.add_argument("--audit", action="store_true", help="Run built-in content audits after building")
    parser.add_argument("--no-write", action="store_true", help="Compile in memory and audit without writing files")
    args = parser.parse_args()
    data_root = Path(args.data).resolve()
    maps_by_id, manifest = compile_content(data_root, write=not args.no_write)
    if args.audit:
        audit = run_audits(data_root, maps_by_id, manifest)
        print_summary(audit, manifest)
        return 0 if not audit.errors else 1
    print(f"Wrote {len(maps_by_id)} v3 maps and Campaign Manifest v2 under {data_root}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
