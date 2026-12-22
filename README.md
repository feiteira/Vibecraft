# Vibecraft

**A four-race real-time strategy game in the StarCraft II tradition, built in the open with Godot and .NET.**

![Vibecraft 3D skirmish battlefield](docs/images/vibecraft-3d.png)

> **Status:** Playable POC — 44-mission solo campaign (Releases A+B), 10-chapter co-op v3, Story Studio map editor + 64 MCP tools, skirmish, mid-match saves, AI matches, replays, and peer-to-peer online PvP/co-op. No accounts or central servers.

## Welcome to the Hearthline

Nine garden worlds circle a dying star, tended by the Long Garden and its caretaker, the Curator. Four civilizations — each with its own way of remembering, growing, connecting and imagining — fight for what comes next.

- **Earthans — Memory.** A Terran-descended diaspora of porcelain cities, lacquered war machines and disciplined combined arms. Relocate production, issue Great Edicts, plant Banner Standards and strike from the shadows with Censors.
- **Choir — Succession.** A Zerg-descended biosphere of pack hunters, living canopies and rapid adaptation. Grow Biomass, hatch broods and shape the battlefield through Bloom, Mire and Ember.
- **Rorgh — Communion.** A Protoss-descended collective bound by compassion and liturgy. Link units in a golden Lattice, Welcome foes, turn the willing and warp armies through Procession fields.
- **Unwritten — Possibility.** Escapees from a finished story fighting to keep the future open. Fight beside Echo duplicates, rewrite reality and borrow power from tomorrow as Debt.

## What you can play

