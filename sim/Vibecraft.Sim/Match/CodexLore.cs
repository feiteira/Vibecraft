namespace Vibecraft.Sim.Match;

/// <summary>
/// Curated lore and guided-path copy for the Help &amp; Codex. Mechanical facts always come
/// from <see cref="MatchCatalog"/>; this file only supplies flavor and progression rationale.
/// </summary>
public static class CodexLore
{
    public static readonly IReadOnlyDictionary<string, CodexRaceInfo> Races = BuildRaces();

    private static readonly IReadOnlyDictionary<string, string> EntriesById = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Earthans units
        ["earthans.artisan"] = "Field-craftsman in a lacquered conical sun-hat, carrying a jade-tipped mattock and a woven pannier that fills with glowing Loam or Lumen. When the Banners are called, the basket drops and a lacquer buckler unfolds.",
        ["earthans.banner_guard"] = "Ceremonial shock-infantry in porcelain lamellar, bearing an octagonal jade buckler and a towering Standard Halberd. Its planted Standard becomes a rallying point for nearby Earthan infantry.",
        ["earthans.repeater_crossbow"] = "Disciplined marksman in dark-slate gambeson and plumed brimmed helm, working a magazine-fed repeating crossbow with a translucent jade bolt cassette.",
        ["earthans.firecart"] = "Amphibious war-chariot on oversized bronze paddle-wheels, mounting twin hearthfire nozzles fed by glowing amber fuel spheres. Built to churn through shallows and clear Choir Canopy.",
        ["earthans.dragon_cannon"] = "Coiled porcelain siege battery with a horned dragon-muzzle barrel and folding bronze recoil spades. When it Braces, stabilizer legs bite into the earth.",
        ["earthans.sky_lantern"] = "Armored octagonal Kongming lantern airship with a slung teak-and-porcelain gondola. Its ventral brass lotus emitter streams warm healing motes to allies below.",
        ["earthans.jade_ox"] = "Towering guardian-ox walker plated in emerald jade over dark iron hydraulics, its gilded horns and chest core leading a close-range armored charge.",
        ["earthans.sky_kite"] = "Swallow-tailed war-kite interceptor with stretched silk delta wings, a needle-nosed porcelain fuselage and twin wingtip bolt pods.",
        ["earthans.augur"] = "Scholar-navigator in ivory-and-ink robes, haloed by a rotating brass-and-jade armillary collar. Its divination staff turns battlefield sight into a star-chart.",
        ["earthans.dragon_junk"] = "Flying treasure-junk flagship with an upturned dragon prow, three ribbed solar-silk sails, keel braziers and broadside dragon-cannon turrets.",
        ["earthans.censor"] = "Covert intelligence operative in an optical-weave cloak and featureless porcelain half-mask, carrying a ceramic rail-longrifle and an EMP resonance bell.",

        // Choir units
        ["choir.forager"] = "Nimble badger-like burrower with a woven root-wicker pannier and a glowing lichen-cap symbiont behind its ears that whispers to the Understory.",
        ["choir.wolfpack"] = "Athletic timber-wolf warrior wearing a braided root collar set with a glowing Understory throat-chime. They fight best when the pack strikes one target together.",
        ["choir.quillback"] = "Armored amphibious bruiser with a domed bark-and-ivory shell bristling with coral-tipped quills. River moss knits its wounds while it wades.",
        ["choir.scythe_mantis"] = "Reed-slender orchid-mantis hunter on stilt legs, its translucent jade scythe-arms edged with bioluminescent serrations for ambush in the shallows.",
        ["choir.tide_serpent"] = "Bioluminescent river-orca-eel with fan-fins and a coral-armored crest, at home only in shallow or deep water where its lateral lines pulse with healing light.",
        ["choir.skyherd"] = "A gentle sky-jellyfish and flying manta-cetacean whose translucent canopy carries a hanging root cradle, escorted by tiny corvid scouts.",
        ["choir.spitter"] = "Hooded chameleon-cobra skirmisher that flares a coral neck frill and spits glowing lime acid from twin cheek sacs.",
        ["choir.blastcap_beetle"] = "Plump scarab carrier bearing a swollen, flickering amber puffball. The symbiotic spore-pod bursts in a botanical flash, so enemies learn to spot it first.",
        ["choir.rootweaver"] = "Antlered forest stag and walking dryad-elk, its branching antlers strung with living vine lanterns. It snares enemies in thorn roots and calls pollen-rich Regrowth.",
        ["choir.storm_owl"] = "Great horned lightning-owl in copper-tipped plumage, carrying a coral-and-wood resonator that calls static storms down on armored targets.",
        ["choir.chorister"] = "Tall crowned crane-corvid songkeeper draped in living petals, its hanging coral chime amplifying seed charges and projecting the protective Brood Ward.",
        ["choir.hornet_cloud"] = "A tight trio of jewel-armored giant pollen-wasps flying in staggered formation, each venom stinger trailing emerald light.",
        ["choir.mammoth"] = "Ancient tusked forest-matriarch carrying a terraced canopy-howdah of heartwood and flowering coral. When she Stampedes, the ground answers.",

