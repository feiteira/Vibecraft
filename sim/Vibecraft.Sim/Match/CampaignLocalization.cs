using Vibecraft.Sim.Editor;

namespace Vibecraft.Sim.Match;

/// <summary>
/// Deterministic pure-.NET localization overlay resolver for campaign string
/// tables (<c>strings/&lt;locale&gt;.json</c>). Keys are stable mission / step /
/// objective / choice / intermission / codex identifiers; any missing key falls
/// back cleanly to the canonical English text supplied by the caller.
/// </summary>
public sealed class CampaignLocalization
{
    public const string DefaultLocale = "en";

    private readonly Dictionary<string, string> _localeStrings;
    private readonly Dictionary<string, string> _englishStrings;

    private CampaignLocalization(
        string locale,
        IReadOnlyDictionary<string, string>? english,
        IReadOnlyDictionary<string, string>? localized)
    {
        Locale = NormalizeLocale(locale);
        _englishStrings = english is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(english, StringComparer.Ordinal);
        _localeStrings = localized is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(localized, StringComparer.Ordinal);
    }

    public static CampaignLocalization Empty(string? locale = null) =>
        new(locale ?? DefaultLocale, null, null);

    public string Locale { get; }

    public bool IsEmpty => _localeStrings.Count == 0 && _englishStrings.Count == 0;

    public int KeyCount
    {
        get
        {
            if (_localeStrings.Count == 0)
            {
                return _englishStrings.Count;
            }

            if (_englishStrings.Count == 0)
            {
                return _localeStrings.Count;
            }

            var keys = new HashSet<string>(_englishStrings.Keys, StringComparer.Ordinal);
            keys.UnionWith(_localeStrings.Keys);
            return keys.Count;
        }
    }

    public static string NormalizeLocale(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return DefaultLocale;
        }

