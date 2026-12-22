using System.Text.Json;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>
/// Shared JSON parsing/writing helpers for the Map Format v3 story layer.
/// Kept internal and dependency-free (pure BCL) so both MatchScenario and the
/// editor MapDocument serialize identically.
/// </summary>
internal static class MapV3Schema
{
    public static readonly IReadOnlyDictionary<string, JsonElement> EmptyUnknown =
        new Dictionary<string, JsonElement>(StringComparer.Ordinal);

    public static readonly IReadOnlyDictionary<string, int> EmptyLedgerFlags =
        new Dictionary<string, int>(StringComparer.Ordinal);

    public static void CollectUnknown(
        JsonElement element,
        IReadOnlySet<string> known,
        string path,
        IDictionary<string, JsonElement> unknown)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var prefix = string.IsNullOrEmpty(path) ? "/" : path + "/";
        foreach (var property in element.EnumerateObject())
        {
            if (known.Contains(property.Name))
            {
                continue;
            }

            unknown[prefix + property.Name] = property.Value.Clone();
        }
    }

    public static void CollectUnknownArrayItem(
        JsonElement element,
        IReadOnlySet<string> known,
        string pathPrefix,
        IDictionary<string, JsonElement> unknown)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var id = TryReadString(element, "id");
        var key = !string.IsNullOrWhiteSpace(id) ? id! : "*";
        CollectUnknown(element, known, pathPrefix + "/" + key, unknown);
    }

    public static void WriteUnknownProperties(
        Utf8JsonWriter writer,
        IReadOnlyDictionary<string, JsonElement>? unknown,
        string path)
    {
        if (unknown is null || unknown.Count == 0)
        {
            return;
        }

        var prefix = string.IsNullOrEmpty(path) ? "/" : path + "/";
        foreach (var pair in unknown.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            var name = pair.Key.Substring(prefix.Length);
            if (name.Length == 0 || name.Contains('/'))
            {
                continue;
            }

            writer.WritePropertyName(name);
            pair.Value.WriteTo(writer);
        }
    }

    public static IReadOnlyDictionary<string, JsonElement> Freeze(
        IDictionary<string, JsonElement>? unknown) =>
        unknown is null || unknown.Count == 0
            ? EmptyUnknown
            : new Dictionary<string, JsonElement>(unknown, StringComparer.Ordinal);

    public static Dictionary<string, JsonElement> CopyUnknown(
        IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        var copy = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (unknown is not null)
        {
            foreach (var pair in unknown)
            {
                copy[pair.Key] = pair.Value;
            }
        }

        return copy;
    }

    // ---------------------------------------------------------------------
    // Story mission
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> StoryKeys = new(StringComparer.Ordinal)
    {
        "missionId", "campaignGroup", "act", "order", "title", "briefing", "race", "enemyRace",
        "subtitle", "storyRecap", "levelKind", "hingeEventId", "parTicks", "allyRace", "enemyRace2",
        "alliedAi", "aiDifficulty", "enemyAiCount", "allowRaceChoice", "difficultyScaling",
        "startingResources", "startingForces", "failOnHeadquartersLoss", "outcomes", "requiresMissions",
        "cast", "mastery"
    };

    public static StoryMissionDefinition ParseStory(
        JsonElement element,
        IDictionary<string, JsonElement> unknown)
    {
        CollectUnknown(element, StoryKeys, "story", unknown);
        return new StoryMissionDefinition(
            ReadRequiredString(element, "missionId"),
            ReadOptionalString(element, "campaignGroup") ?? string.Empty,
            ReadOptionalString(element, "act") ?? string.Empty,
            ReadOptionalInt(element, "order") ?? 0,
            ReadOptionalString(element, "title") ?? string.Empty,
            ReadOptionalString(element, "briefing") ?? string.Empty,
            ReadOptionalString(element, "race") ?? string.Empty,
            ReadOptionalString(element, "enemyRace") ?? string.Empty,
            ReadOptionalString(element, "subtitle"),
            ReadOptionalString(element, "storyRecap"),
            ReadOptionalString(element, "levelKind"),
            ReadOptionalString(element, "hingeEventId"),
            ReadOptionalInt(element, "parTicks"),
            ReadOptionalString(element, "allyRace"),
            ReadOptionalString(element, "enemyRace2"),
            ReadOptionalStringArray(element, "alliedAi"),
            ReadOptionalString(element, "aiDifficulty") ?? "easy",
            ReadOptionalInt(element, "enemyAiCount") ?? 1,
            ReadOptionalBool(element, "allowRaceChoice", false),
            TryGetObject(element, "difficultyScaling", out var scaling) ? ParseDifficultyScaling(scaling) : null,
            TryGetObject(element, "startingResources", out var resources) ? ParseStartingResources(resources) : null,
            TryGetObject(element, "startingForces", out var forces) ? ParseStartingForces(forces) : null,
            ReadOptionalBool(element, "failOnHeadquartersLoss", false),
            TryGetArray(element, "outcomes", out var outcomes) ? ParseOutcomes(outcomes) : null,
            ReadOptionalStringArray(element, "requiresMissions"),
            TryGetArray(element, "cast", out var cast) ? ParseCast(cast) : null,
            TryGetObject(element, "mastery", out var mastery) ? ParseMastery(mastery) : null);
    }

    public static void WriteStory(Utf8JsonWriter writer, StoryMissionDefinition story) =>
        WriteStory(writer, story, null);

    public static void WriteStory(Utf8JsonWriter writer, StoryMissionDefinition story, IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        writer.WriteStartObject();
        writer.WriteString("missionId", story.MissionId);
        writer.WriteString("campaignGroup", story.CampaignGroup);
        writer.WriteString("act", story.Act);
        writer.WriteNumber("order", story.Order);
        writer.WriteString("title", story.Title);
        writer.WriteString("briefing", story.Briefing);
        writer.WriteString("race", story.Race);
        writer.WriteString("enemyRace", story.EnemyRace);
        if (story.Subtitle is not null) writer.WriteString("subtitle", story.Subtitle);
        if (story.StoryRecap is not null) writer.WriteString("storyRecap", story.StoryRecap);
        if (story.LevelKind is not null) writer.WriteString("levelKind", story.LevelKind);
        if (story.HingeEventId is not null) writer.WriteString("hingeEventId", story.HingeEventId);
        if (story.ParTicks is int parTicks) writer.WriteNumber("parTicks", parTicks);
        if (story.AllyRace is not null) writer.WriteString("allyRace", story.AllyRace);
        if (story.EnemyRace2 is not null) writer.WriteString("enemyRace2", story.EnemyRace2);
        WriteStringArrayIfPresent(writer, "alliedAi", story.AlliedAi);
        if (!string.Equals(story.AiDifficulty, "easy", StringComparison.Ordinal))
        {
            writer.WriteString("aiDifficulty", story.AiDifficulty);
        }
        if (story.EnemyAiCount != 1) writer.WriteNumber("enemyAiCount", story.EnemyAiCount);
        if (story.AllowRaceChoice) writer.WriteBoolean("allowRaceChoice", true);
        if (story.DifficultyScaling is not null)
        {
            writer.WritePropertyName("difficultyScaling");
            WriteDifficultyScaling(writer, story.DifficultyScaling);
        }
        if (story.StartingResources is not null)
        {
            writer.WritePropertyName("startingResources");
            WriteStartingResources(writer, story.StartingResources);
        }
        if (story.StartingForces is not null)
        {
            writer.WritePropertyName("startingForces");
            WriteStartingForces(writer, story.StartingForces);
        }
        if (story.FailOnHeadquartersLoss) writer.WriteBoolean("failOnHeadquartersLoss", true);
        if (story.Outcomes is not null && story.Outcomes.Count > 0)
        {
            writer.WritePropertyName("outcomes");
            WriteOutcomes(writer, story.Outcomes);
        }
        WriteStringArrayIfPresent(writer, "requiresMissions", story.RequiresMissions);
        if (story.Cast is not null && story.Cast.Count > 0)
        {
            writer.WritePropertyName("cast");
            WriteCast(writer, story.Cast);
        }
        if (story.Mastery is not null)
        {
            writer.WritePropertyName("mastery");
            WriteMastery(writer, story.Mastery);
        }
        WriteUnknownProperties(writer, unknown, "story");
        writer.WriteEndObject();
    }

    public static CampaignDifficultyScaling ParseDifficultyScaling(JsonElement element) =>
        new(
            TryGetObject(element, "story", out var story) ? ParseTierScaling(story) : null,
            TryGetObject(element, "standard", out var standard) ? ParseTierScaling(standard) : null,
            TryGetObject(element, "veteran", out var veteran) ? ParseTierScaling(veteran) : null,
            TryGetObject(element, "master", out var master) ? ParseTierScaling(master) : null);

    private static CampaignDifficultyTierScaling ParseTierScaling(JsonElement element) =>
        new(
            ReadOptionalFloat(element, "waveIntervalMultiplier") ?? 1f,
            ReadOptionalFloat(element, "enemyHpMultiplier") ?? 1f,
            ReadOptionalFloat(element, "enemyDamageMultiplier") ?? 1f,
            ReadOptionalFloat(element, "bonusTimerMultiplier") ?? 1f,
            ReadOptionalFloat(element, "heroDurabilityMultiplier") ?? 1f);

    private static void WriteDifficultyScaling(Utf8JsonWriter writer, CampaignDifficultyScaling scaling)
    {
        writer.WriteStartObject();
        WriteTierIfPresent(writer, "story", scaling.Story);
        WriteTierIfPresent(writer, "standard", scaling.Standard);
        WriteTierIfPresent(writer, "veteran", scaling.Veteran);
        WriteTierIfPresent(writer, "master", scaling.Master);
        writer.WriteEndObject();
    }

    private static void WriteTierIfPresent(Utf8JsonWriter writer, string name, CampaignDifficultyTierScaling? tier)
    {
        if (tier is null) return;
        writer.WritePropertyName(name);
        writer.WriteStartObject();
        if (tier.WaveIntervalMultiplier != 1f) writer.WriteNumber("waveIntervalMultiplier", tier.WaveIntervalMultiplier);
        if (tier.EnemyHpMultiplier != 1f) writer.WriteNumber("enemyHpMultiplier", tier.EnemyHpMultiplier);
        if (tier.EnemyDamageMultiplier != 1f) writer.WriteNumber("enemyDamageMultiplier", tier.EnemyDamageMultiplier);
        if (tier.BonusTimerMultiplier != 1f) writer.WriteNumber("bonusTimerMultiplier", tier.BonusTimerMultiplier);
        if (tier.HeroDurabilityMultiplier != 1f) writer.WriteNumber("heroDurabilityMultiplier", tier.HeroDurabilityMultiplier);
        writer.WriteEndObject();
    }

    private static StoryStartingResources ParseStartingResources(JsonElement element) =>
        new(
            ReadOptionalInt(element, "loam") ?? 0,
            ReadOptionalInt(element, "lumen") ?? 0,
            ReadOptionalInt(element, "allyLoam"),
            ReadOptionalInt(element, "allyLumen"));

    private static void WriteStartingResources(Utf8JsonWriter writer, StoryStartingResources resources)
    {
        writer.WriteStartObject();
        if (resources.Loam != 0) writer.WriteNumber("loam", resources.Loam);
        if (resources.Lumen != 0) writer.WriteNumber("lumen", resources.Lumen);
        if (resources.AllyLoam is int allyLoam) writer.WriteNumber("allyLoam", allyLoam);
        if (resources.AllyLumen is int allyLumen) writer.WriteNumber("allyLumen", allyLumen);
        writer.WriteEndObject();
    }

    private static StoryStartingForces ParseStartingForces(JsonElement element) =>
        new(
            ReadOptionalStringArray(element, "player"),
            ReadOptionalStringArray(element, "enemy"),
            ReadOptionalStringArray(element, "ally"),
            ReadOptionalStringArray(element, "enemy2"));

    private static void WriteStartingForces(Utf8JsonWriter writer, StoryStartingForces forces)
    {
        writer.WriteStartObject();
        WriteStringArrayIfPresent(writer, "player", forces.Player);
        WriteStringArrayIfPresent(writer, "enemy", forces.Enemy);
        WriteStringArrayIfPresent(writer, "ally", forces.Ally);
        WriteStringArrayIfPresent(writer, "enemy2", forces.Enemy2);
        writer.WriteEndObject();
    }

    private static IReadOnlyList<StoryOutcomeDefinition> ParseOutcomes(JsonElement array)
    {
        var list = new List<StoryOutcomeDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            Dictionary<string, int>? flags = null;
            if (TryGetObject(element, "grantLedgerFlags", out var flagsElement))
            {
                flags = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var property in flagsElement.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.Number &&
                        property.Value.TryGetInt32(out var flagValue))
                    {
                        flags[property.Name] = flagValue;
                    }
                }
            }

            list.Add(new StoryOutcomeDefinition(
                ReadRequiredString(element, "id"),
                ReadOptionalString(element, "name") ?? string.Empty,
                ReadOptionalString(element, "description") ?? string.Empty,
                ReadOptionalStringArray(element, "requiresObjectives")?.ToArray() ?? Array.Empty<string>(),
                ReadOptionalString(element, "nextMission"),
                flags));
        }

        return list;
    }

    private static void WriteOutcomes(Utf8JsonWriter writer, IReadOnlyList<StoryOutcomeDefinition> outcomes)
    {
        writer.WriteStartArray();
        foreach (var outcome in outcomes)
        {
            writer.WriteStartObject();
            writer.WriteString("id", outcome.Id);
            writer.WriteString("name", outcome.Name);
            writer.WriteString("description", outcome.Description);
            writer.WritePropertyName("requiresObjectives");
            writer.WriteStartArray();
            foreach (var id in outcome.RequirementIds ?? Array.Empty<string>())
            {
                writer.WriteStringValue(id);
            }
            writer.WriteEndArray();
            if (outcome.NextMissionId is not null) writer.WriteString("nextMission", outcome.NextMissionId);
            if (outcome.GrantLedgerFlags is not null && outcome.GrantLedgerFlags.Count > 0)
            {
                writer.WritePropertyName("grantLedgerFlags");
                writer.WriteStartObject();
                foreach (var pair in outcome.GrantLedgerFlags.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    writer.WriteNumber(pair.Key, pair.Value);
                }
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static IReadOnlyList<CampaignStoryCastMember> ParseCast(JsonElement array)
    {
        var list = new List<CampaignStoryCastMember>();
        foreach (var element in array.EnumerateArray())
        {
            list.Add(new CampaignStoryCastMember(
                ReadRequiredString(element, "id"),
                ReadOptionalString(element, "displayName") ?? string.Empty,
                ReadOptionalString(element, "portraitId"),
                ReadOptionalString(element, "flipbookId"),
                ReadOptionalString(element, "role"),
                ReadOptionalString(element, "factionAccent")));
        }
        return list;
    }

    private static void WriteCast(Utf8JsonWriter writer, IReadOnlyList<CampaignStoryCastMember> cast)
    {
        writer.WriteStartArray();
        foreach (var member in cast)
        {
            writer.WriteStartObject();
            writer.WriteString("id", member.Id);
            writer.WriteString("displayName", member.DisplayName);
            if (member.PortraitId is not null) writer.WriteString("portraitId", member.PortraitId);
            if (member.FlipbookId is not null) writer.WriteString("flipbookId", member.FlipbookId);
            if (member.Role is not null) writer.WriteString("role", member.Role);
            if (member.FactionAccent is not null) writer.WriteString("factionAccent", member.FactionAccent);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static StoryMasteryDefinition ParseMastery(JsonElement element) =>
        new(
            ReadOptionalInt(element, "parTicks") ?? 0,
            ReadOptionalString(element, "unbrokenObjectiveId"),
            ReadOptionalBool(element, "idealRequiresAllBonus", false));

    private static void WriteMastery(Utf8JsonWriter writer, StoryMasteryDefinition mastery)
    {
        writer.WriteStartObject();
        writer.WriteNumber("parTicks", mastery.ParTicks);
        if (mastery.UnbrokenObjectiveId is not null)
        {
            writer.WriteString("unbrokenObjectiveId", mastery.UnbrokenObjectiveId);
        }
        if (mastery.IdealRequiresAllBonus) writer.WriteBoolean("idealRequiresAllBonus", true);
        writer.WriteEndObject();
    }

    // ---------------------------------------------------------------------
    // Roster & preplaced unit story extensions
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> RosterKeys = new(StringComparer.Ordinal)
    {
        "units", "buildings", "upgrades", "addons"
    };

    public static ScenarioRosterRestriction? ParseRoster(
        JsonElement playerElement,
        string playerPath,
        IDictionary<string, JsonElement> unknown)
    {
        if (!TryGetObject(playerElement, "roster", out var rosterElement))
        {
            return null;
        }

        CollectUnknown(rosterElement, RosterKeys, playerPath + "/roster", unknown);
        return new ScenarioRosterRestriction(
            ReadOptionalStringArray(rosterElement, "units"),
            ReadOptionalStringArray(rosterElement, "buildings"),
            ReadOptionalStringArray(rosterElement, "upgrades"),
            ReadOptionalStringArray(rosterElement, "addons"));
    }

    public static void WriteRoster(Utf8JsonWriter writer, ScenarioRosterRestriction? roster)
    {
        if (roster is null) return;
        writer.WritePropertyName("roster");
        writer.WriteStartObject();
        WriteStringArrayIfPresent(writer, "units", roster.Units);
        WriteStringArrayIfPresent(writer, "buildings", roster.Buildings);
        WriteStringArrayIfPresent(writer, "upgrades", roster.Upgrades);
        WriteStringArrayIfPresent(writer, "addons", roster.Addons);
        writer.WriteEndObject();
    }

    private static readonly HashSet<string> PreplacedUnitExtensionKeys = new(StringComparer.Ordinal)
    {
        "displayName", "storyRole", "invulnerable", "revivePolicy", "hpMultiplier",
        "damageMultiplier", "facingDeg", "bossPhases"
    };

    public static (
        string? DisplayName,
        StoryUnitRole? StoryRole,
        bool Invulnerable,
        StoryRevivePolicy? RevivePolicy,
        float HpMultiplier,
        float DamageMultiplier,
        float FacingDeg,
        IReadOnlyList<BossPhaseDefinition>? BossPhases) ParsePreplacedUnitExtensions(JsonElement element)
    {
        List<BossPhaseDefinition>? phases = null;
        if (TryGetArray(element, "bossPhases", out var phasesElement))
        {
            phases = new List<BossPhaseDefinition>();
            foreach (var phaseElement in phasesElement.EnumerateArray())
            {
                phases.Add(new BossPhaseDefinition(
                    ReadOptionalString(phaseElement, "name") ?? string.Empty,
                    ReadOptionalFloat(phaseElement, "healthPercentThreshold") ?? 0f));
            }
        }

        return (
            ReadOptionalString(element, "displayName"),
            ReadOptionalString(element, "storyRole") is { } roleToken
                ? EnumParsing.ParseSnake<StoryUnitRole>(roleToken)
                : null,
            ReadOptionalBool(element, "invulnerable", false),
            ReadOptionalString(element, "revivePolicy") is { } reviveToken
                ? EnumParsing.ParseSnake<StoryRevivePolicy>(reviveToken)
                : null,
            ReadOptionalFloat(element, "hpMultiplier") ?? 1f,
            ReadOptionalFloat(element, "damageMultiplier") ?? 1f,
            ReadOptionalFloat(element, "facingDeg") ?? 0f,
            phases);
    }

    public static void WritePreplacedUnitExtensions(Utf8JsonWriter writer, PreplacedUnitDefinition unit)
    {
        if (unit.DisplayName is not null) writer.WriteString("displayName", unit.DisplayName);
        if (unit.StoryRole is StoryUnitRole role) writer.WriteString("storyRole", EnumParsing.ToSnake(role));
        if (unit.Invulnerable) writer.WriteBoolean("invulnerable", true);
        if (unit.RevivePolicy is StoryRevivePolicy revive) writer.WriteString("revivePolicy", EnumParsing.ToSnake(revive));
        if (unit.HpMultiplier != 1f) writer.WriteNumber("hpMultiplier", unit.HpMultiplier);
        if (unit.DamageMultiplier != 1f) writer.WriteNumber("damageMultiplier", unit.DamageMultiplier);
        if (unit.FacingDeg != 0f) writer.WriteNumber("facingDeg", unit.FacingDeg);
        if (unit.BossPhases is not null && unit.BossPhases.Count > 0)
        {
            writer.WritePropertyName("bossPhases");
            writer.WriteStartArray();
            foreach (var phase in unit.BossPhases)
            {
                writer.WriteStartObject();
                writer.WriteString("name", phase.Name);
                writer.WriteNumber("healthPercentThreshold", phase.HealthPercentThreshold);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }
    }

    // ---------------------------------------------------------------------
    // Props
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> PropKeys = new(StringComparer.Ordinal)
    {
        "id", "propKind", "position", "yawDeg", "scale", "blocking", "tag", "label", "glowColor"
    };

    public static List<MapPropDefinition> ParseProps(JsonElement array, IDictionary<string, JsonElement> unknown)
    {
        var list = new List<MapPropDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            CollectUnknownArrayItem(element, PropKeys, "props", unknown);
            list.Add(new MapPropDefinition(
                ReadRequiredString(element, "id"),
                ReadRequiredString(element, "propKind"),
                ReadRequiredPosition(element, "position"),
                ReadOptionalFloat(element, "yawDeg") ?? 0f,
                ReadOptionalFloat(element, "scale") ?? 1f,
                ReadOptionalBool(element, "blocking", false),
                ReadOptionalString(element, "tag"),
                ReadOptionalString(element, "label"),
                ReadOptionalString(element, "glowColor")));
        }
        return list;
    }

    public static void WriteProps(
        Utf8JsonWriter writer,
        IReadOnlyList<MapPropDefinition> props,
        IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        writer.WriteStartArray();
        foreach (var prop in props)
        {
            writer.WriteStartObject();
            writer.WriteString("id", prop.Id);
            writer.WriteString("propKind", prop.PropKind);
            WritePosition(writer, "position", prop.Position);
            if (prop.YawDeg != 0f) writer.WriteNumber("yawDeg", prop.YawDeg);
            if (prop.Scale != 1f) writer.WriteNumber("scale", prop.Scale);
            if (prop.Blocking) writer.WriteBoolean("blocking", true);
            if (prop.Tag is not null) writer.WriteString("tag", prop.Tag);
            if (prop.Label is not null) writer.WriteString("label", prop.Label);
            if (prop.GlowColor is not null) writer.WriteString("glowColor", prop.GlowColor);
            WriteUnknownProperties(writer, unknown, "props/" + prop.Id);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    // ---------------------------------------------------------------------
    // Quiet zones
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> QuietZoneKeys = new(StringComparer.Ordinal)
    {
        "id", "name", "shape", "center", "radius", "min", "max", "enabledInitially",
        "effect", "severity", "expandPerTick", "maxRadius", "anchorTag"
    };

    public static List<QuietZoneDefinition> ParseQuietZones(JsonElement array, IDictionary<string, JsonElement> unknown)
    {
        var list = new List<QuietZoneDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            CollectUnknownArrayItem(element, QuietZoneKeys, "quietZones", unknown);
            var shape = ParseAreaShape(ReadOptionalString(element, "shape") ?? "circle");
            var center = shape == MapAreaShape.Circle ? ReadRequiredPosition(element, "center") : Vec2.Zero;
            var radius = shape == MapAreaShape.Circle ? ReadOptionalFloat(element, "radius") ?? 0f : 0f;
            var min = shape == MapAreaShape.Rect ? ReadRequiredPosition(element, "min") : Vec2.Zero;
            var max = shape == MapAreaShape.Rect ? ReadRequiredPosition(element, "max") : Vec2.Zero;
            var effect = ReadOptionalString(element, "effect") is { } effectToken
                ? EnumParsing.ParseSnake<QuietZoneEffect>(effectToken)
                : QuietZoneEffect.SlowAndMute;
            list.Add(new QuietZoneDefinition(
                ReadRequiredString(element, "id"),
                ReadOptionalString(element, "name") ?? ReadRequiredString(element, "id"),
                shape,
                center,
                min,
                max,
                radius,
                ReadOptionalBool(element, "enabledInitially", true),
                effect,
                ReadOptionalFloat(element, "severity") ?? 0f,
                ReadOptionalFloat(element, "expandPerTick") ?? 0f,
                ReadOptionalFloat(element, "maxRadius"),
                ReadOptionalString(element, "anchorTag")));
        }
        return list;
    }

    public static void WriteQuietZones(
        Utf8JsonWriter writer,
        IReadOnlyList<QuietZoneDefinition> zones,
        IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        writer.WriteStartArray();
        foreach (var zone in zones)
        {
            writer.WriteStartObject();
            writer.WriteString("id", zone.Id);
            writer.WriteString("name", zone.Name);
            writer.WriteString("shape", zone.Shape == MapAreaShape.Rect ? "rect" : "circle");
            if (zone.Shape == MapAreaShape.Rect)
            {
                WritePosition(writer, "min", zone.Min);
                WritePosition(writer, "max", zone.Max);
            }
            else
            {
                WritePosition(writer, "center", zone.Center);
                writer.WriteNumber("radius", zone.Radius);
            }
            if (!zone.EnabledInitially) writer.WriteBoolean("enabledInitially", false);
            if (zone.Effect != QuietZoneEffect.SlowAndMute)
            {
                writer.WriteString("effect", EnumParsing.ToSnake(zone.Effect));
            }
            if (zone.Severity != 0f) writer.WriteNumber("severity", zone.Severity);
            if (zone.ExpandPerTick != 0f) writer.WriteNumber("expandPerTick", zone.ExpandPerTick);
            if (zone.MaxRadius is float maxRadius) writer.WriteNumber("maxRadius", maxRadius);
            if (zone.AnchorTag is not null) writer.WriteString("anchorTag", zone.AnchorTag);
            WriteUnknownProperties(writer, unknown, "quietZones/" + zone.Id);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    // ---------------------------------------------------------------------
    // Story objectives
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> ObjectiveKeys = new(StringComparer.Ordinal)
    {
        "id", "description", "kind", "primary", "targetTicks", "targetCount", "unitType",
        "buildingType", "upgradeId", "targetTag", "areaId", "region", "variableName",
        "counterLabel", "requires", "failOnLoss", "requireBothPlayers", "assignedPlayerSlot",
        "hidden", "showProgressBar"
    };

    public static List<StoryObjectiveDefinition> ParseObjectives(JsonElement array, IDictionary<string, JsonElement> unknown)
    {
        var list = new List<StoryObjectiveDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            CollectUnknownArrayItem(element, ObjectiveKeys, "objectives", unknown);
            Vec2? regionCenter = null;
            var regionRadius = 0f;
            if (TryGetObject(element, "region", out var regionElement))
            {
                regionCenter = ReadRequiredPosition(regionElement, "center");
                regionRadius = ReadOptionalFloat(regionElement, "radius") ?? 0f;
            }

            list.Add(new StoryObjectiveDefinition(
                ReadRequiredString(element, "id"),
                ReadOptionalString(element, "description") ?? string.Empty,
                EnumParsing.ParseSnake<StoryObjectiveKind>(ReadRequiredString(element, "kind")),
                ReadOptionalBool(element, "primary", true),
                ReadOptionalInt(element, "targetTicks") ?? 0,
                ReadOptionalInt(element, "targetCount") ?? 0,
                ReadOptionalString(element, "unitType"),
                ReadOptionalString(element, "buildingType"),
                ReadOptionalString(element, "upgradeId"),
                ReadOptionalString(element, "targetTag"),
                ReadOptionalString(element, "areaId"),
                regionCenter,
                regionRadius,
                ReadOptionalString(element, "variableName"),
                ReadOptionalString(element, "counterLabel"),
                ReadOptionalStringArray(element, "requires"),
                ReadOptionalBool(element, "failOnLoss", false),
                ReadOptionalBool(element, "requireBothPlayers", false),
                ReadOptionalInt(element, "assignedPlayerSlot"),
                ReadOptionalBool(element, "hidden", false),
                ReadOptionalBool(element, "showProgressBar", true)));
        }
        return list;
    }

    public static void WriteObjectives(
        Utf8JsonWriter writer,
        IReadOnlyList<StoryObjectiveDefinition> objectives,
        IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        writer.WriteStartArray();
        foreach (var objective in objectives)
        {
            writer.WriteStartObject();
            writer.WriteString("id", objective.Id);
            writer.WriteString("description", objective.Description);
            writer.WriteString("kind", EnumParsing.ToSnake(objective.Kind));
            if (!objective.Primary) writer.WriteBoolean("primary", false);
            if (objective.TargetTicks != 0) writer.WriteNumber("targetTicks", objective.TargetTicks);
            if (objective.TargetCount != 0) writer.WriteNumber("targetCount", objective.TargetCount);
            if (objective.UnitTypeId is not null) writer.WriteString("unitType", objective.UnitTypeId);
            if (objective.BuildingTypeId is not null) writer.WriteString("buildingType", objective.BuildingTypeId);
            if (objective.UpgradeId is not null) writer.WriteString("upgradeId", objective.UpgradeId);
            if (objective.TargetTag is not null) writer.WriteString("targetTag", objective.TargetTag);
            if (objective.AreaId is not null) writer.WriteString("areaId", objective.AreaId);
            if (objective.RegionCenter is Vec2 center)
            {
                writer.WritePropertyName("region");
                writer.WriteStartObject();
                WritePosition(writer, "center", center);
                writer.WriteNumber("radius", objective.RegionRadius);
                writer.WriteEndObject();
            }
            if (objective.VariableName is not null) writer.WriteString("variableName", objective.VariableName);
            if (objective.CounterLabel is not null) writer.WriteString("counterLabel", objective.CounterLabel);
            WriteStringArrayIfPresent(writer, "requires", objective.Requires);
            if (objective.FailOnLoss) writer.WriteBoolean("failOnLoss", true);
            if (objective.RequireBothPlayers) writer.WriteBoolean("requireBothPlayers", true);
            if (objective.AssignedPlayerSlot is int slot) writer.WriteNumber("assignedPlayerSlot", slot);
            if (objective.Hidden) writer.WriteBoolean("hidden", true);
            if (!objective.ShowProgressBar) writer.WriteBoolean("showProgressBar", false);
            WriteUnknownProperties(writer, unknown, "objectives/" + objective.Id);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    // ---------------------------------------------------------------------
    // Camera shots
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> CameraShotKeys = new(StringComparer.Ordinal)
    {
        "id", "name", "mode", "target", "lookAt", "keyframes", "yaw", "pitch", "roll", "offset",
        "distance", "eyeHeightRatio", "eyeHeightOverride", "forwardOffset", "fov", "durationTicks",
        "blendTicks", "ease", "follow", "shake", "ignoreFog", "letterbox", "suppressHud", "pipInset",
        "dialogueAnchor", "fallbackShotId"
    };

    public static List<CameraShotDefinition> ParseCameraShots(JsonElement array, IDictionary<string, JsonElement> unknown)
    {
        var list = new List<CameraShotDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            CollectUnknownArrayItem(element, CameraShotKeys, "cameraShots", unknown);
            List<CameraKeyframeDefinition>? keyframes = null;
            if (TryGetArray(element, "keyframes", out var keyframesElement))
            {
                keyframes = new List<CameraKeyframeDefinition>();
                foreach (var frameElement in keyframesElement.EnumerateArray())
                {
                    keyframes.Add(new CameraKeyframeDefinition(
                        ReadOptionalFloat(frameElement, "t") ?? 0f,
                        ReadRequiredVec3(frameElement, "position"),
                        ReadRequiredVec3(frameElement, "lookAt"),
                        ReadOptionalFloat(frameElement, "fov") ?? 0f,
                        ReadOptionalFloat(frameElement, "roll") ?? 0f));
                }
            }

            list.Add(new CameraShotDefinition(
                ReadRequiredString(element, "id"),
                ReadOptionalString(element, "name") ?? ReadRequiredString(element, "id"),
                ParseCameraShotMode(ReadRequiredString(element, "mode")),
                TryGetObject(element, "target", out var target) ? ParseCameraTarget(target) : null,
                TryGetObject(element, "lookAt", out var lookAt) ? ParseCameraTarget(lookAt) : null,
                keyframes,
                ReadOptionalFloat(element, "yaw"),
                ReadOptionalFloat(element, "pitch"),
                ReadOptionalFloat(element, "roll"),
                TryGetArray(element, "offset", out var offset) ? ReadVec3(offset, "offset") : null,
                ReadOptionalFloat(element, "distance"),
                ReadOptionalFloat(element, "eyeHeightRatio") ?? 0.82f,
                ReadOptionalFloat(element, "eyeHeightOverride"),
                ReadOptionalFloat(element, "forwardOffset") ?? 0f,
                ReadOptionalFloat(element, "fov"),
                ReadOptionalInt(element, "durationTicks") ?? 0,
                ReadOptionalInt(element, "blendTicks") ?? 0,
                ParseCameraEase(ReadOptionalString(element, "ease") ?? "easeInOut"),
                ReadOptionalBool(element, "follow", false),
                ReadOptionalBool(element, "shake", false),
                ReadOptionalBool(element, "ignoreFog", false),
                ReadOptionalBool(element, "letterbox", false),
                ReadOptionalBool(element, "suppressHud", false),
                ReadOptionalBool(element, "pipInset", false),
                ReadOptionalString(element, "dialogueAnchor"),
                ReadOptionalString(element, "fallbackShotId")));
        }
        return list;
    }

    public static void WriteCameraShots(
        Utf8JsonWriter writer,
        IReadOnlyList<CameraShotDefinition> shots,
        IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        writer.WriteStartArray();
        foreach (var shot in shots)
        {
            writer.WriteStartObject();
            writer.WriteString("id", shot.Id);
            writer.WriteString("name", shot.Name);
            writer.WriteString("mode", CameraShotModeToken(shot.Mode));
            if (shot.Target is not null)
            {
                writer.WritePropertyName("target");
                WriteCameraTarget(writer, shot.Target);
            }
            if (shot.LookAt is not null)
            {
                writer.WritePropertyName("lookAt");
                WriteCameraTarget(writer, shot.LookAt);
            }
            if (shot.Keyframes is not null && shot.Keyframes.Count > 0)
            {
                writer.WritePropertyName("keyframes");
                writer.WriteStartArray();
                foreach (var frame in shot.Keyframes)
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("t", frame.T);
                    WriteVec3(writer, "position", frame.Position);
                    WriteVec3(writer, "lookAt", frame.LookAt);
                    writer.WriteNumber("fov", frame.Fov);
                    if (frame.Roll != 0f) writer.WriteNumber("roll", frame.Roll);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
            }
            if (shot.Yaw is float yaw) writer.WriteNumber("yaw", yaw);
            if (shot.Pitch is float pitch) writer.WriteNumber("pitch", pitch);
            if (shot.Roll is float roll) writer.WriteNumber("roll", roll);
            if (shot.Offset is Vec3 offset) WriteVec3(writer, "offset", offset);
            if (shot.Distance is float distance) writer.WriteNumber("distance", distance);
            if (MathF.Abs(shot.EyeHeightRatio - 0.82f) > 1e-6f) writer.WriteNumber("eyeHeightRatio", shot.EyeHeightRatio);
            if (shot.EyeHeightOverride is float eyeOverride) writer.WriteNumber("eyeHeightOverride", eyeOverride);
            if (shot.ForwardOffset != 0f) writer.WriteNumber("forwardOffset", shot.ForwardOffset);
            if (shot.Fov is float fov) writer.WriteNumber("fov", fov);
            if (shot.DurationTicks != 0) writer.WriteNumber("durationTicks", shot.DurationTicks);
            if (shot.BlendTicks != 0) writer.WriteNumber("blendTicks", shot.BlendTicks);
            if (shot.Ease != CameraEase.EaseInOut) writer.WriteString("ease", CameraEaseToken(shot.Ease));
            if (shot.Follow) writer.WriteBoolean("follow", true);
            if (shot.Shake) writer.WriteBoolean("shake", true);
            if (shot.IgnoreFog) writer.WriteBoolean("ignoreFog", true);
            if (shot.Letterbox) writer.WriteBoolean("letterbox", true);
            if (shot.SuppressHud) writer.WriteBoolean("suppressHud", true);
            if (shot.PipInset) writer.WriteBoolean("pipInset", true);
            if (shot.DialogueAnchor is not null) writer.WriteString("dialogueAnchor", shot.DialogueAnchor);
            if (shot.FallbackShotId is not null) writer.WriteString("fallbackShotId", shot.FallbackShotId);
            WriteUnknownProperties(writer, unknown, "cameraShots/" + shot.Id);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static StoryCameraTarget ParseCameraTarget(JsonElement element) =>
        new(
            EnumParsing.ParseSnake<StoryCameraTargetKind>(ReadOptionalString(element, "kind") ?? "point"),
            ReadOptionalString(element, "unitId"),
            ReadOptionalString(element, "tag"),
            ReadOptionalString(element, "areaId"),
            ReadOptionalString(element, "propId"),
            TryGetArray(element, "point", out var point) ? ReadVec2Element(point, "point") : null);

    private static void WriteCameraTarget(Utf8JsonWriter writer, StoryCameraTarget target)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", EnumParsing.ToSnake(target.Kind));
        if (target.UnitId is not null) writer.WriteString("unitId", target.UnitId);
        if (target.Tag is not null) writer.WriteString("tag", target.Tag);
        if (target.AreaId is not null) writer.WriteString("areaId", target.AreaId);
        if (target.PropId is not null) writer.WriteString("propId", target.PropId);
        if (target.Point is Vec2 point) WritePosition(writer, "point", point);
        writer.WriteEndObject();
    }

    // ---------------------------------------------------------------------
    // Story sequences
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> SequenceKeys = new(StringComparer.Ordinal)
    {
        "id", "name", "skippable", "lockInput", "holdSimulation", "pauseAi", "steps"
    };

    private static readonly HashSet<string> StepKeys = new(StringComparer.Ordinal)
    {
        "kind", "atTick", "condition", "speaker", "text", "portraitOrFlipbookId", "flipbookId",
        "durationTicks", "shotId", "enabled", "color", "sfxId", "mood", "biome", "quietIntensity",
        "vfxKind", "targetId", "targetTag", "unitId", "lookAtAreaId", "lookAtPoint", "clip", "path",
        "invulnerable", "owner", "paused", "objectiveId", "variableName", "op", "value", "flagName",
        "areaId", "terrainKind", "strandedPolicy", "quietZoneId", "action", "options", "optionsIds",
        "optionIds", "ids", "rosterKind"
    };

    public static List<StorySequenceDefinition> ParseStorySequences(JsonElement array, IDictionary<string, JsonElement> unknown)
    {
        var list = new List<StorySequenceDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            CollectUnknownArrayItem(element, SequenceKeys, "storySequences", unknown);
            var steps = new List<StorySequenceStepDefinition>();
            if (TryGetArray(element, "steps", out var stepsElement))
            {
                var stepIndex = 0;
                foreach (var stepElement in stepsElement.EnumerateArray())
                {
                    CollectUnknown(stepElement, StepKeys, $"storySequences/{ReadOptionalString(element, "id") ?? "*"}/step[{stepIndex}]", unknown);
                    steps.Add(ParseSequenceStep(stepElement));
                    stepIndex++;
                }
            }

            list.Add(new StorySequenceDefinition(
                ReadRequiredString(element, "id"),
                ReadOptionalString(element, "name") ?? ReadRequiredString(element, "id"),
                ReadOptionalBool(element, "skippable", true),
                ReadOptionalBool(element, "lockInput", false),
                ReadOptionalBool(element, "holdSimulation", false),
                ReadOptionalBool(element, "pauseAi", false),
                steps));
        }
        return list;
    }

    private static StorySequenceStepDefinition ParseSequenceStep(JsonElement element)
    {
        var options = new List<StoryChoiceOption>();
        List<string>? optionIds = null;
        if (TryGetArray(element, "options", out var optionsElement))
        {
            foreach (var optionElement in optionsElement.EnumerateArray())
            {
                if (optionElement.ValueKind == JsonValueKind.String)
                {
                    var optionId = optionElement.GetString() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(optionId))
                    {
                        (optionIds ??= new List<string>()).Add(optionId);
                        options.Add(new StoryChoiceOption(optionId, optionId));
                    }
                    continue;
                }

                if (optionElement.ValueKind == JsonValueKind.Object)
                {
                    options.Add(ParseChoiceOption(optionElement));
                }
            }
        }
        if (TryGetArray(element, "optionsIds", out var legacyOptions) ||
            TryGetArray(element, "optionIds", out legacyOptions))
        {
            var ids = legacyOptions.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString() ?? string.Empty)
                .Where(id => id.Length > 0)
                .ToArray();
            if (ids.Length > 0)
            {
                optionIds = ids.ToList();
                if (options.Count == 0)
                {
                    options.AddRange(ids.Select(id => new StoryChoiceOption(id, id)));
                }
            }
        }

        return new StorySequenceStepDefinition(
            ParseSequenceStepKind(ReadRequiredString(element, "kind")),
            ReadOptionalInt(element, "atTick") ?? 0,
            TryGetObject(element, "condition", out var condition) ? ParseStepCondition(condition) : null,
            ReadOptionalString(element, "speaker"),
            ReadOptionalString(element, "text"),
            ReadOptionalString(element, "portraitOrFlipbookId") ?? ReadOptionalString(element, "flipbookId"),
            ReadOptionalInt(element, "durationTicks") ?? 0,
            ReadOptionalString(element, "shotId"),
            ReadOptionalBool(element, "enabled", true),
            ReadOptionalString(element, "color"),
            ReadOptionalString(element, "sfxId"),
            ReadOptionalString(element, "mood") is { } mood ? EnumParsing.ParseSnake<StoryMusicMood>(mood) : null,
            ReadOptionalString(element, "biome"),
            ReadOptionalFloat(element, "quietIntensity") ?? 0f,
            ReadOptionalString(element, "vfxKind") is { } vfx ? EnumParsing.ParseSnake<StoryVfxKind>(vfx) : null,
            ReadOptionalString(element, "targetId"),
            ReadOptionalString(element, "targetTag"),
            ReadOptionalString(element, "unitId"),
            ReadOptionalString(element, "lookAtAreaId"),
            TryGetArray(element, "lookAtPoint", out var lookAtPoint) ? ReadVec2Element(lookAtPoint, "lookAtPoint") : null,
            ReadOptionalString(element, "clip") is { } clip ? EnumParsing.ParseSnake<StoryAnimationClip>(clip) : null,
            TryGetArray(element, "path", out var path) ? ReadPath(path) : null,
            ReadOptionalBool(element, "invulnerable", false),
            ReadOptionalString(element, "owner"),
            ReadOptionalBool(element, "paused", false),
            ReadOptionalString(element, "objectiveId"),
            ReadOptionalString(element, "variableName"),
            ReadOptionalString(element, "op"),
            ReadOptionalInt(element, "value") ?? 0,
            ReadOptionalString(element, "flagName"),
            ReadOptionalString(element, "areaId"),
            ReadOptionalString(element, "terrainKind") is { } terrain ? ParseTerrainToken(terrain) : null,
            ReadOptionalString(element, "strandedPolicy") is { } stranded
                ? EnumParsing.ParseSnake<StrandedUnitPolicy>(stranded)
                : StrandedUnitPolicy.Rescue,
            ReadOptionalString(element, "quietZoneId"),
            ReadOptionalString(element, "action"),
            optionIds,
            ReadOptionalStringArray(element, "ids"),
            ReadOptionalString(element, "rosterKind"),
            options.Count > 0 ? options : null);
    }

    public static StoryChoiceOption ParseChoiceOption(JsonElement element) =>
        new(
            ReadRequiredString(element, "id"),
            ReadOptionalString(element, "label") ?? ReadRequiredString(element, "id"),
            ReadOptionalString(element, "description"),
            TryGetObject(element, "setVariable", out var setVariable)
                ? new StoryVariableAssignment(
                    ReadRequiredString(setVariable, "variableName"),
                    ReadOptionalInt(setVariable, "value") ?? 0)
                : null,
            TryGetObject(element, "setCampaignFlag", out var setFlag)
                ? new StoryFlagAssignment(
                    ReadRequiredString(setFlag, "flagName"),
                    ReadOptionalInt(setFlag, "value") ?? 0)
                : null,
            ReadOptionalString(element, "jumpToSequenceId"));

    public static StoryStepCondition ParseStepCondition(JsonElement element) =>
        new(
            ParseStepConditionKind(ReadRequiredString(element, "kind")),
            ReadOptionalString(element, "variableName"),
            ReadOptionalInt(element, "value") ?? 0,
            ReadOptionalString(element, "flagName"),
            ReadOptionalString(element, "objectiveId"),
            ReadOptionalString(element, "objectiveState") is { } state
                ? EnumParsing.ParseSnake<StoryObjectiveState>(state)
                : null,
            ReadOptionalString(element, "difficulty") is { } difficulty
                ? EnumParsing.ParseSnake<CampaignDifficulty>(difficulty)
                : null);

    public static void WriteStorySequences(
        Utf8JsonWriter writer,
        IReadOnlyList<StorySequenceDefinition> sequences,
        IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        writer.WriteStartArray();
        foreach (var sequence in sequences)
        {
            writer.WriteStartObject();
            writer.WriteString("id", sequence.Id);
            writer.WriteString("name", sequence.Name);
            if (!sequence.Skippable) writer.WriteBoolean("skippable", false);
            if (sequence.LockInput) writer.WriteBoolean("lockInput", true);
            if (sequence.HoldSimulation) writer.WriteBoolean("holdSimulation", true);
            if (sequence.PauseAi) writer.WriteBoolean("pauseAi", true);
            writer.WritePropertyName("steps");
            writer.WriteStartArray();
            for (var index = 0; index < sequence.StepList.Count; index++)
            {
                WriteSequenceStep(writer, sequence.StepList[index], unknown, $"storySequences/{sequence.Id}/step[{index}]");
            }
            writer.WriteEndArray();
            WriteUnknownProperties(writer, unknown, "storySequences/" + sequence.Id);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void WriteSequenceStep(
        Utf8JsonWriter writer,
        StorySequenceStepDefinition step,
        IReadOnlyDictionary<string, JsonElement>? unknown,
        string path)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", SequenceStepKindToken(step.Kind));
        if (step.AtTick != 0) writer.WriteNumber("atTick", step.AtTick);
        if (step.Condition is not null)
        {
            writer.WritePropertyName("condition");
            WriteStepCondition(writer, step.Condition);
        }
        if (step.Speaker is not null) writer.WriteString("speaker", step.Speaker);
        if (step.Text is not null) writer.WriteString("text", step.Text);
        if (step.PortraitOrFlipbookId is not null) writer.WriteString("portraitOrFlipbookId", step.PortraitOrFlipbookId);
        if (step.DurationTicks != 0) writer.WriteNumber("durationTicks", step.DurationTicks);
        if (step.ShotId is not null) writer.WriteString("shotId", step.ShotId);
        if (!step.Enabled) writer.WriteBoolean("enabled", false);
        if (step.Color is not null) writer.WriteString("color", step.Color);
        if (step.SfxId is not null) writer.WriteString("sfxId", step.SfxId);
        if (step.Mood is StoryMusicMood mood) writer.WriteString("mood", EnumParsing.ToSnake(mood));
        if (step.Biome is not null) writer.WriteString("biome", step.Biome);
        if (step.QuietIntensity != 0f) writer.WriteNumber("quietIntensity", step.QuietIntensity);
        if (step.VfxKind is StoryVfxKind vfx) writer.WriteString("vfxKind", EnumParsing.ToSnake(vfx));
        if (step.TargetId is not null) writer.WriteString("targetId", step.TargetId);
        if (step.TargetTag is not null) writer.WriteString("targetTag", step.TargetTag);
        if (step.UnitId is not null) writer.WriteString("unitId", step.UnitId);
        if (step.LookAtAreaId is not null) writer.WriteString("lookAtAreaId", step.LookAtAreaId);
        if (step.LookAtPoint is Vec2 lookAt) WritePosition(writer, "lookAtPoint", lookAt);
        if (step.Clip is StoryAnimationClip clip) writer.WriteString("clip", EnumParsing.ToSnake(clip));
        if (step.Path is not null && step.Path.Count > 0)
        {
            writer.WritePropertyName("path");
            writer.WriteStartArray();
            foreach (var point in step.Path)
            {
                writer.WriteStartArray();
                writer.WriteNumberValue(point.X);
                writer.WriteNumberValue(point.Y);
                writer.WriteEndArray();
            }
            writer.WriteEndArray();
        }
        if (step.Invulnerable) writer.WriteBoolean("invulnerable", true);
        if (step.Owner is not null) writer.WriteString("owner", step.Owner);
        if (step.Paused) writer.WriteBoolean("paused", true);
        if (step.ObjectiveId is not null) writer.WriteString("objectiveId", step.ObjectiveId);
        if (step.VariableName is not null) writer.WriteString("variableName", step.VariableName);
        if (step.Op is not null) writer.WriteString("op", step.Op);
        if (step.Value != 0) writer.WriteNumber("value", step.Value);
        if (step.FlagName is not null) writer.WriteString("flagName", step.FlagName);
        if (step.AreaId is not null) writer.WriteString("areaId", step.AreaId);
        if (step.TerrainKind is TerrainKind terrain) writer.WriteString("terrainKind", TerrainToken(terrain));
        if (step.StrandedPolicy != StrandedUnitPolicy.Rescue)
        {
            writer.WriteString("strandedPolicy", EnumParsing.ToSnake(step.StrandedPolicy));
        }
        if (step.QuietZoneId is not null) writer.WriteString("quietZoneId", step.QuietZoneId);
        if (step.Action is not null) writer.WriteString("action", step.Action);
        if (step.Options is not null && step.Options.Count > 0)
        {
            writer.WritePropertyName("options");
            writer.WriteStartArray();
            foreach (var option in step.Options)
            {
                WriteChoiceOption(writer, option);
            }
            writer.WriteEndArray();
        }
        else if (step.OptionsIds is not null && step.OptionsIds.Count > 0)
        {
            writer.WritePropertyName("optionsIds");
            writer.WriteStartArray();
            foreach (var optionId in step.OptionsIds)
            {
                writer.WriteStringValue(optionId);
            }
            writer.WriteEndArray();
        }
        WriteStringArrayIfPresent(writer, "ids", step.RosterIds);
        if (step.RosterKind is not null) writer.WriteString("rosterKind", step.RosterKind);
        WriteUnknownProperties(writer, unknown, path);
        writer.WriteEndObject();
    }

    private static void WriteStepCondition(Utf8JsonWriter writer, StoryStepCondition condition)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", StepConditionKindToken(condition.Kind));
        if (condition.VariableName is not null) writer.WriteString("variableName", condition.VariableName);
        if (condition.Value != 0) writer.WriteNumber("value", condition.Value);
        if (condition.FlagName is not null) writer.WriteString("flagName", condition.FlagName);
        if (condition.ObjectiveId is not null) writer.WriteString("objectiveId", condition.ObjectiveId);
        if (condition.ObjectiveState is StoryObjectiveState state)
        {
            writer.WriteString("objectiveState", EnumParsing.ToSnake(state));
        }
        if (condition.Difficulty is CampaignDifficulty difficulty)
        {
            writer.WriteString("difficulty", EnumParsing.ToSnake(difficulty));
        }
        writer.WriteEndObject();
    }

    public static void WriteChoiceOption(Utf8JsonWriter writer, StoryChoiceOption option)
    {
        writer.WriteStartObject();
        writer.WriteString("id", option.Id);
        writer.WriteString("label", option.Label);
        if (option.Description is not null) writer.WriteString("description", option.Description);
        if (option.SetVariable is StoryVariableAssignment variable)
        {
            writer.WritePropertyName("setVariable");
            writer.WriteStartObject();
            writer.WriteString("variableName", variable.VariableName);
            writer.WriteNumber("value", variable.Value);
            writer.WriteEndObject();
        }
        if (option.SetCampaignFlag is StoryFlagAssignment flag)
        {
            writer.WritePropertyName("setCampaignFlag");
            writer.WriteStartObject();
            writer.WriteString("flagName", flag.FlagName);
            writer.WriteNumber("value", flag.Value);
            writer.WriteEndObject();
        }
        if (option.JumpToSequenceId is not null) writer.WriteString("jumpToSequenceId", option.JumpToSequenceId);
        writer.WriteEndObject();
    }

    // ---------------------------------------------------------------------
    // Story barks
    // ---------------------------------------------------------------------

    private static readonly HashSet<string> BarkKeys = new(StringComparer.Ordinal)
    {
        "id", "eventKind", "speaker", "text", "targetFilter", "portraitOrFlipbookId",
        "durationTicks", "cooldownTicks", "maxPlays", "condition"
    };

    public static List<StoryBarkDefinition> ParseBarks(JsonElement array, IDictionary<string, JsonElement> unknown)
    {
        var list = new List<StoryBarkDefinition>();
        foreach (var element in array.EnumerateArray())
        {
            CollectUnknownArrayItem(element, BarkKeys, "storyBarks", unknown);
            list.Add(new StoryBarkDefinition(
                ReadRequiredString(element, "id"),
                EnumParsing.ParseSnake<StoryBarkEventKind>(ReadRequiredString(element, "eventKind")),
                ReadRequiredString(element, "speaker"),
                ReadOptionalString(element, "text") ?? string.Empty,
                ReadOptionalString(element, "targetFilter"),
                ReadOptionalString(element, "portraitOrFlipbookId"),
                ReadOptionalInt(element, "durationTicks") ?? 140,
                ReadOptionalInt(element, "cooldownTicks") ?? 400,
                ReadOptionalInt(element, "maxPlays") ?? 1,
                TryGetObject(element, "condition", out var condition) ? ParseStepCondition(condition) : null));
        }
        return list;
    }

    public static void WriteBarks(
        Utf8JsonWriter writer,
        IReadOnlyList<StoryBarkDefinition> barks,
        IReadOnlyDictionary<string, JsonElement>? unknown)
    {
        writer.WriteStartArray();
        foreach (var bark in barks)
        {
            writer.WriteStartObject();
            writer.WriteString("id", bark.Id);
            writer.WriteString("eventKind", EnumParsing.ToSnake(bark.EventKind));
            writer.WriteString("speaker", bark.Speaker);
            writer.WriteString("text", bark.Text);
            if (bark.TargetFilter is not null) writer.WriteString("targetFilter", bark.TargetFilter);
            if (bark.PortraitOrFlipbookId is not null) writer.WriteString("portraitOrFlipbookId", bark.PortraitOrFlipbookId);
            if (bark.DurationTicks != 140) writer.WriteNumber("durationTicks", bark.DurationTicks);
            if (bark.CooldownTicks != 400) writer.WriteNumber("cooldownTicks", bark.CooldownTicks);
            if (bark.MaxPlays != 1) writer.WriteNumber("maxPlays", bark.MaxPlays);
            if (bark.Condition is not null)
            {
                writer.WritePropertyName("condition");
                WriteStepCondition(writer, bark.Condition);
            }
            WriteUnknownProperties(writer, unknown, "storyBarks/" + bark.Id);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    // ---------------------------------------------------------------------
    // Trigger extension fields
    // ---------------------------------------------------------------------

    public static void WriteConditionExtension(Utf8JsonWriter writer, TriggerConditionDefinition condition)
    {
        if (condition.StateToken is not null) writer.WriteString("state", condition.StateToken);
    }

    public static void WriteTaskExtensions(Utf8JsonWriter writer, TriggerTaskDefinition task)
    {
        if (task.TargetId is not null) writer.WriteString("targetId", task.TargetId);
        if (task.PortraitOrFlipbookId is not null) writer.WriteString("portraitOrFlipbookId", task.PortraitOrFlipbookId);
        if (task.StateToken is not null) writer.WriteString("state", task.StateToken);
        if (task.Intensity != 0f) writer.WriteNumber("intensity", task.Intensity);
        if (task.Options is not null && task.Options.Count > 0)
        {
            writer.WritePropertyName("options");
            writer.WriteStartArray();
            foreach (var option in task.Options)
            {
                WriteChoiceOption(writer, option);
            }
            writer.WriteEndArray();
        }
        WriteStringArrayIfPresent(writer, "ids", task.Ids);
        if (task.DisplayName is not null) writer.WriteString("displayName", task.DisplayName);
        if (task.StoryRole is StoryUnitRole role) writer.WriteString("storyRole", EnumParsing.ToSnake(role));
        if (task.FacingDeg != 0f) writer.WriteNumber("facingDeg", task.FacingDeg);
        if (task.RevivePolicy is StoryRevivePolicy revive) writer.WriteString("revivePolicy", EnumParsing.ToSnake(revive));
    }

    public static string ConditionKindToken(TriggerConditionKind kind) => kind switch
    {
        TriggerConditionKind.UnitInArea => "unit_in_area",
        TriggerConditionKind.BuildingInArea => "building_in_area",
        TriggerConditionKind.ElapsedTicks => "elapsed_ticks",
        TriggerConditionKind.UnitCount => "unit_count",
        TriggerConditionKind.BuildingCount => "building_count",
        TriggerConditionKind.PlayerResources => "player_resources",
        TriggerConditionKind.WatchtowerControlled => "watchtower_controlled",
        TriggerConditionKind.DestructibleDestroyed => "destructible_destroyed",
        TriggerConditionKind.VariableCompare => "variable_compare",
        TriggerConditionKind.TriggerFired => "trigger_fired",
        TriggerConditionKind.ObjectiveState => "objective_state",
        TriggerConditionKind.StorySequenceFinished => "story_sequence_finished",
        TriggerConditionKind.UnitHealthPercentBelow => "unit_health_percent_below",
        TriggerConditionKind.UnitDead => "unit_dead",
        TriggerConditionKind.StoryChoiceSelected => "story_choice_selected",
        TriggerConditionKind.CampaignFlagCompare => "campaign_flag_compare",
        TriggerConditionKind.DifficultyCompare => "difficulty_compare",
        TriggerConditionKind.QuietZoneState => "quiet_zone_state",
        _ => "unit_in_area"
    };

    public static TriggerConditionKind ParseConditionKind(string token) => token switch
    {
        "unit_in_area" => TriggerConditionKind.UnitInArea,
        "building_in_area" => TriggerConditionKind.BuildingInArea,
        "elapsed_ticks" => TriggerConditionKind.ElapsedTicks,
        "unit_count" => TriggerConditionKind.UnitCount,
        "building_count" => TriggerConditionKind.BuildingCount,
        "player_resources" => TriggerConditionKind.PlayerResources,
        "watchtower_controlled" => TriggerConditionKind.WatchtowerControlled,
        "destructible_destroyed" => TriggerConditionKind.DestructibleDestroyed,
        "variable_compare" => TriggerConditionKind.VariableCompare,
        "trigger_fired" => TriggerConditionKind.TriggerFired,
        "objective_state" => TriggerConditionKind.ObjectiveState,
        "story_sequence_finished" => TriggerConditionKind.StorySequenceFinished,
        "unit_health_percent_below" => TriggerConditionKind.UnitHealthPercentBelow,
        "unit_dead" => TriggerConditionKind.UnitDead,
        "story_choice_selected" => TriggerConditionKind.StoryChoiceSelected,
        "campaign_flag_compare" => TriggerConditionKind.CampaignFlagCompare,
        "difficulty_compare" => TriggerConditionKind.DifficultyCompare,
        "quiet_zone_state" => TriggerConditionKind.QuietZoneState,
        _ => throw new FormatException($"Unknown trigger condition kind '{token}'.")
    };

    public static string TaskKindToken(TriggerTaskKind kind) => kind switch
    {
        TriggerTaskKind.OrderUnitsAttackMove => "order_units_attack_move",
        TriggerTaskKind.OrderUnitsMove => "order_units_move",
        TriggerTaskKind.OrderUnitsPatrol => "order_units_patrol",
        TriggerTaskKind.OrderUnitsHold => "order_units_hold",
        TriggerTaskKind.OrderUnitsStop => "order_units_stop",
        TriggerTaskKind.SpawnUnits => "spawn_units",
        TriggerTaskKind.SpawnBuilding => "spawn_building",
        TriggerTaskKind.RemoveUnits => "remove_units",
        TriggerTaskKind.GrantResources => "grant_resources",
        TriggerTaskKind.ShowMessage => "show_message",
        TriggerTaskKind.PingMinimap => "ping_minimap",
        TriggerTaskKind.RevealArea => "reveal_area",
        TriggerTaskKind.SetVariable => "set_variable",
        TriggerTaskKind.SetTriggerEnabled => "set_trigger_enabled",
        TriggerTaskKind.EndMatch => "end_match",
        TriggerTaskKind.PlayStorySequence => "play_story_sequence",
        TriggerTaskKind.ShowDialogue => "show_dialogue",
        TriggerTaskKind.ShowStoryChoice => "show_story_choice",
        TriggerTaskKind.PlayBark => "play_bark",
        TriggerTaskKind.CameraShot => "camera_shot",
        TriggerTaskKind.EndCameraShot => "end_camera_shot",
        TriggerTaskKind.Letterbox => "letterbox",
        TriggerTaskKind.FadeScreen => "fade_screen",
        TriggerTaskKind.SetHudVisible => "set_hud_visible",
        TriggerTaskKind.PlayAudio => "play_audio",
        TriggerTaskKind.SetMusicMood => "set_music_mood",
        TriggerTaskKind.SetAtmosphere => "set_atmosphere",
        TriggerTaskKind.SpawnVfxCue => "spawn_vfx_cue",
        TriggerTaskKind.LockInput => "lock_input",
        TriggerTaskKind.UnlockInput => "unlock_input",
        TriggerTaskKind.AddObjective => "add_objective",
        TriggerTaskKind.CompleteObjective => "complete_objective",
        TriggerTaskKind.FailObjective => "fail_objective",
        TriggerTaskKind.UpdateObjectiveCounter => "update_objective_counter",
        TriggerTaskKind.ChoreographUnits => "choreograph_units",
        TriggerTaskKind.SetAiPaused => "set_ai_paused",
        TriggerTaskKind.UnlockRoster => "unlock_roster",
        TriggerTaskKind.SetCampaignFlag => "set_campaign_flag",
        TriggerTaskKind.ModifyTerrain => "modify_terrain",
        TriggerTaskKind.SetQuietZone => "set_quiet_zone",
        _ => "show_message"
    };

    public static TriggerTaskKind ParseTaskKind(string token) => token switch
    {
        "order_units_attack_move" => TriggerTaskKind.OrderUnitsAttackMove,
        "order_units_move" => TriggerTaskKind.OrderUnitsMove,
        "order_units_patrol" => TriggerTaskKind.OrderUnitsPatrol,
        "order_units_hold" => TriggerTaskKind.OrderUnitsHold,
        "order_units_stop" => TriggerTaskKind.OrderUnitsStop,
        "spawn_units" => TriggerTaskKind.SpawnUnits,
        "spawn_building" => TriggerTaskKind.SpawnBuilding,
        "remove_units" => TriggerTaskKind.RemoveUnits,
        "grant_resources" => TriggerTaskKind.GrantResources,
        "show_message" => TriggerTaskKind.ShowMessage,
        "ping_minimap" => TriggerTaskKind.PingMinimap,
        "reveal_area" => TriggerTaskKind.RevealArea,
        "set_variable" => TriggerTaskKind.SetVariable,
        "set_trigger_enabled" => TriggerTaskKind.SetTriggerEnabled,
        "end_match" => TriggerTaskKind.EndMatch,
        "play_story_sequence" => TriggerTaskKind.PlayStorySequence,
        "show_dialogue" => TriggerTaskKind.ShowDialogue,
        "show_story_choice" => TriggerTaskKind.ShowStoryChoice,
        "play_bark" => TriggerTaskKind.PlayBark,
        "camera_shot" => TriggerTaskKind.CameraShot,
        "end_camera_shot" => TriggerTaskKind.EndCameraShot,
        "letterbox" => TriggerTaskKind.Letterbox,
        "fade_screen" => TriggerTaskKind.FadeScreen,
        "set_hud_visible" => TriggerTaskKind.SetHudVisible,
        "play_audio" => TriggerTaskKind.PlayAudio,
        "set_music_mood" => TriggerTaskKind.SetMusicMood,
        "set_atmosphere" => TriggerTaskKind.SetAtmosphere,
        "spawn_vfx_cue" => TriggerTaskKind.SpawnVfxCue,
        "lock_input" => TriggerTaskKind.LockInput,
        "unlock_input" => TriggerTaskKind.UnlockInput,
        "add_objective" => TriggerTaskKind.AddObjective,
        "complete_objective" => TriggerTaskKind.CompleteObjective,
        "fail_objective" => TriggerTaskKind.FailObjective,
        "update_objective_counter" => TriggerTaskKind.UpdateObjectiveCounter,
        "choreograph_units" => TriggerTaskKind.ChoreographUnits,
        "set_ai_paused" => TriggerTaskKind.SetAiPaused,
        "unlock_roster" => TriggerTaskKind.UnlockRoster,
        "set_campaign_flag" => TriggerTaskKind.SetCampaignFlag,
        "modify_terrain" => TriggerTaskKind.ModifyTerrain,
        "set_quiet_zone" => TriggerTaskKind.SetQuietZone,
        _ => throw new FormatException($"Unknown trigger task kind '{token}'.")
    };

    // ---------------------------------------------------------------------
    // Enum token maps
    // ---------------------------------------------------------------------

    public static string CameraShotModeToken(CameraShotMode mode) => mode switch
    {
        CameraShotMode.TacticalFocus => "tacticalFocus",
        CameraShotMode.Establishing => "establishing",
        CameraShotMode.Orbit => "orbit",
        CameraShotMode.Dolly => "dolly",
        CameraShotMode.Spline => "spline",
        CameraShotMode.OverShoulder => "overShoulder",
        CameraShotMode.UnitPov => "unitPov",
        CameraShotMode.Fixed => "fixed",
        _ => "fixed"
    };

    public static CameraShotMode ParseCameraShotMode(string token) => token switch
    {
        "tacticalFocus" or "tactical_focus" => CameraShotMode.TacticalFocus,
        "establishing" => CameraShotMode.Establishing,
        "orbit" => CameraShotMode.Orbit,
        "dolly" => CameraShotMode.Dolly,
        "spline" => CameraShotMode.Spline,
        "overShoulder" or "over_shoulder" => CameraShotMode.OverShoulder,
        "unitPov" or "unit_pov" => CameraShotMode.UnitPov,
        "fixed" => CameraShotMode.Fixed,
        _ => throw new FormatException($"Unknown camera shot mode '{token}'.")
    };

    public static string CameraEaseToken(CameraEase ease) => ease switch
    {
        CameraEase.Linear => "linear",
        CameraEase.EaseInOut => "easeInOut",
        CameraEase.Cubic => "cubic",
        _ => "easeInOut"
    };

    public static CameraEase ParseCameraEase(string token) => token switch
    {
        "linear" => CameraEase.Linear,
        "easeInOut" or "ease_in_out" => CameraEase.EaseInOut,
        "cubic" => CameraEase.Cubic,
        _ => throw new FormatException($"Unknown camera ease '{token}'.")
    };

    public static string SequenceStepKindToken(StorySequenceStepKind kind) => kind switch
    {
        StorySequenceStepKind.Dialogue => "dialogue",
        StorySequenceStepKind.EndCameraShot => "endCameraShot",
        StorySequenceStepKind.CameraShot => "cameraShot",
        StorySequenceStepKind.Choice => "choice",
        StorySequenceStepKind.Letterbox => "letterbox",
        StorySequenceStepKind.Fade => "fade",
        StorySequenceStepKind.Hud => "hud",
        StorySequenceStepKind.Sfx => "sfx",
        StorySequenceStepKind.MusicMood => "musicMood",
        StorySequenceStepKind.Atmosphere => "atmosphere",
        StorySequenceStepKind.VfxCue => "vfxCue",
        StorySequenceStepKind.UnitFace => "unitFace",
        StorySequenceStepKind.UnitAnimate => "unitAnimate",
        StorySequenceStepKind.UnitMovePath => "unitMovePath",
        StorySequenceStepKind.SetUnitInvulnerable => "setUnitInvulnerable",
        StorySequenceStepKind.TransferOwnership => "transferOwnership",
        StorySequenceStepKind.SetAiPaused => "setAiPaused",
        StorySequenceStepKind.ObjectiveAdd => "objectiveAdd",
        StorySequenceStepKind.ObjectiveComplete => "objectiveComplete",
        StorySequenceStepKind.ObjectiveFail => "objectiveFail",
        StorySequenceStepKind.SetVariable => "setVariable",
        StorySequenceStepKind.SetCampaignFlag => "setCampaignFlag",
        StorySequenceStepKind.UnlockRoster => "unlockRoster",
        StorySequenceStepKind.ModifyTerrain => "modifyTerrain",
        StorySequenceStepKind.SetQuietZone => "setQuietZone",
        StorySequenceStepKind.Wait => "wait",
        _ => "wait"
    };

    public static StorySequenceStepKind ParseSequenceStepKind(string token) => token switch
    {
        "dialogue" => StorySequenceStepKind.Dialogue,
        "endCameraShot" or "end_camera_shot" => StorySequenceStepKind.EndCameraShot,
        "cameraShot" or "camera_shot" => StorySequenceStepKind.CameraShot,
        "choice" => StorySequenceStepKind.Choice,
        "letterbox" => StorySequenceStepKind.Letterbox,
        "fade" => StorySequenceStepKind.Fade,
        "hud" => StorySequenceStepKind.Hud,
        "sfx" => StorySequenceStepKind.Sfx,
        "musicMood" or "music_mood" => StorySequenceStepKind.MusicMood,
        "atmosphere" => StorySequenceStepKind.Atmosphere,
        "vfxCue" or "vfx_cue" => StorySequenceStepKind.VfxCue,
        "unitFace" or "unit_face" => StorySequenceStepKind.UnitFace,
        "unitAnimate" or "unit_animate" => StorySequenceStepKind.UnitAnimate,
        "unitMovePath" or "unit_move_path" => StorySequenceStepKind.UnitMovePath,
        "setUnitInvulnerable" or "set_unit_invulnerable" => StorySequenceStepKind.SetUnitInvulnerable,
        "transferOwnership" or "transfer_ownership" => StorySequenceStepKind.TransferOwnership,
        "setAiPaused" or "set_ai_paused" => StorySequenceStepKind.SetAiPaused,
        "objectiveAdd" or "objective_add" => StorySequenceStepKind.ObjectiveAdd,
        "objectiveComplete" or "objective_complete" => StorySequenceStepKind.ObjectiveComplete,
        "objectiveFail" or "objective_fail" => StorySequenceStepKind.ObjectiveFail,
        "setVariable" or "set_variable" => StorySequenceStepKind.SetVariable,
        "setCampaignFlag" or "set_campaign_flag" => StorySequenceStepKind.SetCampaignFlag,
        "unlockRoster" or "unlock_roster" => StorySequenceStepKind.UnlockRoster,
        "modifyTerrain" or "modify_terrain" => StorySequenceStepKind.ModifyTerrain,
        "setQuietZone" or "set_quiet_zone" => StorySequenceStepKind.SetQuietZone,
        "wait" => StorySequenceStepKind.Wait,
        _ => throw new FormatException($"Unknown story sequence step kind '{token}'.")
    };

    private static string StepConditionKindToken(StoryStepConditionKind kind) => kind switch
    {
        StoryStepConditionKind.IfVariable => "ifVariable",
        StoryStepConditionKind.IfCampaignFlag => "ifCampaignFlag",
        StoryStepConditionKind.IfObjectiveState => "ifObjectiveState",
        StoryStepConditionKind.IfDifficulty => "ifDifficulty",
        _ => "ifVariable"
    };

    private static StoryStepConditionKind ParseStepConditionKind(string token) => token switch
    {
        "ifVariable" or "if_variable" => StoryStepConditionKind.IfVariable,
        "ifCampaignFlag" or "if_campaign_flag" => StoryStepConditionKind.IfCampaignFlag,
        "ifObjectiveState" or "if_objective_state" => StoryStepConditionKind.IfObjectiveState,
        "ifDifficulty" or "if_difficulty" => StoryStepConditionKind.IfDifficulty,
        _ => throw new FormatException($"Unknown story step condition kind '{token}'.")
    };

    public static string TerrainToken(TerrainKind terrain) => terrain switch
    {
        TerrainKind.Land => "land",
        TerrainKind.Bridge => "bridge",
        TerrainKind.ShallowWater => "shallow",
        TerrainKind.DeepWater => "deep",
        TerrainKind.Cliff => "cliff",
        _ => "land"
    };

    public static TerrainKind ParseTerrainToken(string token) => token switch
    {
        "land" => TerrainKind.Land,
        "bridge" => TerrainKind.Bridge,
        "shallow" or "shallow_water" or "shallowWater" => TerrainKind.ShallowWater,
        "deep" or "deep_water" or "deepWater" => TerrainKind.DeepWater,
        "cliff" => TerrainKind.Cliff,
        _ => throw new FormatException($"Unknown terrain kind '{token}'.")
    };

    public static MapAreaShape ParseAreaShape(string token) => token switch
    {
        "circle" => MapAreaShape.Circle,
        "rect" => MapAreaShape.Rect,
        _ => throw new FormatException($"Unknown map area shape '{token}'.")
    };

    // ---------------------------------------------------------------------
    // Low-level JSON helpers
    // ---------------------------------------------------------------------

    public static void WritePosition(Utf8JsonWriter writer, string name, Vec2 position)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        writer.WriteNumberValue(position.X);
        writer.WriteNumberValue(position.Y);
        writer.WriteEndArray();
    }

    public static void WriteVec3(Utf8JsonWriter writer, string name, Vec3 value)
    {
        writer.WritePropertyName(name);
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    public static void WriteStringArrayIfPresent(Utf8JsonWriter writer, string name, IReadOnlyList<string>? values)
    {
        if (values is null)
        {
            return;
        }

        writer.WritePropertyName(name);
        writer.WriteStartArray();
        foreach (var value in values)
        {
            writer.WriteStringValue(value);
        }
        writer.WriteEndArray();
    }

    public static bool TryGetObject(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out var candidate) && candidate.ValueKind == JsonValueKind.Object)
        {
            value = candidate;
            return true;
        }

        value = default;
        return false;
    }

    public static bool TryGetArray(JsonElement element, string name, out JsonElement value)
    {
        if (element.TryGetProperty(name, out var candidate) && candidate.ValueKind == JsonValueKind.Array)
        {
            value = candidate;
            return true;
        }

        value = default;
        return false;
    }

    public static string? TryReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static string ReadRequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Missing string property '{name}'.");
        }

        return value.GetString() ?? string.Empty;
    }

    public static string? ReadOptionalString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    public static int? ReadOptionalInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Property '{name}' must be an integer.");
        }

        return result;
    }

    public static bool ReadOptionalBool(JsonElement element, string name, bool defaultValue) =>
        element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => defaultValue
            }
            : defaultValue;

    public static float? ReadOptionalFloat(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetSingle(out var result) || !float.IsFinite(result))
        {
            throw new FormatException($"Property '{name}' must be a finite number.");
        }

        return result;
    }

    public static List<string>? ReadOptionalStringArray(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var list = new List<string>();
        foreach (var entry in value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String)
            {
                throw new FormatException($"Property '{name}' entries must be strings.");
            }

            list.Add(entry.GetString() ?? string.Empty);
        }

        return list;
    }

    public static Vec2 ReadRequiredPosition(JsonElement element, string name, string? propertyName = null)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array ||
            value.GetArrayLength() != 2)
        {
            throw new FormatException($"Property '{propertyName ?? name}' must be an [x, y] position.");
        }

        return ReadVec2Element(value, propertyName ?? name);
    }

    public static Vec2 ReadVec2Element(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 2 ||
            element[0].ValueKind != JsonValueKind.Number || element[1].ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Property '{name}' must be an [x, y] position.");
        }

        return new Vec2(element[0].GetSingle(), element[1].GetSingle());
    }

    public static Vec3 ReadRequiredVec3(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException($"Property '{name}' must be an [x, y, z] position.");
        }

        return ReadVec3(value, name);
    }

    public static Vec3 ReadVec3(JsonElement value, string name)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3 ||
            value[0].ValueKind != JsonValueKind.Number ||
            value[1].ValueKind != JsonValueKind.Number ||
            value[2].ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Property '{name}' must be an [x, y, z] position.");
        }

        return new Vec3(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle());
    }

    public static List<Vec2> ReadPath(JsonElement array)
    {
        var path = new List<Vec2>();
        foreach (var entry in array.EnumerateArray())
        {
            path.Add(ReadVec2Element(entry, "path"));
        }
        return path;
    }
}