- **Campaign — 44 missions (Release A “Voices” + Release B “Branches”).** Each race has an Act 0 squad prologue, a nine-mission arc with branching 05a/05b paths deepened by 05a2/05b2 missions, and an ending; all four converge in the four-mission Finale (`finale.00`–`finale.03`, three endings mirroring co-op). Objectives include base assault, defense, capture, escort, boss fights, dynamic terrain and Quiet hazards, with progressive roster unlocks, 4 difficulty tiers, Hearthline Ledger cross-mission consequences, mastery `parTicks`, and a dual-clock `StoryDirector` driving spline/PoV camera shots, animated flipbook comms, reactive barks, structured choices and F7 story log.
- **The Living Hearthline.** Between-mission **Command Decks** with cast conversations and re-specpable campaign-only **Register Doctrines** (24 options, isolated from skirmish), the cross-perspective **Hinge Chronicle**, **Curator's Trials** mutator challenges, and **The Margin Workshop** — validated `.vccamp` community campaign packs with localization overlays, custom portraits/codex and a sample pack.
- **Story Studio & AI-native MCP.** Map Format v3 authoring in the in-game editor: 7-page viewport-first Story Studio, Director's Mode spline recording, 3D gizmos, 13 objective kinds, roster/doctrine editors, story playtest + F3 debugger, and 64 MCP tools including Tier 2 Story Architect diagnostics (`capture_shot_preview`, `simulate_branch_matrix`, `analyze_mission_pacing`, `audit_campaign_continuity`, `generate_storyboard_report`).
- **Asymmetric Four-Race Construction.** Each race builds differently — Earthans cooperative on-site assist, Choir Forager root-mutation on Living Canopy, Rorgh Procession warp-in inside Relay power, Unwritten Echo-Drafting with a killable Drafting Echo — fully data-driven and balanced across the 16-pairing matrix and FFA9/1v8 soaks.
- **Dedicated after-action report.** Every battle ends on a full-screen Mission Report instead of an overlay, with **Summary** and **Comparison** tabs covering outcome/objectives/highlights and side-by-side player statistics: APM, accepted/rejected commands, Loam/Lumen gathered, workers and units trained/lost, buildings completed/lost, supply, live units and upgrades. Campaign reports offer **Next Mission**, **Replay/Retry Mission** and **Campaign Menu**; skirmish reports offer **Play Again/Rematch** and **Skirmish Lobby**; online and co-op reports return to the lobby or advance the co-op room to the next chapter.
- **Skirmish — play your way.** Take on one AI, up to eight allied AIs (1vN), or a 9-player free-for-all. Pick Easy, Normal or Hard; watch 2–9 AIs battle with a difficulty for each; or unwind in the Experiment sandbox with free resources and no win condition.
- **Online multiplayer — PvP & Co-op PvE (up to 8 players).** Host or join rooms with Syncthing-style cryptographic Device IDs, mutual-TLS certificate pinning, automatic LAN discovery, STUN/UPnP NAT helpers and an opaque end-to-end-encrypted relay fallback. Share one invite code, mix humans and AI in any team layout, and reconnect mid-match with automatic catch-up and optional AI takeover.
- **2-Player Online Co-op Campaign — *The Two-Voice Register* (Co-op v3).** A handcrafted 10-chapter v3 story (3 Acts, 2 branching forks, 3 endings) for two online commanders, each flying a different faction with their own commander role, animated flipbook comms, choreographed camera sequences and shared story runtime. Hold joint objectives *together*, trade twin-commander banter, drop tactical pings and bounce straight into the next chapter without leaving the room.
- **Race-defining warfare.** 46 units, 32 buildings, 35 upgrades and 32 active abilities across four races, with two resources (Loam and Lumen), add-ons, tech trees, capital ships and distinct racial mechanics.
- **Eight large race-styled battlefields.** Six competitive 1v1 maps (80×52, 6 bases per player) drawn from four race map styles — Origin Land (Earthans), Heartgrove (Choir), Chorus Sanctum (Rorgh) and Thin Margin (Unwritten) — plus the 96×96 four-player Fourfold Verge and the 104×104 nine-player Ninefold Basin, with multi-tier elevation, high-ground vision, water routes, bridges, watchtowers and destructible rocks. Every base follows the shared **8–12 Loam / 2–3 Hearthwell (4:1)** rule — 8/2 or 12/3 only, with main bases always one of those two profiles.
- **Replays & spectator mode.** Every match is recorded deterministically so you can rewatch with timeline seeking, speed controls and fog-of-war perspectives.
- **Save & restore.** F5 quick-saves and F9 quick-loads an in-progress battle; the in-game menu (Esc/M) groups Save Game, Load Game, Resume, Surrender and Return to Lobby/Main Menu, and the main-menu **LOAD GAME** browser manages save files (leaving a battle auto-saves). Campaign objectives, AI opponents and the exact deterministic match state resume at the saved tick.
- **Help & Codex.** Interactive tech trees, guided build paths, browsable units and buildings with live rotating 3D models, lore, and a full field manual.
- **Comfort and polish.** Remappable hotkeys with two slots per action, UI scaling from 75% to 150%, a high-contrast palette, rich tooltips and an in-game command log. All models, portraits, icons, music and sound are original project assets.

## Screenshots

| Title screen | Skirmish lobby |
|:---:|:---:|
| [![Title screen](docs/images/vibecraft-title.png)](docs/images/vibecraft-title.png) | [![Skirmish lobby](docs/images/vibecraft-lobby.png)](docs/images/vibecraft-lobby.png) |
| *Hearthline key art, campaign, skirmish, replays, codex and settings* | *Four faction cards, mode tabs, AI difficulty and tactical map preview* |

| Campaign hub | Campaign mission |
|:---:|:---:|
| [![Campaign hub](docs/images/vibecraft-campaign-hub.png)](docs/images/vibecraft-campaign-hub.png) | [![Campaign mission](docs/images/vibecraft-campaign-mission.png)](docs/images/vibecraft-campaign-mission.png) |
| *44 missions across four race campaigns and the shared four-mission Finale* | *Live objectives, capture zones, escort and boss overlays* |

