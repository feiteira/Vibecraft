# Maps, Terrain, and Water

## Map shape

Maps follow the StarCraft II school of layout, extended with water:

- 2–4 player symmetric rotations; 1v1 maps use rotational (180°) symmetry.
- Main base on high ground with a ramp and a natural expansion at the choke below it.
- A third and fourth base; contested center with watchtowers/vision points.
- Optional destructible rocks or neutral obstacles to shape early routes.
- Paths: every base and every ground objective must be reachable by a **Terrestrial** worker through a land/bridge route. Water may never be the only route to a required base.
- Base resource rules: every base has **8–12 Loam Beds** and **2–3 Hearthwells proportionally at 4:1** — the only legal profiles are **8 Loam + 2 Hearthwells** and **12 Loam + 3 Hearthwells**; every **main base must be exactly 8/2 or 12/3**. Loam Beds form a compact arc facing the base center (max 140°); Hearthwells sit beyond the ends of the Loam arc (never between the base and its Loam beds): two-Hearthwell bases put one at each end, three-Hearthwell bases put one at each end and the third beyond one end (at most two per end). Resource nodes sit 3.5–5.4 tiles from expansion centers and 3.5–6.5 from main-base pad centers, at least 1.1 tiles apart (Hearthwells at least 1.3 tiles apart so a Hearthtap fits on each), and clear of the buildable pad. See [55-economy.md](55-economy.md).
- Base pads and main buildings: every base has a flat, same-elevation, non-ramp, unobstructed buildable disc (radius 2.7 for expansions, radius 5.4 for mains). Main pads leave **5×** the free build space of expansion pads after subtracting the HQ footprint. `baseSites.center` records each base's pad/resource-arc center, while `starts[].center` records the main building (HQ) position: on a main base the HQ sits inside the 5.4-tile pad, offset toward its resource arc and not necessarily at the pad center. The HQ footprint must stay on flat same-elevation non-ramp land inside the main pad, and **every main-base resource node must be 3.5–6.3 tiles from the main building itself**. See [55-economy.md](55-economy.md).
- Water adds shortcuts, flanks, islands, and alternative attack routes. Water-capable units get tactical advantages, not mandatory access to basic economy.
- No random terrain generation for competitive maps; handcrafted layouts, validated by a pathing/layout checker.

## Terrain kinds

| Kind | Glyph | Description |
|---|---|---|
| `land` | `.` | Standard ground, any elevation; walkable by land movement classes |
| `bridge` | `b` | A constructed land span over water; behaves like land for Terrestrial, Wading, Hover, and Air; Aquatic cannot use it |
| `shallow_water` | `s` | Fords, reefs, flooded flats; passable only to water-capable classes |
| `deep_water` | `d` | Rivers, bays, basins; passable only to Aquatic, Hover, and Air |
| `cliff` | `#` | Impassable ground/void; only Air may cross |

Elevation/ramps are an optional second layer on `TerrainGrid` (`elevationFile` in a scenario JSON; glyphs `.`/`0` tier 0, `^`/`1` tier 1, `2` tier 2, `3` tier 3, `r` ramp, same dimensions as the terrain map; a ramp infers its base level from adjacent non-ramp land and bridges tiers exactly one apart). Ground movement classes can cross between elevation levels only via a ramp tile (Air ignores elevation; Hover is blocked by elevation edges like other ground classes); `GridPathfinder`, destination slots, `CrowdMover`, Terrestrial connectivity validation and building footprints honor elevation transitions. Buildings must be on flat, same-elevation, non-ramp land; water/bridge/cliff placement remains forbidden. Ground units also obey the **high-ground sightline rule**: a ground observer at elevation E sees cells up to E only; cells above E stay hidden unless an allied unit occupies that high ground or a connecting ramp, the observer is Air, or a controlling Watchtower / survey scan overlooks the area. The client renders the full continuous multi-tier heightfield, sloped ramps, shadows and terrain-following objects.

## Movement classes

