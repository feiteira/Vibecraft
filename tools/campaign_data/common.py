"""Shared constants, rosters, speakers and authoring helpers for the Release A campaign.

All 44 missions are authored as explicit mission records in the race modules; this
module holds only cross-cutting catalogs and small structural constructors.
"""
from __future__ import annotations

import json
from functools import lru_cache
from pathlib import Path
from typing import Any

REPO_ROOT = Path(__file__).resolve().parents[2]
DATA_ROOT = REPO_ROOT / "data"

RACES = ("earthans", "choir", "rorgh", "unwritten")
RACE_ORDER = ("00", "01", "02", "03", "04", "05a", "05a2", "05b", "05b2", "06")

# Explicit cumulative roster reveal schedule (new unlocks granted by each mission).
# Mission 06 unions both branch specialties plus the last unlocks; Finale uses the
# full race catalog. Tests/audits verify every catalog entry is covered exactly.
ROSTER_UNLOCKS: dict[str, dict[str, dict[str, list[str]]]] = {
    "earthans": {
        "00": {"units": ["earthans.artisan", "earthans.banner_guard"]},
        "01": {
            "units": ["earthans.repeater_crossbow"],
            "buildings": [
                "earthans.chancery",
                "earthans.supply_depot",
                "earthans.lantern_kiln",
                "earthans.drill_hall",
            ],
        },
        "02": {
            "units": ["earthans.firecart"],
            "buildings": ["earthans.standards_hall"],
            "upgrades": ["earthans.attack_1", "earthans.standard_doctrine"],
        },
        "03": {
            "units": ["earthans.augur"],
            "buildings": ["earthans.sky_dock"],
            "upgrades": ["earthans.armor_1", "earthans.vision_1", "earthans.edict_mastery"],
        },
        "04": {
            "units": ["earthans.dragon_cannon"],
            "upgrades": ["earthans.attack_2", "earthans.armor_2"],
            "addons": ["earthans.drill_yard"],
        },
        "05a": {
            "units": ["earthans.sky_lantern", "earthans.sky_kite"],
            "upgrades": ["earthans.quartermaster"],
            "addons": ["earthans.conscription_post"],
        },
        "05b": {
            "units": ["earthans.jade_ox", "earthans.censor"],
            "buildings": ["earthans.censorate", "earthans.signal_bastion"],
            "upgrades": ["earthans.censor_doctrine"],
        },
        "05a2": {},
        "05b2": {},
        "06": {"units": ["earthans.dragon_junk"]},
    },
    "choir": {
        "00": {"units": ["choir.forager", "choir.wolfpack"]},
        "01": {
            "units": ["choir.spitter"],
            "buildings": [
                "choir.hearthroot",
                "choir.brood_grove",
                "choir.seedpod",
                "choir.sunwell_bloom",
            ],
        },
        "02": {
            "units": ["choir.quillback", "choir.skyherd"],
            "buildings": ["choir.hearttree", "choir.cloud_roost"],
            "upgrades": ["choir.attack_1", "choir.vision_1"],
        },
        "03": {
            "units": ["choir.scythe_mantis", "choir.rootweaver"],
            "upgrades": ["choir.armor_1", "choir.pack_instincts"],
            "addons": ["choir.molt_chamber"],
        },
        "04": {
            "units": ["choir.blastcap_beetle", "choir.chorister"],
            "upgrades": ["choir.attack_2", "choir.armor_2"],
        },
        "05a": {
            "units": ["choir.tide_serpent", "choir.storm_owl"],
            "upgrades": ["choir.brood_pulse"],
        },
        "05b": {
            "units": ["choir.hornet_cloud", "choir.mammoth"],
            "buildings": ["choir.elder_glade"],
            "upgrades": ["choir.succession_mastery"],
        },
        "05a2": {},
        "05b2": {},
        "06": {"buildings": ["choir.spore_spire"]},
    },
    "rorgh": {
        "00": {"units": ["rorgh.pilgrim", "rorgh.willbearer"]},
        "01": {
            "units": ["rorgh.chanter"],
            "buildings": [
                "rorgh.reliquary",
                "rorgh.chorus_hall",
                "rorgh.relay",
                "rorgh.chorus_lens",
            ],
            "upgrades": ["rorgh.vision_1"],
        },
        "02": {
            "units": ["rorgh.visitor"],
            "buildings": ["rorgh.sanctum"],
            "upgrades": ["rorgh.attack_1"],
        },
        "03": {
            "units": ["rorgh.cantor", "rorgh.censer"],
            "buildings": ["rorgh.procession_gate"],
            "upgrades": ["rorgh.armor_1", "rorgh.welcome_doctrine"],
        },
        "04": {
            "units": ["rorgh.shepherd", "rorgh.herald"],
            "upgrades": ["rorgh.lattice_communion"],
        },
        "05a": {
            "units": ["rorgh.seraph"],
            "buildings": ["rorgh.nexus_beacon"],
            "upgrades": ["rorgh.processional_industry"],
        },
        "05b": {
            "units": ["rorgh.hymn"],
            "buildings": ["rorgh.radiance_spire"],
            "upgrades": ["rorgh.radiance_doctrine"],
        },
        "05a2": {},
        "05b2": {},
        "06": {
            "units": ["rorgh.weaver"],
            "upgrades": ["rorgh.attack_2", "rorgh.armor_2"],
            "addons": ["rorgh.chorus_amplifier"],
        },
    },
    "unwritten": {
        "00": {"units": ["unwritten.draughtsman", "unwritten.skirmisher"]},
        "01": {
            "units": ["unwritten.eraser"],
            "buildings": [
                "unwritten.scriptorium",
                "unwritten.drafting_hall",
                "unwritten.folio_cache",
                "unwritten.margin_siphon",
            ],
            "upgrades": ["unwritten.vision_1"],
        },
        "02": {"units": ["unwritten.marginal"], "upgrades": ["unwritten.attack_1"]},
        "03": {
            "units": ["unwritten.surveyor", "unwritten.redactor"],
            "buildings": ["unwritten.cathedral"],
            "upgrades": ["unwritten.armor_1"],
        },
        "04": {
            "units": ["unwritten.revisionist"],
            "buildings": ["unwritten.observatory", "unwritten.palimpsest_hall"],
            "upgrades": ["unwritten.insight_architecture", "unwritten.deep_script"],
        },
        "05a": {
            "units": ["unwritten.skyfold", "unwritten.palewing"],
            "upgrades": ["unwritten.frame_anchors"],
        },
        "05b": {
            "units": ["unwritten.draft_golem"],
            "buildings": ["unwritten.margin_spire"],
            "upgrades": ["unwritten.editorial_cycle"],
        },
        "05a2": {},
        "05b2": {},
        "06": {
            "units": ["unwritten.treatise"],
            "upgrades": ["unwritten.attack_2", "unwritten.armor_2"],
            "addons": ["unwritten.revision_desk"],
        },
    },
}


