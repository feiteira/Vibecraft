using System.Text.Json;
using System.Text.Json.Serialization;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

/// <summary>A custom Codex lore entry supplied by a community campaign pack.</summary>
public sealed record CustomCodexEntry(
    string Id,
    string Title,
    string Kind,
    string Body,
    string? RaceId = null,
    string? PortraitId = null);

/// <summary>Metadata for an installed Margin Workshop campaign directory.</summary>
public sealed record CustomCampaignInfo(
    string Id,
    string Title,
    string Author,
    string Version,
    string? Description,
    string? CoverArtId,
    string Directory,
    IReadOnlyList<string> Locales,
    int MapCount,
    int MissionCount,
    IReadOnlyList<string> MissionIds,
    CampaignManifestDefinition Manifest);

/// <summary>A fully loaded custom campaign (catalog, scenarios, overlays, codex, portraits).</summary>
public sealed class LoadedCustomCampaign
{
    public LoadedCustomCampaign(
        CustomCampaignInfo info,
        CampaignCatalog baseCatalog,
        CampaignCatalog catalog,
        IReadOnlyDictionary<string, MatchScenario> scenarios,
        CampaignLocalization localization,
        IReadOnlyList<CustomCodexEntry> codexEntries,
        IReadOnlyDictionary<string, byte[]> portraits)
    {
        Info = info;
        BaseCatalog = baseCatalog;
        Catalog = catalog;
        Scenarios = scenarios;
        Localization = localization;
        CodexEntries = codexEntries;
        Portraits = portraits;
    }

    public CustomCampaignInfo Info { get; }
    public string Id => Info.Id;
    public string Directory => Info.Directory;
    public CampaignCatalog BaseCatalog { get; }
    public CampaignCatalog Catalog { get; }
    public IReadOnlyDictionary<string, MatchScenario> Scenarios { get; }
    public CampaignLocalization Localization { get; }
    public IReadOnlyList<CustomCodexEntry> CodexEntries { get; }
    public IReadOnlyDictionary<string, byte[]> Portraits { get; }

    public MatchScenario GetScenario(string scenarioId)
    {
        if (Scenarios.TryGetValue(scenarioId, out var scenario))
        {
            return scenario;
        }

        throw new KeyNotFoundException($"Custom campaign '{Id}' does not contain map '{scenarioId}'.");
    }

    public MatchScenario GetScenarioForMission(CampaignMissionDefinition mission) =>
        GetScenario(mission.ScenarioId);
}

public sealed record CampaignPackImportOutcome(
    bool Ok,
    CampaignPackValidationReport Validation,
    CustomCampaignInfo? Campaign,
    IReadOnlyList<MapValidationIssue> MapIssues,
    string? Error);

/// <summary>
/// The Margin Workshop runtime: strict `.vccamp` import/unpack, discovery of
/// installed packs under a campaigns root, isolated progress paths and custom
/// catalog/scenario/codex/localization loading.
/// </summary>
public static class CampaignWorkshop
{
    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ProgressFileName(string campaignId) =>
        $"campaign_progress_{SanitizeId(campaignId)}.json";

    public static string IsolatedProgressPath(string progressDirectory, string campaignId) =>
        Path.Combine(progressDirectory, ProgressFileName(campaignId));