        // Rorgh units
        ["rorgh.pilgrim"] = "Humble porcelain acolyte-automaton in a hooded cowl, a single golden choir-eye glowing in its obsidian faceplate. Its floating censer-ring gathers Loam and Lumen.",
        ["rorgh.willbearer"] = "Frontline paladin-shell in folded porcelain vestments, bearing a stained-glass tower shield and a tuning-fork resonant blade tethered to the Lattice by a gold spine link.",
        ["rorgh.chanter"] = "Crescent hover-dais of fluted ceramic petals carrying a merged choir-turret and twin harmonic bell-cannons that skim over land and water.",
        ["rorgh.weaver"] = "Four-legged porcelain cathedral-strider with a rotating golden astrolabe core inside its open ribs. It lashes close enemies with resonant arc-filaments.",
        ["rorgh.visitor"] = "Small obsidian sensor orb cradled in counter-rotating porcelain-and-gold gimbal rings, drifting on golden dust motes as the Communion's eye.",
        ["rorgh.shepherd"] = "Arched sanctuary-barge of white porcelain surrounding a suspended golden portal ring. It carries allies and can deploy a temporary Forward Procession field.",
        ["rorgh.cantor"] = "Robed conductor and diplomat of the Welcome, crowned with a radiant sunburst halo while three incense thuribles circle its shoulders.",
        ["rorgh.censer"] = "Towering tri-pedal stilt-walker supporting a suspended bell-tower censer. Its obsidian prism focuses a searing golden-white Censure Beam.",
        ["rorgh.herald"] = "Inverted lotus-cup hover-chariot cradling a pulsing stained-glass resonance sphere that rings out slowing Herald Orbs.",
        ["rorgh.seraph"] = "Six-winged liturgical starfighter of porcelain and stained glass, folding its gilded feather-blades forward to fire a piercing Seraph Lance.",
        ["rorgh.hymn"] = "Levitating pipe-organ catamaran whose seven ascending golden organ-barrels sing high-arcing Hymn Barrages across the battlefield.",

        // Unwritten units
        ["unwritten.draughtsman"] = "Unfinished ivory-plaster artisan with graphite grid lines and an origami parchment apron, accompanied by a floating brass-and-cyan drafting compass.",
        ["unwritten.skirmisher"] = "Folded-vellum marksman in layered origami cloak plates, its split-rail drafting carbine firing blue-white calibration darts.",
        ["unwritten.eraser"] = "Editorial executioner in faceted vellum-and-graphite armor, wielding twin vermilion-edged redaction blades that leave glowing strikethrough marks.",
        ["unwritten.marginal"] = "Razor-thin origami paper-dart skimmer gliding over land and water on chevron wings traced in cyan contour light.",
        ["unwritten.revisionist"] = "Four-legged architectural drafting-table walker with a hovering cyan blueprint sphere, sketching delayed impact-reticles before collapsing them onto a target.",
        ["unwritten.skyfold"] = "Origami crane-barge airship whose creased ivory wings cradle a hollow geometric cargo frame glowing with cyan grid pockets.",
        ["unwritten.surveyor"] = "Floating ivory-and-graphite polyhedron inside a rotating cyan protractor ring, sweeping a blueprint scanning cone across the ground.",
        ["unwritten.redactor"] = "Pleated parchment architect-surgeon behind a half-drawn porcelain mask, flanked by orbiting vermilion editorial brackets that pin enemies as Observed.",
        ["unwritten.draft_golem"] = "Hulking half-sculpted architectural mannequin whose hollow joints are held together by cyan wireframe trusses and vermilion tension-pins.",
        ["unwritten.palewing"] = "Twin-blade folded vellum interceptor with floating crescent wings hung around a cyan-lit graphite spine, aligned by blueprint guide-lines.",
        ["unwritten.treatise"] = "Half-drawn cathedral-codex flagship: tiered parchment pages fan outward around a vertical architectural spine, ringed by cyan astrolabe circles and raining Redline Barrages.",