@lru_cache(maxsize=1)
def match_catalog() -> dict[str, Any]:
    return json.loads((DATA_ROOT / "match" / "poc_match.json").read_text())


@lru_cache(maxsize=1)
def asset_manifest() -> dict[str, Any]:
    return json.loads((DATA_ROOT / "assets" / "manifest.json").read_text())


@lru_cache(maxsize=1)
def catalog_by_race() -> dict[str, dict[str, list[str]]]:
    match = match_catalog()
    result: dict[str, dict[str, list[str]]] = {
        race: {"units": [], "buildings": [], "upgrades": [], "addons": []}
        for race in RACES
    }
    for unit_id in match["unitStats"]:
        race = unit_id.split(".")[0]
        if race in result:
            result[race]["units"].append(unit_id)
    for building in match["buildings"]:
        race = building["race"]
        result[race]["buildings"].append(building["id"])
    for upgrade in match["upgrades"]:
        race = upgrade["race"]
        result[race]["upgrades"].append(upgrade["id"])
    for addon in match["addons"]:
        race = addon["race"]
        result[race]["addons"].append(addon["id"])
    return result


def roster_for(race: str, suffix: str) -> dict[str, list[str]]:
    """Cumulative roster allowlist up to and including a race mission suffix."""
    all_ids = catalog_by_race()[race]
    roster = {"units": [], "buildings": [], "upgrades": [], "addons": []}
    if suffix == "finale":
        for kind in roster:
            roster[kind] = list(all_ids[kind])
        return roster
    if suffix == "05a":
        sequence = ["00", "01", "02", "03", "04", "05a"]
    elif suffix == "05a2":
        sequence = ["00", "01", "02", "03", "04", "05a", "05a2"]
    elif suffix == "05b":
        sequence = ["00", "01", "02", "03", "04", "05b"]
    elif suffix == "05b2":
        sequence = ["00", "01", "02", "03", "04", "05b", "05b2"]
    elif suffix == "06":
        sequence = ["00", "01", "02", "03", "04", "05a", "05a2", "05b", "05b2", "06"]
    else:
        sequence = [item for item in ("00", "01", "02", "03", "04") if int(item) <= int(suffix)]
    for step in sequence:
        unlocks = ROSTER_UNLOCKS[race].get(step, {})
        for kind in roster:
            for entry in unlocks.get(kind, []):
                if entry not in roster[kind]:
                    roster[kind].append(entry)
    return roster