| Help & Codex | Replay archive |
|:---:|:---:|
| [![Help & Codex](docs/images/vibecraft-codex.png)](docs/images/vibecraft-codex.png) | [![Replay archive](docs/images/vibecraft-replays.png)](docs/images/vibecraft-replays.png) |
| *Interactive tech trees, 3D unit previews, lore and field manual* | *Deterministic match archive with seekable spectator playback* |

## Codex

### Factions at a glance

| Faction | Identity | Signature systems | Worker | Headquarters |
|---|---|---|---|---|
| **Earthans** | Memory · combined arms | Great Edicts, Banner Standards, Decamp/Encamp, Census & Survey | Artisan | Chancery |
| **Choir** | Succession · swarm & adaptation | Biomass, Living Canopy (Bloom / Mire / Ember), Succession, Pack Tactics, Seed charges | Forager | Hearthroot |
| **Rorgh** | Communion · shields & liturgy | Lattice, Welcome / Testimony / Perspectives, Integration, Procession & Warp-In | Pilgrim | Reliquary |
| **Unwritten** | Possibility · duality & revision | Duality Echoes, Transpose / Consolidate, Advance / Debt, Observation / Insight, Readings & Revision | Draughtsman | Scriptorium |

### Units

Costs are listed as **Loam / Lumen** (`—` means no Lumen cost). Supply is the unit's supply cost. Each render is captured from the unit's in-game 3D model.

#### Earthans — 11 units

| Render | Unit | Role | Cost | Supply | Highlights |
|---|---|---|---|---:|---|
| <a href="docs/images/units/earthans-artisan.png"><img src="docs/images/units/earthans-artisan.png" width="64" height="64" alt="Artisan render"></a> | Artisan | Worker | 50 / — | 1 | Builds structures, gathers Loam and can found expansion headquarters |
| <a href="docs/images/units/earthans-banner_guard.png"><img src="docs/images/units/earthans-banner_guard.png" width="64" height="64" alt="Banner Guard render"></a> | Banner Guard | Melee / Standard anchor | 100 / — | 2 | Rallying Cry; plants Banner Standards that shield nearby infantry |
| <a href="docs/images/units/earthans-repeater_crossbow.png"><img src="docs/images/units/earthans-repeater_crossbow.png" width="64" height="64" alt="Repeater Crossbow render"></a> | Repeater Crossbow | Ranged core | 50 / — | 1 | Disciplined core ranged infantry |
| <a href="docs/images/units/earthans-firecart.png"><img src="docs/images/units/earthans-firecart.png" width="64" height="64" alt="Firecart render"></a> | Firecart | Anti-swarm / Canopy clearer | 100 / — | 2 | Wades shallows; Fireburst clears hostile Canopy |
| <a href="docs/images/units/earthans-dragon_cannon.png"><img src="docs/images/units/earthans-dragon_cannon.png" width="64" height="64" alt="Dragon Cannon render"></a> | Dragon Cannon | Siege | 150 / 125 | 3 | Long-range siege; Brace channels +2 armor |
| <a href="docs/images/units/earthans-sky_lantern.png"><img src="docs/images/units/earthans-sky_lantern.png" width="64" height="64" alt="Sky Lantern render"></a> | Sky Lantern | Transport / Heal | 100 / 100 | 2 | Flying transport (4); Lantern Mend heals allies |
| <a href="docs/images/units/earthans-jade_ox.png"><img src="docs/images/units/earthans-jade_ox.png" width="64" height="64" alt="Jade Ox render"></a> | Jade Ox | Heavy walker | 200 / 75 | 4 | Massive frontline walker |
| <a href="docs/images/units/earthans-sky_kite.png"><img src="docs/images/units/earthans-sky_kite.png" width="64" height="64" alt="Sky Kite render"></a> | Sky Kite | Air control | 125 / 75 | 2 | Air-control fighter |
| <a href="docs/images/units/earthans-augur.png"><img src="docs/images/units/earthans-augur.png" width="64" height="64" alt="Augur render"></a> | Augur | Detection / caster | 75 / 75 | 2 | Detector; Farsight reveals, Oathmark marks and slows |
| <a href="docs/images/units/earthans-dragon_junk.png"><img src="docs/images/units/earthans-dragon_junk.png" width="64" height="64" alt="Dragon Junk render"></a> | Dragon Junk | Capital ship | 350 / 250 | 6 | Heavy air capital ship |
| <a href="docs/images/units/earthans-censor.png"><img src="docs/images/units/earthans-censor.png" width="64" height="64" alt="Censor render"></a> | Censor | Sniper / stealth | 125 / 75 | 2 | Censor Veil stealth; EMP Pulse jams abilities and breaks Lattice |