    public static string SanitizeId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "custom_campaign";
        }

        var builder = new System.Text.StringBuilder(raw.Length);
        foreach (var ch in raw.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
            }
            else if (ch is '-' or '_' or '.')
            {
                builder.Append(ch);
            }
            else if (ch is ' ' or '/' or '\\')
            {
                if (builder.Length == 0 || builder[^1] != '_')
                {
                    builder.Append('_');
                }
            }
        }

        var result = builder.ToString().Trim('.', '_');
        return result.Length == 0 ? "custom_campaign" : result;
    }

    public static string DeriveCampaignId(CampaignManifestDefinition? manifest, string? fallbackName = null)
    {
        if (!string.IsNullOrWhiteSpace(manifest?.Id))
        {
            return SanitizeId(manifest!.Id);
        }

        if (!string.IsNullOrWhiteSpace(manifest?.Title))
        {
            return SanitizeId(manifest!.Title);
        }

        if (manifest?.Missions is { Count: > 0 } && !string.IsNullOrWhiteSpace(manifest.Missions[0].Id))
        {
            var firstId = manifest.Missions[0].Id;
            var dot = firstId.IndexOf('.');
            return SanitizeId(dot > 0 ? firstId[..dot] : firstId);
        }

        return SanitizeId(fallbackName ?? "custom_campaign");
    }

    public static CampaignPackImportOutcome TryImport(
        string packPath,
        string installRoot,
        string dataRoot,
        MatchCatalog catalog,
        MovementTable table,
        string? locale = null)
    {
        var validation = CampaignPackArchive.Validate(packPath);
        if (!validation.Ok)
        {
            return new CampaignPackImportOutcome(false, validation, null, Array.Empty<MapValidationIssue>(), validation.FirstError);
        }

        CampaignPack pack;
        try
        {
            pack = CampaignPackArchive.Read(packPath, locale);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or FormatException)
        {
            return new CampaignPackImportOutcome(false, validation, null, Array.Empty<MapValidationIssue>(), exception.Message);
        }

        var mapIssues = new List<MapValidationIssue>();
        foreach (var pair in pack.Maps.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            MapDocument document;
            try
            {
                document = MapDocument.FromJson(pair.Value, dataRoot, Path.GetFileName(pair.Key));
            }
            catch (Exception exception)
            {
                mapIssues.Add(new MapValidationIssue(
                    MapValidationSeverity.Error,
                    "map-load",
                    $"Map '{pair.Key}' could not be loaded: {exception.Message}"));
                continue;
            }

            var report = MapValidator.Validate(document, catalog, table);
            mapIssues.AddRange(report.Issues.Where(issue => issue.Severity == MapValidationSeverity.Error));
        }

        if (mapIssues.Count > 0)
        {
            return new CampaignPackImportOutcome(
                false,
                validation,
                null,
                mapIssues,
                $"Campaign pack contains {mapIssues.Count} map validation error(s).");
        }

        var campaignId = DeriveCampaignId(pack.Manifest, Path.GetFileNameWithoutExtension(packPath));
        var targetDirectory = Path.Combine(installRoot, campaignId);
        try
        {
            Directory.CreateDirectory(installRoot);
            if (Directory.Exists(targetDirectory))
            {
                Directory.Delete(targetDirectory, recursive: true);
            }

            Directory.CreateDirectory(targetDirectory);
            foreach (var pair in pack.Files.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                var relative = pair.Key.Replace('/', Path.DirectorySeparatorChar);
                var destination = Path.GetFullPath(Path.Combine(targetDirectory, relative));
                var rootFull = Path.GetFullPath(targetDirectory);
                if (!destination.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                    !string.Equals(destination, rootFull, StringComparison.Ordinal))
                {
                    return new CampaignPackImportOutcome(
                        false,
                        validation,
                        null,
                        Array.Empty<MapValidationIssue>(),
                        $"Refusing to extract unsafe path '{pair.Key}'.");
                }

                var destinationDirectory = Path.GetDirectoryName(destination);
                if (!string.IsNullOrEmpty(destinationDirectory))
                {
                    Directory.CreateDirectory(destinationDirectory);
                }

                File.WriteAllBytes(destination, pair.Value);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new CampaignPackImportOutcome(false, validation, null, Array.Empty<MapValidationIssue>(), exception.Message);
        }

        var info = TryReadInfo(targetDirectory);
        if (info is null)
        {
            return new CampaignPackImportOutcome(
                false,
                validation,
                null,
                Array.Empty<MapValidationIssue>(),
                "Imported campaign manifest could not be read.");
        }

        return new CampaignPackImportOutcome(true, validation, info, Array.Empty<MapValidationIssue>(), null);
    }

    public static CustomCampaignInfo Import(
        string packPath,
        string installRoot,
        string dataRoot,
        MatchCatalog catalog,
        MovementTable table,
        string? locale = null)
    {
        var outcome = TryImport(packPath, installRoot, dataRoot, catalog, table, locale);
        if (!outcome.Ok || outcome.Campaign is null)
        {
            var detail = outcome.Error ??
                         string.Join("; ", outcome.MapIssues.Select(issue => $"{issue.Code}: {issue.Message}")) ??
                         "unknown error";
            throw new InvalidDataException($"Campaign pack import failed: {detail}");
        }

        return outcome.Campaign;
    }

    public static IReadOnlyList<CustomCampaignInfo> Discover(string installRoot)
    {
        if (string.IsNullOrWhiteSpace(installRoot) || !Directory.Exists(installRoot))
        {
            return Array.Empty<CustomCampaignInfo>();
        }

        var result = new List<CustomCampaignInfo>();
        foreach (var directory in Directory.GetDirectories(installRoot).OrderBy(path => path, StringComparer.Ordinal))
        {
            var info = TryReadInfo(directory);
            if (info is not null)
            {
                result.Add(info);
            }
        }

        return result.OrderBy(info => info.Title, StringComparer.Ordinal)
            .ThenBy(info => info.Id, StringComparer.Ordinal)
            .ToArray();
    }

    public static CustomCampaignInfo? TryReadInfo(string campaignDirectory)
    {
        try
        {
            var manifestPath = Path.Combine(campaignDirectory, "campaign.json");
            if (!File.Exists(manifestPath))
            {
                return null;
            }

            var manifest = JsonSerializer.Deserialize<CampaignManifestDefinition>(
                File.ReadAllText(manifestPath),
                ManifestJsonOptions);
            if (manifest is null)
            {
                return null;
            }

            var mapsDirectory = Path.Combine(campaignDirectory, "maps");
            var mapFiles = Directory.Exists(mapsDirectory)
                ? Directory.GetFiles(mapsDirectory, "*.json")
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .ToArray()
                : Array.Empty<string>();
            if (mapFiles.Length == 0)
            {
                return null;
            }

            var stringsDirectory = Path.Combine(campaignDirectory, "strings");
            var locales = Directory.Exists(stringsDirectory)
                ? Directory.GetFiles(stringsDirectory, "*.json")
                    .Select(path => Path.GetFileNameWithoutExtension(path).ToLowerInvariant())
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(locale => locale, StringComparer.Ordinal)
                    .ToArray()
                : Array.Empty<string>();

            var missionIds = (manifest.Missions ?? Array.Empty<CampaignManifestMission>())
                .Select(mission => mission.Id)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .ToArray();
            var id = DeriveCampaignId(manifest, Path.GetFileName(campaignDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
            return new CustomCampaignInfo(
                id,
                string.IsNullOrWhiteSpace(manifest.Title) ? id : manifest.Title,
                manifest.Author ?? string.Empty,
                string.IsNullOrWhiteSpace(manifest.Version) ? "1.0.0" : manifest.Version,
                manifest.Description,
                manifest.CoverArtId,
                campaignDirectory,
                locales,
                mapFiles.Length,
                missionIds.Length > 0 ? missionIds.Length : mapFiles.Length,
                missionIds,
                manifest);
        }
        catch
        {
            return null;
        }
    }

    public static LoadedCustomCampaign Load(
        string campaignDirectory,
        MatchCatalog catalog,
        string? locale = null,
        string? dataRoot = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(campaignDirectory);
        ArgumentNullException.ThrowIfNull(catalog);

        var info = TryReadInfo(campaignDirectory) ??
                   throw new InvalidDataException($"Campaign directory '{campaignDirectory}' is not a valid campaign pack.");
        var manifestPath = Path.Combine(campaignDirectory, "campaign.json");
        var manifestRaw = File.ReadAllText(manifestPath);
        var conversations = ParseConversations(manifestRaw);

        var scenarios = new Dictionary<string, MatchScenario>(StringComparer.Ordinal);
        var mapsDirectory = Path.Combine(campaignDirectory, "maps");
        var root = string.IsNullOrWhiteSpace(dataRoot) ? campaignDirectory : dataRoot!;
        foreach (var file in Directory.GetFiles(mapsDirectory, "*.json").OrderBy(path => path, StringComparer.Ordinal))
        {
            var scenario = MatchScenario.LoadFromFile(file, root);
            scenarios[scenario.Id] = scenario;
        }

        var baseCatalog = BuildCatalog(
            info,
            manifestRaw,
            conversations,
            scenarios,
            catalog);
        var localization = CampaignLocalization.LoadFromDirectory(campaignDirectory, locale);
        var localizedCatalog = localization.LocalizeCatalog(baseCatalog);
        var codexEntries = LoadCodexEntries(campaignDirectory);
        var portraits = LoadPortraits(campaignDirectory);
        return new LoadedCustomCampaign(
            info,
            baseCatalog,
            localizedCatalog,
            scenarios,
            localization,
            codexEntries,
            portraits);
    }

    private static IReadOnlyList<CampaignIntermissionConversation> ParseConversations(string manifestRaw)
    {
        try
        {
            using var document = JsonDocument.Parse(manifestRaw, new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
            return CampaignCatalog.ParseIntermissionConversations(document.RootElement);
        }
        catch
        {
            return Array.Empty<CampaignIntermissionConversation>();
        }
    }

    private static CampaignCatalog BuildCatalog(
        CustomCampaignInfo info,
        string manifestRaw,
        IReadOnlyList<CampaignIntermissionConversation> conversations,
        IReadOnlyDictionary<string, MatchScenario> scenarios,
        MatchCatalog matchCatalog)
    {
        var manifest = info.Manifest;
        var manifestMissions = manifest.Missions ?? Array.Empty<CampaignManifestMission>();
        var missions = new List<CampaignMissionDefinition>();
        if (manifestMissions.Count > 0)
        {
            foreach (var manifestMission in manifestMissions)
            {
                var scenario = FindScenario(scenarios, manifestMission.MapId) ??
                               FindScenario(scenarios, manifestMission.Id);
                if (scenario is null)
                {
                    throw new InvalidDataException(
                        $"Campaign mission '{manifestMission.Id}' references missing map '{manifestMission.MapId}'.");
                }

                missions.Add(BuildMissionDefinition(manifestMission, scenario, matchCatalog));
            }
        }
        else
        {
            foreach (var scenario in scenarios.Values.OrderBy(scenario => scenario.Id, StringComparer.Ordinal))
            {
                var story = scenario.Story;
                var race = story?.Race ?? "earthans";
                var group = string.IsNullOrWhiteSpace(story?.CampaignGroup) ? "custom" : story!.CampaignGroup;
                var mission = new CampaignManifestMission(
                    story?.MissionId ?? scenario.Id,
                    scenario.Id,
                    group,
                    story?.Act ?? string.Empty,
                    story?.Order ?? 0,
                    race,
                    story?.RequiresMissions);
                missions.Add(BuildMissionDefinition(mission, scenario, matchCatalog));
            }
        }

        return CampaignCatalog.Create(
            missions.ToArray(),
            manifest.SchemaVersion,
            manifest.Title ?? info.Title,
            manifest.Author ?? info.Author,
            manifest.Version ?? info.Version,
            manifest.Description ?? info.Description,
            manifest.CoverArtId ?? info.CoverArtId,
            manifest.HingeEvents,
            manifest.Difficulties,
            manifest.Doctrines,
            manifest.Intermissions,
            manifest.Trials,
            conversations);
    }

    private static MatchScenario? FindScenario(IReadOnlyDictionary<string, MatchScenario> scenarios, string? mapId)
    {
        if (string.IsNullOrWhiteSpace(mapId))
        {
            return null;
        }

        var wanted = mapId.Trim();
        if (scenarios.TryGetValue(wanted, out var direct))
        {
            return direct;
        }

        var normalized = wanted
            .Replace(".vcmap.json", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(".json", string.Empty, StringComparison.OrdinalIgnoreCase);
        foreach (var pair in scenarios)
        {
            if (string.Equals(pair.Key, wanted, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pair.Key, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return pair.Value;
            }
        }

        return null;
    }

    private static CampaignMissionDefinition BuildMissionDefinition(
        CampaignManifestMission manifestMission,
        MatchScenario scenario,
        MatchCatalog matchCatalog)
    {
        var story = scenario.Story;
        var race = !string.IsNullOrWhiteSpace(manifestMission.Race)
            ? manifestMission.Race
            : story?.Race ?? "earthans";
        if (!matchCatalog.Races.ContainsKey(race))
        {
            race = matchCatalog.Races.Keys.OrderBy(id => id, StringComparer.Ordinal).First();
        }

        var enemyRace = !string.IsNullOrWhiteSpace(story?.EnemyRace)
            ? story!.EnemyRace
            : (race == "choir" ? "earthans" : "choir");
        if (!matchCatalog.Races.ContainsKey(enemyRace))
        {
            enemyRace = race;
        }

        var objectives = scenario.Objectives
            .Select(ToCampaignObjective)
            .ToArray();
        var outcomes = (story?.OutcomeList ?? Array.Empty<StoryOutcomeDefinition>())
            .Select(outcome => new CampaignOutcomeDefinition(
                outcome.Id,
                outcome.Name,
                outcome.Description,
                outcome.RequirementIds,
                outcome.NextMissionId,
                outcome.GrantLedgerFlags))
            .ToArray();
        var dialogue = new List<CampaignDialogueLine>();
        foreach (var sequence in scenario.StorySequences)
        {
            foreach (var step in sequence.StepList)
            {
                if (step.Kind == StorySequenceStepKind.Dialogue &&
                    !string.IsNullOrWhiteSpace(step.Speaker) &&
                    !string.IsNullOrWhiteSpace(step.Text))
                {
                    dialogue.Add(new CampaignDialogueLine(step.AtTick, step.Speaker!, step.Text!));
                }
            }
        }

        var aiDifficulty = story?.AiDifficulty is "easy" or "normal" or "hard"
            ? story.AiDifficulty
            : "easy";
        return new CampaignMissionDefinition(
            manifestMission.Id,
            race,
            string.IsNullOrWhiteSpace(story?.Title) ? manifestMission.Id : story!.Title,
            scenario.Id,
            enemyRace,
            Math.Max(1, story?.EnemyAiCount ?? 1),
            aiDifficulty,
            story?.Briefing ?? string.Empty,
            objectives,
            dialogue.OrderBy(line => line.Tick).ToArray(),
            story?.StartingResources?.Loam,
            story?.StartingResources?.Lumen,
            story?.StartingForces?.Player,
            story?.StartingForces?.Enemy,
            null,
            story?.FailOnHeadquartersLoss ?? false,
            string.IsNullOrWhiteSpace(manifestMission.Group) ? race : manifestMission.Group,
            manifestMission.RequiresMissions ??
            (story?.RequiresMissions is { Count: > 0 } ? story.RequiresMissions : null),
            outcomes.Length > 0 ? outcomes : null,
            AllyRaceId: story?.AllyRace,
            EnemyRace2: story?.EnemyRace2,
            AllyStartingLoam: story?.StartingResources?.AllyLoam,
            AllyStartingLumen: story?.StartingResources?.AllyLumen,
            AllyStartingUnits: story?.StartingForces?.Ally,
            Enemy2StartingUnits: story?.StartingForces?.Enemy2,
            AllowRaceChoice: story?.AllowRaceChoice ?? false,
            ActLabel: string.IsNullOrWhiteSpace(manifestMission.Act) ? story?.Act : manifestMission.Act,
            StoryRecap: story?.StoryRecap,
            LevelKind: story?.LevelKind,
            HingeEventId: story?.HingeEventId,
            AlliedAi: story?.AlliedAi,
            DifficultyScaling: story?.DifficultyScaling,
            ParTicks: story?.ParTicks ?? story?.Mastery?.ParTicks,
            Order: manifestMission.Order != 0 ? manifestMission.Order : story?.Order);
    }

    private static CampaignObjectiveDefinition ToCampaignObjective(StoryObjectiveDefinition objective)
    {
        var kind = Enum.TryParse<CampaignObjectiveKind>(objective.Kind.ToString(), out var parsed)
            ? parsed
            : CampaignObjectiveKind.KillEnemyUnits;
        return new CampaignObjectiveDefinition(
            objective.Id,
            objective.Description,
            kind,
            objective.TargetTicks,
            objective.Primary,
            objective.TargetCount,
            objective.UnitTypeId,
            objective.RegionCenter,
            objective.RegionRadius,
            objective.FailOnLoss,
            objective.RequirementIds.FirstOrDefault(),
            objective.RequireBothPlayers,
            objective.AssignedPlayerSlot,
            objective.TargetTag,
            objective.AreaId,
            objective.VariableName,
            objective.CounterLabel,
            objective.BuildingTypeId,
            objective.UpgradeId);
    }

    public static IReadOnlyList<CustomCodexEntry> LoadCodexEntries(string campaignDirectory)
    {
        var codexDirectory = Path.Combine(campaignDirectory, "codex");
        if (!Directory.Exists(codexDirectory))
        {
            return Array.Empty<CustomCodexEntry>();
        }

        var entries = new List<CustomCodexEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(codexDirectory, "*.json").OrderBy(path => path, StringComparer.Ordinal))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions
                {
                    CommentHandling = JsonCommentHandling.Skip,
                    AllowTrailingCommas = true
                });
                var root = document.RootElement;
                IEnumerable<JsonElement> elements;
                if (root.ValueKind == JsonValueKind.Array)
                {
                    elements = root.EnumerateArray().ToArray();
                }
                else if (root.ValueKind == JsonValueKind.Object &&
                         root.TryGetProperty("entries", out var list) &&
                         list.ValueKind == JsonValueKind.Array)
                {
                    elements = list.EnumerateArray().ToArray();
                }
                else if (root.ValueKind == JsonValueKind.Object)
                {
                    elements = new[] { root };
                }
                else
                {
                    continue;
                }

                var index = 0;
                foreach (var element in elements)
                {
                    if (element.ValueKind != JsonValueKind.Object)
                    {
                        index++;
                        continue;
                    }

                    var id = ReadString(element, "id") ??
                             $"{Path.GetFileNameWithoutExtension(file)}_{index + 1:00}";
                    var title = ReadString(element, "title") ??
                                ReadString(element, "name") ??
                                id;
                    var kind = ReadString(element, "kind") ?? "lore";
                    var body = ReadString(element, "body") ??
                               ReadString(element, "text") ??
                               ReadString(element, "lore") ??
                               ReadString(element, "description") ??
                               string.Empty;
                    var raceId = ReadString(element, "raceId") ?? ReadString(element, "race");
                    var portraitId = ReadString(element, "portraitId") ?? ReadString(element, "portrait");
                    if (seen.Add(id))
                    {
                        entries.Add(new CustomCodexEntry(id, title, kind, body, raceId, portraitId));
                    }

                    index++;
                }
            }
            catch
            {
                // Malformed custom codex files are ignored by the browser; import validation covers JSON syntax.
            }
        }

        return entries.OrderBy(entry => entry.Id, StringComparer.Ordinal).ToArray();
    }

    public static IReadOnlyDictionary<string, byte[]> LoadPortraits(string campaignDirectory)
    {
        var portraitsDirectory = Path.Combine(campaignDirectory, "portraits");
        if (!Directory.Exists(portraitsDirectory))
        {
            return new Dictionary<string, byte[]>(StringComparer.Ordinal);
        }

        var result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.GetFiles(portraitsDirectory, "*.png").OrderBy(path => path, StringComparer.Ordinal))
        {
            result[Path.GetFileNameWithoutExtension(file)] = File.ReadAllBytes(file);
        }

        return result;
    }

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) &&
        value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()
            : null;
}