# Hearthline Ledger cross-mission payoffs. Every downstream mission reads prior
# choices through campaign_flag_compare triggers and turns them into tangible
# advantages (starting Lumen/Loam, optional reinforcement squads, pre-revealed
# zones, and Finale coalition callbacks). All entries are strictly additive and
# stay dormant on an empty Ledger, so every mission remains 100% winnable.
LEDGER_PAYOFFS: dict[str, list[dict[str, Any]]] = {
    # Earthans
    "earthans.01": [
        {"id": "cores", "flag": "earthans.cores_saved", "value": 1, "lumen": 80},
    ],
    "earthans.02": [
        {"id": "cores_perfect", "flag": "earthans.cores_saved", "value": 2, "lumen": 60, "reveal": "primary"},
    ],
    "earthans.03": [
        {"id": "civilians", "flag": "earthans.civilians_evacuated", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.banner_guard", "count": 1}]},
    ],
    "earthans.04": [
        {"id": "memory", "flag": "earthans.memory_choice", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.firecart", "count": 1}]},
    ],
    "earthans.05a": [
        {"id": "grove", "flag": "earthans.grove_spared", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.sky_lantern", "count": 1}]},
    ],
    "earthans.05b": [
        {"id": "memory", "flag": "earthans.memory_choice", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.jade_ox", "count": 1}]},
    ],
    "earthans.05a2": [
        {"id": "open_gate", "flag": "earthans.open_gate_kept", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.sky_kite", "count": 1}]},
    ],
    "earthans.05b2": [
        {"id": "protectorate", "flag": "earthans.protectorate_sealed", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.censor", "count": 1}]},
    ],
    "earthans.06": [
        {"id": "long_table", "flag": "earthans.long_table_kept", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.jade_ox", "count": 1}]},
        {"id": "walled_road", "flag": "earthans.walled_road_held", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.jade_ox", "count": 1}]},
        {"id": "grove", "flag": "earthans.grove_spared", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.sky_lantern", "count": 1}]},
        {"id": "civilians", "flag": "earthans.civilians_evacuated", "value": 1, "lumen": 80},
    ],
    # Choir
    "choir.01": [
        {"id": "consent", "flag": "choir.consent_pact", "value": 1, "lumen": 80},
    ],
    "choir.02": [
        {"id": "root", "flag": "choir.first_root_awakened", "value": 1, "lumen": 60, "reveal": "primary"},
    ],
    "choir.03": [
        {"id": "bloomheart", "flag": "choir.bloomheart_held", "value": 1, "lumen": 50,
         "spawn": [{"owner": "player", "unitTypeId": "choir.wolfpack", "count": 1}]},
    ],
    "choir.04": [
        {"id": "rebel", "flag": "choir.rebel_pack_spared", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "choir.quillback", "count": 1}]},
    ],
    "choir.05a": [
        {"id": "bloomheart", "flag": "choir.bloomheart_held", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "choir.tide_serpent", "count": 1}]},
    ],
    "choir.05b": [
        {"id": "root", "flag": "choir.first_root_awakened", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "choir.hornet_cloud", "count": 1}]},
    ],
    "choir.05a2": [
        {"id": "listening", "flag": "choir.listening_grove_held", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "choir.storm_owl", "count": 1}]},
    ],
    "choir.05b2": [
        {"id": "harvest", "flag": "choir.red_harvest_reckoning", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "choir.hornet_cloud", "count": 1}]},
    ],
    "choir.06": [
        {"id": "asking_grove", "flag": "choir.asking_grove_held", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "choir.chorister", "count": 1}]},
        {"id": "red_canopy", "flag": "choir.red_canopy_taken", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "choir.tide_serpent", "count": 1}]},
        {"id": "consent", "flag": "choir.consent_pact", "value": 2, "lumen": 100},
        {"id": "bloomheart", "flag": "choir.bloomheart_held", "value": 1, "lumen": 60, "reveal": "primary"},
    ],
    # Rorgh
    "rorgh.01": [
        {"id": "refusal", "flag": "rorgh.first_refusal_honored", "value": 1, "lumen": 80},
    ],
    "rorgh.02": [
        {"id": "rooted", "flag": "rorgh.welcome_line_rooted", "value": 1, "lumen": 60, "reveal": "primary"},
    ],
    "rorgh.03": [
        {"id": "survivors", "flag": "rorgh.survivors_escorted", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.chanter", "count": 1}]},
    ],
    "rorgh.04": [
        {"id": "broadcast", "flag": "rorgh.overchorus_broadcast_broken", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.cantor", "count": 1}]},
    ],
    "rorgh.05a": [
        {"id": "refusal", "flag": "rorgh.first_refusal_honored", "value": 2, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.seraph", "count": 1}]},
    ],
    "rorgh.05b": [
        {"id": "broadcast", "flag": "rorgh.overchorus_broadcast_broken", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.hymn", "count": 1}]},
    ],
    "rorgh.05a2": [
        {"id": "open_hand", "flag": "rorgh.open_hand_kept", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.seraph", "count": 1}]},
    ],
    "rorgh.05b2": [
        {"id": "overchorus", "flag": "rorgh.overchorus_ascendant_sealed", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.hymn", "count": 1}]},
    ],
    "rorgh.06": [
        {"id": "second_voice", "flag": "rorgh.second_voice_honored", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.shepherd", "count": 1}]},
        {"id": "silent_choir", "flag": "rorgh.silent_choir_answered", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "rorgh.weaver", "count": 1}]},
        {"id": "refusal", "flag": "rorgh.first_refusal_honored", "value": 1, "lumen": 100},
        {"id": "broadcast", "flag": "rorgh.overchorus_broadcast_broken", "value": 1, "lumen": 60, "reveal": "primary"},
    ],
    # Unwritten
    "unwritten.01": [
        {"id": "village", "flag": "unwritten.village_anchored", "value": 1, "lumen": 80},
    ],
    "unwritten.02": [
        {"id": "theta", "flag": "unwritten.theta_survivors_warned", "value": 1, "lumen": 60, "reveal": "primary"},
    ],
    "unwritten.03": [
        {"id": "redoubt", "flag": "unwritten.open_sea_redoubt_held", "value": 1, "lumen": 80},
    ],
    "unwritten.04": [
        {"id": "mirrors", "flag": "unwritten.mirrors_stabilized", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.revisionist", "count": 1}]},
    ],
    "unwritten.05a": [
        {"id": "people", "flag": "unwritten.actual_people_saved", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.skyfold", "count": 1}]},
    ],
    "unwritten.05b": [
        {"id": "mirrors", "flag": "unwritten.mirrors_stabilized", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.draft_golem", "count": 1}]},
    ],
    "unwritten.05a2": [
        {"id": "argument", "flag": "unwritten.quill_argument_held", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.palewing", "count": 1}]},
    ],
    "unwritten.05b2": [
        {"id": "knife", "flag": "unwritten.redactor_knife_wielded", "value": 1, "lumen": 60,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.draft_golem", "count": 1}]},
    ],
    "unwritten.06": [
        {"id": "letters", "flag": "unwritten.letters_delivered", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.skyfold", "count": 1}]},
        {"id": "clean_page", "flag": "unwritten.clean_page_turned", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.draft_golem", "count": 1}]},
        {"id": "village", "flag": "unwritten.village_anchored", "value": 2, "lumen": 100},
        {"id": "mirrors", "flag": "unwritten.mirrors_stabilized", "value": 1, "lumen": 60, "reveal": "primary"},
    ],
    # Finale coalition callbacks
    "finale.00": [
        {"id": "earthans_coalition", "flag": "earthans.sanctuary_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:1", "unitTypeId": "earthans.banner_guard", "count": 2}]},
        {"id": "choir_coalition", "flag": "choir.great_bloom_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:2", "unitTypeId": "choir.wolfpack", "count": 2}]},
        {"id": "unwritten_coalition", "flag": "unwritten.open_sea_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:3", "unitTypeId": "unwritten.skirmisher", "count": 2}]},
        {"id": "long_table", "flag": "earthans.long_table_kept", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:1", "unitTypeId": "earthans.augur", "count": 1}]},
        {"id": "asking_grove", "flag": "choir.asking_grove_held", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:2", "unitTypeId": "choir.chorister", "count": 1}]},
    ],
    "finale.01": [
        {"id": "choir_coalition", "flag": "choir.great_bloom_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:1", "unitTypeId": "choir.quillback", "count": 2}]},
        {"id": "rorgh_coalition", "flag": "rorgh.one_choir_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:2", "unitTypeId": "rorgh.willbearer", "count": 2}]},
        {"id": "unwritten_coalition", "flag": "unwritten.open_sea_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:3", "unitTypeId": "unwritten.marginal", "count": 2}]},
        {"id": "walled_road", "flag": "earthans.walled_road_held", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "earthans.jade_ox", "count": 1}]},
    ],
    "finale.02": [
        {"id": "earthans_coalition", "flag": "earthans.sanctuary_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:1", "unitTypeId": "earthans.banner_guard", "count": 2}]},
        {"id": "rorgh_coalition", "flag": "rorgh.one_choir_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:2", "unitTypeId": "rorgh.willbearer", "count": 2}]},
        {"id": "unwritten_coalition", "flag": "unwritten.open_sea_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:3", "unitTypeId": "unwritten.skirmisher", "count": 2}]},
        {"id": "red_canopy", "flag": "choir.red_canopy_taken", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "choir.mammoth", "count": 1}]},
    ],
    "finale.03": [
        {"id": "earthans_coalition", "flag": "earthans.sanctuary_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:1", "unitTypeId": "earthans.banner_guard", "count": 2}]},
        {"id": "choir_coalition", "flag": "choir.great_bloom_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:2", "unitTypeId": "choir.wolfpack", "count": 2}]},
        {"id": "rorgh_coalition", "flag": "rorgh.one_choir_promise", "value": 1, "lumen": 60,
         "spawn": [{"owner": "slot:3", "unitTypeId": "rorgh.willbearer", "count": 2}]},
        {"id": "letters", "flag": "unwritten.letters_delivered", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.skyfold", "count": 1}]},
        {"id": "clean_page", "flag": "unwritten.clean_page_turned", "value": 1, "lumen": 80,
         "spawn": [{"owner": "player", "unitTypeId": "unwritten.draft_golem", "count": 1}]},
    ],
}