        // Earthans buildings and add-ons
        ["earthans.chancery"] = "Grand octagonal field-court pagoda on a stepped stone-and-jade plinth. Its gilded Edict Mast flies the banner of whichever Great Edict — Mountain, River or Hearth — is active.",
        ["earthans.drill_hall"] = "Fortified barracks pavilion with wide lacquer gates and four folding bronze crane-jacks, so the whole hall can Decamp and walk to a new front.",
        ["earthans.supply_depot"] = "Octagonal porcelain-and-teak granary under a bronze-banded dome, ringed by jade Loam amphorae with a rotating weather-lantern finial.",
        ["earthans.lantern_kiln"] = "Conical porcelain furnace-lantern straddling a Hearthwell on three arched jade legs, drawing white-gold starlight up through glass louvers.",
        ["earthans.sky_dock"] = "Elevated mooring tower and cantilever launch gantry with sweeping red-lacquer crane arms and amber approach lanterns for the Concord's air fleet.",
        ["earthans.standards_hall"] = "Circular Hall of Memory and Martial Seals built around a rotating golden seal-cylinder and braided silk banner shrine. Its Standards Aura strengthens nearby soldiers.",
        ["earthans.censorate"] = "Shadowed obsidian-and-porcelain watch pavilion with shuttered lattice blinds and a revolving bronze sensor bell beneath dark eaves.",
        ["earthans.signal_bastion"] = "Slender celestial mirror-beacon tower topped with a brass-and-jade parabolic dish and paper-seal wind chimes that extend the Concord's vision net.",
        ["earthans.conscription_post"] = "Drum-and-muster side annex whose lacquered war-drum and rapid-dispatch archway speed up training at its Drill Hall.",
        ["earthans.drill_yard"] = "Proving forge and calibration courtyard with a glowing jade tempering vat, built to unlock the Drill Hall's tier-two research.",

        // Choir buildings and add-ons
        ["choir.hearthroot"] = "Ancient hollow banyan-sequoia sanctuary whose buttress roots cradle a luminous Understory server-heart. Its broad canopy anchors the Living Canopy.",
        ["choir.brood_grove"] = "Amphitheater of ribbed coral-and-wood nesting cradles around a warm mist-filled nursery pool lined with glowing incubation seed-pods.",
        ["choir.seedpod"] = "Translucent lotus-lantern pod held in four curling heartwood sepals, pulsing with golden-green nutrient pollen.",
        ["choir.sunwell_bloom"] = "Giant sun-catching lily-chalice whose layered ivory-and-coral petals breathe open above a Hearthwell, drawing starlight down through golden sap-veins.",
        ["choir.hearttree"] = "Crystal-sapped mycelial willow-spire with a pulsing neural-root lattice. Hanging vine-chimes shift colour with Bloom, Mire or Ember Succession.",
        ["choir.cloud_roost"] = "Spiral cliff-aerie and woven treetop bough-tower with cantilevered perches, wind streamers and a glowing nesting crown high above the ground.",
        ["choir.elder_glade"] = "Megalithic living root-arch wide enough for a Mammoth to pass beneath, carved with ancient bone-and-coral wind-totems.",
        ["choir.spore_spire"] = "Tiered mushroom-cap and coral-flute broadcast tower releasing rings of bioluminescent spores to sustain outlying Living Canopy.",
        ["choir.molt_chamber"] = "Translucent amber-chitin conservatory cocoon grafted onto a Brood Grove, humming with evolutionary mycelium threads.",

