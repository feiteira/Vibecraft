# Economy — Loam and Lumen

> Loam is what the Hearthline is made of. Lumen is what it might still become.

Vibecraft replaces the generic minerals-and-gas pair with two resources native to the setting. All four races spend the same two: **Loam** (common) and **Lumen** (rare). Supply remains a shared 200-point logistics cap. The canonical ids are `loam`, `lumen`, and `supply`; POC roster costs use `loam` and `lumen`.

## The two resources

| Resource | Role | Source | Gathered by | Spent on | Readability |
|---|---|---|---|---|---|
| **Loam** (`loam`) | Common, abundant | **Loam Beds** | Workers, returned to a drop-off | Workers, supply buildings, basic units, most structures, production, expansion | Dark terraced beds of living soil with jade shoots and slow drifting motes |
| **Lumen** (`lumen`) | Rare, advanced | **Hearthwells**; requires a **Hearthtap** | Workers, returned to a drop-off | Advanced units, high-tier structures, upgrades, and signature powers where specified | A land-bound well of white-gold liquid starlight with a low harmonic hum |

### Loam — the world beneath

Loam is the Garden's engineered living substrate, not ore. Every world in the Hearthline was seeded with it, and every race shapes it into bodies, buildings, and ammunition. Workers gather it from **Loam Beds** in baskets, pods, canisters, or panniers according to race. It is the main budget of the early game: workers, supply, first-line units, production, and expansion should all be affordable with Loam alone.

### Lumen — the light that remains

Lumen is condensed starlight pooled in rare **Hearthwells**, a luminous essence left by the dying star Hearth. It is not gas and is not burned as fuel; spending it makes advanced systems possible. A Hearthwell cannot be harvested until a worker completes a **Hearthtap** on it. Lumen unlocks the specialist and high-tier parts of a roster and is the main reason expansions and contested wells matter.

## Faction lenses

The shared ids, costs, and rules never change by race. The names below are optional flavor for tooltips, art, voice, and campaign text; the default HUD uses **Loam** and **Lumen**.

| Race | Loam called | Lumen called | Expression |
|---|---|---|---|
| **Earthan Concord** | Hearthclay | Hearthfire | Restorers dig fertile clay from dead worlds and keep old hearthfires lit for their greatest engines. |
| **Verdant Choir** | Living Loam | Sun-sap | Soil is tended and starlight is drawn through living root-crowns; advanced beasts need both. |
| **Rorgh Communion** | Relic Clay | Chorus Light | Ceramic bodies are shaped from clay and kindled by a shared light; elite shells cannot be made without it. |
| **The Unwritten** | Draft | Margin Ink | Draft is provisional matter; luminous Margin Ink fixes a draft into a lasting shape. |

### Hearthtap skins

A Hearthtap is the functional building that opens a Hearthwell. Its mechanics are identical for every race: built on a land Hearthwell, occupies it, and enables workers to carry Lumen. Each race dresses it differently:

| Race | Hearthtap skin |
|---|---|
| Earthans | **Lantern Kiln** |
| Choir | **Sunwell Bloom** |
| Rorgh | **Chorus Lens** |
| Unwritten | **Margin Siphon** |

No race gets a gathering-rate bonus from its skin. Any future economic asymmetry must be explicit, visible, and tested.

## Gathering and costs