| Class | Land | Bridge | Shallow water | Deep water | Cliff | Notes |
|---|---|---|---|---|---|---|
| **Terrestrial** | Yes (1.00) | Yes (1.00) | No | No | No | Cannot enter water at all; blocked by any water without a bridge |
| **Wading** | Yes (1.00) | Yes (1.00) | Yes (**0.85**) | No | No | Enters shallow water only; 15% slow in shallow water; blocked by deep water |
| **Aquatic** | No | No | Yes (1.00) | Yes (1.00) | No | Lives in water only; cannot leave water or use bridges |
| **Hover** | Yes (1.00) | Yes (1.00) | Yes (1.00) | Yes (1.00) | No | Skims over land and all water; still blocked by cliffs/void |
| **Air** | Yes (1.00) | Yes (1.00) | Yes (1.00) | Yes (1.00) | Yes (1.00) | Flies over everything within map bounds |

The authoritative table lives in `/data/terrain/movement_classes.json`. A multiplier of `0` or `null` means impassable.

**Why five classes:** “some units go over water” maps to Hover/Aquatic/Air; “others not” maps to Terrestrial; “others only shallow water” maps to Wading. The distinction between Aquatic (in the water) and Hover (over the water) gives different races and units distinct map relationships.

## Water rules

- **Shallow water is a real barrier to Terrestrial units.** A shallow river splits a land army unless it has a bridge, an air transport, or a Wading unit. This is what makes the shallow-only class meaningful.
- **Deep water stops Wading units.** A deep river or bay requires Hover, Air, or a bridge to cross.
- **Aquatic units cannot walk onto land or bridges.** They can contest water routes, islands, and fords, and must be supported by land/air units to project power.
- **Bridges count as land for movement.** They are the universal Terrestrial/Wading/Hover crossing. Aquatic units path around them. Bridges may become destructible in a later phase; the POC treats them as static.
- **Wading units are slowed by 15% in shallow water.** No other class is slowed by terrain in the POC.
- **Aquatic submerge/stealth** (deep water, when stationary) is a post-POC stretch; it is not in the POC ruleset.
- **Vision:** water does not block vision in the POC. Deep-water vision and submerged ambush are a later extension.
- **Buildings and resources:** land only. Loam Beds, Hearthwells, Hearthtaps, and all other structures sit on land; no naval production buildings are required. Water units are produced from existing structures. See [55-economy.md](55-economy.md).

## Map design templates

### 1. Twin Rivers (classic layout, shallow center + deep flanks)

- Main and natural separated from the center by a shallow river with two fords and one bridge.
- Deep pools/basins on the outer flanks with an island watchtower.
- Terrestrial armies fight for bridges; Wading units contest fords; Aquatic/Hover units threaten the deep flank.

### 2. Drowned Terrace (coastal map)

- One side is a deep bay with a shallow shelf along the shore and an island expansion with a rich node or vision tower.
- The land route wraps around the bay; water units get a fast flank and can threaten the island.
- Bridges connect the main land route; deep water prevents Wading units from cutting straight across the bay.

### 3. Highland Canal (reservoirs and viaducts)

- Mountain reservoirs form shallow channels and deep basins between plateaus.
- Two bridges control the central crossings; cliff paths are Air-only.
- Hover and Air units can bypass bridges; Terrestrial armies must hold the viaducts.

## Pathfinding and simulation

- Pathfinding is grid-based over the terrain layer. A navigation domain is chosen per unit from its movement class (Terrestrial, Wading, Aquatic, Hover, Air); units in the same class share a graph/flow field.
- Terrain entry cost = `1.0 / speedMultiplier` for passable cells, so Wading units prefer land/bridge over shallow water when the route length is close.
- Path requests for mixed groups are split by movement class: each unit follows the best path for its own class. A group containing Terrestrial and Wading units will not all take the same ford.
- Start/goal validation: if desired destination is impassable for that unit, the client selects the nearest reachable cell (or refuses the order with cursor feedback). The POC pathfinder returns “no path” when no route exists.
- Performance: integer grid coordinates, 4-neighbor POC search (8-neighbor with corner checks in the client build), spatial caching of static terrain, dynamic blockers layered on top. Flow fields are the Alpha-scale pathing plan for large groups.

## Race water capabilities (POC roster)