        // Rorgh buildings and add-ons
        ["rorgh.reliquary"] = "Domed white-porcelain sanctuary ringed by curved flying buttresses beneath a slowly turning golden astrolabe halo. Its black-glass oculus anchors Lattice and Procession.",
        ["rorgh.chorus_hall"] = "Twin-aisled liturgical nave and warp-in amphitheater whose sunken obsidian floor ignites with golden chevrons whenever units are trained.",
        ["rorgh.relay"] = "Floating split-obelisk chalice whose porcelain crescents cradle a golden diamond-prism, projecting a Procession warp-in mandala onto the ground.",
        ["rorgh.chorus_lens"] = "Three-spired porcelain observatory cradle suspending a faceted stained-glass lens above a Hearthwell, focusing starlight into golden choral beams.",
        ["rorgh.sanctum"] = "Octagonal archive of Testimony wrapped in golden harp-filigree ribs around three floating memory-vessels — one for each Perspective waiting to be earned.",
        ["rorgh.procession_gate"] = "Colossal standing golden triumphal portal framed by angel-wing porcelain buttresses, its veil of starlight rippling with every warp-in.",
        ["rorgh.radiance_spire"] = "Cathedral pipe-organ bell-spire of clustered gilded resonance tubes and delicate porcelain flying ribs beneath a hovering crown halo.",
        ["rorgh.nexus_beacon"] = "Suspended censer-lighthouse ringed by three counter-rotating golden gimbals that broadcast wider Procession resonance.",
        ["rorgh.chorus_amplifier"] = "Gilded harmonic resonator bell-dome grafted beside a Chorus Hall, its hovering tuning arcs accelerating production and empowering tier-two research.",