#### Choir — 13 units

| Render | Unit | Role | Cost | Supply | Highlights |
|---|---|---|---|---:|---|
| <a href="docs/images/units/choir-forager.png"><img src="docs/images/units/choir-forager.png" width="64" height="64" alt="Forager render"></a> | Forager | Worker | 50 / — | 1 | Builds, gathers and reclaims battle Remains as Biomass |
| <a href="docs/images/units/choir-wolfpack.png"><img src="docs/images/units/choir-wolfpack.png" width="64" height="64" alt="Wolfpack render"></a> | Wolfpack | Melee swarm | 50 / — | 1 | Pack Tactics; Terrifying Howl; can molt into a Scythe Mantis |
| <a href="docs/images/units/choir-quillback.png"><img src="docs/images/units/choir-quillback.png" width="64" height="64" alt="Quillback render"></a> | Quillback | Durable short-range | 75 / 25 | 2 | Tough bruiser; regenerates in shallow water |
| <a href="docs/images/units/choir-scythe_mantis.png"><img src="docs/images/units/choir-scythe_mantis.png" width="64" height="64" alt="Scythe Mantis render"></a> | Scythe Mantis | Wading ambusher | 100 / 75 | 2 | Scythe Whirl; Mire Cloak stealth |
| <a href="docs/images/units/choir-tide_serpent.png"><img src="docs/images/units/choir-tide_serpent.png" width="64" height="64" alt="Tide Serpent render"></a> | Tide Serpent | Aquatic skirmisher | 75 / 25 | 2 | Deep-water skirmisher with strong water regeneration |
| <a href="docs/images/units/choir-skyherd.png"><img src="docs/images/units/choir-skyherd.png" width="64" height="64" alt="Skyherd render"></a> | Skyherd | Supply / Scout | 100 / — | 0 | Flying supply and scout |
| <a href="docs/images/units/choir-spitter.png"><img src="docs/images/units/choir-spitter.png" width="64" height="64" alt="Spitter render"></a> | Spitter | Ranged core | 75 / — | 1 | Acid Spit shreds armor and deals damage over time |
| <a href="docs/images/units/choir-blastcap_beetle.png"><img src="docs/images/units/choir-blastcap_beetle.png" width="64" height="64" alt="Blastcap Beetle render"></a> | Blastcap Beetle | Suicide AoE | 50 / 25 | 1 | Blastcap Burst area explosion |
| <a href="docs/images/units/choir-rootweaver.png"><img src="docs/images/units/choir-rootweaver.png" width="64" height="64" alt="Rootweaver render"></a> | Rootweaver | Control / support | 100 / 75 | 2 | Root Snare slows enemies; Regrowth heals allies |
| <a href="docs/images/units/choir-storm_owl.png"><img src="docs/images/units/choir-storm_owl.png" width="64" height="64" alt="Storm Owl render"></a> | Storm Owl | Anti-armor air caster | 125 / 75 | 2 | Storm Call reduces enemy attack and speed |
| <a href="docs/images/units/choir-chorister.png"><img src="docs/images/units/choir-chorister.png" width="64" height="64" alt="Chorister render"></a> | Chorister | Brood support | 100 / 50 | 2 | Brood Ward; raises Seed charge cap |
| <a href="docs/images/units/choir-hornet_cloud.png"><img src="docs/images/units/choir-hornet_cloud.png" width="64" height="64" alt="Hornet Cloud render"></a> | Hornet Cloud | Air swarm | 40 / 25 | 1 | Cheap air swarm; Hornet Swarm envenoms |
| <a href="docs/images/units/choir-mammoth.png"><img src="docs/images/units/choir-mammoth.png" width="64" height="64" alt="Mammoth render"></a> | Mammoth | Massive tank | 250 / 150 | 5 | Stampede area damage |

