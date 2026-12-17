# Faction Bibles

All four races spend the same two resources — **Loam** (common) and **Lumen** (rare) — plus a shared 200-point Supply cap. Loam and Lumen replace generic minerals and gas with the Hearthline's living soil and condensed starlight; see the [economy spec](55-economy.md). Tech is SC2-style, damage is tag-based (Light, Armored, Biological, Mechanical, Massive). Each race has one unique layer; see the POC rosters in `/data/races/poc_rosters.json` for exact movement classes and placeholder `loam`/`lumen` costs.

## Earthans

**Terran DNA, East Asian-inspired diaspora.** Mobile combined arms, strong defensive positions, relocatable production, workers who can be called to arms. Aesthetics: silk-and-ceramic futurism — lacquer red, jade, porcelain composite, gold circuitry, calligraphic banners, pagoda field cranes, war kites, sky lanterns, dragon-prowed junk ships. This is a fictional diaspora synthesis, not a single real culture pasted on; use cultural consultants and avoid “mystic East” clichés.

- **Standards and Banners:** Banner Guard plants a Standard. Banner-tagged infantry near it gain +1 armor and share part of incoming damage. The Standard can be destroyed or disabled; replanting has a cooldown. Counterplay: AoE, displacement, focusing the Standard.
- **Great Edicts:** at the Chancery keep one active: **Mountain** (defense/structure durability), **River** (mobility, faster camp relocation), or **Hearth** (economy/worker efficiency). Switching has a cooldown and is visible to the opponent via the Chancery banner icon.
- **Call the Banners:** Court ability; up to eight Artisans become temporary Militia for ~25s, then return to work if alive. Long cooldown.
- **Decamp / Encamp:** T2/T3 production buildings pack up and relocate slowly, unable to produce while moving.
- **High Court:** **Census** (temporary extra worker) and **Survey** (scan). Add-ons: Drill Yard (tech), Conscription Post (reactor).

**Roster map:** Artisan (worker), Banner Guard (melee/anchor), Repeater Crossbow (ranged core), Firecart (anti-swarm/Canopy clearer, Wading), Dragon Cannon (siege), Jade Ox (heavy walker), Sky Lantern (heal/transport), Sky Kite (air control), Augur (detection/caster), Dragon Junk (capital ship), Censor (sniper/stealth specialist). POC slice: Artisan, Banner Guard, Repeater Crossbow, Firecart, Dragon Cannon, Sky Lantern.

**Water:** mostly Terrestrial; Firecart wades shallow water; Sky Lantern and other air units cross everything. Earthan armies need bridges, fords with Firecarts, or air transport to cross water.

**Strengths/weaknesses:** formation and defensive strength; AoE breaks Banners, harassment punishes slow camp moves, Edict switches create timing windows.

## Choir

**Zerg DNA, AI-enabled biosphere-conscious animals.** A multispecies civilization — corvids, wolves, elephants, cetaceans, insects, fungi — linked by **the Understory**, a consensus AI and ecological caretaker. Animals remain persons; packs argue; the AI advises more than it commands. Look: bioluminescent mycelium, coral, lichen, feathers, chitin, pollen, seed-pod architecture, great trees with server-hearts; animals carry visible symbionts.

- **Living Canopy and Succession:** Groves, Skyherds, and Choristers spread Canopy. A connected region can shift to one **climax biome** by spending Biomass and waiting through a telegraphed transition:
  - **Bloom:** healing, economy, rooted/armored structures.
  - **Mire:** speed, ambush, slows enemies, stealth for specific ambushers.
  - **Ember:** fire-adapted renewal; bonus damage to structures/armored; gives up healing; more flammable.
  Enemies can clear Canopy, kill Hearttrees, or disrupt transitions.
- **Biomass:** a Choir-only Succession currency (not the common resource Loam), harvested by Reclaimers from battle Remains and mature Canopy; spent on Succession and Molt upgrades, not units.
- **Pack Tactics:** small damage bonus for each additional Choir unit attacking the same target nearby, capped low.
- **Seedpods/Choristers:** standard Zerg-style larva/queen loop.
- **Instincts** *(stretch)*: bounded standing orders for packs; no resource cheating.

**Roster map:** Forager (worker), Wolfpack (cheap melee), Quillback (durable, Wading), Scythe Mantis (Wading ambusher), Tide Serpent (Aquatic skirmisher), Spitter (ranged core), Blastcap Beetle (suicide AoE), Rootweaver (control/support), Hornet Cloud (air swarm), Storm Owl (anti-air caster), Mammoth (massive tank), Skyherd/Watcher (supply/scout/detector), Skywhale (flying siege). POC slice: Forager, Wolfpack, Quillback, Scythe Mantis, Tide Serpent, Skyherd.

**Water:** the most water-flexible race. Wading units (Quillback, Scythe Mantis) use shallow water; the Tide Serpent lives only in shallow/deep water; Skyherd and other air units cross everything.

**Strengths/weaknesses:** map control, healing, terrain adaptation; setup time, visible biome commitments, AoE against swarms, Hearttree assassination.

## Rorgh

**Protoss DNA, Borg-like collective built on compassion.** A post-biological chorus of minds that survived the loss of its home by merging. They call outsiders “Singles” with compassion and offer **the Welcome**. Look: sacred machine and porcelain reliquary — white ceramic, black glass, gold filigree, hovering processional rings, choir robes as armored shells, stained-glass optics, censer smoke and visible neural relics. Warm light and choral sound.