- Workers are the only gatherers, and every worker is Terrestrial. Loam Beds, Hearthwells, and Hearthtaps are land-only; every base's resources must be reachable by a Terrestrial worker over land or bridges.
- Workers deposit at the nearest headquarters or an approved drop-off. There is no passive trickle, upkeep, or random yield.
- Nodes are finite. Every base has **8–12 Loam beds** and **2–3 Hearthwells**, scaling **proportionally at 4 Loam beds per Hearthwell**. With whole nodes this gives exactly two legal profiles: **8 Loam + 2 Hearthwells** or **12 Loam + 3 Hearthwells**. These two profiles have the same finite base yield (standard skirmish yield 3600 Loam / 1200 Lumen per base: 450/600 per node on 8/2, 300/400 per node on 12/3), so choosing more, smaller beds does not inflate map budgets.
- **Main base rule:** every main base must always be exactly **8/2 or 12/3** (never a 4/1 legacy cluster, 10/3 mix, 8/3, or any other combination). Expansions use the same two legal profiles; large skirmish/PvE maps use a 12/3 main plus 8/2 expansions, while compact campaign/co-op maps use 8/2 mains.
- **Base layout rules:** Loam Beds form a compact arc facing the base center (max 140° total span); Hearthwells sit beyond the ends of the Loam arc (never between the base and its Loam beds). Two-Hearthwell bases put one at each end; three-Hearthwell bases put one at each end and the third beyond one end (at most two per end). Each base has an explicit `baseSites` pad center and a flat same-elevation build pad—radius 2.7 for expansions (enough for the HQ plus supply/defense space) and radius 5.4 for main bases, which provide **5×** the free build space of an expansion after subtracting the HQ footprint. The main building (HQ; `starts[].center`) sits on flat same-elevation non-ramp land inside the main pad, offset toward the resource arc rather than fixed at the pad center, and **every main-base resource node must be 3.5–6.3 tiles from the main building itself**. Resources sit on the same elevation 3.5–5.4 tiles from expansion centers (3.5–6.5 from main-base pad centers), at least 1.1 tiles apart (adjacent Hearthwells at least 1.3 tiles apart so a 0.6-radius Hearthtap fits on each), and clear of the pad. `tools/base_layout.py`, `BaseLayoutRules.cs`, `DataValidator`, `MapValidator`, the map editor/MCP `stamp_base`, and every generator (`generate_skirmish_maps.py`, `generate_campaign_data.py`, `generate_coop_campaign.py`) enforce these rules on all skirmish, PvE, Ninefold, campaign, and co-op maps.
- **Cost rules:** workers never cost Lumen; every race has at least one Lumen-free line unit and at least one Lumen-requiring advanced unit. Loam pays the base costs, Lumen gates advanced units, tech, and signature powers.
- POC roster numbers are placeholders in the balance bands from [20-factions.md](20-factions.md); costs will be tuned during Phase 1 greyboxing.

## What is not a common resource

- **Supply** is a shared 200-point logistics cap granted by headquarters, supply buildings, or race equivalents. It is never gathered or spent like Loam or Lumen.
- **Biomass** is the Choir's separate Succession and Molt currency, earned from Remains and mature Canopy. It is not Loam and does not pay unit costs.
- **Insight** and **Debt** are the Unwritten's separate vision and Advance mechanics. Margin Ink (Lumen) neither pays Debt nor replaces Insight.
- **Testimony** and **Perspectives** are Rorgh progression systems, not spendable generic resources.

## Counterplay and readability

- Destroying a Hearthtap stops Lumen income from that well until it is rebuilt. Raiding wells is a real strategic play, especially against tech-heavy plans.
- Both resource nodes are visible on the map. Depleted Loam Beds flatten into bare soil; depleted Hearthwells go dark.
- Vibecraft must not ship crystal shards, blue gas geysers, or generic drills. Its economy should read as **soil and starlight** at a glance.
- Shared costs and gathering keep balance legible across six race matchups; racial identity lives in what each race builds and how it spends, not in hidden economy rules.

## Data and validation

- `/data/economy/resources.json` is the canonical resource catalog: resource ids, roles, node names, extractor, and the Supply cap.
- `/data/races/poc_rosters.json` schema version 2 stores each unit's cost as `loam` and `lumen` (plus `supply`). Legacy `ore` and `gas` keys are forbidden.
- `/data/match/poc_match.json` adds POC unit combat/training stats, per-race headquarters/production/supply/Hearthtap definitions, and harvest rules; `/data/match/scenarios/*.json` defines map starts and finite node layouts following the base profiles above: all six competitive 1v1 maps are 2 starts/80×52/12 base sites/130 nodes (104 Loam + 26 Hearthwells; main 12/3 + five 8/2 expansions per player = 65 nodes/side) with unchanged 21600 Loam/7200 Lumen per-player totals; `Fourfold Verge` is 4 starts/96×96/20 base sites/220 nodes (176 Loam + 44 Hearthwells; main 12/3 + four 8/2 expansions per player = 55 nodes/player, 18000 Loam/6000 Lumen per player); `Ninefold Basin` is 9 starts/104×104/27 base sites/315 nodes (252 Loam + 63 Hearthwells; main 12/3 + two 8/2 expansions per player = 35 nodes/player, 10800 Loam/3600 Lumen per player), round-robin ordered by commander. All 31 campaign maps (34×18, 2 main bases, 8/2 each = 20 nodes/map) and all 10 co-op maps (4 main bases, 8/2 each = 40 nodes/map) follow the same rule while preserving each side's prior per-base finite yield totals. Every scenario includes `baseSites` metadata validated against map terrain/elevation. Building prerequisites use `requires` in `poc_match.json` (own-race completed building), and tier-2 attack/armor upgrades require race production add-ons (`requiredAddon`: Drill Yard/Molt Chamber/Chorus Amplifier/Revision Desk).
- Tests validate the catalog, roster, and match-data invariants: non-negative integer costs, no legacy keys, Lumen-free workers, at least one Lumen-free line unit and one Lumen-cost advanced unit per race, one building per role per race, completed owned Hearthtap gating for Lumen, finite node depletion, and deterministic match replays.