#### Rorgh — 11 units

| Render | Unit | Role | Cost | Supply | Highlights |
|---|---|---|---|---:|---|
| <a href="docs/images/units/rorgh-pilgrim.png"><img src="docs/images/units/rorgh-pilgrim.png" width="64" height="64" alt="Pilgrim render"></a> | Pilgrim | Worker | 50 / — | 1 | Builds, gathers and expands |
| <a href="docs/images/units/rorgh-willbearer.png"><img src="docs/images/units/rorgh-willbearer.png" width="64" height="64" alt="Willbearer render"></a> | Willbearer | Melee shield-bearer | 100 / — | 2 | Warpable frontline shield-bearer |
| <a href="docs/images/units/rorgh-chanter.png"><img src="docs/images/units/rorgh-chanter.png" width="64" height="64" alt="Chanter render"></a> | Chanter | Ranged hover-platform | 125 / 50 | 2 | Chorus Ward restores shields; hover platform |
| <a href="docs/images/units/rorgh-weaver.png"><img src="docs/images/units/rorgh-weaver.png" width="64" height="64" alt="Weaver render"></a> | Weaver | Heavy walker | 250 / 100 | 4 | Massive heavy walker |
| <a href="docs/images/units/rorgh-visitor.png"><img src="docs/images/units/rorgh-visitor.png" width="64" height="64" alt="Visitor render"></a> | Visitor | Detector / Scout | 25 / 75 | 1 | Flying detector and scout |
| <a href="docs/images/units/rorgh-shepherd.png"><img src="docs/images/units/rorgh-shepherd.png" width="64" height="64" alt="Shepherd render"></a> | Shepherd | Transport / Forward relay | 150 / 100 | 2 | Flying transport; Forward Procession enables forward Warp-In |
| <a href="docs/images/units/rorgh-cantor.png"><img src="docs/images/units/rorgh-cantor.png" width="64" height="64" alt="Cantor render"></a> | Cantor | Caster / Welcome | 100 / 75 | 2 | Welcome marks targets for Testimony; can Integrate weakened Welcomed foes |
| <a href="docs/images/units/rorgh-censer.png"><img src="docs/images/units/rorgh-censer.png" width="64" height="64" alt="Censer render"></a> | Censer | Tall beam walker | 175 / 125 | 3 | Censure Beam shreds armor and deals damage over time |
| <a href="docs/images/units/rorgh-herald.png"><img src="docs/images/units/rorgh-herald.png" width="64" height="64" alt="Herald render"></a> | Herald | Area-denial orb | 125 / 100 | 2 | Herald Orb slows enemies |
| <a href="docs/images/units/rorgh-seraph.png"><img src="docs/images/units/rorgh-seraph.png" width="64" height="64" alt="Seraph render"></a> | Seraph | Air superiority | 175 / 125 | 3 | Seraph Lance bursts a single target |
| <a href="docs/images/units/rorgh-hymn.png"><img src="docs/images/units/rorgh-hymn.png" width="64" height="64" alt="Hymn render"></a> | Hymn | Long-range artillery | 175 / 125 | 3 | Hover artillery; Hymn Barrage |

#### Unwritten — 11 units

Every non-worker Unwritten unit spawns an **Echo** duplicate and can **Transpose** or **Consolidate** it.