- **Lattice:** Rorgh units near another Rorgh form a link; linked units regenerate shields faster, gain a small cohesion bonus, and can be targets of Chorus support. Isolated units are **Severed** and lose these bonuses. Gold threads show links; silence/EMP/displacement break them; AoE punishes clumping.
- **The Welcome / Testimony / Perspectives:** mark enemies with Welcome. Marked enemies that die yield Testimony for their race; the first Testimony from Earthans, Choir, or Unwritten unlocks a one-time **Perspective** upgrade (e.g., Banner-like aura, Choir-like regeneration, Unwritten-like decoy). Adaptation, not full copying.
- **Integration:** a Shepherd or Cantor channels Welcome on a weakened, non-Massive enemy to convert it into a Rorgh **Willing** variant. Interruptible; each type only once; launch scope limited to workers and basic infantry (asset-scope decision; test one conversion first).
- **Procession and Relays:** Pilgrims raise structures; Relays grant supply and a warp-in field; units arrive through a visible Procession portal. Shepherds can deploy temporary forward Procession fields (20s, 6-tile radius; `rorgh.forward_procession`). Earthans Censor EMP Pulse jams hostile units (blocking abilities and breaking Lattice links).

**Roster map:** Pilgrim (worker), Willbearer (melee shield-bearer), Chanter (ranged hover-platform), Cantor (caster/Welcome), Weaver (heavy walker), Censer (tall beam walker), Herald (area-denial orb), Visitor (flying detector), Shepherd (transport/forward relay), Seraph (air superiority), Radiance (ramping beam), Hymn (long-range artillery), Basilica (carrier), First Voice (late-game flagship). POC slice: Pilgrim, Willbearer, Chanter, Weaver, Visitor, Shepherd.

**Water:** Chanter hovertanks skim over land and all water; air units cross everything; Willbearer, Weaver, and Pilgrim need bridges or land routes.

**Strengths/weaknesses:** elite engagements, shields/Lattice, late-game tech, adaptation via Perspectives; expensive, slow to rebuild, AoE/attrition, Lattice can be broken, Welcome can be denied.

## Unwritten

**Original race; escaped possibilities.** Unwritten are the Garden’s discarded possible people, who escaped the Curator’s pruning into the Margin and learned to draft themselves into reality. Look: unfinished ivory bodies, graphite construction lines, cyan blueprint glow, vermilion editor marks, translucent afterimages; layered parchment architecture and half-drawn cathedrals.

**New mechanics — launch set:**

1. **Duality (Actual + Echo):** every combat unit is an Actual and an Echo. The Echo mirrors orders, deals ~35% damage, has ~50% HP, and cannot be commanded separately.
   - **Transpose:** swap Actual/Echo positions on a cooldown.
   - **Consolidate:** merge Echo into Actual for a heal and short damage buff; Echo reforms after time out of combat, faster inside a Frame.
   - If Actual dies, Echo becomes the new Actual at low health and is briefly stunned; if both die, the unit dies.
   - Enemies cannot tell which is Actual unless they Observe it. AoE hits both. Counterplay: splash, observation/detection, forcing Transpose, killing the Echo.
2. **The Advance (debt):** instantly finish a non-worker unit, building, or research for a ~20–25% surcharge paid as public **Debt** due in ~60s. If unpaid, **Correction** removes the most recently Advanced asset and locks Advance for ~30s. Max Debt scales with HQ tier.
3. **Observation, Insight, Actualize:** Unwritten vision marks enemies **Observed** — no cloak or mobility abilities, bonus damage from Unwritten. First sightings and new map vision generate **Insight**, spent on **Actualize** (pin and reveal a target for ~1.5–2s).
4. **Palimpsests and Frames:** supply building projects a Frame; Echoes reform faster inside, and (stretch) units can swap A/B **Readings** out of combat. Frames are soft anchors, not hard power fields.

**Readings and Revision (implemented stretch systems):** out-of-combat A/B Readings (Draft baseline vs Margin +2 attack/+1 vision/-1 armor; Echoes mirror the Actual) via `SwapReadingCommand`, and Revision at a Palimpsest Hall (`RevisionCommand`: 5 Insight, 30s cooldown, deterministic local 2s rewind of nearby Unwritten units' positions/HP/shields).

**Roster map:** Draughtsman (worker), Skirmisher (ranged pair), Eraser (anti-armor pair), Marginal (hover scout/harasser), Surveyor (flying detector; generates Insight), Redactor (caster; Actualize), Draft Golem (heavy pair), Revisionist (delayed-barrage artillery pair), Skyfold (air transport), Palewing (air fighter pair), Treatise (capital ship). POC slice: Draughtsman, Skirmisher, Eraser, Marginal, Revisionist, Skyfold.

**Water:** Marginal hovers over land and all water; Skyfold and other air units fly; Skirmisher, Eraser, Revisionist, Draughtsman are Terrestrial and need bridges/land.

**Strengths/weaknesses:** vision play, tempo swings via Advance, evasion via Duality; splash damage, observation/detection, Debt Corrections, high skill floor, fragile Echoes.

## Balance guardrails

| Template | Loam / Lumen | Supply | Effective HP band | DPS band |
|---|---|---|---|---|
| Worker | 50 / 0 | 1 | 40–45 | ~4.7 |
| T1 line unit | 50–100 / 0–50 | 1–2 | 45–150 | 9–19 |
| Specialist/scout/caster | 75–150 / 25–100 | 2 | 60–160 | 10–20 + utility |
| T2 heavy | 150–275 / 100–200 | 3–6 | 175–500 | 15–57 |
| T3 capital | 300–400 / 200–300 | 6 | 450–700 | 40–85 |
| Supply building | 100 / 0 | +8 supply | 200–400 | — |
| T1/T2/T3 production | 150–250 / 0–150 | — | 850–1,250 | 36–46s typical |

POC roster costs are placeholder Loam/Lumen amounts (workers never cost Lumen; every race has a Lumen-free line unit and a Lumen-cost advanced unit). Movement classes are authoritative; see [55-economy.md](55-economy.md).