# Speaker -> visual id (either a character portrait id or an animated flipbook id).
SPEAKER_VISUALS: dict[str, dict[str, str]] = {
    "Chancellor Wen Sora": {"portraitId": "chancellor_wen_sora", "faction": "earthans"},
    "General Han Rui": {"portraitId": "general_han_rui", "faction": "earthans"},
    "Archivist Ye": {"portraitId": "archivist_ye", "faction": "earthans"},
    "Banner Guard": {"flipbookId": "units_earthans_banner_guard", "faction": "earthans"},
    "Ark Artisan": {"flipbookId": "units_earthans_artisan", "faction": "earthans"},
    "Repeater Crossbow": {"flipbookId": "units_earthans_repeater_crossbow", "faction": "earthans"},
    "Firecart Crew": {"flipbookId": "units_earthans_firecart", "faction": "earthans"},
    "Augur Circle": {"flipbookId": "units_earthans_augur", "faction": "earthans"},
    "Dragon Cannon": {"flipbookId": "units_earthans_dragon_cannon", "faction": "earthans"},
    "Chancery Clerk": {"flipbookId": "buildings_earthans_chancery", "faction": "earthans"},
    "Drill Master": {"flipbookId": "buildings_earthans_drill_hall", "faction": "earthans"},
    "Sable-of-Nine-Flights": {"portraitId": "sable_of_nine_flights", "faction": "choir"},
    "Mother Thistle": {"portraitId": "mother_thistle", "faction": "choir"},
    "the Understory": {"portraitId": "the_understory", "faction": "choir"},
    "Wolfpack Scout": {"flipbookId": "units_choir_wolfpack", "faction": "choir"},
    "Forager Choir": {"flipbookId": "units_choir_forager", "faction": "choir"},
    "Spitter Clutch": {"flipbookId": "units_choir_spitter", "faction": "choir"},
    "Quillback Elder": {"flipbookId": "units_choir_quillback", "faction": "choir"},
    "Brood Grove": {"flipbookId": "buildings_choir_brood_grove", "faction": "choir"},
    "Hearthroot Voice": {"flipbookId": "buildings_choir_hearthroot", "faction": "choir"},
    "the First Voice": {"portraitId": "the_first_voice", "faction": "rorgh"},
    "Cantor Ilun": {"portraitId": "cantor_ilun", "faction": "rorgh"},
    "the Overchorus": {"portraitId": "the_overchorus", "faction": "rorgh"},
    "Pilgrim Choir": {"flipbookId": "units_rorgh_pilgrim", "faction": "rorgh"},
    "Willbearer Line": {"flipbookId": "units_rorgh_willbearer", "faction": "rorgh"},
    "Chanter Platform": {"flipbookId": "units_rorgh_chanter", "faction": "rorgh"},
    "Relay Warden": {"flipbookId": "buildings_rorgh_relay", "faction": "rorgh"},
    "Reliquary Bell": {"flipbookId": "buildings_rorgh_reliquary", "faction": "rorgh"},
    "Quill": {"portraitId": "quill", "faction": "unwritten"},
    "the Draughtsman": {"portraitId": "the_draughtsman", "faction": "unwritten"},
    "the Redactor": {"portraitId": "the_redactor", "faction": "unwritten"},
    "Skirmisher Line": {"flipbookId": "units_unwritten_skirmisher", "faction": "unwritten"},
    "Draughtsman Crew": {"flipbookId": "units_unwritten_draughtsman", "faction": "unwritten"},
    "Eraser Column": {"flipbookId": "units_unwritten_eraser", "faction": "unwritten"},
    "Marginal Scout": {"flipbookId": "units_unwritten_marginal", "faction": "unwritten"},
    "Surveyor Line": {"flipbookId": "units_unwritten_surveyor", "faction": "unwritten"},
    "Drafting Hall": {"flipbookId": "buildings_unwritten_drafting_hall", "faction": "unwritten"},
    "Scriptorium Echo": {"flipbookId": "buildings_unwritten_scriptorium", "faction": "unwritten"},
    "the Curator": {"portraitId": "the_curator", "faction": "curator"},
}


