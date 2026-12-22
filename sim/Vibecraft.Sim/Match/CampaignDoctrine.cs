using System.Text;

namespace Vibecraft.Sim.Match;

/// <summary>A selectable campaign-only Register Doctrine option.</summary>
public sealed record CampaignDoctrineOption(
    string Id,
    string Name,
    string Description,
    IReadOnlyDictionary<string, float> Modifiers)
{
    public float GetModifier(string key, float fallback = 1f) =>
        Modifiers is not null && Modifiers.TryGetValue(key, out var value) ? value : fallback;
}

/// <summary>A campaign-only Register Doctrine with its paired options.</summary>
public sealed record CampaignDoctrineDefinition(
    string Id,
    string RaceId,
    int Tier,
    string Name,
    string Description,
    IReadOnlyList<CampaignDoctrineOption> Options,
    string? UnlockCriteria = null)
{
    public IReadOnlyList<CampaignDoctrineOption> OptionList =>
        Options ?? Array.Empty<CampaignDoctrineOption>();

    public CampaignDoctrineOption? FindOption(string optionId) =>
        OptionList.FirstOrDefault(option => string.Equals(option.Id, optionId, StringComparison.Ordinal));
}

/// <summary>
/// Deterministic, campaign-only modifier bundle selected on the Command Deck.
/// Never injected into skirmish, ladder, or multiplayer launches.
/// </summary>
public sealed record CampaignDoctrineModifierSet(
    IReadOnlyDictionary<string, string> SelectedOptionIds,
    IReadOnlyDictionary<string, float> EffectiveModifiers)
{
    public static CampaignDoctrineModifierSet Empty { get; } = new(
        new Dictionary<string, string>(StringComparer.Ordinal),
        new Dictionary<string, float>(StringComparer.Ordinal));

    public static CampaignDoctrineModifierSet FromSelections(
        IEnumerable<CampaignDoctrineDefinition> definitions,
        IReadOnlyDictionary<string, string> selectedOptionIds) =>
        CampaignDoctrineModifiers.Build(definitions, selectedOptionIds);

    public bool IsEmpty =>
        (SelectedOptionIds is null || SelectedOptionIds.Count == 0) &&
        (EffectiveModifiers is null || EffectiveModifiers.Count == 0);

    public float GetModifier(string key, float fallback = 1f) =>
        EffectiveModifiers is not null && EffectiveModifiers.TryGetValue(key, out var value) ? value : fallback;

    public float Get(string key, float fallback = 1f) => GetModifier(key, fallback);

    public string DeterministicHash() => CampaignDoctrineModifiers.DeterministicHash(this);

    public string DeterminismHash() => DeterministicHash();
}

/// <summary>
/// Helpers for building/normalizing doctrine modifier sets, built-in doctrine
/// lookup, deterministic hashing, and competitive/skirmish isolation checks.
/// </summary>
public static class CampaignDoctrineModifiers
{
    public const string LayoutCompetitive = "competitive";
    public const string LayoutSkirmish = "skirmish";
    public const string LayoutLadder = "ladder";
    public const string LayoutMultiplayer = "multiplayer";
    public const string LayoutPve4P = "pve_4p";
    public const string LayoutCampaign = "campaign";
    public const string LayoutTrial = "trial";

    private static readonly IReadOnlyList<CampaignDoctrineDefinition> BuiltIn = BuildBuiltInDoctrines();

    /// <summary>All built-in campaign-only Register Doctrines.</summary>
    public static IReadOnlyList<CampaignDoctrineDefinition> BuiltInDoctrines => BuiltIn;

    /// <summary>Built-in doctrines for a race, ordered by tier then declaration order.</summary>
    public static IReadOnlyList<CampaignDoctrineDefinition> GetBuiltInDoctrines(string raceId) =>
        BuiltIn
            .Where(doctrine => string.Equals(doctrine.RaceId, raceId, StringComparison.Ordinal))
            .OrderBy(doctrine => doctrine.Tier)
            .ThenBy(doctrine => doctrine.Id, StringComparer.Ordinal)
            .ToArray();

    public static CampaignDoctrineDefinition? FindBuiltInDoctrine(string doctrineId) =>
        BuiltIn.FirstOrDefault(doctrine => string.Equals(doctrine.Id, doctrineId, StringComparison.Ordinal));

    public static CampaignDoctrineDefinition? GetBuiltInDoctrine(string doctrineId) =>
        FindBuiltInDoctrine(doctrineId);