| Race | Terrestrial | Wading | Aquatic | Hover | Air |
|---|---|---|---|---|---|
| Earthan Concord | Artisan, Banner Guard, Repeater Crossbow, Dragon Cannon | Firecart | — | — | Sky Lantern |
| Verdant Choir | Forager, Wolfpack | Quillback, Scythe Mantis | Tide Serpent | — | Skyherd |
| Rorgh Communion | Pilgrim, Willbearer, Weaver | — | — | Chanter | Visitor, Shepherd |
| The Unwritten | Draughtsman, Skirmisher, Eraser, Revisionist | — | — | Marginal | Skyfold |

Requirements enforced by tests:

- Every race has at least one unit with shallow-water access (Wading, Aquatic, Hover, or Air).
- Every race has at least one unit with deep-water access (Aquatic, Hover, or Air).
- Every worker is Terrestrial, so all economies obey the land-route rule.
- Each race’s full roster must keep these properties as units are added.

## Readability and art

- Shallow water: teal, translucent, visible sand/stone bed and caustic light; fords are clearly marked with lighter foam edges.
- Deep water: dark blue/black with stronger wave motion and no visible bed; deep water islands have distinct shoreline foam.
- Bridges: strongly contrasting warm wood/stone with railings; never visually confusable with a ford.
- Movement feedback: hover units cast a moving shadow/ripple above deep water; Wading units create waist-high ripples; Aquatic units leave wakes and dive when idle.
- Cursor/path feedback: invalid destination for selected movement class shows a red “no entry” marker; mixed selections show per-class path hints in the client build.

## Current map pool

POC/skirmish scenarios live in `/data/match/scenarios/` as self-contained v2 maps and are loaded/validated by `MatchLibrary`. Every skirmish map uses one of the four race map styles: **Origin Land** (`origin_land`, Earthans), **Heartgrove** (`heartgrove`, Choir), **Chorus Sanctum** (`chorus_sanctum`, Rorgh), or **Thin Margin** (`thin_margin`, Unwritten); the two grand team maps keep the shared **Ninefold Sanctum** (`ninefold_sanctum`) style.

- **Competitive 1v1 pool (6 maps, 80×52, 180° rotational symmetry, 12 base sites / 6 bases per player, 130 nodes = 104 Loam + 26 Hearthwells — each player: 12/3 main + five 8/2 expansions — 4 mirrored watchtowers and 4 mirrored destructible rocks):**
  - `Hearthline Crossing` — `origin_land`: broad sunlit S-curve river valley with three curved bridge crossings, gold fords, tiered Origin Land plateaus and a central raised bluff.
  - `Highland Canal` — `origin_land`: twin curved highland aqueduct canals with lock bridges, mirror reservoirs, tiered terraces and paired shrines.
  - `Twin Rivers` — `heartgrove`: vast twin-lobed Heartgrove lagoon with a root-island, paired causeway bridges and satellite grove pools.
  - `Drowned Terrace` — `heartgrove`: wide terraced coastal lagoon with organic shallows, deep heart, crescent islets and lagoon causeways.
  - `Ember Basin` — `chorus_sanctum`: golden Sanctum caldera with a central reliquary island, bronze processional causeways, thermal pools and outer sanctuary ridges.
  - `Glass Flats` — `thin_margin`: pale Thin Margin mirror-basins, crystalline cliff spines, straight precursor bridges and geometric ink flats.
- **Dedicated 4-player PvE map:**
  - `Fourfold Verge` — 96×96, 4 starts at 90° rotations, 5 bases per player (20 base sites, 220 nodes = 176 Loam + 44 Hearthwells — 12/3 main + four 8/2 expansions each), 8 rotational watchtowers and 8 rotational destructible rocks, a huge central Sanctuary lagoon with a four-way bridge hub, elevated holy island and concentric outer terraces; metadata `basesPerPlayer: 5`, `loamPerPlayer: 18000`, `lumenPerPlayer: 6000`.