def cast_for(speakers: list[str]) -> list[dict[str, Any]]:
    """Build unique structured cast records for every speaker in a mission."""
    result: list[dict[str, Any]] = []
    seen: set[str] = set()
    for speaker in speakers:
        if speaker in seen:
            continue
        seen.add(speaker)
        visual = SPEAKER_VISUALS.get(speaker)
        if visual is None:
            raise KeyError(f"Unknown speaker '{speaker}'")
        member_id = speaker.lower().replace(" ", "_").replace("-", "_").replace("'", "")
        member: dict[str, Any] = {
            "id": member_id,
            "displayName": speaker,
            "role": "character" if "portraitId" in visual else "field",
            "factionAccent": visual["faction"],
        }
        if "portraitId" in visual:
            member["portraitId"] = visual["portraitId"]
        else:
            member["flipbookId"] = visual["flipbookId"]
        result.append(member)
    return result


def visual_id_for_speaker(speaker: str) -> str:
    visual = SPEAKER_VISUALS[speaker]
    return visual.get("portraitId") or visual["flipbookId"]


def difficulty_scaling(seed: int = 0) -> dict[str, dict[str, float]]:
    wobble = (seed % 5) * 0.01
    return {
        "story": {
            "waveIntervalMultiplier": round(1.32 + wobble, 3),
            "enemyHpMultiplier": round(0.80 - wobble, 3),
            "enemyDamageMultiplier": round(0.75 - wobble, 3),
            "bonusTimerMultiplier": round(1.25 + wobble, 3),
            "heroDurabilityMultiplier": 1.25,
        },
        "standard": {
            "waveIntervalMultiplier": 1.0,
            "enemyHpMultiplier": 1.0,
            "enemyDamageMultiplier": 1.0,
            "bonusTimerMultiplier": 1.0,
            "heroDurabilityMultiplier": 1.0,
        },
        "veteran": {
            "waveIntervalMultiplier": round(0.92 - wobble, 3),
            "enemyHpMultiplier": round(1.05 + wobble, 3),
            "enemyDamageMultiplier": round(1.05 + wobble, 3),
            "bonusTimerMultiplier": round(0.95 - wobble, 3),
            "heroDurabilityMultiplier": 1.0,
        },
        "master": {
            "waveIntervalMultiplier": round(0.84 - wobble, 3),
            "enemyHpMultiplier": round(1.06 + wobble, 3),
            "enemyDamageMultiplier": round(1.06 + wobble, 3),
            "bonusTimerMultiplier": round(0.85 - wobble, 3),
            "heroDurabilityMultiplier": 1.0,
        },
    }