        return locale.Trim().Replace('_', '-').ToLowerInvariant();
    }

    public static CampaignLocalization FromOverlay(
        IReadOnlyDictionary<string, string>? overlay,
        string? locale = null) =>
        new(locale ?? DefaultLocale, null, overlay);

    public static CampaignLocalization FromJson(string json, string? locale = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var overlay = CampaignPackArchive.LoadLocalizationOverlay(json);
        return new CampaignLocalization(locale ?? DefaultLocale, null, overlay);
    }

    /// <summary>Loads <c>strings/en.json</c> (base) plus <c>strings/&lt;locale&gt;.json</c> from an unpacked campaign directory.</summary>
    public static CampaignLocalization LoadFromDirectory(string campaignDirectory, string? locale = null)
    {
        if (string.IsNullOrWhiteSpace(campaignDirectory))
        {
            return Empty(locale);
        }

        var chosen = NormalizeLocale(locale);
        var english = ReadDirectoryStrings(campaignDirectory, DefaultLocale);
        if (string.Equals(chosen, DefaultLocale, StringComparison.Ordinal))
        {
            return new CampaignLocalization(chosen, null, english);
        }

        var localized = ReadDirectoryStrings(campaignDirectory, chosen);
        return new CampaignLocalization(chosen, english, localized);
    }

    private static IReadOnlyDictionary<string, string>? ReadDirectoryStrings(string campaignDirectory, string locale)
    {
        var stringsDirectory = Path.Combine(campaignDirectory, "strings");
        string[] candidates;
        if (Directory.Exists(stringsDirectory))
        {
            candidates = new[]
            {
                Path.Combine(stringsDirectory, locale + ".json"),
                Path.Combine(stringsDirectory, locale.Replace('-', '_') + ".json")
            };
        }
        else
        {
            candidates = new[]
            {
                Path.Combine(campaignDirectory, locale + ".json")
            };
        }

        foreach (var path in candidates)
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var raw = File.ReadAllText(path);
                return CampaignPackArchive.LoadLocalizationOverlay(raw);
            }
            catch
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>Builds a resolver from a validated <see cref="CampaignPack"/> (base en plus selected locale).</summary>
    public static CampaignLocalization FromPack(CampaignPack pack, string? locale = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var chosen = NormalizeLocale(locale ?? pack.Locale);
        var resolved = pack.ResolveStrings(chosen);
        return new CampaignLocalization(chosen, null, resolved);
    }

    public string Resolve(string? key, string fallbackEnglish)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return fallbackEnglish;
        }

        if (_localeStrings.TryGetValue(key!, out var localized) && !string.IsNullOrWhiteSpace(localized))
        {
            return localized;
        }

        if (_englishStrings.TryGetValue(key!, out var english) && !string.IsNullOrWhiteSpace(english))
        {
            return english;
        }

        return fallbackEnglish;
    }

    public string ResolveOrFallback(string key, string fallbackEnglish) => Resolve(key, fallbackEnglish);

    public bool TryResolve(string? key, out string value)
    {
        value = string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        if (_localeStrings.TryGetValue(key!, out var localized) && !string.IsNullOrWhiteSpace(localized))
        {
            value = localized;
            return true;
        }

        if (_englishStrings.TryGetValue(key!, out var english) && !string.IsNullOrWhiteSpace(english))
        {
            value = english;
            return true;
        }

        return false;
    }

    // ------------------------------------------------------------------
    // Stable key helpers
    // ------------------------------------------------------------------

    public static string MissionTitleKey(string missionId) => $"mission.{missionId}.title";
    public static string MissionBriefingKey(string missionId) => $"mission.{missionId}.briefing";
    public static string MissionRecapKey(string missionId) => $"mission.{missionId}.recap";
    public static string ObjectiveKey(string missionId, string objectiveId) =>
        $"mission.{missionId}.objective.{objectiveId}";
    public static string OutcomeNameKey(string missionId, string outcomeId) =>
        $"mission.{missionId}.outcome.{outcomeId}.name";
    public static string OutcomeDescriptionKey(string missionId, string outcomeId) =>
        $"mission.{missionId}.outcome.{outcomeId}.description";
    public static string DialogueKey(string missionId, int index) =>
        $"mission.{missionId}.dialogue.{index:00}";
    public static string StepTextKey(string missionId, string stepId) =>
        $"mission.{missionId}.step.{stepId}.text";
    public static string ChoiceLabelKey(string missionId, string stepId, string optionId) =>
        $"mission.{missionId}.choice.{stepId}.{optionId}";
    public static string TriggerTextKey(string missionId, string triggerId) =>
        $"mission.{missionId}.trigger.{triggerId}.text";
    public static string IntermissionTitleKey(string intermissionId) =>
        $"intermission.{intermissionId}.title";
    public static string ConversationTitleKey(string conversationId) =>
        $"conversation.{conversationId}.title";
    public static string ConversationLineKey(string conversationId, int index) =>
        $"conversation.{conversationId}.line.{index:00}";
    public static string CodexTitleKey(string entryId) => $"codex.{entryId}.title";
    public static string CodexBodyKey(string entryId) => $"codex.{entryId}.body";

    public string ResolveMissionTitle(CampaignMissionDefinition mission) =>
        Resolve(MissionTitleKey(mission.Id), mission.Name);

    public string ResolveMissionBriefing(CampaignMissionDefinition mission) =>
        Resolve(MissionBriefingKey(mission.Id), mission.Briefing);

    public string ResolveMissionRecap(CampaignMissionDefinition mission) =>
        Resolve(MissionRecapKey(mission.Id), mission.StoryRecap ?? string.Empty);

    public string ResolveObjective(CampaignMissionDefinition mission, CampaignObjectiveDefinition objective) =>
        Resolve(ObjectiveKey(mission.Id, objective.Id), objective.Description);

    public string ResolveObjective(string missionId, string objectiveId, string fallback) =>
        Resolve(ObjectiveKey(missionId, objectiveId), fallback);

    public string ResolveOutcomeName(CampaignMissionDefinition mission, CampaignOutcomeDefinition outcome) =>
        Resolve(OutcomeNameKey(mission.Id, outcome.Id), outcome.Name);

    public string ResolveOutcomeDescription(CampaignMissionDefinition mission, CampaignOutcomeDefinition outcome) =>
        Resolve(OutcomeDescriptionKey(mission.Id, outcome.Id), outcome.Description);

    public string ResolveDialogue(
        string missionId,
        int index,
        string fallback,
        string? stepId = null)
    {
        if (!string.IsNullOrWhiteSpace(stepId))
        {
            var stepKey = StepTextKey(missionId, stepId!);
            if (TryResolve(stepKey, out var stepText))
            {
                return stepText;
            }
        }

        return Resolve(DialogueKey(missionId, index), fallback);
    }

    public string ResolveChoiceLabel(
        string missionId,
        string stepId,
        string optionId,
        string fallback) =>
        Resolve(ChoiceLabelKey(missionId, stepId, optionId), fallback);

    public string ResolveIntermissionTitle(CampaignIntermissionDefinition intermission) =>
        Resolve(IntermissionTitleKey(intermission.Id), intermission.Title);

    public string ResolveConversationTitle(string conversationId, string fallback) =>
        Resolve(ConversationTitleKey(conversationId), fallback);

    public string ResolveConversationLine(string conversationId, int index, string fallback) =>
        Resolve(ConversationLineKey(conversationId, index), fallback);

    public CampaignMissionDefinition LocalizeMission(CampaignMissionDefinition mission)
    {
        ArgumentNullException.ThrowIfNull(mission);
        if (IsEmpty)
        {
            return mission;
        }

        var objectives = mission.Objectives
            .Select(objective => objective with
            {
                Description = ResolveObjective(mission, objective)
            })
            .ToArray();
        var outcomes = mission.MissionOutcomes
            .Select(outcome => outcome with
            {
                Name = ResolveOutcomeName(mission, outcome),
                Description = ResolveOutcomeDescription(mission, outcome)
            })
            .ToArray();
        var dialogue = mission.Dialogue
            .Select((line, index) => line with
            {
                Text = ResolveDialogue(mission.Id, index, line.Text)
            })
            .ToArray();
        var triggers = mission.Triggers?
            .Select(trigger => trigger.Text is null
                ? trigger
                : trigger with
                {
                    Text = Resolve(TriggerTextKey(mission.Id, trigger.Id), trigger.Text)
                })
            .ToArray();

        return mission with
        {
            Name = ResolveMissionTitle(mission),
            Briefing = ResolveMissionBriefing(mission),
            StoryRecap = mission.StoryRecap is null
                ? null
                : ResolveMissionRecap(mission),
            Objectives = objectives,
            Outcomes = outcomes.Length > 0 ? outcomes : mission.Outcomes,
            Dialogue = dialogue,
            Triggers = triggers
        };
    }

    public CampaignIntermissionDefinition LocalizeIntermission(CampaignIntermissionDefinition intermission) =>
        intermission with { Title = ResolveIntermissionTitle(intermission) };

    /// <summary>Applies this overlay to every mission and intermission in a catalog.</summary>
    public CampaignCatalog LocalizeCatalog(CampaignCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (IsEmpty)
        {
            return catalog;
        }

        return catalog.WithMissionsAndIntermissions(
            catalog.Missions.Select(LocalizeMission).ToArray(),
            catalog.Intermissions.Select(LocalizeIntermission).ToArray());
    }
}
