# StarCraft II Benchmark

Snapshot taken during planning from Liquipedia StarCraft II Legacy of the Void unit, building, and Resources pages; lore/context cross-checked against the StarCraft Wiki/Fandom and Wikipedia. Re-verify against the live patch and the in-game editor before freezing a data pack. Build times are game seconds. Mineral/gas are listed as `minerals/gas`.

Vibecraft translates this economy into its own setting: **Loam** (common, from Loam Beds) corresponds to SC2 minerals, and **Lumen** (rare, from Hearthwells through a Hearthtap) corresponds to SC2 gas. The tables below keep SC2's own labels as historical benchmark data; Vibecraft data uses `loam` and `lumen`. See [55-economy.md](55-economy.md).

## Economy and macro

| Benchmark | Terran | Zerg | Protoss |
|---|---|---|---|
| Worker | SCV — 50, 12s, 45 HP, 1 supply | Drone — 50, 12s, 40 HP, 1 supply | Probe — 50, 12s, 20 HP + 20 shields, 1 supply |
| Main / supply | Command Center — 400, 71s, +15 supply; Supply Depot — 100, 21s, +8 | Hatchery — 275, 71s, +6 supply + larvae; Overlord — 100, 18s, +8 | Nexus — 400, 71s, +15 supply; Pylon — 100, 18s, +8 |
| T1 production | Barracks — 150, 46s, requires Depot | Spawning Pool — 200, 46s | Gateway — 150, 46s |
| T2 / T3 examples | Factory 150/100, 43s → Starport 150/100, 36s; Fusion Core 150/150, 46s | Lair 150/100, 57s → Hive 200/150, 71s | Cybernetics Core 150, 36s; Robotics Facility 150/100, 46s; Fleet Beacon 300/200, 43s |
| Macro hook | Add-ons, lift-off, MULE + scan | Larvae, creep, Queen injects | Pylon power, warp-in, Chrono Boost |

Standard base: 8 mineral patches (4 × 1,800 + 4 × 900 = 10,800 minerals), 2 geysers × 2,000 gas. Workers carry 5 minerals or 4 gas per trip; MULE carries 25 minerals. Supply cap 200.

## Representative units

| Role | Terran | Zerg | Protoss |
|---|---|---|---|
| Basic ranged | Marine — 50, 18s, 1 supply, 45 HP; 6 dmg, 0.61s cooldown, 9.8 DPS, range 5 | Hydralisk — 100/50, 24s, 2 supply, 90 HP; 12 dmg, 0.59s cooldown, 20.4 DPS, range 5 | Stalker — 125/50, 27s, 2 supply, 80 + 80 shields; 13 dmg, 1.34s cooldown, 9.7 DPS, range 6 |
| Light melee | — | Zergling — 25, 17s, 0.5 supply, 35 HP; 5 dmg, 0.497s cooldown, 10 DPS, melee | Zealot — 100, 27s, 2 supply, 100 HP + 50 shields; 8 × 2 dmg, 0.86s cooldown, 18.6 DPS, melee |
| Heavy | Siege Tank — 150/125, 32s, 3 supply, 175 HP; tank mode 15 dmg, 0.74s cooldown, 20.3 DPS, range 7 | Ultralisk — 275/200, 39s, 6 supply, 500 HP; 35 dmg, 0.61s cooldown, 57.4 DPS, melee | Immortal — 250/100, 39s, 4 supply, 200 HP + 100 shields; 20 dmg, 1.143s cooldown, 17.5 DPS, range 6 |