def obj(
    objective_id: str,
    description: str,
    kind: str,
    primary: bool = True,
    **extra: Any,
) -> dict[str, Any]:
    record: dict[str, Any] = {
        "id": objective_id,
        "description": description,
        "kind": kind,
        "primary": primary,
    }
    for key, value in extra.items():
        if value is not None:
            record[key] = value
    return record


def outcome(
    outcome_id: str,
    name: str,
    description: str,
    requires: list[str] | None = None,
    next_mission: str | None = None,
    flags: dict[str, int] | None = None,
) -> dict[str, Any]:
    record: dict[str, Any] = {
        "id": outcome_id,
        "name": name,
        "description": description,
        "requiresObjectives": list(requires or []),
    }
    if next_mission:
        record["nextMission"] = next_mission
    if flags:
        record["grantLedgerFlags"] = dict(flags)
    return record


def prop(
    prop_id: str,
    prop_kind: str,
    position: tuple[float, float],
    *,
    tag: str | None = None,
    label: str | None = None,
    yaw: float = 0.0,
    scale: float = 1.0,
    blocking: bool = False,
    glow: str | None = None,
) -> dict[str, Any]:
    record: dict[str, Any] = {
        "id": prop_id,
        "propKind": prop_kind,
        "position": [position[0], position[1]],
        "yawDeg": yaw,
        "scale": scale,
        "blocking": blocking,
    }
    if tag:
        record["tag"] = tag
    if label:
        record["label"] = label
    if glow:
        record["glowColor"] = glow
    return record