- **Nine-slot PvE/FFA map:**
  - `Ninefold Basin` — 104×104, 9 radial starts around a circular Long Garden lagoon and Tier-2 Sanctuary island connected by nine processional causeways/bridges; 27 base sites (3 bases per player: 12/3 main + two 8/2 expansions = 35 nodes/player) and 315 nodes (252 Loam + 63 Hearthwells) round-robin ordered so each commander's node pool matches their own bases.
- Plus 31 unique 34×18 campaign mission maps (`campaign_*`, each with two 8/2 main bases = 20 nodes/map) and 10 co-op campaign maps (each with four 8/2 main bases = 40 nodes/map), re-skinned to the race styles (Earthans `origin_land`, Choir `heartgrove`, Rorgh `chorus_sanctum`, Unwritten `thin_margin`, finales/central Long Garden `ninefold_sanctum`) while preserving their v2 geometry, triggers and objectives. Scenario library totals 39 solo/skirmish scenarios plus 10 co-op scenarios, all validated by `DataValidator`/`MapValidator` and the golden snapshot.

All eight skirmish/PvE maps are generated deterministically by `tools/generate_skirmish_maps.py`; each has `metadata` in its scenario JSON (`layout: competitive` / `pve_4p`, `symmetry: rotational_180` / `rotational_90`, `basesPerPlayer`, `loamPerPlayer`, `lumenPerPlayer`, `pathingTiles`, `waterRoutes`). `DataValidator` validates metadata against the actual grid/nodes: 180° or 90° terrain/elevation/start/node/watchtower/destructible symmetry, equal resource and start budgets, every base cluster following the legal 8/2 or 12/3 profile (main base within 6 tiles of the start), shortest Terrestrial pathing cost, and distinct water/bridge route components. Every scenario (competitive, PvE, Ninefold, campaign) must also provide `baseSites`: `BaseLayoutRules`/`DataValidator`/`MapValidator` check each cluster against its base pad center, base profile (8–12 Loam, 2–3 Hearthwells proportional 4:1; main bases 8/2 or 12/3), flat same-elevation HQ/build pads (2.7 expansion / 5.4 main = 5× free build space), main-building placement inside the main pad on flat same-elevation land, main-building-to-resource distances (3.5–6.3 tiles), resource distances/spacing and same-tier footprints, the compact Loam arc (max 140°) with Hearthwell(s) beyond its ends (one per end, or two on one end + one on the other for 12/3), main-vs-expansion free build space ratio, and start/site coverage. `MatchLibrary`/validator also enforce land placement, unique start/node slots, and Terrestrial connectivity for every scenario. `/data/maps/test_water_crossing.txt` remains the small pathfinding fixture.

### Map layers and object schema

Scenarios may include optional map layers (all validated by `DataValidator` and covered by tests):

- `elevationFile`: path to an ASCII elevation map matching the terrain dimensions (`.`/`0` tier0, `^`/`1` tier1, `2` tier2, `3` tier3, `r` ramp; comments/blank lines ignored); high/ramp glyphs must be on land, ramp base levels are inferred from adjacent non-ramp land and must touch an adjacent tier exactly one level apart, and competitive maps must mirror terrain/elevation/ramps under 180° rotation. Snapshot includes `hasElevation` and an elevation-layer hash.
- `watchtowers`: `[{ "id": "...", "position": [x,y], "vision": 10.0, "captureRadius": 3.0 }]`; neutral towers are captured by the sole team with a unit inside the capture radius (allied teams share control, contested when hostile units also enter, previous controller retained when vacated) and reveal vision for the controlling team. Rendered in 3D with a control-colored orb/ring; included in deterministic hash.
- `destructibles`: `[{ "id": "...", "position": [x,y], "radius": 0.55, "hp": 240 }]`; neutral blocking obstacles on land (not ramps/water) that join the crowd solver as immovable ground bodies and blocked footprint cells. Units can be ordered with `AttackCommand` to destroy them; on destruction the footprint is cleared and pathing opens. Rendered as rock clusters in 3D; right-clicking a visible obstacle orders an attack.

The client renders the terrain as a continuous heightfield with 20-tile horizon skirts, organic coastlines, multi-tier cliffs/ramps, depth-driven water, arched bridges, procedural dressing and 4× topographic lobby/battle minimaps.
