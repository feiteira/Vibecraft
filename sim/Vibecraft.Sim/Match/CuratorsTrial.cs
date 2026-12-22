namespace Vibecraft.Sim.Match;

/// <summary>
/// Deterministic Curator's Trial mutator bundle selected before a campaign
/// launch. Trials are pure campaign/playtest modifiers and are strictly rejected
/// on competitive/skirmish launches just like <see cref="CampaignDoctrineModifierSet"/>.
/// </summary>
public sealed record CuratorsTrialSet(
    IReadOnlyList<string> ActiveTrialIds,
    IReadOnlyDictionary<string, float> Modifiers,
    string? InvertedRaceId = null)
{
    public static CuratorsTrialSet Empty { get; } = new(
        Array.Empty<string>(),
        new Dictionary<string, float>(StringComparer.Ordinal));

    public bool IsEmpty =>
        (ActiveTrialIds is null || ActiveTrialIds.Count == 0) &&
        (Modifiers is null || Modifiers.Count == 0);

    public bool Contains(string trialId) =>
        ActiveTrialIds is not null &&
        ActiveTrialIds.Contains(trialId, StringComparer.Ordinal);

    public bool IsAcceleratingQuiet => Contains("accelerating_quiet");

    public bool IsOneDraft => Contains("one_draft");

    public bool IsInvertedRegister => Contains("inverted_register");

    public bool IsSpeedOfTheHearth => Contains("speed_of_the_hearth");

    public float GetModifier(string key, float fallback = 1f) =>
        Modifiers is not null && Modifiers.TryGetValue(key, out var value) ? value : fallback;

    public float Get(string key, float fallback = 1f) => GetModifier(key, fallback);

    public string DeterministicHash() => CuratorsTrialRuntime.DeterministicHash(this);

    public string DeterminismHash() => DeterministicHash();
}

/// <summary>
/// Built-in Curator's Trial definitions and deterministic resolution/isolation helpers.
/// Mirrors the canonical trials declared in <c>data/campaign/poc_campaign.json</c>.
/// </summary>
public static class CuratorsTrialRuntime
{
    public const string AcceleratingQuietId = "accelerating_quiet";
    public const string OneDraftId = "one_draft";
    public const string InvertedRegisterId = "inverted_register";
    public const string SpeedOfTheHearthId = "speed_of_the_hearth";

    public static readonly IReadOnlyList<string> CanonicalRaceOrder =
        new[] { "earthans", "choir", "rorgh", "unwritten" };

    private static readonly IReadOnlyList<CampaignTrialDefinition> BuiltIn = BuildBuiltInTrials();

    public static IReadOnlyList<CampaignTrialDefinition> BuiltInTrials => BuiltIn;

    public static CampaignTrialDefinition? FindBuiltInTrial(string trialId) =>
        BuiltIn.FirstOrDefault(trial => string.Equals(trial.Id, trialId, StringComparison.Ordinal));

    public static CampaignTrialDefinition? FindTrial(
        IEnumerable<CampaignTrialDefinition>? definitions,
        string trialId)
    {
        if (definitions is not null)
        {
            var found = definitions.FirstOrDefault(trial =>
                string.Equals(trial.Id, trialId, StringComparison.Ordinal));
            if (found is not null)
            {
                return found;
            }
        }

        return FindBuiltInTrial(trialId);
    }