    public static CampaignDoctrineDefinition? Find(string doctrineId) => FindBuiltInDoctrine(doctrineId);

    public static CampaignDoctrineOption? FindBuiltInOption(string doctrineId, string optionId) =>
        FindBuiltInDoctrine(doctrineId)?.FindOption(optionId);

    public static CampaignDoctrineDefinition? FindDoctrine(
        IEnumerable<CampaignDoctrineDefinition>? definitions,
        string doctrineId)
    {
        if (definitions is null)
        {
            return FindBuiltInDoctrine(doctrineId);
        }

        return definitions.FirstOrDefault(doctrine =>
            string.Equals(doctrine.Id, doctrineId, StringComparison.Ordinal));
    }

    public static CampaignDoctrineOption? FindOption(
        IEnumerable<CampaignDoctrineDefinition>? definitions,
        string doctrineId,
        string optionId) =>
        FindDoctrine(definitions, doctrineId)?.FindOption(optionId);

    public static CampaignDoctrineModifierSet Build(
        IEnumerable<CampaignDoctrineDefinition>? definitions,
        IReadOnlyDictionary<string, string>? selectedOptionIds)
    {
        var definitionsById = new Dictionary<string, CampaignDoctrineDefinition>(StringComparer.Ordinal);
        if (definitions is not null)
        {
            foreach (var doctrine in definitions)
            {
                definitionsById[doctrine.Id] = doctrine;
            }
        }

        foreach (var doctrine in BuiltIn)
        {
            definitionsById.TryAdd(doctrine.Id, doctrine);
        }

        var selections = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (selectedOptionIds is not null)
        {
            foreach (var pair in selectedOptionIds)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value))
                {
                    continue;
                }

