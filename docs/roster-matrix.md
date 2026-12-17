# Roster Size, Supply, and Water Matrix

Generated from `data/races/poc_rosters.json` and `data/match/poc_match.json`; tests in `tests/Vibecraft.Sim.Tests/Match/RosterMatrixTests.cs` enforce these bands and water-identity rules.

## Guardrail bands

| Band | Supply | Radius | Notes |
|---|---|---|---|
| Workers | 1 | ~0.22 | Terrestrial, Loam only, one per race |
| Light line / swarm | 1–2 | 0.18–0.30 | Affordable core army; some Wading/Air/Hover specialists |
| Heavy / siege / support | 2–4 | 0.24–0.48 | Tags carry Armored/Mechanical/Biological/Massive identities |
| Massive / capital | 4–6 | 0.40–0.55 | Massive units supply 4–6; capital ships supply 6 |
| Max supply | 200 | — | Shared across all races |

## Water identity

- Every worker is Terrestrial, so every base/economy route must be land/bridge reachable.
- Each race has at least one Wading/Aquatic/Hover/Air unit for shallow water and at least one Aquatic/Hover/Air unit for deep water; every unit carries a water-trait summary surfaced in tooltips and enforced by tests.
- Movement classes follow `/data/terrain/movement_classes.json`; water traits add damage/vision/regen identity without making water access mandatory for basic economy or objectives.

## Earthans (11 units / 8 buildings)

| Unit | Role | Supply | Tags | Loam/Lumen | Class | Water trait |
|---|---|---:|---|---:|---|---|
| Artisan | Worker | 1 | Light, Biological | 50/0 | terrestrial | No special water bonus. |
| Banner Guard | Melee / Standard anchor | 2 | Armored, Biological | 100/0 | terrestrial | No special water bonus. |
| Repeater Crossbow | Ranged core | 1 | Light, Biological | 50/0 | terrestrial | No special water bonus. |
| Firecart | Anti-swarm / Canopy clearer | 2 | Armored, Mechanical | 100/0 | wading | Wades shallows; +3 damage while standing in shallow water. |
| Dragon Cannon | Siege | 3 | Armored, Mechanical | 150/125 | terrestrial | No special water bonus. |
| Sky Lantern | Transport / Heal | 2 | Light, Mechanical | 100/100 | air | Air support ignores water; +2 vision. |
| Jade Ox | Heavy walker | 4 | Armored, Mechanical, Massive | 200/75 | terrestrial | Terrestrial heavy walker; no water bonus. |
| Sky Kite | Air control | 2 | Light, Mechanical | 125/75 | air | Air control; +2 vision; ignores water. |
| Augur | Detection / caster | 2 | Light, Biological | 75/75 | terrestrial | Detection caster; +1 vision in water. |
| Dragon Junk | Capital ship | 6 | Armored, Mechanical, Massive | 350/250 | air | Air capital ship; +2 vision; ignores water. |
| Censor | Sniper / stealth specialist | 2 | Light, Biological | 125/75 | terrestrial | Long sightline; +1 vision in water. |

## Choir (13 units / 8 buildings)

| Unit | Role | Supply | Tags | Loam/Lumen | Class | Water trait |
|---|---|---:|---|---:|---|---|
| Forager | Worker | 1 | Light, Biological | 50/0 | terrestrial | No special water bonus. |
| Wolfpack | Melee swarm | 1 | Light, Biological | 50/0 | terrestrial | No special water bonus. |
| Quillback | Durable short-range | 2 | Armored, Biological | 75/25 | wading | Wades shallows; regenerates 2 HP/sec in water; +1 vision. |
| Scythe Mantis | Wading ambusher | 2 | Light, Biological | 100/75 | wading | Shallow-water ambusher; +4 damage and +1 vision in water. |
| Tide Serpent | Aquatic skirmisher | 2 | Light, Biological | 75/25 | aquatic | Aquatic skirmisher; +3 damage, +2 vision, regenerates 4 HP/sec in water. |
| Skyherd | Supply / Scout | 0 | Armored, Biological | 100/0 | air | Air scout/supply; +3 vision; ignores water. |
| Spitter | Ranged core | 1 | Light, Biological | 75/0 | terrestrial | No special water bonus. |
| Blastcap Beetle | Suicide AoE | 1 | Light, Biological | 50/25 | terrestrial | No special water bonus. |
| Rootweaver | Control / support caster | 2 | Light, Biological | 100/75 | terrestrial | No special water bonus. |
| Storm Owl | Anti-armor air caster | 2 | Light, Biological | 125/75 | air | Air support ignores water; +2 vision. |
| Chorister | Brood support (Seed charge cap) | 2 | Light, Biological | 100/50 | terrestrial | No special water bonus. |
| Hornet Cloud | Air swarm | 1 | Light, Biological | 40/25 | air | Air swarm ignores water; +2 vision. |
| Mammoth | Massive tank | 5 | Armored, Biological, Massive | 250/150 | terrestrial | Terrestrial massive tank; no water bonus. |