    public static CuratorsTrialSet FromIds(
        IEnumerable<string>? trialIds,
        IEnumerable<CampaignTrialDefinition>? definitions = null,
        string? invertedRaceId = null)
    {
        var requested = (trialIds ?? Array.Empty<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        if (requested.Length == 0)
        {
            return CuratorsTrialSet.Empty;
        }

        var definitionList = definitions?.ToArray();
        var active = new List<string>(requested.Length);
        var modifiers = new SortedDictionary<string, float>(StringComparer.Ordinal);
        foreach (var id in requested)
        {
            var definition = FindTrial(definitionList, id);
            if (definition is null)
            {
                continue;
            }

            active.Add(definition.Id);
            foreach (var mutator in (definition.Mutators ?? Array.Empty<CampaignTrialMutator>())
                             .OrderBy(entry => entry.Kind, StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(mutator.Kind))
                {
                    continue;
                }

                modifiers[mutator.Kind] = modifiers.TryGetValue(mutator.Kind, out var existing)
                    ? existing * mutator.Amount
                    : mutator.Amount;
            }
        }

        if (active.Count == 0)
        {
            return CuratorsTrialSet.Empty;
        }

        active.Sort(StringComparer.Ordinal);
        var normalizedRace = string.IsNullOrWhiteSpace(invertedRaceId)
            ? null
            : invertedRaceId.Trim().ToLowerInvariant();
        return new CuratorsTrialSet(
            active.ToArray(),
            new Dictionary<string, float>(modifiers, StringComparer.Ordinal),
            active.Contains(InvertedRegisterId, StringComparer.Ordinal) ? normalizedRace : null);
    }

    public static CuratorsTrialSet FromId(string? trialId, string? invertedRaceId = null) =>
        string.IsNullOrWhiteSpace(trialId)
            ? CuratorsTrialSet.Empty
            : FromIds(new[] { trialId }, null, invertedRaceId);

    public static bool IsAllowedForLaunch(string? launchMode, string? layout)
    {
        if (!string.IsNullOrWhiteSpace(launchMode) &&
            !CampaignDoctrineModifiers.IsCampaignOrTrialMode(launchMode))
        {
            return false;
        }

        return !CampaignDoctrineModifiers.IsSkirmishLayout(layout);
    }

    public static bool CanInject(CuratorsTrialSet? set, string? launchMode, string? layout) =>
        (set is null || set.IsEmpty) || IsAllowedForLaunch(launchMode, layout);

    public static void EnsureIsolated(CuratorsTrialSet? set, string? launchMode, string? layout)
    {
        if (set is null || set.IsEmpty)
        {
            return;
        }

        if (CampaignDoctrineModifiers.IsSkirmishLayout(layout))
        {
            throw new InvalidOperationException(
                $"Curator's Trials cannot be launched on a competitive/skirmish layout '{layout}'.");
        }

        if (!string.IsNullOrWhiteSpace(launchMode) &&
            !CampaignDoctrineModifiers.IsCampaignOrTrialMode(launchMode))
        {
            throw new InvalidOperationException(
                $"Curator's Trials cannot be injected into launch mode '{launchMode}'.");
        }
    }

    /// <summary>Resolves the alternate faction for Inverted Register, cycling to the next canonical race when none is chosen.</summary>
    public static string ResolveInvertedRace(string originalRaceId, string? requestedAlternateRaceId)
    {
        var original = (originalRaceId ?? string.Empty).Trim().ToLowerInvariant();
        var requested = (requestedAlternateRaceId ?? string.Empty).Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(requested) &&
            !string.Equals(requested, original, StringComparison.Ordinal) &&
            CanonicalRaceOrder.Contains(requested, StringComparer.Ordinal))
        {
            return requested;
        }

        var index = -1;
        for (var i = 0; i < CanonicalRaceOrder.Count; i++)
        {
            if (string.Equals(CanonicalRaceOrder[i], original, StringComparison.Ordinal))
            {
                index = i;
                break;
            }
        }

        return index >= 0
            ? CanonicalRaceOrder[(index + 1) % CanonicalRaceOrder.Count]
            : CanonicalRaceOrder[0];
    }

    public static IReadOnlyList<string> InvertedStartingUnits(string alternateRaceId, bool hadStartingUnits)
    {
        if (!hadStartingUnits)
        {
            return Array.Empty<string>();
        }

        return CampaignMissionDefinition.DefaultCoopFinaleStartingUnits(alternateRaceId).ToArray();
    }

    public static PlayerSetup ApplyInvertedSetup(PlayerSetup setup, string alternateRaceId)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (string.Equals(setup.RaceId, alternateRaceId, StringComparison.Ordinal))
        {
            return setup;
        }

        var hadStartingUnits = setup.StartingUnits is { Count: > 0 };
        return setup with
        {
            RaceId = alternateRaceId,
            StartingUnits = InvertedStartingUnits(alternateRaceId, hadStartingUnits)
        };
    }

    public static string DeterministicHash(CuratorsTrialSet? set)
    {
        if (set is null || set.IsEmpty)
        {
            return "0000000000000000";
        }

        var hasher = new TrialHashBuilder();
        var ids = (set.ActiveTrialIds ?? Array.Empty<string>())
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        hasher.AddInt(ids.Length);
        foreach (var id in ids)
        {
            hasher.AddString(id);
        }

        var modifiers = set.Modifiers ?? new Dictionary<string, float>();
        hasher.AddInt(modifiers.Count);
        foreach (var pair in modifiers.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            hasher.AddString(pair.Key);
            hasher.AddFloat(pair.Value);
        }

        hasher.AddString(set.InvertedRaceId ?? string.Empty);
        return hasher.Finish();
    }

    private static IReadOnlyList<CampaignTrialDefinition> BuildBuiltInTrials()
    {
        static IReadOnlyList<CampaignTrialMutator> Mutators(params (string Kind, float Amount)[] values) =>
            values.Select(value => new CampaignTrialMutator(value.Kind, value.Amount)).ToArray();

        return new[]
        {
            new CampaignTrialDefinition(
                AcceleratingQuietId,
                "Accelerating Quiet",
                "Creeping Quiet rifts expand faster and cut deeper across every campaign map.",
                "Complete any race arc (earthans.06, choir.06, rorgh.06 or unwritten.06).",
                Mutators(("quiet_expand_multiplier", 1.75f), ("quiet_severity_multiplier", 1.25f))),
            new CampaignTrialDefinition(
                OneDraftId,
                "One Draft",
                "No hero revives, and every campaign launch starts with half its resources.",
                "Complete rorgh.06.",
                Mutators(("hero_revive_disabled", 1f), ("starting_resources_multiplier", 0.5f))),
            new CampaignTrialDefinition(
                InvertedRegisterId,
                "Inverted Register",
                "Play a campaign mission using another faction's army and register.",
                "Complete all four race arcs.",
                Mutators(("inverted_roster", 1f))),
            new CampaignTrialDefinition(
                SpeedOfTheHearthId,
                "Speed of the Hearth",
                "Enemy waves arrive 20% faster while production answers slightly quicker.",
                "Complete finale.00.",
                Mutators(("wave_interval_multiplier", 0.8f), ("production_speed_multiplier", 1.1f)))
        };
    }

    private struct TrialHashBuilder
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