More verified examples from the same source: Marauder 100/25, 21s, 2 supply, 125 HP; Reaper 50/50, 32s, 1 supply, 60 HP, speed 5.25; Ghost 150/125, 29s, 2 supply, 125 HP; Hellion 100, 21s, 2 supply, 90 HP; Widow Mine 75/25, 21s, 2 supply, 90 HP; Cyclone 150/100, 32s, 3 supply, 120 HP; Thor 300/200, 43s, 6 supply, 400 HP; Viking 125/75, 30s, 2 supply, 135 HP; Medivac 100/100, 30s, 2 supply, 150 HP; Liberator 150/125, 43s, 3 supply, 180 HP; Raven 100/150, 34s, 2 supply, 140 HP; Banshee 150/100, 43s, 3 supply, 140 HP; Battlecruiser 400/300, 64s, 6 supply, 550 HP, armor 3. Baneling 25/25 (plus Zergling), 14s morph, 30 HP; Roach 75/25, 19s, 145 HP, 16 dmg, 11.2 DPS; Ravager 25/75 plus Roach, 120 HP, 16 dmg, 14.0 DPS, range 6; Lurker 50/100 plus Hydralisk, 190 HP, 20 dmg, 14.0 DPS, range 8; Infestor 100/150, 36s, 90 HP; Swarm Host 100/75, 29s, 160 HP; Mutalisk 100/100, 24s, 120 HP, 9 dmg, 8.26 DPS, speed 5.6; Corruptor 150/100, 29s, 200 HP, 14 dmg, 10.29 DPS; Brood Lord 150/150 plus Corruptor, 225 HP, 20 × 2 dmg, range 10; Viper 100/200, 29s, 150 HP. Adept 100/25, 30s, 2 supply, 70 + 70 shields; Sentry 50/100, 23s, 2 supply, 40 + 40 shields; High Templar 50/150, 40s, 2 supply, 40 + 40 shields; Dark Templar 125/125, 40s, 2 supply, 40 HP + 80 shields, 45 dmg; Colossus 300/200, 54s, 4 supply, 250 + 100 shields, 10 × 2 dmg, 18.7 DPS, range 7; Disruptor 150/150, 36s, 4 supply, 100 + 100 shields; Archon 10 HP + 350 shields, 25 dmg splash, 20 DPS, range 3; Observer 25/75, 18s, 1 supply, 40 + 30 shields; Warp Prism 250, 36s, 2 supply, 80 + 100 shields; Phoenix 150/100, 25s, 2 supply, 120 + 60 shields, 5 × 2 dmg, 12.7 DPS; Void Ray 250/150, 43s, 3 supply, 150 + 100 shields, 6 dmg, 16.8 DPS; Oracle 150/150, 37s, 3 supply, 100 + 60 shields; Tempest 250/175, 43s, 4 supply, 200 + 100 shields, 40 dmg, 17.0 DPS, range 10; Carrier 350/250, 64s, 6 supply, 300 + 150 shields; Mothership 400/400, 89s, 6 supply, 350 + 350 shields.

Selected buildings: Factory 150/100, 43s; Starport 150/100, 36s; Engineering Bay 125, 25s; Armory 150/50, 46s; Ghost Academy 150/50, 29s; Fusion Core 150/150, 46s; Bunker 100, 29s; Missile Turret 100, 18s; Sensor Tower 100/50, 18s. Spawning Pool 200, 46s; Evolution Chamber 75, 25s; Roach Warren 150, 39s; Baneling Nest 100/50, 43s; Hydralisk Den 100/100, 29s; Infestation Pit 100/100, 36s; Spire 150/150, 66s; Greater Spire 150/200, 71s; Ultralisk Cavern 150/200, 46s; Nydus Network 150/150, 36s; Spine Crawler 100, 36s; Spore Crawler 75, 21s. Gateway 150, 46s; Cybernetics Core 150, 36s; Forge 150, 32s; Twilight Council 150/100, 36s; Robotics Facility 150/100, 46s; Robotics Bay 150/150, 46s; Stargate 150/150, 43s; Fleet Beacon 300/200, 43s; Templar Archives 150/200, 36s; Dark Shrine 150/150, 71s; Shield Battery 100, 29s; Photon Cannon 150, 29s.

## Lessons adopted

1. **Race identity = macro + production + information**, not just stats. Define each race's macro hook before its unit list.
2. **Counters are tag-based with soft counters.** Light/Armored, Biological/Mechanical, Massive, ground/air, splash vs clumped, range vs speed, detection vs stealth.
3. **Use budget bands as guardrails**, not copied numbers. See [20-factions.md](20-factions.md) and the POC roster data.

## Phase 0 data pack target

Fields for each SC2 unit: id, race, name, role, tier, producer, requirements; cost (loam, lumen, supply, build time); HP, shields, armor, size, tags, speed, sight; weapons (targets, damage, hits, cooldown, DPS, range, splash, bonus-vs); abilities; upgrades; morphs. Buildings add footprint, supply granted, produces, researches, add-ons. Upgrades add building, cost, time, prerequisites, effect, levels. Macro rules are stored separately (resources, mining rates, supply rules, add-ons, larvae, creep, warp-in, shield rules, timing benchmarks).

No full data pack has been generated yet; the tables above are the verified starting point.