                selections[pair.Key] = pair.Value;
            }
        }

        var effective = new SortedDictionary<string, float>(StringComparer.Ordinal);
        foreach (var selection in selections)
        {
            if (!definitionsById.TryGetValue(selection.Key, out var doctrine))
            {
                continue;
            }

            var option = doctrine.FindOption(selection.Value);
            if (option?.Modifiers is null)
            {
                continue;
            }

            foreach (var modifier in option.Modifiers.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (effective.TryGetValue(modifier.Key, out var existing))
                {
                    effective[modifier.Key] = existing * modifier.Value;
                }
                else
                {
                    effective[modifier.Key] = modifier.Value;
                }
            }
        }

        return new CampaignDoctrineModifierSet(
            selections,
            effective);
    }

    public static CampaignDoctrineModifierSet Create(
        IEnumerable<CampaignDoctrineDefinition>? definitions,
        IReadOnlyDictionary<string, string>? selectedOptionIds) =>
        Build(definitions, selectedOptionIds);

    public static CampaignDoctrineModifierSet Resolve(
        IEnumerable<CampaignDoctrineDefinition>? definitions,
        IReadOnlyDictionary<string, string>? selectedOptionIds) =>
        Build(definitions, selectedOptionIds);

    public static CampaignDoctrineModifierSet Merge(
        CampaignDoctrineModifierSet first,
        CampaignDoctrineModifierSet second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        var selected = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (first.SelectedOptionIds is not null)
        {
            foreach (var pair in first.SelectedOptionIds) selected[pair.Key] = pair.Value;
        }

        if (second.SelectedOptionIds is not null)
        {
            foreach (var pair in second.SelectedOptionIds) selected[pair.Key] = pair.Value;
        }

        var modifiers = new SortedDictionary<string, float>(StringComparer.Ordinal);
        if (first.EffectiveModifiers is not null)
        {
            foreach (var pair in first.EffectiveModifiers) modifiers[pair.Key] = pair.Value;
        }

        if (second.EffectiveModifiers is not null)
        {
            foreach (var pair in second.EffectiveModifiers)
            {
                modifiers[pair.Key] = modifiers.TryGetValue(pair.Key, out var existing)
                    ? existing * pair.Value
                    : pair.Value;
            }
        }

        return new CampaignDoctrineModifierSet(selected, modifiers);
    }

    /// <summary>Stable FNV-1a hash of the normalized modifier set.</summary>
    public static string DeterministicHash(CampaignDoctrineModifierSet? set)
    {
        if (set is null)
        {
            return "0000000000000000";
        }

        var hasher = new DoctrineHashBuilder();
        var selected = set.SelectedOptionIds ?? new Dictionary<string, string>();
        var modifiers = set.EffectiveModifiers ?? new Dictionary<string, float>();
        hasher.AddInt(selected.Count);
        foreach (var pair in selected.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddString(pair.Value);
        }

        hasher.AddInt(modifiers.Count);
        foreach (var pair in modifiers.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddFloat(pair.Value);
        }

        return hasher.Finish();
    }

    public static string ComputeHash(CampaignDoctrineModifierSet? set) => DeterministicHash(set);

    public static string Hash(CampaignDoctrineModifierSet? set) => DeterministicHash(set);

    public static string DeterminismHash(CampaignDoctrineModifierSet? set) => DeterministicHash(set);

    /// <summary>True for layouts where campaign-only doctrines/story modifiers are forbidden.</summary>
    public static bool IsCompetitiveLayout(string? layout)
    {
        if (string.IsNullOrWhiteSpace(layout))
        {
            return false;
        }

        return string.Equals(layout.Trim(), LayoutCompetitive, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(layout.Trim(), LayoutPve4P, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSkirmishLayout(string? layout)
    {
        if (string.IsNullOrWhiteSpace(layout))
        {
            return false;
        }

        var normalized = layout.Trim();
        return IsCompetitiveLayout(normalized) ||
               string.Equals(normalized, LayoutSkirmish, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, LayoutLadder, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, LayoutMultiplayer, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCampaignOrTrialMode(string? launchMode)
    {
        if (string.IsNullOrWhiteSpace(launchMode))
        {
            return false;
        }

        var normalized = launchMode.Trim();
        return string.Equals(normalized, LayoutCampaign, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, LayoutTrial, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, "campaign_trial", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, "trial_mutator", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, "curators_trial", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True only when doctrines may be injected: campaign/trial launch and a
    /// non-competitive/non-skirmish map layout.
    /// </summary>
    public static bool IsAllowedForLaunch(string? launchMode, string? layout)
    {
        if (!IsCampaignOrTrialMode(launchMode))
        {
            return false;
        }

        return !IsCompetitiveLayout(layout) &&
               !string.Equals(layout?.Trim(), LayoutSkirmish, StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(layout?.Trim(), LayoutLadder, StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(layout?.Trim(), LayoutMultiplayer, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Number of bonus objectives earned (ideal outcomes/mastery) needed to unlock
    /// a Register Doctrine tier. Tier N requires N earned bonus objectives.
    /// </summary>
    public static bool IsDoctrineTierUnlocked(CampaignProgress? progress, CampaignCatalog? catalog, string raceId, int tier)
    {
        if (tier <= 0)
        {
            return true;
        }

        if (progress is null || catalog is null)
        {
            return false;
        }

        return progress.BonusObjectiveCount(catalog, raceId) >= tier;
    }

    public static bool CanInject(CampaignDoctrineModifierSet? set, string? launchMode, string? layout) =>
        (set is null || set.IsEmpty) || IsAllowedForLaunch(launchMode, layout);

    public static bool IsAllowedOnLayout(CampaignDoctrineModifierSet? set, string? layout) =>
        (set is null || set.IsEmpty) || !IsSkirmishLayout(layout);

    /// <summary>Throws when a doctrine set would leak into competitive/skirmish play.</summary>
    public static void EnsureIsolated(CampaignDoctrineModifierSet? set, string? launchMode, string? layout)
    {
        if (CanInject(set, launchMode, layout))
        {
            return;
        }

        throw new InvalidOperationException(
            $"Campaign doctrines cannot be injected into launch mode '{launchMode}' on layout '{layout}'.");
    }

    public static void ValidateIsolation(CampaignDoctrineModifierSet? set, string? layout)
    {
        if (IsAllowedOnLayout(set, layout))
        {
            return;
        }

        throw new InvalidOperationException(
            $"Campaign doctrines are forbidden on competitive/skirmish layout '{layout}'.");
    }

    private static IReadOnlyList<CampaignDoctrineDefinition> BuildBuiltInDoctrines()
    {
        static IReadOnlyDictionary<string, float> Mods(params (string Key, float Value)[] values)
        {
            var map = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var (key, value) in values)
            {
                map[key] = value;
            }

            return map;
        }

        return new[]
        {
            new CampaignDoctrineDefinition(
                "earthans.memory.oathbound", "earthans", 1,
                "Memory Doctrines — Oathbound Stand", "Standards and banners shelter the line.", new[]
                {
                    new CampaignDoctrineOption("earthans.memory.oathbound_standards", "Oathbound Standards",
                        "Banner auras reach farther and grant sturdier armor.",
                        Mods(("standard_aura_radius_multiplier", 1.25f), ("standard_hp_multiplier", 1.15f))),
                    new CampaignDoctrineOption("earthans.memory.swift_decamp", "Swift Decamp",
                        "Earthan structures relocate and assemble faster.",
                        Mods(("building_relocation_speed_multiplier", 1.35f), ("build_speed_multiplier", 1.12f)))
                }),
            new CampaignDoctrineDefinition(
                "earthans.memory.archive", "earthans", 2,
                "Memory Doctrines — Archive", "Choose what the archive illuminates.", new[]
                {
                    new CampaignDoctrineOption("earthans.memory.archive_optics", "Archive Optics",
                        "Augurs see farther and uncover more Insight.",
                        Mods(("vision_multiplier", 1.15f), ("insight_gain_multiplier", 1.2f))),
                    new CampaignDoctrineOption("earthans.memory.bastion_masonry", "Bastion Masonry",
                        "Structures endure longer under siege.",
                        Mods(("building_hp_multiplier", 1.15f), ("building_armor_bonus", 1f)))
                }),
            new CampaignDoctrineDefinition(
                "earthans.memory.living", "earthans", 3,
                "Memory Doctrines — Living Memory", "The Ark calls its people home.", new[]
                {
                    new CampaignDoctrineOption("earthans.memory.living_memory", "Living Memory",
                        "Artisans mend and construct with practiced speed.",
                        Mods(("worker_repair_multiplier", 1.4f), ("worker_build_multiplier", 1.1f))),
                    new CampaignDoctrineOption("earthans.memory.call_of_the_ark", "Call of the Ark",
                        "Every muster answers with extra militia.",
                        Mods(("militia_grant_bonus", 4f), ("production_speed_multiplier", 1.08f)))
                }),
            new CampaignDoctrineDefinition(
                "choir.succession.rootbound", "choir", 1,
                "Succession Doctrines — Rootbound", "The grove decides how it grows.", new[]
                {
                    new CampaignDoctrineOption("choir.succession.deep_roots", "Deep Roots",
                        "Canopy networks spread farther and heal faster.",
                        Mods(("canopy_radius_multiplier", 1.15f), ("regen_multiplier", 1.2f))),
                    new CampaignDoctrineOption("choir.succession.wild_flight", "Wild Flight",
                        "Packs move with quicker, leaner stride.",
                        Mods(("pack_speed_multiplier", 1.12f), ("morph_speed_multiplier", 1.15f)))
                }),
            new CampaignDoctrineDefinition(
                "choir.succession.bloom", "choir", 2,
                "Succession Doctrines — Bloom", "Abundance and appetite in balance.", new[]
                {
                    new CampaignDoctrineOption("choir.succession.molting_bloom", "Molting Bloom",
                        "Morphs and broods come faster.",
                        Mods(("brood_speed_multiplier", 1.2f), ("upgrade_speed_multiplier", 1.1f))),
                    new CampaignDoctrineOption("choir.succession.thornwall", "Thornwall",
                        "Living structures bristle with defense.",
                        Mods(("building_hp_multiplier", 1.12f), ("lattice_armor_bonus", 1f)))
                }),
            new CampaignDoctrineDefinition(
                "choir.succession.commonwealth", "choir", 3,
                "Succession Doctrines — Commonwealth", "The forest speaks as one.", new[]
                {
                    new CampaignDoctrineOption("choir.succession.understory_counsel", "Understory Counsel",
                        "Succession changes cost less and finish sooner.",
                        Mods(("succession_cost_multiplier", 0.8f), ("succession_speed_multiplier", 1.2f))),
                    new CampaignDoctrineOption("choir.succession.spore_communion", "Spore Communion",
                        "Seed charges recover faster and hit harder.",
                        Mods(("seed_regen_multiplier", 0.75f), ("ability_damage_multiplier", 1.08f)))
                }),
            new CampaignDoctrineDefinition(
                "rorgh.communion.open_hand", "rorgh", 1,
                "Communion Doctrines — Open Hand", "Welcome is a discipline of consent.", new[]
                {
                    new CampaignDoctrineOption("rorgh.communion.open_welcome", "Open Welcome",
                        "Welcomes last longer and teach more.",
                        Mods(("welcome_duration_multiplier", 1.25f), ("testimony_gain_multiplier", 1.15f))),
                    new CampaignDoctrineOption("rorgh.communion.processional_industry", "Processional Industry",
                        "Relay lattices extend farther and build faster.",
                        Mods(("procession_radius_multiplier", 1.15f), ("build_speed_multiplier", 1.12f)))
                }),
            new CampaignDoctrineDefinition(
                "rorgh.communion.liturgy", "rorgh", 2,
                "Communion Doctrines — Liturgy", "Choose the shape of the chorus.", new[]
                {
                    new CampaignDoctrineOption("rorgh.communion.radiance_doctrine", "Radiance Doctrine",
                        "Hymns and censers burn brighter.",
                        Mods(("ability_damage_multiplier", 1.12f), ("vision_multiplier", 1.1f))),
                    new CampaignDoctrineOption("rorgh.communion.chorus_ward", "Chorus Ward",
                        "The lattice shields its members more tightly.",
                        Mods(("lattice_armor_bonus", 1f), ("shield_regen_multiplier", 1.2f)))
                }),
            new CampaignDoctrineDefinition(
                "rorgh.communion.one_choir", "rorgh", 3,
                "Communion Doctrines — One Choir", "Unity must still ask.", new[]
                {
                    new CampaignDoctrineOption("rorgh.communion.shepherds_grace", "Shepherd's Grace",
                        "Shepherds and heralds move with purpose.",
                        Mods(("hero_durability_multiplier", 1.2f), ("production_speed_multiplier", 1.08f))),
                    new CampaignDoctrineOption("rorgh.communion.reliquary_bounty", "Reliquary Bounty",
                        "The Reliquary yields deeper reserves and raises its works faster.",
                        Mods(("resource_gain_multiplier", 1.12f), ("build_speed_multiplier", 1.06f)))
                }),
            new CampaignDoctrineDefinition(
                "unwritten.margin.draft", "unwritten", 1,
                "Possibility Doctrines — Draft", "The page can be redrawn.", new[]
                {
                    new CampaignDoctrineOption("unwritten.margin.echo_drafting", "Echo Drafting",
                        "Drafts complete faster and echoes endure.",
                        Mods(("build_speed_multiplier", 1.15f), ("echo_durability_multiplier", 1.25f))),
                    new CampaignDoctrineOption("unwritten.margin.frame_anchors", "Frame Anchors",
                        "Frames reach farther and steady the advance.",
                        Mods(("frame_radius_multiplier", 1.2f), ("frame_speed_multiplier", 1.1f)))
                }),
            new CampaignDoctrineDefinition(
                "unwritten.margin.redline", "unwritten", 2,
                "Possibility Doctrines — Redline", "What is written can be unwritten.", new[]
                {
                    new CampaignDoctrineOption("unwritten.margin.editorial_cycle", "Editorial Cycle",
                        "Revisions recover faster and reveal more.",
                        Mods(("revision_cooldown_multiplier", 0.8f), ("insight_gain_multiplier", 1.15f))),
                    new CampaignDoctrineOption("unwritten.margin.advance_grace", "Advance Grace",
                        "Debt accumulates more slowly and with less surcharge.",
                        Mods(("max_debt_multiplier", 1.25f), ("advance_surcharge_multiplier", 0.85f)))
                }),
            new CampaignDoctrineDefinition(
                "unwritten.margin.fifth_register", "unwritten", 3,
                "Possibility Doctrines — Fifth Register", "A future chosen, not merely kept open.", new[]
                {
                    new CampaignDoctrineOption("unwritten.margin.unfinished_accord", "Unfinished Accord",
                        "Duality strengthens as forces cooperate.",
                        Mods(("echo_damage_ratio_multiplier", 1.2f), ("production_speed_multiplier", 1.08f))),
                    new CampaignDoctrineOption("unwritten.margin.erasure_arts", "Erasure Arts",
                        "Erasers and skirmishers strike with precision.",
                        Mods(("ability_damage_multiplier", 1.12f), ("pack_speed_multiplier", 1.06f)))
                })
        };
    }

    private struct DoctrineHashBuilder
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;
        private ulong _hash;

        public void AddInt(int value)
        {
            _hash = _hash == 0 ? Offset : _hash;
            _hash ^= (uint)value;
            _hash *= Prime;
        }

        public void AddFloat(float value) => AddInt(BitConverter.SingleToInt32Bits(value));

        public void AddString(string value)
        {
            _hash = _hash == 0 ? Offset : _hash;
            foreach (var character in value)
            {
                AddInt(character);
            }

            AddInt(-1);
        }

        public string Finish() => (_hash == 0 ? Offset : _hash).ToString("x16");
    }
}