def area(
    area_id: str,
    name: str,
    center: tuple[float, float],
    radius: float,
    color: str = "#55d6ff",
) -> dict[str, Any]:
    return {
        "id": area_id,
        "name": name,
        "shape": "circle",
        "center": [round(center[0], 3), round(center[1], 3)],
        "radius": radius,
        "color": color,
    }


def rect_area(
    area_id: str,
    name: str,
    min_point: tuple[float, float],
    max_point: tuple[float, float],
    color: str = "#55d6ff",
) -> dict[str, Any]:
    return {
        "id": area_id,
        "name": name,
        "shape": "rect",
        "min": [round(min_point[0], 3), round(min_point[1], 3)],
        "max": [round(max_point[0], 3), round(max_point[1], 3)],
        "color": color,
    }


def quiet_zone(
    zone_id: str,
    name: str,
    center: tuple[float, float],
    radius: float,
    *,
    effect: str = "slow_and_mute",
    severity: float = 0.35,
    expand_per_tick: float = 0.0,
    max_radius: float | None = None,
    anchor_tag: str | None = None,
    enabled: bool = True,
) -> dict[str, Any]:
    record: dict[str, Any] = {
        "id": zone_id,
        "name": name,
        "shape": "circle",
        "center": [round(center[0], 3), round(center[1], 3)],
        "radius": radius,
        "enabledInitially": enabled,
        "effect": effect,
        "severity": severity,
        "expandPerTick": expand_per_tick,
    }
    if max_radius is not None:
        record["maxRadius"] = max_radius
    if anchor_tag is not None:
        record["anchorTag"] = anchor_tag
    return record