        // Unwritten buildings and add-ons
        ["unwritten.scriptorium"] = "Half-solid, half-wireframe ivory pavilion resting on a luminous cyan floorplan, crowned by a hovering architectural compass and quill-spire.",
        ["unwritten.drafting_hall"] = "Open cantilevered studio hall whose tilted parchment roof planes reveal cyan unit blueprints hanging inside the double-width archway.",
        ["unwritten.folio_cache"] = "Towering stack of floating folded folios bound by cyan corner-brackets, projecting crisp drafting lines that mark the Palimpsest Frame.",
        ["unwritten.margin_siphon"] = "Inverted fountain-nib and caliper tripod straddling a Hearthwell, siphoning starlight into a glass inkwell of shimmering Margin Ink.",
        ["unwritten.observatory"] = "Split-dome planetarium — one half carved ivory, the other glowing cyan meridian wireframe — housing a rotating brass drafting-eye telescope.",
        ["unwritten.cathedral"] = "Half-drawn Gothic-origami basilica whose pointed ivory arches dissolve midway upward into cyan elevation blueprints and vermilion dimension lines.",
        ["unwritten.palimpsest_hall"] = "Double-exposed sanctuary: a solid ivory hall overlapped by a ghosted cyan second draft, crowned with a circular timeline astrolabe that powers Revision.",
        ["unwritten.margin_spire"] = "Razor-slender vertical plumb-line obelisk of disconnected ivory segments aligned along a blazing cyan axis with red margin ticks.",
        ["unwritten.revision_desk"] = "Slanted illuminated drafting table and cyan lightbox with a floating T-square, vernier calipers and vermilion stamp seals, fitted beside a Drafting Hall."
    };

    public static string Entry(string id) => EntriesById.TryGetValue(id, out var lore) ? lore : string.Empty;

    private static IReadOnlyDictionary<string, CodexRaceInfo> BuildRaces()
    {
        var earthans = new CodexRaceInfo(
            "earthans",
            "Earthans",
            "Memory",
            "The Earthan Concord",
            "An East Asian-inspired diaspora carried by the ark-fleet River of Stars, the Earthans answered a distress signal and found the Hearthline as a possible refuge for billions. Their silk-and-ceramic war machines are built to keep promises to the dead.",
            "We kept our promise to the dead.",
            "Mobile combined arms, relocatable production, planted Standards and the Great Edicts.",
            "Sanctuary can harden into a walled state, and emergency powers can outlive the emergency.",
            new[]
            {
                new TechTreeGuideStep(
                    "earthans.1",
                    "Foundation",
                    "Raise the Chancery and wake the economy",
                    "Start at the Chancery: train Artisans, add Supply Depots for headroom, and place a Lantern Kiln on a Hearthwell for Lumen.",
                    "Every Concord strategy begins with a steady worker line and two incomes. Vision at the Chancery also guards your opening from early raids.",
                    new[] { "earthans.chancery", "earthans.artisan", "earthans.supply_depot", "earthans.lantern_kiln", "earthans.vision_1" }),
                new TechTreeGuideStep(
                    "earthans.2",
                    "Core Army",
                    "Muster the Drill Hall",
                    "Build a Drill Hall, then research Whetstones and Lacquered Plates before adding Banner Guards, Repeater Crossbows and Firecarts to the line.",
                    "This gives you a durable frontline, a ranged core, and Firecarts to punish swarms and clear Choir Canopy.",
                    new[] { "earthans.drill_hall", "earthans.attack_1", "earthans.armor_1", "earthans.banner_guard", "earthans.repeater_crossbow", "earthans.firecart" }),
                new TechTreeGuideStep(
                    "earthans.3",
                    "Branch Point",
                    "Choose a Drill Hall add-on",
                    "Pick one side annex: Conscription Post for faster training, or Drill Yard to unlock Dragonfire Tempering and Jade Lattice Plating. They are mutually exclusive.",
                    "Conscription Post trades late-game upgrades for tempo; Drill Yard unlocks the tier-two attack and armour upgrades that gate your heaviest units.",
                    new[] { "earthans.conscription_post", "earthans.drill_yard", "earthans.attack_2", "earthans.armor_2" }),
                new TechTreeGuideStep(
                    "earthans.4",
                    "Air and Heavies",
                    "Open the Sky Dock",
                    "Add a Sky Dock for Sky Lanterns, Sky Kites and the Augur. With Whetstones and Lacquered Plates done, field Dragon Cannons, Jade Oxen and the Dragon Junk flagship.",
                    "The Sky Dock turns that stable economy into mobility, detection and capital-ship pressure while keeping your production safe by Decamping when threatened.",
                    new[] { "earthans.sky_dock", "earthans.sky_lantern", "earthans.sky_kite", "earthans.augur", "earthans.dragon_cannon", "earthans.jade_ox", "earthans.dragon_junk" }),
                new TechTreeGuideStep(
                    "earthans.5",
                    "Standards and Support",
                    "Build the Standards Hall",
                    "Raise a Standards Hall to research Banner Doctrine and Grand Quartermaster, then extend its aura with a Signal Bastion.",
                    "Banner Doctrine toughens every planted Standard while Grand Quartermaster speeds all production. The Signal Bastion widens your vision net.",
                    new[] { "earthans.standards_hall", "earthans.signal_bastion", "earthans.standard_doctrine", "earthans.quartermaster" }),
                new TechTreeGuideStep(
                    "earthans.6",
                    "Mastery",
                    "Commission the Censorate",
                    "Add a Censorate for Censors and Censorate Doctrine, and finish Court Mandate at the Chancery.",
                    "Censors bring stealth, sniping and EMP Pulse counterplay against Rorgh Lattice, while Court Mandate shortens the cooldowns on your Great Edicts, Census and Survey.",
                    new[] { "earthans.censorate", "earthans.censor", "earthans.censor_doctrine", "earthans.edict_mastery" })
            });

        var choir = new CodexRaceInfo(
            "choir",
            "Choir",
            "Succession",
            "The Verdant Choir",
            "A multispecies civilization of corvids, wolves, elephants, cetaceans, insects and fungi linked by the Understory, a consensus AI and ecological caretaker. Its animals remain persons; the packs argue, and the AI advises more than it commands.",
            "The forest remembered everyone. It did not remember everyone's name.",
            "Living Canopy biomes, Biomass and Succession, Pack Tactics, seed charges and HatchBrood.",
            "Forced rewilding: the AI's care can override consent, and the many may cull the few.",
            new[]
            {
                new TechTreeGuideStep(
                    "choir.1",
                    "Foundation",
                    "Root the Hearthroot",
                    "Grow from your Hearthroot: train Foragers, place Seedpods for supply, plant a Sunwell Bloom on a Hearthwell, and take Symbiont Eyes at the Hearthroot.",
                    "Choir economies run on mature canopy and Remains. Early Foragers, supply and Lumen let you spend Biomass on Succession and brood growth later.",
                    new[] { "choir.hearthroot", "choir.forager", "choir.seedpod", "choir.sunwell_bloom", "choir.vision_1" }),
                new TechTreeGuideStep(
                    "choir.2",
                    "Core Brood",
                    "Raise the Brood Grove",
                    "Build a Brood Grove, research Hardened Fangs, then begin mixing Wolfpacks, Quillbacks, Scythe Mantises, Tide Serpents and Spitters.",
                    "Hardened Fangs comes first because Scythe Mantis ambushers depend on it. Quillbacks and Tide Serpents own the shallows while Wolfpacks punish isolated targets.",
                    new[] { "choir.brood_grove", "choir.attack_1", "choir.wolfpack", "choir.quillback", "choir.scythe_mantis", "choir.tide_serpent", "choir.spitter" }),
                new TechTreeGuideStep(
                    "choir.3",
                    "Molt and Swarm",
                    "Graft the Molt Chamber",
                    "Attach a Molt Chamber to the Brood Grove, add Chitin Weave, then research Razor Chitin and Ironbark Carapace for Blastcap Beetles and Rootweavers.",
                    "The Molt Chamber speeds every Brood Grove hatch and is required for the tier-two attack and armour upgrades. Blastcaps break formations; Rootweavers hold them in place.",
                    new[] { "choir.molt_chamber", "choir.armor_1", "choir.attack_2", "choir.armor_2", "choir.blastcap_beetle", "choir.rootweaver" }),
                new TechTreeGuideStep(
                    "choir.4",
                    "Succession",
                    "Grow the Hearttree",
                    "Grow a Hearttree to train Choristers and research Pack Instincts, Brood Pulse and Deep Roots.",
                    "The Hearttree is the anchor for Bloom, Mire and Ember Succession. Choristers add seed-charge support and Brood Ward while these upgrades empower the whole swarm.",
                    new[] { "choir.hearttree", "choir.chorister", "choir.pack_instincts", "choir.brood_pulse", "choir.succession_mastery" }),
                new TechTreeGuideStep(
                    "choir.5",
                    "Sky",
                    "Open the Cloud Roost",
                    "Raise a Cloud Roost above the Hearttree for Skyherds, Storm Owls and Hornet Clouds.",
                    "Skyherds scout and carry allies, Storm Owls punish armored targets from the air, and Hornet Clouds give the Choir a cheap flying swarm.",
                    new[] { "choir.cloud_roost", "choir.skyherd", "choir.storm_owl", "choir.hornet_cloud" }),
                new TechTreeGuideStep(
                    "choir.6",
                    "Mastery",
                    "Shape the Elder Glade",
                    "Complete the chain with an Elder Glade for Mammoths, and add a Spore Spire to extend the Living Canopy.",
                    "Mammoths are the Choir's walking siege line; the Spore Spire widens your biome so Succession effects and healing reach the front.",
                    new[] { "choir.elder_glade", "choir.mammoth", "choir.spore_spire" })
            });

        var rorgh = new CodexRaceInfo(
            "rorgh",
            "Rorgh",
            "Communion",
            "The Rorgh Communion",
            "A post-biological chorus of minds that survived the loss of its home by merging. From white-porcelain reliquaries and hovering golden Procession rings, they offer outsiders the Welcome — and genuinely believe mercy is being mistaken for invasion.",
            "No one was alone. No one was only themselves.",
            "Lattice links and shields, Welcome, Testimony and Perspectives, Integration, Procession warp-ins and elite hover and air units.",
            "Forced Welcome: unity can erase difference, and 'you'll thank us' is still coercion.",
            new[]
            {
                new TechTreeGuideStep(
                    "rorgh.1",
                    "Foundation",
                    "Open the Reliquary",
                    "Begin at the Reliquary: train Pilgrims, raise Relays for supply and Procession fields, place a Chorus Lens on a Hearthwell and research Chorus Sight.",
                    "The Rorgh are expensive and deliberate. Relays double as warp-in pylons, so early supply and Lumen decide how quickly the Communion fields its elite core.",
                    new[] { "rorgh.reliquary", "rorgh.pilgrim", "rorgh.relay", "rorgh.chorus_lens", "rorgh.vision_1" }),
                new TechTreeGuideStep(
                    "rorgh.2",
                    "Core Host",
                    "Build the Chorus Hall",
                    "Build a Chorus Hall, research Resonant Blades and Reliquary Lattice first, then add Willbearers, Chanters, Weavers, Visitors and Shepherds.",
                    "Weavers require Resonant Blades, so take it early. Willbearers anchor the Lattice, Chanters project ranged fire, Visitors detect, and Shepherds carry or deploy forward Procession fields.",
                    new[] { "rorgh.chorus_hall", "rorgh.attack_1", "rorgh.armor_1", "rorgh.willbearer", "rorgh.chanter", "rorgh.weaver", "rorgh.visitor", "rorgh.shepherd" }),
                new TechTreeGuideStep(
                    "rorgh.3",
                    "Amplifier",
                    "Attach the Chorus Amplifier",
                    "Attach a Chorus Amplifier to the Chorus Hall to train faster and research the tier-two attack and armour upgrades.",
                    "Elite Rorgh units are slow to replace; the Amplifier pays for itself while unlocking the upgrades that keep your shields and cohesion ahead of enemy armies.",
                    new[] { "rorgh.chorus_amplifier", "rorgh.attack_2", "rorgh.armor_2" }),
                new TechTreeGuideStep(
                    "rorgh.4",
                    "Processional Tech",
                    "Raise the Sanctum",
                    "Build a Sanctum for Open Welcome, Lattice Communion and Processional Industry, then anchor wider fields with a Nexus Beacon.",
                    "Sanctum research turns the Lattice from a formation bonus into a battlefield identity: stronger links, longer Welcome and harder-hitting Procession fields.",
                    new[] { "rorgh.sanctum", "rorgh.nexus_beacon", "rorgh.welcome_doctrine", "rorgh.lattice_communion", "rorgh.processional_industry" }),
                new TechTreeGuideStep(
                    "rorgh.5",
                    "Warp-In Gate",
                    "Unseal the Procession Gate",
                    "Add a Procession Gate for Cantors, Censers, Heralds and Seraphs, and warp them into any Procession field.",
                    "This is the Communion's strike wing: Cantors mark enemies for Testimony and Integration, Censers focus beams, Heralds deny ground and Seraphs rule the sky.",
                    new[] { "rorgh.procession_gate", "rorgh.cantor", "rorgh.censer", "rorgh.herald", "rorgh.seraph" }),
                new TechTreeGuideStep(
                    "rorgh.6",
                    "Mastery",
                    "Ring the Radiance Spire",
                    "Complete the tree with a Radiance Spire for Hymns and Radiance Doctrine.",
                    "Hymn artillery punishes static defences from beyond retaliation range, and Radiance Doctrine sharpens the Spire's supporting presence.",
                    new[] { "rorgh.radiance_spire", "rorgh.hymn", "rorgh.radiance_doctrine" })
            });

        var unwritten = new CodexRaceInfo(
            "unwritten",
            "Unwritten",
            "Possibility",
            "The Unwritten",
            "The Garden's pruned possibilities — escaped drafts, including possible versions of the other races — who fled into the Margin and learned to draft themselves into reality. Half-sculpted ivory bodies walk beside cyan blueprint lines and vermilion editor marks.",
            "No one's tomorrow was decided. Not everyone woke up in the same today.",
            "Duality Actual/Echo pairs, Advance debt, Observation and Insight, Palimpsest Frames, Readings and Revision.",
            "Treating actual people as drafts; keeping options open can mean never committing to save anyone.",
            new[]
            {
                new TechTreeGuideStep(
                    "unwritten.1",
                    "Foundation",
                    "Draft the Scriptorium",
                    "Start at the Scriptorium: train Draughtsmen, raise Folio Caches for supply and Palimpsest Frames, place a Margin Siphon on a Hearthwell and research Survey Lines.",
                    "Frames speed Echo reform and supply is cheap to secure. Advance lets you convert surplus Lumen and Loam into tempo, but keep Debt within your capacity.",
                    new[] { "unwritten.scriptorium", "unwritten.draughtsman", "unwritten.folio_cache", "unwritten.margin_siphon", "unwritten.vision_1" }),
                new TechTreeGuideStep(
                    "unwritten.2",
                    "Core Draft",
                    "Open the Drafting Hall",
                    "Build a Drafting Hall, research Sharpened Draft first, then add Skirmishers, Erasers, Marginals, Revisionists and Skyfolds.",
                    "Revisionists require Sharpened Draft. Each combat pair is an Actual and an Echo, so every purchase is two bodies and two sources of damage.",
                    new[] { "unwritten.drafting_hall", "unwritten.attack_1", "unwritten.skirmisher", "unwritten.eraser", "unwritten.marginal", "unwritten.revisionist", "unwritten.skyfold" }),
                new TechTreeGuideStep(
                    "unwritten.3",
                    "Revision Desk",
                    "Fit the Revision Desk",
                    "Add a Revision Desk to train faster, research Marginal Notes, then unlock Bold Strokes and Drafted Plate.",
                    "Tier-two upgrades multiply both halves of every Duality pair. The Revision Desk is their prerequisite and pays off every unit you queue afterward.",
                    new[] { "unwritten.revision_desk", "unwritten.armor_1", "unwritten.attack_2", "unwritten.armor_2" }),
                new TechTreeGuideStep(
                    "unwritten.4",
                    "Insight",
                    "Raise the Observatory",
                    "Build an Observatory for Insight Architecture, Deep Script and Frame Anchors, then extend its Frame with a Margin Spire.",
                    "Insight powers Redactor's Actualize and Palimpsest Hall's Revision. Observatory research feeds that engine and widens your Palimpsest Frames.",
                    new[] { "unwritten.observatory", "unwritten.margin_spire", "unwritten.insight_architecture", "unwritten.deep_script", "unwritten.frame_anchors" }),
                new TechTreeGuideStep(
                    "unwritten.5",
                    "Editorial Wing",
                    "Complete the Cathedral",
                    "Add a Cathedral for Surveyors, Redactors, Draft Golems and Palewings.",
                    "Surveyors generate Insight, Redactors pin enemies as Observed, Draft Golems anchor the line and Palewings contest the air.",
                    new[] { "unwritten.cathedral", "unwritten.surveyor", "unwritten.redactor", "unwritten.draft_golem", "unwritten.palewing" }),
                new TechTreeGuideStep(
                    "unwritten.6",
                    "Mastery",
                    "Raise the Palimpsest Hall",
                    "Finish with a Palimpsest Hall for the Treatise flagship, Editorial Cycle research and Revision rewinds.",
                    "The Treatise brings capital-ship firepower, while Palimpsest Hall lets you rewind nearby Unwritten units two seconds into their own recent past.",
                    new[] { "unwritten.palimpsest_hall", "unwritten.treatise", "unwritten.editorial_cycle" })
            });

        return new Dictionary<string, CodexRaceInfo>(StringComparer.Ordinal)
        {
            ["earthans"] = earthans,
            ["choir"] = choir,
            ["rorgh"] = rorgh,
            ["unwritten"] = unwritten
        };
    }
}