| Render | Unit | Role | Cost | Supply | Highlights |
|---|---|---|---|---:|---|
| <a href="docs/images/units/unwritten-draughtsman.png"><img src="docs/images/units/unwritten-draughtsman.png" width="64" height="64" alt="Draughtsman render"></a> | Draughtsman | Worker | 50 / — | 1 | Builds, gathers and expands |
| <a href="docs/images/units/unwritten-skirmisher.png"><img src="docs/images/units/unwritten-skirmisher.png" width="64" height="64" alt="Skirmisher render"></a> | Skirmisher | Ranged pair | 75 / — | 2 | Ranged fighter and Echo |
| <a href="docs/images/units/unwritten-eraser.png"><img src="docs/images/units/unwritten-eraser.png" width="64" height="64" alt="Eraser render"></a> | Eraser | Anti-armor pair | 100 / 25 | 2 | Unwrite and Erasing Mark |
| <a href="docs/images/units/unwritten-marginal.png"><img src="docs/images/units/unwritten-marginal.png" width="64" height="64" alt="Marginal render"></a> | Marginal | Scout / Harasser | 75 / 25 | 2 | Hovering scout and harasser |
| <a href="docs/images/units/unwritten-revisionist.png"><img src="docs/images/units/unwritten-revisionist.png" width="64" height="64" alt="Revisionist render"></a> | Revisionist | Delayed-barrage artillery | 150 / 125 | 3 | Long-range artillery pair |
| <a href="docs/images/units/unwritten-skyfold.png"><img src="docs/images/units/unwritten-skyfold.png" width="64" height="64" alt="Skyfold render"></a> | Skyfold | Transport | 100 / 100 | 2 | Flying transport (4) |
| <a href="docs/images/units/unwritten-surveyor.png"><img src="docs/images/units/unwritten-surveyor.png" width="64" height="64" alt="Surveyor render"></a> | Surveyor | Flying detector | 50 / 75 | 1 | Detector; generates Insight |
| <a href="docs/images/units/unwritten-redactor.png"><img src="docs/images/units/unwritten-redactor.png" width="64" height="64" alt="Redactor render"></a> | Redactor | Caster / Actualize | 125 / 100 | 2 | Actualize spends Insight to pin and reveal an enemy |
| <a href="docs/images/units/unwritten-draft_golem.png"><img src="docs/images/units/unwritten-draft_golem.png" width="64" height="64" alt="Draft Golem render"></a> | Draft Golem | Heavy pair | 250 / 150 | 4 | Rewrite Slam area damage |
| <a href="docs/images/units/unwritten-palewing.png"><img src="docs/images/units/unwritten-palewing.png" width="64" height="64" alt="Palewing render"></a> | Palewing | Air fighter pair | 150 / 100 | 2 | Rewrite Bolt |
| <a href="docs/images/units/unwritten-treatise.png"><img src="docs/images/units/unwritten-treatise.png" width="64" height="64" alt="Treatise render"></a> | Treatise | Capital ship | 350 / 250 | 6 | Air capital ship; Redline Barrage debuffs armor and speed |

### Buildings

All structures are worker-built. Headquarters train workers, accept resources and can be rebuilt to expand; each Hearthtap must be placed on a Hearthwell to produce Lumen. Add-ons attach to the first production building, speed training there by 25% where noted, and unlock tier-2 upgrades.

| Faction | Headquarters | Supply | Lumen extractor | Production | Tech & support | Add-ons |
|---|---|---|---|---|---|---|
| **Earthans** | Chancery | Supply Depot | Lantern Kiln | Drill Hall, Sky Dock, Censorate | Standards Hall, Signal Bastion | Conscription Post, Drill Yard |
| **Choir** | Hearthroot | Seedpod | Sunwell Bloom | Brood Grove, Cloud Roost, Elder Glade | Hearttree, Spore Spire | Molt Chamber |
| **Rorgh** | Reliquary | Relay | Chorus Lens | Chorus Hall, Procession Gate, Radiance Spire | Sanctum, Nexus Beacon | Chorus Amplifier |
| **Unwritten** | Scriptorium | Folio Cache | Margin Siphon | Drafting Hall, Cathedral, Palimpsest Hall | Observatory, Margin Spire | Revision Desk |