## Rorgh (11 units / 8 buildings)

| Unit | Role | Supply | Tags | Loam/Lumen | Class | Water trait |
|---|---|---:|---|---:|---|---|
| Pilgrim | Worker | 1 | Light, Mechanical | 50/0 | terrestrial | No special water bonus. |
| Willbearer | Melee shield-bearer | 2 | Armored, Mechanical | 100/0 | terrestrial | No special water bonus. |
| Chanter | Ranged hover-platform | 2 | Armored, Mechanical | 125/50 | hover | Hover platform; +2 damage and +1 vision while over water. |
| Weaver | Heavy walker | 4 | Armored, Mechanical, Massive | 250/100 | terrestrial | No special water bonus. |
| Visitor | Detector / Scout | 1 | Light, Mechanical | 25/75 | air | Air detector; +3 vision; ignores water. |
| Shepherd | Transport / Forward relay | 2 | Armored, Mechanical | 150/100 | air | Air transport/relay; +2 vision; ignores water. |
| Cantor | Caster / Welcome | 2 | Light, Mechanical | 100/75 | terrestrial | No special water bonus. |
| Censer | Tall beam walker | 3 | Armored, Mechanical | 175/125 | terrestrial | No special water bonus. |
| Herald | Area-denial orb | 2 | Armored, Mechanical | 125/100 | hover | Hover platform; +1 vision while over water. |
| Seraph | Air superiority | 3 | Armored, Mechanical | 175/125 | air | Air superiority ignores water; +2 vision. |
| Hymn | Long-range artillery | 3 | Armored, Mechanical | 175/125 | hover | Hover organ-cannon; +2 damage and +1 vision while over water. |

## Unwritten (11 units / 8 buildings)

| Unit | Role | Supply | Tags | Loam/Lumen | Class | Water trait |
|---|---|---:|---|---:|---|---|
| Draughtsman | Worker | 1 | Light, Mechanical | 50/0 | terrestrial | No special water bonus. |
| Skirmisher | Ranged pair | 2 | Light, Mechanical | 75/0 | terrestrial | No special water bonus. |
| Eraser | Anti-armor pair | 2 | Armored, Mechanical | 100/25 | terrestrial | No special water bonus. |
| Marginal | Scout / Harasser | 2 | Light, Mechanical | 75/25 | hover | Hover scout; +2 vision while over water. |
| Revisionist | Delayed-barrage artillery | 3 | Armored, Mechanical | 150/125 | terrestrial | No special water bonus. |
| Skyfold | Transport | 2 | Armored, Mechanical | 100/100 | air | Air transport; +2 vision; ignores water. |
| Surveyor | Flying detector / Insight generator | 1 | Light, Mechanical | 50/75 | air | Flying detector; +2 vision; ignores water; generates Insight. |
| Redactor | Caster / Actualize | 2 | Light, Mechanical | 125/100 | terrestrial | No special water bonus. |
| Draft Golem | Heavy pair | 4 | Armored, Mechanical | 250/150 | terrestrial | No special water bonus. |
| Palewing | Air fighter pair | 2 | Armored, Mechanical | 150/100 | air | Air fighter; +2 vision; ignores water. |
| Treatise | Capital ship | 6 | Armored, Mechanical, Massive | 350/250 | air | Air capital ship; +2 vision; ignores water. |

## Building roster

- **Earthans** (8): Chancery (headquarters), Drill Hall (production), Supply Depot (supply), Lantern Kiln (hearthtap), Sky Dock (production), Standards Hall (tech aura), Censorate (production), Signal Bastion (tech vision-aura support)
- **Choir** (8): Hearthroot (headquarters), Brood Grove (production), Seedpod (supply), Sunwell Bloom (hearthtap), Hearttree (tech/Canopy), Cloud Roost (production), Elder Glade (production), Spore Spire (tech Canopy support)
- **Rorgh** (8): Reliquary (headquarters), Chorus Hall (production), Relay (supply), Chorus Lens (hearthtap), Sanctum (tech/Procession), Procession Gate (production), Radiance Spire (production), Nexus Beacon (tech Procession support)
- **Unwritten** (8): Scriptorium (headquarters), Drafting Hall (production), Folio Cache (supply), Margin Siphon (hearthtap), Observatory (tech/Frame), Cathedral (production), Palimpsest Hall (production), Margin Spire (tech Frame support)

## Balance verification

- Headless 1v1 all-16 ordered pairing matrix (`scripts/run_pairing_matrix.sh`), full-completion FFA9/1v8 soak batches, 30 Hz full-match/FFA9 benchmarks, and the 31-mission campaign playtest are the balance/regression gates.
- Supply/movement/water invariants are covered by `RosterMatrixTests`; catalog/ability/upgrade/status counts are covered by catalog tests.