### Technology & abilities

| Faction | Upgrades | Signature research | Active abilities |
|---|---|---|---|
| **Earthans** | 9 | Banner Doctrine, Court Mandate, Grand Quartermaster, Censorate Doctrine | Brace, Lantern Mend, Rallying Cry, Farsight, Oathmark, Fireburst, Censor Veil, EMP Pulse |
| **Choir** | 8 | Pack Instincts, Brood Pulse, Deep Roots | Scythe Whirl, Terrifying Howl, Mire Cloak, Acid Spit, Blastcap Burst, Root Snare, Regrowth, Storm Call, Brood Ward, Hornet Swarm, Stampede |
| **Rorgh** | 9 | Lattice Communion, Open Welcome, Processional Industry, Radiance Doctrine | Chorus Ward, Welcome, Censure Beam, Herald Orb, Seraph Lance, Hymn Barrage, Forward Procession |
| **Unwritten** | 9 | Insight Architecture, Deep Script, Frame Anchors, Editorial Cycle | Unwrite, Erasing Mark, Actualize, Rewrite Slam, Rewrite Bolt, Redline Barrage |

Every race also has attack, armor and vision upgrades, plus add-on-gated tier-2 attack and armor upgrades.

### Maps

| Map | Players | Style | Character |
|---|---|---|---|
| Hearthline Crossing | 1v1 · 80×52 | Origin Land (Earthans) | S-curved river, 6 bases per player, terraced highlands, 4 watchtowers and 4 destructible rocks |
| Highland Canal | 1v1 · 80×52 | Origin Land (Earthans) | Twin curved aqueducts, lock bridges, 6 bases per player, 4 watchtowers and 4 destructibles |
| Twin Rivers | 1v1 · 80×52 | Heartgrove (Choir) | Root-island lagoon, paired causeway bridges and satellite grove pools |
| Drowned Terrace | 1v1 · 80×52 | Heartgrove (Choir) | Broad terraced lagoon, crescent islets, 6 bases per player |
| Ember Basin | 1v1 · 80×52 | Chorus Sanctum (Rorgh) | Sanctum caldera, reliquary island and bronze processional causeways |
| Glass Flats | 1v1 · 80×52 | Thin Margin (Unwritten) | Mirror-basins, crystalline cliff spines and straight precursor bridges |
| Fourfold Verge | 4 · 96×96 | Ninefold Sanctum | Central Sanctuary lagoon and bridge hub; 5 bases per player, 8 watchtowers and 8 destructibles |
| Ninefold Basin | up to 9 · 104×104 | Ninefold Sanctum | Nine radial capitals plus 2nd/3rd bases each around a central Sanctuary island |

All maps feature multi-tier elevation, ramps, high-ground sightlines and distinct race-styled terrain, water, sky and procedural dressing. The campaign adds 44 unique v3 mission maps plus 10 co-op v3 maps re-skinned to their race styles.

## Get started

All you need is the **.NET 8 SDK** (or newer compatible SDK) and **Godot 4.7.2 .NET/mono**. From the project root:

```bash
./run.sh                          # build and open the main menu
./run.sh --quickstart             # jump straight into 1v1 Earthans vs Choir
./run.sh --ai-vs-ai --speed=2     # watch 2-9 AIs battle
./run.sh --campaign=earthans.01   # start the Earthans campaign
./run.sh --replays                # browse saved replays
./run.sh --saves                  # load a saved game
./run.sh --codex                  # open Help & Codex
./run.sh --multiplayer            # open the online multiplayer browser
./scripts/run_relay.sh            # run your own relay/rendezvous server
```

The launch scripts auto-detect `dotnet` and Godot; set `DOTNET_ROOT`/`DOTNET_BIN` or `GODOT_BIN` if your tools live elsewhere. After the first build, add `--no-build` to skip rebuilding. Full launch flags and manual commands are listed in the [development reference](docs/DEVELOPMENT.md).

Nightly packages for Linux, Windows, and macOS are built automatically from `main` at 03:00 UTC; download the latest from the rolling [`nightly` prerelease](https://github.com/feiteira/Vibecraft/releases/tag/nightly) or the workflow artifacts.

## Controls

| Action | Input |
|---|---|
| Select | Left-click or drag a box; Shift adds; Ctrl+click selects all units of that type (owned buildings: all on-screen buildings of that type); double-click selects all units of a type |
| Move, attack, gather, set rally | Right-click |
| Attack-move | `A`, then left-click |
| Stop / Hold / Patrol | `S` / `H` / `P`, then left-click for patrol |
| Control groups | `Ctrl+1`–`0` assign, `1`–`0` recall, Shift add, Alt steal |
| Camera | Arrow keys pan, mouse wheel zooms, `Q`/`E` rotate, minimap click/drag |
| Match | Space pause, `[` / `]` change speed, `Tab` toggle AI control, `R` restart, `F5` quick save, `F9` quick load, `Esc` / `M` in-game menu (Save, Load, Surrender, Return) |
| Mission Report | `Tab`/`←`/`→` switch Summary/Comparison, `Enter` default action, `R` replay/rematch, `M` menu/lobby |
| Online match | Space requests a host-synced pause, `Enter` opens chat, `M` leaves the match (auto-saves the replay) |
| Co-op campaign | `Alt` + right-click drops a tactical ping for your partner; `F7` toggles the story transmission log |
| Story & witness | `F7` story log (solo + co-op), `Ctrl+V` Witness Mode (Tactical → Over-Shoulder → Unit PoV) on a selected unit in replays/spectator/live, `F3` performance/story-debug overlay |
| Interface | `F8` command log, `F10` hotkey drawer, `F3` performance overlay, `Esc` cancel |

Every hotkey can be rebound in **Settings & Hotkeys**.

## Learn more

- **World & rules:** [Vision](docs/00-vision.md) · [Factions](docs/20-factions.md) · [Story](docs/30-story.md) · [Economy](docs/55-economy.md) · [Maps, terrain & water](docs/50-maps-and-water.md) · [Input & hotkeys](docs/40-input-and-hotkeys.md) · [Roster matrix](docs/roster-matrix.md)
- **Balance & sign-off:** [Balance Review Report](docs/design/BALANCE_REVIEW_REPORT.md) · [Asymmetric Construction ADR](docs/design/ADR-asymmetric-construction.md) · [Roster matrix](docs/roster-matrix.md)
- **Engineering:** [Tech architecture](docs/70-tech-architecture.md) · [AI](docs/60-ai-poc.md) · [Movement & crowds](docs/90-movement-and-crowds.md) · [Development & project status](docs/DEVELOPMENT.md) · [Roadmap](docs/80-roadmap.md) · [Master plan](docs/MASTER_PLAN.md)
- **Project:** [Contributing](CONTRIBUTING.md) · [Modding](docs/MODDING.md) · [Packaging](docs/PACKAGING.md) · [Versioning](docs/VERSIONING.md) · [Asset credits](docs/asset-credits.md) · [Changelog](CHANGELOG.md)

## Contributing

Vibecraft is a solo-led open-source project. Bug reports, playtests, balance ideas, maps, data and original art or audio are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md). Run `./test.sh` for the test suite and `./smoke.sh` for the headless smoke suite.

## License

Code is licensed under **MIT** ([LICENSE](LICENSE)). Original art, data, documentation and lore are licensed under **CC BY-SA 4.0** ([LICENSE-ASSETS.md](LICENSE-ASSETS.md), [asset credits](docs/asset-credits.md)).
