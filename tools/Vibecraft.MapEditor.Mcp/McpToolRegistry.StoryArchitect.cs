using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vibecraft.Sim;
using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.MapEditor.Mcp;

public sealed partial class McpToolRegistry
{
    private sealed record CampaignAuditIssue(
        string Severity,
        string Code,
        string Message,
        string? MapId = null,
        string? EntityId = null);

    private sealed class CampaignAuditResult
    {
        public CampaignManifestDefinition? Manifest { get; set; }

        public int MissionCount { get; set; }

        public int MapCount { get; set; }

        public List<CampaignAuditIssue> Issues { get; } = new();

        public List<Dictionary<string, object?>> Maps { get; } = new();

        public List<Dictionary<string, object?>> RosterReveal { get; } = new();

        public List<Dictionary<string, object?>> HingeEvents { get; } = new();

        public List<Dictionary<string, object?>> LedgerFlags { get; } = new();

        public Dictionary<string, object?> Assets { get; set; } = new();

        public Dictionary<string, object?> Coordinates { get; set; } = new();

        public int ErrorCount => Issues.Count(issue => issue.Severity == "error");

        public int WarningCount => Issues.Count(issue => issue.Severity == "warning");
    }

    private sealed record ResolvedMissionMap(
        CampaignManifestMission Mission,
        MapDocument? Document,
        string? Json,
        string? Path,
        string? Error);

    private sealed class AssetIndex
    {
        public HashSet<string> Portraits { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Flipbooks { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Audio { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    // ---------------------------------------------------------------------
    // Campaign map resolution & audit helpers
    // ---------------------------------------------------------------------

    private List<ResolvedMissionMap> ResolveCampaignMissions(
        CampaignManifestDefinition manifest,
        string? manifestPath,
        ToolArgs args,
        out CampaignPack? pack,
        out List<string> issues)
    {
        issues = new List<string>();
        pack = null;
        var packMapByKey = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(manifestPath) &&
            manifestPath!.EndsWith(".vccamp", StringComparison.OrdinalIgnoreCase))
        {
            var resolvedPack = ResolveExistingPath(manifestPath);
            pack = CampaignPackArchive.Read(resolvedPack);
            foreach (var pair in pack.Maps)
            {
                packMapByKey[pair.Key] = pair.Value;
            }
        }

        var explicitMapPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (args.GetRaw("mapPaths") is JsonElement mapPathsElement &&
            mapPathsElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in mapPathsElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                {
                    explicitMapPaths[property.Name] = property.Value.GetString() ?? string.Empty;
                }
                else if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    var entryArgs = new ToolArgs(property.Value);
                    explicitMapPaths[property.Name] = entryArgs.GetString("json")
                        ?? entryArgs.GetString("path") ?? string.Empty;
                }
            }
        }

        var mapsDir = args.GetString("mapsDir");
        if (string.IsNullOrWhiteSpace(mapsDir) &&
            !string.IsNullOrWhiteSpace(manifestPath) &&
            !manifestPath!.EndsWith(".vccamp", StringComparison.OrdinalIgnoreCase))
        {
            var resolvedManifest = ResolveExistingPath(manifestPath);
            mapsDir = Path.GetDirectoryName(resolvedManifest);
        }

        var catalogEntries = MapCatalogDiscovery.Discover(_dataRoot, _customMapsDir);
        var results = new List<ResolvedMissionMap>();
        if (manifest.Missions is null)
        {
            return results;
        }

        foreach (var mission in manifest.Missions)
        {
            var candidates = new[] { mission.MapId, mission.Id }
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            string? json = null;
            string? sourcePath = null;
            string? error = null;

            // Explicit map paths win.
            foreach (var candidate in candidates)
            {
                if (explicitMapPaths.TryGetValue(candidate, out var explicitValue) &&
                    !string.IsNullOrWhiteSpace(explicitValue))
                {
                    if (explicitValue.TrimStart().StartsWith("{", StringComparison.Ordinal))
                    {
                        json = explicitValue;
                    }
                    else
                    {
                        var resolved = ResolveExistingPath(explicitValue);
                        if (File.Exists(resolved))
                        {
                            json = File.ReadAllText(resolved);
                            sourcePath = resolved;
                        }
                        else
                        {
                            error = $"Map file '{resolved}' does not exist.";
                        }
                    }

                    if (json is not null)
                    {
                        break;
                    }
                }
            }

            // Loaded pack maps.
            if (json is null && packMapByKey.Count > 0)
            {
                foreach (var candidate in candidates)
                {
                    foreach (var pair in packMapByKey.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                    {
                        var fileName = System.IO.Path.GetFileName(pair.Key);
                        if (string.Equals(fileName, candidate, StringComparison.OrdinalIgnoreCase) ||
                            fileName.StartsWith(candidate + ".", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(fileName.Replace(".vcmap.json", string.Empty, StringComparison.OrdinalIgnoreCase),
                                candidate, StringComparison.OrdinalIgnoreCase))
                        {
                            json = pair.Value;
                            sourcePath = pair.Key;
                            break;
                        }
                    }

                    if (json is not null)
                    {
                        break;
                    }
                }
            }

            // Current editor session document.
            if (json is null)
            {
                var current = _session.Document;
                var currentStoryId = current.Story?.MissionId;
                if (candidates.Any(candidate =>
                        string.Equals(current.Id, candidate, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(currentStoryId, candidate, StringComparison.OrdinalIgnoreCase)) ||
                    (currentStoryId is not null &&
                     string.Equals(currentStoryId, mission.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    json = current.ToJson();
                    sourcePath = _session.SourcePath;
                }
            }

            // Built-in / discovered catalog maps.
            if (json is null)
            {
                foreach (var candidate in candidates)
                {
                    var entry = catalogEntries.FirstOrDefault(candidateEntry =>
                        string.Equals(candidateEntry.Id, candidate, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(System.IO.Path.GetFileNameWithoutExtension(candidateEntry.FilePath),
                            candidate, StringComparison.OrdinalIgnoreCase));
                    if (entry is not null && File.Exists(entry.FilePath))
                    {
                        json = File.ReadAllText(entry.FilePath);
                        sourcePath = entry.FilePath;
                        break;
                    }
                }
            }

            // Direct file lookups.
            if (json is null)
            {
                var directories = new List<string>();
                if (!string.IsNullOrWhiteSpace(mapsDir))
                {
                    directories.Add(mapsDir!);
                }

                directories.Add(_customMapsDir);
                directories.Add(System.IO.Path.Combine(_dataRoot, "maps", "custom"));
                directories.Add(System.IO.Path.Combine(_dataRoot, "match", "scenarios"));
                foreach (var directory in directories.Where(Directory.Exists))
                {
                    foreach (var candidate in candidates)
                    {
                        foreach (var fileName in new[]
                                 {
                                     candidate + ".vcmap.json",
                                     candidate + ".json"
                                 })
                        {
                            var path = System.IO.Path.Combine(directory, fileName);
                            if (File.Exists(path))
                            {
                                json = File.ReadAllText(path);
                                sourcePath = path;
                                break;
                            }
                        }

                        if (json is not null)
                        {
                            break;
                        }
                    }

                    if (json is not null)
                    {
                        break;
                    }
                }
            }

            MapDocument? document = null;
            if (json is not null)
            {
                try
                {
                    document = MapDocument.FromJson(json, _dataRoot, sourcePath);
                }
                catch (Exception exception) when (exception is FormatException or InvalidOperationException
                                                      or ArgumentException or JsonException)
                {
                    error = exception.Message;
                }
            }

            if (document is null && error is null)
            {
                error = $"Could not resolve a map for mission '{mission.Id}' (mapId '{mission.MapId}').";
            }

            if (error is not null)
            {
                issues.Add(error);
            }

            results.Add(new ResolvedMissionMap(mission, document, json, sourcePath, error));
        }

        return results;
    }

    private Dictionary<string, string> ResolveCampaignMapJsonMap(
        CampaignManifestDefinition manifest,
        ToolArgs args)
    {
        var resolved = ResolveCampaignMissions(manifest, null, args, out _, out _);
        var maps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in resolved)
        {
            if (entry.Json is null)
            {
                continue;
            }

            var keyId = !string.IsNullOrWhiteSpace(entry.Document?.Id)
                ? entry.Document!.Id
                : entry.Mission.MapId;
            maps[$"maps/{SanitizePackId(keyId)}.vcmap.json"] = entry.Json;
        }

        return maps;
    }

    private CampaignAuditResult BuildCampaignAudit(
        CampaignManifestDefinition? manifest,
        string? manifestPath,
        ToolArgs args)
    {
        var audit = new CampaignAuditResult { Manifest = manifest };
        if (manifest is null)
        {
            audit.Issues.Add(new CampaignAuditIssue("error", "manifest-missing", "No campaign manifest is loaded or provided."));
            return audit;
        }

        var missions = manifest.Missions?.ToArray() ?? Array.Empty<CampaignManifestMission>();
        audit.MissionCount = missions.Length;
        if (missions.Length == 0)
        {
            audit.Issues.Add(new CampaignAuditIssue(
                "error",
                "manifest-missions-empty",
                "Campaign manifest declares no missions."));
        }

        var resolved = ResolveCampaignMissions(manifest, manifestPath, args, out var pack, out _);
        var resolvedByMission = resolved
            .GroupBy(entry => entry.Mission.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        audit.MapCount = resolved.Count(entry => entry.Document is not null);

        foreach (var entry in resolved)
        {
            audit.Maps.Add(new Dictionary<string, object?>
            {
                ["missionId"] = entry.Mission.Id,
                ["mapId"] = entry.Mission.MapId,
                ["resolved"] = entry.Document is not null,
                ["mapDocumentId"] = entry.Document?.Id,
                ["path"] = entry.Path,
                ["error"] = entry.Error
            });
            if (entry.Document is null)
            {
                audit.Issues.Add(new CampaignAuditIssue(
                    "error",
                    "map-missing",
                    entry.Error ?? $"Map for mission '{entry.Mission.Id}' could not be resolved.",
                    entry.Mission.MapId,
                    entry.Mission.Id));
            }
        }

        // Duplicate mission ids and maps.
        foreach (var group in missions.GroupBy(mission => mission.Id, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            audit.Issues.Add(new CampaignAuditIssue(
                "error",
                "mission-duplicate",
                $"Mission id '{group.Key}' is declared more than once.",
                null,
                group.Key));
        }

        var duplicateMapIds = missions
            .GroupBy(mission => mission.MapId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();
        foreach (var duplicateMapId in duplicateMapIds)
        {
            audit.Issues.Add(new CampaignAuditIssue(
                "warning",
                "duplicate-map-id",
                $"Map id '{duplicateMapId}' is referenced by more than one mission.",
                duplicateMapId));
        }

        var missionById = missions
            .GroupBy(mission => mission.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        // Mission graph: requirements, cycles and outcome edges.
        foreach (var mission in missions)
        {
            if (mission.RequiresMissions is not null)
            {
                foreach (var requiredId in mission.RequiresMissions)
                {
                    if (!missionById.ContainsKey(requiredId))
                    {
                        audit.Issues.Add(new CampaignAuditIssue(
                            "error",
                            "mission-requires-missing",
                            $"Mission '{mission.Id}' requires missing mission '{requiredId}'.",
                            mission.MapId,
                            requiredId));
                    }
                }
            }

            if (mission.RequiresOutcomes is not null)
            {
                foreach (var edge in mission.RequiresOutcomes)
                {
                    if (!missionById.ContainsKey(edge.MissionId))
                    {
                        audit.Issues.Add(new CampaignAuditIssue(
                            "error",
                            "outcome-edge-missing",
                            $"Mission '{mission.Id}' requires outcome '{edge.OutcomeId}' of missing mission '{edge.MissionId}'.",
                            mission.MapId,
                            edge.OutcomeId));
                    }
                }
            }

            var entry = resolvedByMission.GetValueOrDefault(mission.Id);
            if (entry?.Document is not null)
            {
                var story = entry.Document.Story;
                if (story is not null && !string.IsNullOrWhiteSpace(story.MissionId) &&
                    !string.Equals(story.MissionId, mission.Id, StringComparison.Ordinal))
                {
                    audit.Issues.Add(new CampaignAuditIssue(
                        "warning",
                        "story-mission-id-mismatch",
                        $"Map story missionId '{story.MissionId}' differs from manifest mission id '{mission.Id}'.",
                        mission.MapId,
                        mission.Id));
                }

                if (story?.Outcomes is not null && story.Outcomes.Count > 0)
                {
                    if (story.Outcomes.All(outcome => outcome.RequirementIds.Count > 0))
                    {
                        audit.Issues.Add(new CampaignAuditIssue(
                            "error",
                            "outcome-fallback-missing",
                            $"Mission '{mission.Id}' declares outcomes but no fallback outcome without requiresObjectives.",
                            mission.MapId,
                            mission.Id));
                    }

                    var objectiveIds = entry.Document.Objectives
                        .Select(objective => objective.Id)
                        .ToHashSet(StringComparer.Ordinal);
                    foreach (var outcome in story.Outcomes)
                    {
                        foreach (var requiredObjective in outcome.RequirementIds)
                        {
                            if (!objectiveIds.Contains(requiredObjective))
                            {
                                audit.Issues.Add(new CampaignAuditIssue(
                                    "error",
                                    "outcome-objective-missing",
                                    $"Outcome '{outcome.Id}' requires missing objective '{requiredObjective}'.",
                                    mission.MapId,
                                    outcome.Id));
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(outcome.NextMissionId) &&
                            missions.Length > 0 &&
                            !missionById.ContainsKey(outcome.NextMissionId!))
                        {
                            audit.Issues.Add(new CampaignAuditIssue(
                                "error",
                                "outcome-next-mission-missing",
                                $"Outcome '{outcome.Id}' points at missing nextMission '{outcome.NextMissionId}'.",
                                mission.MapId,
                                outcome.Id));
                        }
                    }
                }
            }
        }

        DetectMissionCycles(missions, missionById, audit);

        // Reachability from root missions.
        var outgoing = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var mission in missions)
        {
            outgoing.TryAdd(mission.Id, new HashSet<string>(StringComparer.Ordinal));
        }

        foreach (var mission in missions)
        {
            if (mission.RequiresMissions is not null)
            {
                foreach (var required in mission.RequiresMissions)
                {
                    if (outgoing.TryGetValue(required, out var targets))
                    {
                        targets.Add(mission.Id);
                    }
                }
            }

            if (mission.RequiresOutcomes is not null)
            {
                foreach (var edge in mission.RequiresOutcomes)
                {
                    if (outgoing.TryGetValue(edge.MissionId, out var targets))
                    {
                        targets.Add(mission.Id);
                    }
                }
            }

            var entry = resolvedByMission.GetValueOrDefault(mission.Id);
            if (entry?.Document?.Story?.Outcomes is not null)
            {
                foreach (var outcome in entry.Document.Story.Outcomes)
                {
                    if (!string.IsNullOrWhiteSpace(outcome.NextMissionId) &&
                        outgoing.TryGetValue(mission.Id, out var targets) &&
                        missionById.ContainsKey(outcome.NextMissionId!))
                    {
                        targets.Add(outcome.NextMissionId!);
                    }
                }
            }
        }

        var roots = missions
            .Where(mission => mission.UnlockedByDefault ||
                              ((mission.RequiresMissions is null || mission.RequiresMissions.Count == 0) &&
                               (mission.RequiresOutcomes is null || mission.RequiresOutcomes.Count == 0)))
            .Select(mission => mission.Id)
            .ToList();
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(roots);
        foreach (var root in roots)
        {
            reachable.Add(root);
        }

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!outgoing.TryGetValue(current, out var targets))
            {
                continue;
            }

            foreach (var target in targets)
            {
                if (reachable.Add(target))
                {
                    queue.Enqueue(target);
                }
            }
        }

        foreach (var mission in missions.Where(mission => !reachable.Contains(mission.Id)))
        {
            audit.Issues.Add(new CampaignAuditIssue(
                "warning",
                "mission-unreachable",
                $"Mission '{mission.Id}' is not reachable from any campaign root or outcome edge.",
                mission.MapId,
                mission.Id));
        }

        // Roster reveal order.
        BuildRosterRevealAudit(missions, resolvedByMission, missionById, audit);

        // Hinge events.
        BuildHingeAudit(manifest, missions, missionById, resolvedByMission, audit);

        // Ledger flag producer/consumer coverage.
        BuildLedgerAudit(manifest, missions, resolvedByMission, audit);

        // Asset existence.
        BuildAssetAudit(resolvedByMission, audit);

        // Unique map/region coordinates.
        BuildCoordinateAudit(missions, resolvedByMission, duplicateMapIds, audit);

        if (pack is not null && audit.Maps.Count == 0)
        {
            audit.Issues.Add(new CampaignAuditIssue(
                "warning",
                "pack-empty-maps",
                "Campaign pack contains no maps."));
        }

        return audit;
    }

    private static void DetectMissionCycles(
        IReadOnlyList<CampaignManifestMission> missions,
        IReadOnlyDictionary<string, CampaignManifestMission> missionById,
        CampaignAuditResult audit)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();

        void Visit(string id)
        {
            if (!missionById.TryGetValue(id, out var mission))
            {
                return;
            }

            if (state.TryGetValue(id, out var currentState))
            {
                if (currentState == 1)
                {
                    var start = stack.IndexOf(id);
                    var cycle = stack.Skip(Math.Max(0, start)).Append(id).ToArray();
                    audit.Issues.Add(new CampaignAuditIssue(
                        "error",
                        "mission-cycle",
                        $"Campaign mission graph contains a cycle: {string.Join(" -> ", cycle)}.",
                        mission.MapId,
                        id));
                }

                return;
            }

            state[id] = 1;
            stack.Add(id);
            if (mission.RequiresMissions is not null)
            {
                foreach (var requirement in mission.RequiresMissions)
                {
                    Visit(requirement);
                }
            }

            if (mission.RequiresOutcomes is not null)
            {
                foreach (var edge in mission.RequiresOutcomes)
                {
                    Visit(edge.MissionId);
                }
            }

            stack.RemoveAt(stack.Count - 1);
            state[id] = 2;
        }

        foreach (var mission in missions)
        {
            Visit(mission.Id);
        }
    }

    private void BuildRosterRevealAudit(
        IReadOnlyList<CampaignManifestMission> missions,
        IReadOnlyDictionary<string, ResolvedMissionMap> resolvedByMission,
        IReadOnlyDictionary<string, CampaignManifestMission> missionById,
        CampaignAuditResult audit)
    {
        var missionOrderIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < missions.Count; i++)
        {
            missionOrderIndex[missions[i].Id] = i;
        }

        var seenByRace = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var lastMissionByRace = new Dictionary<string, CampaignManifestMission>(StringComparer.OrdinalIgnoreCase);
        var orderedMissions = missions
            .OrderBy(mission => mission.Race, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mission => mission.Order)
            .ThenBy(mission => missionOrderIndex[mission.Id])
            .ToArray();

        foreach (var mission in orderedMissions)
        {
            lastMissionByRace[mission.Race] = mission;
            var entry = resolvedByMission.GetValueOrDefault(mission.Id);
            if (entry?.Document is null)
            {
                continue;
            }

            // Requirement ordering check.
            if (mission.RequiresMissions is not null)
            {
                foreach (var requiredId in mission.RequiresMissions)
                {
                    if (!missionById.TryGetValue(requiredId, out var required))
                    {
                        continue;
                    }

                    if (string.Equals(required.Race, mission.Race, StringComparison.OrdinalIgnoreCase) &&
                        (required.Order > mission.Order ||
                         (required.Order == mission.Order &&
                          missionOrderIndex[required.Id] >= missionOrderIndex[mission.Id])))
                    {
                        audit.Issues.Add(new CampaignAuditIssue(
                            "warning",
                            "roster-reveal-order",
                            $"Mission '{mission.Id}' (order {mission.Order}) requires later mission '{required.Id}' (order {required.Order}).",
                            mission.MapId,
                            mission.Id));
                    }
                }
            }

            var raceKey = string.IsNullOrWhiteSpace(mission.Race)
                ? (entry.Document.Story?.Race ?? "unknown")
                : mission.Race;
            if (!seenByRace.TryGetValue(raceKey, out var seen))
            {
                seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                seenByRace[raceKey] = seen;
            }

            foreach (var slot in entry.Document.PlayerSlots)
            {
                if (slot.Roster is null)
                {
                    continue;
                }

                void CheckCategory(string kind, IReadOnlyList<string>? ids, Func<string, bool> exists)
                {
                    if (ids is null)
                    {
                        return;
                    }

                    foreach (var id in ids)
                    {
                        if (!exists(id))
                        {
                            audit.Issues.Add(new CampaignAuditIssue(
                                "error",
                                "roster-unknown-id",
                                $"Mission '{mission.Id}' roster references unknown {kind} id '{id}'.",
                                mission.MapId,
                                id));
                            continue;
                        }

                        var key = kind + ":" + id;
                        if (seen.Add(key))
                        {
                            audit.RosterReveal.Add(new Dictionary<string, object?>
                            {
                                ["race"] = raceKey,
                                ["kind"] = kind,
                                ["id"] = id,
                                ["missionId"] = mission.Id,
                                ["order"] = mission.Order,
                                ["mapId"] = mission.MapId
                            });
                        }
                    }
                }

                CheckCategory("units", slot.Roster.Units, id => _catalog.Units.ContainsKey(id));
                CheckCategory("buildings", slot.Roster.Buildings, id => _catalog.Buildings.ContainsKey(id));
                CheckCategory("upgrades", slot.Roster.Upgrades, id => _catalog.Upgrades.ContainsKey(id));
                CheckCategory("addons", slot.Roster.Addons, id => _catalog.Addons.ContainsKey(id));
            }
        }

        // Final mission completeness for race arcs ending in .06 / finale maps.
        foreach (var pair in lastMissionByRace)
        {
            var lastMission = pair.Value;
            if (!(lastMission.Id.EndsWith(".06", StringComparison.OrdinalIgnoreCase) ||
                  lastMission.Id.StartsWith("finale.", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var lastEntry = resolvedByMission.GetValueOrDefault(lastMission.Id);
            if (lastEntry?.Document is null)
            {
                continue;
            }

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in lastEntry.Document.PlayerSlots.Where(slot => slot.Roster is not null))
            {
                foreach (var id in slot.Roster!.Units ?? Array.Empty<string>()) allowed.Add("units:" + id);
                foreach (var id in slot.Roster.Buildings ?? Array.Empty<string>()) allowed.Add("buildings:" + id);
                foreach (var id in slot.Roster.Upgrades ?? Array.Empty<string>()) allowed.Add("upgrades:" + id);
                foreach (var id in slot.Roster.Addons ?? Array.Empty<string>()) allowed.Add("addons:" + id);
            }

            if (!seenByRace.TryGetValue(pair.Key, out var raceSeen))
            {
                continue;
            }

            foreach (var id in raceSeen.Where(id => !allowed.Contains(id)).OrderBy(value => value, StringComparer.Ordinal))
            {
                audit.Issues.Add(new CampaignAuditIssue(
                    "warning",
                    "roster-final-incomplete",
                    $"Final mission '{lastMission.Id}' does not allow '{id}', which was revealed earlier in race '{pair.Key}'.",
                    lastMission.MapId,
                    id));
            }
        }
    }

    private void BuildHingeAudit(
        CampaignManifestDefinition manifest,
        IReadOnlyList<CampaignManifestMission> missions,
        IReadOnlyDictionary<string, CampaignManifestMission> missionById,
        IReadOnlyDictionary<string, ResolvedMissionMap> resolvedByMission,
        CampaignAuditResult audit)
    {
        var declaredIds = new HashSet<string>(StringComparer.Ordinal);
        if (manifest.HingeEvents is not null)
        {
            foreach (var hinge in manifest.HingeEvents)
            {
                declaredIds.Add(hinge.Id);
                var anchors = hinge.SharedAnchors?.ToArray() ?? Array.Empty<string>();
                var perspectivesReport = new List<Dictionary<string, object?>>();
                var allOk = true;
                if (hinge.Perspectives is null || hinge.Perspectives.Count == 0)
                {
                    allOk = false;
                    audit.Issues.Add(new CampaignAuditIssue(
                        "warning",
                        "hinge-no-perspectives",
                        $"Hinge event '{hinge.Id}' declares no perspectives.",
                        null,
                        hinge.Id));
                }
                else
                {
                    foreach (var perspective in hinge.Perspectives)
                    {
                        var missionExists = missionById.TryGetValue(perspective.MissionId, out var mission);
                        if (!missionExists)
                        {
                            allOk = false;
                            audit.Issues.Add(new CampaignAuditIssue(
                                "error",
                                "hinge-perspective-missing",
                                $"Hinge event '{hinge.Id}' references missing mission '{perspective.MissionId}'.",
                                null,
                                perspective.MissionId));
                        }

                        var entry = resolvedByMission.GetValueOrDefault(perspective.MissionId);
                        if (entry?.Document is null)
                        {
                            allOk = false;
                            audit.Issues.Add(new CampaignAuditIssue(
                                "error",
                                "hinge-map-missing",
                                $"Hinge event '{hinge.Id}' perspective mission '{perspective.MissionId}' has no resolved map.",
                                mission?.MapId,
                                perspective.MissionId));
                        }
                        else
                        {
                            var storyHingeId = entry.Document.Story?.HingeEventId;
                            if (!string.Equals(storyHingeId, hinge.Id, StringComparison.Ordinal))
                            {
                                allOk = false;
                                audit.Issues.Add(new CampaignAuditIssue(
                                    "error",
                                    "hinge-mismatch",
                                    $"Mission '{perspective.MissionId}' story hingeEventId '{storyHingeId ?? "(none)"}' does not match hinge event '{hinge.Id}'.",
                                    mission?.MapId ?? entry.Document.Id,
                                    perspective.MissionId));
                            }

                            var foundAnchors = new List<string>();
                            foreach (var anchor in anchors)
                            {
                                var prop = entry.Document.Props.FirstOrDefault(candidate =>
                                    string.Equals(candidate.Tag, anchor, StringComparison.Ordinal) ||
                                    string.Equals(candidate.Id, anchor, StringComparison.Ordinal) ||
                                    string.Equals(candidate.Label, anchor, StringComparison.Ordinal));
                                var area = entry.Document.Areas.FirstOrDefault(candidate =>
                                    string.Equals(candidate.Id, anchor, StringComparison.Ordinal) ||
                                    string.Equals(candidate.Name, anchor, StringComparison.Ordinal));
                                if (prop is null && area is null)
                                {
                                    allOk = false;
                                    audit.Issues.Add(new CampaignAuditIssue(
                                        "warning",
                                        "hinge-landmark-missing",
                                        $"Hinge event '{hinge.Id}' shared anchor '{anchor}' is not present as a prop/area in mission '{perspective.MissionId}'.",
                                        mission?.MapId ?? entry.Document.Id,
                                        anchor));
                                }
                                else
                                {
                                    foundAnchors.Add(anchor);
                                }
                            }

                            perspectivesReport.Add(new Dictionary<string, object?>
                            {
                                ["missionId"] = perspective.MissionId,
                                ["race"] = perspective.Race,
                                ["mapId"] = entry.Document.Id,
                                ["storyHingeEventId"] = storyHingeId,
                                ["anchorsFound"] = foundAnchors.ToArray(),
                                ["anchorsExpected"] = anchors
                            });
                        }
                    }
                }

                audit.HingeEvents.Add(new Dictionary<string, object?>
                {
                    ["id"] = hinge.Id,
                    ["name"] = hinge.Name,
                    ["ok"] = allOk,
                    ["sharedAnchors"] = anchors,
                    ["perspectives"] = perspectivesReport.ToArray()
                });
            }
        }

        foreach (var entry in resolvedByMission.Values)
        {
            var hingeId = entry.Document?.Story?.HingeEventId;
            if (!string.IsNullOrWhiteSpace(hingeId) && !declaredIds.Contains(hingeId!))
            {
                audit.Issues.Add(new CampaignAuditIssue(
                    "warning",
                    "hinge-undeclared",
                    $"Mission '{entry.Mission.Id}' references hingeEventId '{hingeId}' that is not declared in the campaign manifest.",
                    entry.Mission.MapId,
                    entry.Mission.Id));
            }
        }

    }

    private void BuildLedgerAudit(
        CampaignManifestDefinition manifest,
        IReadOnlyList<CampaignManifestMission> missions,
        IReadOnlyDictionary<string, ResolvedMissionMap> resolvedByMission,
        CampaignAuditResult audit)
    {
        var producers = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var consumers = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void AddProducer(string flag, string source)
        {
            if (string.IsNullOrWhiteSpace(flag))
            {
                return;
            }

            if (!producers.TryGetValue(flag, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                producers[flag] = set;
            }

            set.Add(source);
        }

        void AddConsumer(string flag, string source)
        {
            if (string.IsNullOrWhiteSpace(flag))
            {
                return;
            }

            if (!consumers.TryGetValue(flag, out var set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                consumers[flag] = set;
            }

            set.Add(source);
        }

        foreach (var mission in missions)
        {
            var entry = resolvedByMission.GetValueOrDefault(mission.Id);
            if (entry?.Document is null)
            {
                continue;
            }

            var document = entry.Document;
            var source = mission.Id;

            if (document.Story?.Outcomes is not null)
            {
                foreach (var outcome in document.Story.Outcomes)
                {
                    if (outcome.GrantLedgerFlags is null)
                    {
                        continue;
                    }

                    foreach (var flag in outcome.GrantLedgerFlags.Keys)
                    {
                        AddProducer(flag, source + ":outcome:" + outcome.Id);
                    }
                }
            }

            foreach (var sequence in document.StorySequences)
            {
                foreach (var step in sequence.StepList)
                {
                    if (step.Condition is not null && step.Condition.Kind == StoryStepConditionKind.IfCampaignFlag)
                    {
                        AddConsumer(step.Condition.FlagName ?? step.Condition.VariableName ?? string.Empty,
                            source + ":sequence:" + sequence.Id);
                    }

                    if (step.Kind == StorySequenceStepKind.SetCampaignFlag)
                    {
                        AddProducer(step.FlagName ?? string.Empty, source + ":sequence:" + sequence.Id);
                    }

                    if (step.Options is not null)
                    {
                        foreach (var option in step.Options)
                        {
                            if (option.SetCampaignFlag is not null)
                            {
                                AddProducer(option.SetCampaignFlag.FlagName, source + ":choice:" + option.Id);
                            }
                        }
                    }
                }
            }

            foreach (var bark in document.StoryBarks)
            {
                if (bark.Condition is not null && bark.Condition.Kind == StoryStepConditionKind.IfCampaignFlag)
                {
                    AddConsumer(bark.Condition.FlagName ?? bark.Condition.VariableName ?? string.Empty,
                        source + ":bark:" + bark.Id);
                }
            }

            foreach (var trigger in document.Triggers)
            {
                foreach (var condition in trigger.ConditionList)
                {
                    if (condition.Kind == TriggerConditionKind.CampaignFlagCompare)
                    {
                        AddConsumer(condition.VariableName ?? condition.TargetId ?? string.Empty,
                            source + ":trigger:" + trigger.Id);
                    }
                }

                foreach (var task in trigger.TaskList)
                {
                    if (task.Kind == TriggerTaskKind.SetCampaignFlag)
                    {
                        AddProducer(task.VariableName ?? task.TargetId ?? task.Text ?? string.Empty,
                            source + ":trigger:" + trigger.Id);
                    }
                }
            }
        }

        if (manifest.Intermissions is not null)
        {
            foreach (var intermission in manifest.Intermissions)
            {
                if (intermission.Condition is not null &&
                    intermission.Condition.Kind == StoryStepConditionKind.IfCampaignFlag)
                {
                    AddConsumer(intermission.Condition.FlagName ?? intermission.Condition.VariableName ?? string.Empty,
                        "manifest:intermission:" + intermission.Id);
                }
            }
        }

        var allFlags = producers.Keys
            .Concat(consumers.Keys)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(flag => flag, StringComparer.Ordinal)
            .ToArray();
        foreach (var flag in allFlags)
        {
            if (string.IsNullOrWhiteSpace(flag))
            {
                continue;
            }

            var hasProducer = producers.TryGetValue(flag, out var producerSet);
            var hasConsumer = consumers.TryGetValue(flag, out var consumerSet);
            if (hasProducer && !hasConsumer)
            {
                audit.Issues.Add(new CampaignAuditIssue(
                    "warning",
                    "ledger-producer-orphan",
                    $"Ledger flag '{flag}' is written but never read by any map, trigger, sequence or intermission."));
            }

            if (hasConsumer && !hasProducer)
            {
                audit.Issues.Add(new CampaignAuditIssue(
                    "warning",
                    "ledger-consumer-orphan",
                    $"Ledger flag '{flag}' is read but never written by any map, trigger, sequence or intermission."));
            }

            audit.LedgerFlags.Add(new Dictionary<string, object?>
            {
                ["flag"] = flag,
                ["covered"] = hasProducer && hasConsumer,
                ["producers"] = producerSet?.OrderBy(value => value, StringComparer.Ordinal).ToArray()
                    ?? Array.Empty<string>(),
                ["consumers"] = consumerSet?.OrderBy(value => value, StringComparer.Ordinal).ToArray()
                    ?? Array.Empty<string>()
            });
        }
    }

    private void BuildAssetAudit(
        IReadOnlyDictionary<string, ResolvedMissionMap> resolvedByMission,
        CampaignAuditResult audit)
    {
        var index = LoadAssetIndex();
        var missingPortraits = new List<string>();
        var missingFlipbooks = new List<string>();
        var missingAudio = new List<string>();
        var missingPortraitOrFlipbook = new List<string>();
        var checkedCount = 0;

        bool Matches(HashSet<string> set, string? reference)
        {
            if (string.IsNullOrWhiteSpace(reference))
            {
                return true;
            }

            checkedCount++;
            foreach (var variant in AssetVariants(reference!))
            {
                if (set.Contains(variant))
                {
                    return true;
                }
            }

            return false;
        }

        foreach (var entry in resolvedByMission.Values)
        {
            var document = entry.Document;
            if (document is null)
            {
                continue;
            }

            var mapId = document.Id;
            foreach (var member in document.Story?.CastList ?? Array.Empty<CampaignStoryCastMember>())
            {
                if (member.PortraitId is not null && !Matches(index.Portraits, member.PortraitId))
                {
                    missingPortraits.Add($"{mapId}:{member.Id}:{member.PortraitId}");
                    audit.Issues.Add(new CampaignAuditIssue(
                        "error",
                        "asset-portrait-missing",
                        $"Cast member '{member.Id}' portrait '{member.PortraitId}' was not found in data/assets.",
                        mapId,
                        member.Id));
                }

                if (member.FlipbookId is not null && !Matches(index.Flipbooks, member.FlipbookId))
                {
                    missingFlipbooks.Add($"{mapId}:{member.Id}:{member.FlipbookId}");
                    audit.Issues.Add(new CampaignAuditIssue(
                        "error",
                        "asset-flipbook-missing",
                        $"Cast member '{member.Id}' flipbook '{member.FlipbookId}' was not found in data/assets/portraits/videos.",
                        mapId,
                        member.Id));
                }
            }

            void CheckPortraitOrFlipbook(string? reference, string context)
            {
                if (string.IsNullOrWhiteSpace(reference))
                {
                    return;
                }

                if (!Matches(index.Portraits, reference) && !Matches(index.Flipbooks, reference))
                {
                    missingPortraitOrFlipbook.Add($"{mapId}:{context}:{reference}");
                    audit.Issues.Add(new CampaignAuditIssue(
                        "error",
                        "asset-portrait-or-flipbook-missing",
                        $"{context} portrait/flipbook '{reference}' was not found in data/assets.",
                        mapId,
                        reference));
                }
            }

            foreach (var sequence in document.StorySequences)
            {
                var stepIndex = 0;
                foreach (var step in sequence.StepList)
                {
                    CheckPortraitOrFlipbook(step.PortraitOrFlipbookId, $"{sequence.Id}[{stepIndex}]");
                    if (!string.IsNullOrWhiteSpace(step.SfxId) && !Matches(index.Audio, step.SfxId))
                    {
                        missingAudio.Add($"{mapId}:{sequence.Id}[{stepIndex}]:{step.SfxId}");
                        audit.Issues.Add(new CampaignAuditIssue(
                            "error",
                            "asset-audio-missing",
                            $"Sequence '{sequence.Id}' step {stepIndex} SFX '{step.SfxId}' was not found in data/assets/audio.",
                            mapId,
                            step.SfxId));
                    }

                    stepIndex++;
                }
            }

            foreach (var bark in document.StoryBarks)
            {
                CheckPortraitOrFlipbook(bark.PortraitOrFlipbookId, "bark:" + bark.Id);
            }

            foreach (var trigger in document.Triggers)
            {
                foreach (var task in trigger.TaskList)
                {
                    if (task.Kind == TriggerTaskKind.ShowDialogue || task.Kind == TriggerTaskKind.ShowStoryChoice)
                    {
                        CheckPortraitOrFlipbook(task.PortraitOrFlipbookId, $"trigger:{trigger.Id}");
                    }

                    if (task.Kind == TriggerTaskKind.PlayAudio && !string.IsNullOrWhiteSpace(task.Text) &&
                        !Matches(index.Audio, task.Text))
                    {
                        missingAudio.Add($"{mapId}:trigger:{trigger.Id}:{task.Text}");
                        audit.Issues.Add(new CampaignAuditIssue(
                            "error",
                            "asset-audio-missing",
                            $"Trigger '{trigger.Id}' audio '{task.Text}' was not found in data/assets/audio.",
                            mapId,
                            task.Text));
                    }
                }
            }
        }

        audit.Assets = new Dictionary<string, object?>
        {
            ["checkedReferences"] = checkedCount,
            ["knownPortraits"] = index.Portraits.Count,
            ["knownFlipbooks"] = index.Flipbooks.Count,
            ["knownAudio"] = index.Audio.Count,
            ["missingPortraits"] = missingPortraits.ToArray(),
            ["missingFlipbooks"] = missingFlipbooks.ToArray(),
            ["missingAudio"] = missingAudio.ToArray(),
            ["missingPortraitOrFlipbook"] = missingPortraitOrFlipbook.ToArray()
        };
    }

    private AssetIndex LoadAssetIndex()
    {
        var index = new AssetIndex();
        var assetsRoot = System.IO.Path.Combine(_dataRoot, "assets");
        if (!Directory.Exists(assetsRoot))
        {
            return index;
        }

        var manifestPath = System.IO.Path.Combine(assetsRoot, "manifest.json");
        if (File.Exists(manifestPath))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
                if (document.RootElement.TryGetProperty("portraits", out var portraitsElement) &&
                    portraitsElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var portrait in portraitsElement.EnumerateArray())
                    {
                        foreach (var name in new[] { "id", "gameId", "file" })
                        {
                            if (portrait.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                            {
                                var text = value.GetString();
                                if (!string.IsNullOrWhiteSpace(text))
                                {
                                    var isVideo = text!.Contains("videos/", StringComparison.OrdinalIgnoreCase);
                                    AddAssetVariants(isVideo ? index.Flipbooks : index.Portraits, text);
                                }
                            }
                        }
                    }
                }

                if (document.RootElement.TryGetProperty("audio", out var audioElement) &&
                    audioElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var audio in audioElement.EnumerateArray())
                    {
                        foreach (var name in new[] { "id", "file" })
                        {
                            if (audio.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                            {
                                var text = value.GetString();
                                if (!string.IsNullOrWhiteSpace(text))
                                {
                                    AddAssetVariants(index.Audio, text!);
                                }
                            }
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // The on-disk scan below still provides a usable index.
            }
        }

        void ScanFiles(string directory, HashSet<string> target, bool isVideo)
        {
            var root = System.IO.Path.Combine(assetsRoot, directory);
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var relative = System.IO.Path.GetRelativePath(assetsRoot, file).Replace('\\', '/');
                var text = relative;
                if (isVideo)
                {
                    text = relative;
                }

                AddAssetVariants(target, text);
            }
        }

        void ScanPortraits(string directory)
        {
            var root = System.IO.Path.Combine(assetsRoot, directory);
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var relative = System.IO.Path.GetRelativePath(assetsRoot, file).Replace('\\', '/');
                if (relative.StartsWith("portraits/videos/", StringComparison.OrdinalIgnoreCase))
                {
                    AddAssetVariants(index.Flipbooks, relative);
                }
                else
                {
                    AddAssetVariants(index.Portraits, relative);
                }
            }
        }

        ScanPortraits("portraits");
        ScanFiles("audio", index.Audio, false);
        return index;
    }

    private static void AddAssetVariants(HashSet<string> set, string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var normalized = raw.Trim().Replace('\\', '/');
        if (normalized.StartsWith("assets/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized.Substring("assets/".Length);
        }

        normalized = normalized.TrimStart('/');
        set.Add(normalized);
        set.Add(normalized.ToLowerInvariant());

        var withoutExtension = System.IO.Path.ChangeExtension(normalized, null)?.Replace('\\', '/') ?? normalized;
        set.Add(withoutExtension);
        set.Add(withoutExtension.ToLowerInvariant());

        var fileName = System.IO.Path.GetFileName(withoutExtension);
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            set.Add(fileName);
            set.Add(fileName.ToLowerInvariant());
            set.Add(fileName.Replace('.', '_'));
            set.Add(fileName.Replace('.', '_').ToLowerInvariant());
        }

        var separator = normalized.IndexOf('/');
        while (separator >= 0)
        {
            normalized = normalized[(separator + 1)..];
            var nextWithoutExtension = System.IO.Path.ChangeExtension(normalized, null)?.Replace('\\', '/') ?? normalized;
            set.Add(normalized);
            set.Add(nextWithoutExtension);
            set.Add(nextWithoutExtension.Replace('.', '_'));
            var nextFile = System.IO.Path.GetFileName(nextWithoutExtension);
            if (!string.IsNullOrWhiteSpace(nextFile))
            {
                set.Add(nextFile);
                set.Add(nextFile.Replace('.', '_'));
            }

            separator = normalized.IndexOf('/');
        }
    }

    private static IEnumerable<string> AssetVariants(string reference)
    {
        var normalized = reference.Trim().Replace('\\', '/');
        if (normalized.StartsWith("assets/", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized.Substring("assets/".Length);
        }

        yield return normalized;
        yield return normalized.TrimStart('/');
        var withoutExtension = System.IO.Path.ChangeExtension(normalized, null)?.Replace('\\', '/') ?? normalized;
        yield return withoutExtension;
        var fileName = System.IO.Path.GetFileName(withoutExtension);
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            yield return fileName;
            yield return fileName.Replace('.', '_');
        }

        yield return normalized.Replace('.', '_');
        yield return withoutExtension.Replace('.', '_');
        yield return withoutExtension.Replace('.', '/');
    }

    private static void BuildCoordinateAudit(
        IReadOnlyList<CampaignManifestMission> missions,
        IReadOnlyDictionary<string, ResolvedMissionMap> resolvedByMission,
        IReadOnlyList<string> duplicateMapIds,
        CampaignAuditResult audit)
    {
        var outOfBounds = new List<Dictionary<string, object?>>();
        var centers = new Dictionary<(int X, int Y), List<Dictionary<string, object?>>>();
        foreach (var mission in missions)
        {
            var entry = resolvedByMission.GetValueOrDefault(mission.Id);
            if (entry?.Document is null)
            {
                continue;
            }

            var document = entry.Document;
            foreach (var objective in document.Objectives)
            {
                if (objective.RegionCenter is not Vec2 center)
                {
                    continue;
                }

                if (center.X < 0f || center.Y < 0f ||
                    center.X > document.Width || center.Y > document.Height)
                {
                    outOfBounds.Add(new Dictionary<string, object?>
                    {
                        ["missionId"] = mission.Id,
                        ["mapId"] = mission.MapId,
                        ["objectiveId"] = objective.Id,
                        ["center"] = PointArray(center),
                        ["radius"] = objective.RegionRadius
                    });
                    audit.Issues.Add(new CampaignAuditIssue(
                        "error",
                        "region-out-of-bounds",
                        $"Mission '{mission.Id}' objective '{objective.Id}' region center ({center.X:0.##},{center.Y:0.##}) is outside the map bounds.",
                        mission.MapId,
                        objective.Id));
                }

                var key = ((int)MathF.Round(center.X), (int)MathF.Round(center.Y));
                if (!centers.TryGetValue(key, out var entries))
                {
                    entries = new List<Dictionary<string, object?>>();
                    centers[key] = entries;
                }

                entries.Add(new Dictionary<string, object?>
                {
                    ["missionId"] = mission.Id,
                    ["mapId"] = mission.MapId,
                    ["objectiveId"] = objective.Id
                });
            }
        }

        var duplicateRegions = new List<Dictionary<string, object?>>();
        foreach (var pair in centers.OrderBy(entry => entry.Key.X).ThenBy(entry => entry.Key.Y))
        {
            var distinctMaps = pair.Value
                .Select(entry => entry["mapId"]?.ToString() ?? string.Empty)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();
            if (distinctMaps > 1)
            {
                var record = new Dictionary<string, object?>
                {
                    ["x"] = pair.Key.X,
                    ["y"] = pair.Key.Y,
                    ["mapCount"] = distinctMaps,
                    ["entries"] = pair.Value.ToArray()
                };
                duplicateRegions.Add(record);
                audit.Issues.Add(new CampaignAuditIssue(
                    "warning",
                    "duplicate-region-coordinate",
                    $"Objective region center ({pair.Key.X},{pair.Key.Y}) is reused across {distinctMaps} mission maps.",
                    null,
                    null));
            }
        }

        audit.Coordinates = new Dictionary<string, object?>
        {
            ["duplicateMapIds"] = duplicateMapIds.ToArray(),
            ["outOfBoundsRegions"] = outOfBounds.ToArray(),
            ["duplicateRegions"] = duplicateRegions.ToArray()
        };
    }

    // ---------------------------------------------------------------------
    // Tier 2: capture_shot_preview
    // ---------------------------------------------------------------------

    private object HandleCaptureShotPreview(ToolArgs args)
    {
        var shotId = args.RequireString("shotId");
        var document = _session.Document;
        var shot = document.CameraShots.FirstOrDefault(candidate =>
                       string.Equals(candidate.Id, shotId, StringComparison.Ordinal))
                   ?? document.CameraShots.FirstOrDefault(candidate =>
                       string.Equals(candidate.Id, shotId, StringComparison.OrdinalIgnoreCase));
        if (shot is null)
        {
            throw new McpToolException($"Camera shot '{shotId}' does not exist on the current map.");
        }

        var sampleT = Math.Clamp((float)args.GetDouble("sampleT", 0.5), 0f, 1f);
        var outputPath = args.GetString("outputPath");
        var evaluation = EvaluateShotFraming(document, shot, sampleT);
        var issues = evaluation.Issues;

        if (_bridge.IsConnected)
        {
            try
            {
                var extras = new Dictionary<string, object?>
                {
                    ["shotId"] = shot.Id,
                    ["sampleT"] = sampleT,
                    ["outputPath"] = outputPath
                };
                var result = _bridge.SendControl("capture_shot_preview", extras);
                var plainResult = result is null
                    ? null
                    : JsonSerializer.Deserialize<object>(result.ToJsonString(), McpJson.Options);
                string? pngPath = null;
                object? bridgeDiagnostics = null;
                object? bridgeClipping = null;
                object? bridgeVisibility = null;
                if (result is JsonObject resultObject)
                {
                    pngPath = resultObject["pngPath"]?.GetValue<string>()
                        ?? resultObject["path"]?.GetValue<string>()
                        ?? resultObject["outputPath"]?.GetValue<string>()
                        ?? outputPath;
                    if (resultObject["diagnostics"] is JsonNode diagnosticsNode)
                    {
                        bridgeDiagnostics = JsonSerializer.Deserialize<object>(
                            diagnosticsNode.ToJsonString(), McpJson.Options);
                    }

                    if (resultObject["clipping"] is JsonNode clippingNode)
                    {
                        bridgeClipping = JsonSerializer.Deserialize<object>(
                            clippingNode.ToJsonString(), McpJson.Options);
                    }

                    if (resultObject["visibility"] is JsonNode visibilityNode)
                    {
                        bridgeVisibility = JsonSerializer.Deserialize<object>(
                            visibilityNode.ToJsonString(), McpJson.Options);
                    }
                }

                var localDiagnostics = BuildShotDiagnostics(evaluation, issues);
                var liveResponse = new Dictionary<string, object?>
                {
                    ["ok"] = true,
                    ["shotId"] = shot.Id,
                    ["sampleT"] = sampleT,
                    ["mode"] = CameraShotModeToken(shot.Mode),
                    ["bridgeConnected"] = true,
                    ["bridgeOffline"] = false,
                    ["previewCaptured"] = true,
                    ["pngPath"] = pngPath ?? outputPath,
                    ["outputPath"] = outputPath,
                    ["cameraPosition"] = Vec3Array(evaluation.CameraPosition),
                    ["lookAt"] = Vec3Array(evaluation.LookAt),
                    ["target"] = Vec3Array(evaluation.TargetPoint),
                    ["fov"] = evaluation.Fov,
                    ["distance"] = evaluation.Distance,
                    ["issues"] = issues.ToArray(),
                    ["diagnostics"] = bridgeDiagnostics ?? localDiagnostics,
                    ["localDiagnostics"] = localDiagnostics,
                    ["bridgeResult"] = plainResult
                };
                if (bridgeClipping is not null) liveResponse["clipping"] = bridgeClipping;
                if (bridgeVisibility is not null) liveResponse["visibility"] = bridgeVisibility;
                return liveResponse;
            }
            catch (Exception exception) when (exception is McpToolException or IOException
                                                  or InvalidOperationException or JsonException)
            {
                issues.Add(new Dictionary<string, object?>
                {
                    ["code"] = "bridge-capture-failed",
                    ["severity"] = "warning",
                    ["message"] = $"Live bridge capture failed; returned deterministic offline diagnostics: {exception.Message}"
                });
            }
        }
        else
        {
            issues.Add(new Dictionary<string, object?>
            {
                ["code"] = "bridge-offline",
                ["severity"] = "info",
                ["message"] = "Live Godot editor bridge is offline; evaluated deterministic headless framing diagnostics without rendering a PNG."
            });
        }

        return new Dictionary<string, object?>
        {
            ["ok"] = true,
            ["shotId"] = shot.Id,
            ["sampleT"] = sampleT,
            ["mode"] = CameraShotModeToken(shot.Mode),
            ["bridgeConnected"] = false,
            ["bridgeOffline"] = true,
            ["previewCaptured"] = false,
            ["pngPath"] = null,
            ["outputPath"] = outputPath,
            ["cameraPosition"] = Vec3Array(evaluation.CameraPosition),
            ["lookAt"] = Vec3Array(evaluation.LookAt),
            ["target"] = Vec3Array(evaluation.TargetPoint),
            ["targetResolved"] = evaluation.TargetResolved,
            ["fov"] = evaluation.Fov,
            ["distance"] = evaluation.Distance,
            ["terrainClearance"] = evaluation.TerrainClearance,
            ["cameraInBounds"] = evaluation.CameraInBounds,
            ["clippingRisk"] = evaluation.ClippingRisk,
            ["visible"] = evaluation.TargetVisible,
            ["issues"] = issues.ToArray(),
            ["diagnostics"] = BuildShotDiagnostics(evaluation, issues, offline: true)
        };
    }

    private sealed class ShotFramingEvaluation
    {
        public Vec3 CameraPosition { get; set; }

        public Vec3 LookAt { get; set; }

        public Vec3 TargetPoint { get; set; }

        public float Fov { get; set; } = 50f;

        public float Distance { get; set; }

        public bool TargetResolved { get; set; }

        public bool TargetVisible { get; set; }

        public bool CameraInBounds { get; set; }

        public bool ClippingRisk { get; set; }

        public float TerrainClearance { get; set; }

        public string CameraTerrainKind { get; set; } = "land";

        public List<Dictionary<string, object?>> Issues { get; } = new();
    }

    private static Dictionary<string, object?> BuildShotDiagnostics(
        ShotFramingEvaluation evaluation,
        List<Dictionary<string, object?>> issues,
        bool offline = false) => new()
    {
        ["offline"] = offline,
        ["targetResolved"] = evaluation.TargetResolved,
        ["targetVisible"] = evaluation.TargetVisible,
        ["cameraInBounds"] = evaluation.CameraInBounds,
        ["terrainClearance"] = evaluation.TerrainClearance,
        ["cameraTerrainKind"] = evaluation.CameraTerrainKind,
        ["clippingRisk"] = evaluation.ClippingRisk,
        ["issueCount"] = issues.Count,
        ["blockingIssueCount"] = issues.Count(issue => issue["severity"]?.ToString() == "error"),
        ["issues"] = issues.ToArray()
    };

    private static ShotFramingEvaluation EvaluateShotFraming(
        MapDocument document,
        CameraShotDefinition shot,
        float sampleT)
    {
        var evaluation = new ShotFramingEvaluation();
        Vec2? targetPosition = ResolveCameraTargetPosition(shot.Target, document, out var targetResolved, out var targetPoint);
        evaluation.TargetResolved = targetResolved;
        if (targetPosition is null)
        {
            targetPosition = new Vec2(document.Width * 0.5f, document.Height * 0.5f);
        }

        var targetElevation = ElevationAt(document, targetPosition.Value);
        var targetWorld = new Vec3(targetPosition.Value.X, targetElevation, targetPosition.Value.Y);
        evaluation.TargetPoint = targetWorld;

        Vec3 camera;
        Vec3 lookAt;
        float fov = shot.Fov ?? 50f;
        if (shot.Keyframes is { Count: > 0 } frames &&
            (shot.Mode == CameraShotMode.Spline || shot.Mode == CameraShotMode.Dolly))
        {
            if (frames.Count < 2)
            {
                evaluation.Issues.Add(new Dictionary<string, object?>
                {
                    ["code"] = "spline-keyframes-insufficient",
                    ["severity"] = "error",
                    ["message"] = "Spline/dolly shot has fewer than two keyframes."
                });
            }

            var frame = SampleCameraKeyframes(frames, sampleT);
            camera = frame.Position;
            lookAt = frame.LookAt;
            if (frame.Fov > 0f)
            {
                fov = frame.Fov;
            }
            else if (shot.Fov is float shotFov)
            {
                fov = shotFov;
            }
        }
        else
        {
            var yaw = shot.Yaw ?? 45f;
            var pitch = shot.Pitch ?? -35f;
            var distance = shot.Distance ?? shot.Mode switch
            {
                CameraShotMode.TacticalFocus => 12f,
                CameraShotMode.Establishing => 14f,
                CameraShotMode.OverShoulder => 5f,
                CameraShotMode.UnitPov => 0.2f,
                CameraShotMode.Orbit => 8f,
                _ => 10f
            };
            if (shot.Mode == CameraShotMode.UnitPov)
            {
                var facing = ResolveUnitFacing(shot.Target, document) ?? 0f;
                var eyeHeight = shot.EyeHeightOverride ?? MathF.Max(0.25f, shot.EyeHeightRatio * 1f);
                // Accept optional authored offset as forward clearance fallback.
                var forwardYaw = facing * MathF.PI / 180f;
                var forward = new Vec2(-MathF.Sin(forwardYaw), MathF.Cos(forwardYaw));
                var eye = new Vec2(
                    targetPosition.Value.X + forward.X * shot.ForwardOffset,
                    targetPosition.Value.Y + forward.Y * shot.ForwardOffset);
                camera = new Vec3(eye.X, targetElevation + eyeHeight, eye.Y);
                if (shot.LookAt is not null &&
                    ResolveCameraTargetPosition(shot.LookAt, document, out var lookResolved, out _) is Vec2 lookPoint &&
                    lookResolved)
                {
                    lookAt = new Vec3(lookPoint.X, ElevationAt(document, lookPoint), lookPoint.Y);
                }
                else
                {
                    lookAt = new Vec3(
                        eye.X + forward.X * 6f,
                        targetElevation + eyeHeight,
                        eye.Y + forward.Y * 6f);
                }

                evaluation.Distance = Vec2.Distance(new Vec2(camera.X, camera.Z), targetPosition.Value);
                if (shot.EyeHeightRatio < 0.45f && shot.EyeHeightOverride is null)
                {
                    evaluation.Issues.Add(new Dictionary<string, object?>
                    {
                        ["code"] = "pov-eye-height-low",
                        ["severity"] = "warning",
                        ["message"] = $"unitPov eyeHeightRatio {shot.EyeHeightRatio:0.##} is unusually low for scaled rigs (recommended ~0.82)."
                    });
                }

                if (shot.ForwardOffset < 0.05f)
                {
                    evaluation.Issues.Add(new Dictionary<string, object?>
                    {
                        ["code"] = "pov-forward-offset-risk",
                        ["severity"] = "warning",
                        ["message"] = "unitPov forwardOffset is near zero; own-model MultiMesh geometry may clip the near plane."
                    });
                }

                if (evaluation.Distance < 0.35f)
                {
                    evaluation.Issues.Add(new Dictionary<string, object?>
                    {
                        ["code"] = "pov-self-clip-risk",
                        ["severity"] = "error",
                        ["message"] = "unitPov camera sits too close to its host unit anchor."
                    });
                    evaluation.ClippingRisk = true;
                }
            }
            else if (shot.Mode == CameraShotMode.OverShoulder)
            {
                var facing = ResolveUnitFacing(shot.Target, document);
                var yawDeg = shot.Yaw ?? facing ?? yaw;
                var offset = shot.Offset;
                if (offset is Vec3 explicitOffset)
                {
                    camera = new Vec3(
                        targetWorld.X + explicitOffset.X,
                        targetWorld.Y + explicitOffset.Y,
                        targetWorld.Z + explicitOffset.Z);
                }
                else
                {
                    var (dirX, dirZ) = YawDirection(yawDeg + 180f);
                    camera = new Vec3(
                        targetWorld.X + dirX * distance,
                        targetWorld.Y + MathF.Max(0.6f, MathF.Abs(pitch) * 0.08f) + distance * 0.45f,
                        targetWorld.Z + dirZ * distance);
                }

                lookAt = new Vec3(targetWorld.X, targetWorld.Y + 0.8f, targetWorld.Z);
            }
            else if (shot.Mode == CameraShotMode.Orbit)
            {
                var orbitYaw = yaw + sampleT * 360f;
                var (dirX, dirZ) = YawDirection(orbitYaw);
                camera = new Vec3(
                    targetWorld.X + dirX * distance,
                    targetWorld.Y + MathF.Max(0.5f, distance * 0.45f),
                    targetWorld.Z + dirZ * distance);
                lookAt = targetWorld;
            }
            else if (shot.Mode == CameraShotMode.TacticalFocus)
            {
                var (dirX, dirZ) = YawDirection(yaw);
                camera = new Vec3(
                    targetWorld.X + dirX * distance,
                    targetWorld.Y + distance * 0.75f,
                    targetWorld.Z + dirZ * distance);
                lookAt = targetWorld;
            }
            else
            {
                var (dirX, dirZ) = YawDirection(yaw);
                camera = new Vec3(
                    targetWorld.X + dirX * distance,
                    targetWorld.Y + distance * MathF.Tan(Math.Clamp(MathF.Abs(pitch), 8f, 80f) * MathF.PI / 180f),
                    targetWorld.Z + dirZ * distance);
                if (shot.Offset is Vec3 offset)
                {
                    camera = new Vec3(camera.X + offset.X, camera.Y + offset.Y, camera.Z + offset.Z);
                }

                lookAt = shot.Mode == CameraShotMode.Fixed && shot.LookAt is not null &&
                         ResolveCameraTargetPosition(shot.LookAt, document, out var fixedResolved, out _) is Vec2 fixedPoint &&
                         fixedResolved
                    ? new Vec3(fixedPoint.X, ElevationAt(document, fixedPoint), fixedPoint.Y)
                    : targetWorld;
            }
        }

        evaluation.CameraPosition = camera;
        evaluation.LookAt = lookAt;
        evaluation.Fov = fov;
        if (evaluation.Distance <= 0f)
        {
            evaluation.Distance = MathF.Sqrt(
                (camera.X - lookAt.X) * (camera.X - lookAt.X) +
                (camera.Y - lookAt.Y) * (camera.Y - lookAt.Y) +
                (camera.Z - lookAt.Z) * (camera.Z - lookAt.Z));
        }

        if (!targetResolved)
        {
            evaluation.Issues.Add(new Dictionary<string, object?>
            {
                ["code"] = "target-missing",
                ["severity"] = "error",
                ["message"] = "Camera shot target could not be resolved on the map."
            });
        }

        if (shot.Mode is CameraShotMode.UnitPov or CameraShotMode.OverShoulder &&
            shot.Target is { Kind: not (StoryCameraTargetKind.Unit or StoryCameraTargetKind.Tag) })
        {
            evaluation.Issues.Add(new Dictionary<string, object?>
            {
                ["code"] = "pov-target-invalid",
                ["severity"] = "warning",
                ["message"] = $"{CameraShotModeToken(shot.Mode)} shots are expected to target a unit or tag."
            });
        }

        if (shot.Mode == CameraShotMode.Spline && (shot.Keyframes is null || shot.Keyframes.Count < 2))
        {
            if (!evaluation.Issues.Any(issue => issue["code"]?.ToString() == "spline-keyframes-insufficient"))
            {
                evaluation.Issues.Add(new Dictionary<string, object?>
                {
                    ["code"] = "spline-keyframes-insufficient",
                    ["severity"] = "error",
                    ["message"] = "Spline shot requires at least two keyframes."
                });
            }
        }

        // Camera bounds, terrain clearance & line-of-sight diagnostics.
        var cellX = (int)MathF.Floor(camera.X);
        var cellY = (int)MathF.Floor(camera.Z);
        evaluation.CameraInBounds = cellX >= 0 && cellY >= 0 && cellX < document.Width && cellY < document.Height;
        if (!evaluation.CameraInBounds)
        {
            evaluation.Issues.Add(new Dictionary<string, object?>
            {
                ["code"] = "camera-out-of-bounds",
                ["severity"] = "warning",
                ["message"] = $"Camera sample position ({camera.X:0.##},{camera.Z:0.##}) is outside the map bounds."
            });
        }

        var cameraTerrain = evaluation.CameraInBounds
            ? document.Cells[cellY * document.Width + cellX]
            : TerrainKind.Land;
        evaluation.CameraTerrainKind = TerrainKindToken(cameraTerrain);
        var terrainHeight = evaluation.CameraInBounds ? ElevationAt(document, new Vec2(camera.X, camera.Z)) : 0f;
        evaluation.TerrainClearance = camera.Y - terrainHeight;
        if (evaluation.TerrainClearance < 0.25f)
        {
            evaluation.ClippingRisk = true;
            evaluation.Issues.Add(new Dictionary<string, object?>
            {
                ["code"] = "terrain-clipping",
                ["severity"] = "error",
                ["message"] = $"Camera terrain clearance {evaluation.TerrainClearance:0.##} is below the 0.25 safety margin."
            });
        }

        if (cameraTerrain == TerrainKind.Cliff)
        {
            evaluation.ClippingRisk = true;
            evaluation.Issues.Add(new Dictionary<string, object?>
            {
                ["code"] = "camera-in-cliff",
                ["severity"] = "error",
                ["message"] = "Camera sample position intersects a cliff cell."
            });
        }
        else if (cameraTerrain is TerrainKind.DeepWater or TerrainKind.ShallowWater)
        {
            evaluation.Issues.Add(new Dictionary<string, object?>
            {
                ["code"] = cameraTerrain == TerrainKind.DeepWater ? "camera-underwater" : "camera-in-water",
                ["severity"] = "warning",
                ["message"] = $"Camera sample position is over/inside {TerrainKindToken(cameraTerrain)}."
            });
        }

        var lineBlocked = IsLineOfSightBlocked(document, camera, lookAt);
        if (lineBlocked)
        {
            evaluation.ClippingRisk = true;
            evaluation.Issues.Add(new Dictionary<string, object?>
            {
                ["code"] = "line-of-sight-blocked",
                ["severity"] = "warning",
                ["message"] = "Line of sight from camera sample to look-at crosses a cliff cell."
            });
        }

        evaluation.TargetVisible = targetResolved && evaluation.CameraInBounds && !lineBlocked;
        return evaluation;
    }

    private static Vec2? ResolveCameraTargetPosition(
        StoryCameraTarget? target,
        MapDocument document,
        out bool resolved,
        out string? detail)
    {
        detail = null;
        if (target is null)
        {
            resolved = true;
            return null;
        }

        switch (target.Kind)
        {
            case StoryCameraTargetKind.Unit:
            {
                var unit = document.PreplacedUnits.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, target.UnitId, StringComparison.OrdinalIgnoreCase));
                resolved = unit is not null;
                detail = unit?.Id;
                return unit?.Position;
            }
            case StoryCameraTargetKind.Tag:
            {
                var unit = document.PreplacedUnits.FirstOrDefault(candidate =>
                    string.Equals(candidate.Tag, target.Tag, StringComparison.OrdinalIgnoreCase));
                if (unit is not null)
                {
                    resolved = true;
                    detail = unit.Id;
                    return unit.Position;
                }

                var building = document.PreplacedBuildings.FirstOrDefault(candidate =>
                    string.Equals(candidate.Tag, target.Tag, StringComparison.OrdinalIgnoreCase));
                resolved = building is not null;
                detail = building?.Id;
                return building?.Position;
            }
            case StoryCameraTargetKind.Area:
            {
                var area = document.Areas.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, target.AreaId, StringComparison.OrdinalIgnoreCase));
                resolved = area is not null;
                detail = area?.Id;
                return area?.TargetPoint;
            }
            case StoryCameraTargetKind.Prop:
            {
                var prop = document.Props.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, target.PropId, StringComparison.OrdinalIgnoreCase));
                resolved = prop is not null;
                detail = prop?.Id;
                return prop?.Position;
            }
            case StoryCameraTargetKind.Point:
            {
                resolved = target.Point is not null;
                return target.Point;
            }
            default:
                resolved = false;
                return null;
        }
    }

    private static float? ResolveUnitFacing(StoryCameraTarget? target, MapDocument document)
    {
        if (target is null)
        {
            return null;
        }

        PreplacedUnitDefinition? unit = target.Kind switch
        {
            StoryCameraTargetKind.Unit => document.PreplacedUnits.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, target.UnitId, StringComparison.OrdinalIgnoreCase)),
            StoryCameraTargetKind.Tag => document.PreplacedUnits.FirstOrDefault(candidate =>
                string.Equals(candidate.Tag, target.Tag, StringComparison.OrdinalIgnoreCase)),
            _ => null
        };
        return unit?.FacingDeg;
    }

    private static float ElevationAt(MapDocument document, Vec2 point)
    {
        var x = (int)MathF.Floor(point.X);
        var y = (int)MathF.Floor(point.Y);
        if (x < 0 || y < 0 || x >= document.Width || y >= document.Height)
        {
            return 0f;
        }

        var index = y * document.Width + x;
        return document.Elevation[index] * 0.45f;
    }

    private static (float X, float Z) YawDirection(float yawDegrees)
    {
        var radians = yawDegrees * MathF.PI / 180f;
        return (-MathF.Sin(radians), MathF.Cos(radians));
    }

    private static CameraKeyframeDefinition SampleCameraKeyframes(
        IReadOnlyList<CameraKeyframeDefinition> frames,
        float t)
    {
        if (frames.Count == 1)
        {
            return frames[0];
        }

        var ordered = frames.OrderBy(frame => frame.T).ToArray();
        var clamped = Math.Clamp(t, 0f, 1f);
        if (clamped <= ordered[0].T)
        {
            return ordered[0];
        }

        if (clamped >= ordered[^1].T)
        {
            return ordered[^1];
        }

        var index = 0;
        while (index < ordered.Length - 2 && clamped > ordered[index + 1].T)
        {
            index++;
        }

        var a = ordered[index];
        var b = ordered[index + 1];
        var span = MathF.Max(1e-5f, b.T - a.T);
        var local = Math.Clamp((clamped - a.T) / span, 0f, 1f);
        var smooth = local * local * (3f - 2f * local);
        return new CameraKeyframeDefinition(
            clamped,
            Lerp(a.Position, b.Position, smooth),
            Lerp(a.LookAt, b.LookAt, smooth),
            a.Fov + (b.Fov - a.Fov) * smooth,
            a.Roll + (b.Roll - a.Roll) * smooth);
    }

    private static Vec3 Lerp(Vec3 a, Vec3 b, float t) => new(
        a.X + (b.X - a.X) * t,
        a.Y + (b.Y - a.Y) * t,
        a.Z + (b.Z - a.Z) * t);

    private static bool IsLineOfSightBlocked(MapDocument document, Vec3 from, Vec3 to)
    {
        const int samples = 16;
        for (var i = 1; i < samples; i++)
        {
            var t = i / (float)samples;
            var x = (int)MathF.Floor(from.X + (to.X - from.X) * t);
            var y = (int)MathF.Floor(from.Z + (to.Z - from.Z) * t);
            if (x < 0 || y < 0 || x >= document.Width || y >= document.Height)
            {
                continue;
            }

            if (document.Cells[y * document.Width + x] == TerrainKind.Cliff)
            {
                var terrainHeight = document.Elevation[y * document.Width + x] * 0.45f;
                var sampleHeight = from.Y + (to.Y - from.Y) * t;
                if (sampleHeight < terrainHeight + 0.4f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static float[] Vec3Array(Vec3 value) => new[] { value.X, value.Y, value.Z };

    // ---------------------------------------------------------------------
    // Tier 2: simulate_branch_matrix
    // ---------------------------------------------------------------------

    private object SimulateBranchMatrix(ToolArgs args)
    {
        var document = _session.Document;
        var ticks = Math.Clamp(args.GetInt("ticks", args.GetInt("maxTicks", 600)), 1, 4000);
        var difficulties = new List<CampaignDifficulty>();
        var difficultyRaw = args.GetRaw("difficulties");
        if (difficultyRaw is JsonElement difficultyElement && difficultyElement.ValueKind != JsonValueKind.Null)
        {
            if (difficultyElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in difficultyElement.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String)
                    {
                        throw new McpToolException("difficulties entries must be strings.");
                    }

                    difficulties.Add(ParseDifficultyToken(entry.GetString() ?? "standard"));
                }
            }
            else if (difficultyElement.ValueKind == JsonValueKind.String)
            {
                difficulties.Add(ParseDifficultyToken(difficultyElement.GetString() ?? "standard"));
            }
            else
            {
                throw new McpToolException("difficulties must be an array of strings.");
            }
        }

        if (difficulties.Count == 0)
        {
            difficulties.AddRange(Enum.GetValues<CampaignDifficulty>());
        }

        difficulties = difficulties.Distinct().ToList();

        var flagVariants = new List<IReadOnlyDictionary<string, int>?>();
        var variantsRaw = args.GetRaw("ledgerFlagVariants") ?? args.GetRaw("ledgerFlagsVariants");
        if (variantsRaw is JsonElement variantsElement && variantsElement.ValueKind != JsonValueKind.Null)
        {
            if (variantsElement.ValueKind != JsonValueKind.Array)
            {
                throw new McpToolException("ledgerFlagVariants must be an array of objects.");
            }

            foreach (var entry in variantsElement.EnumerateArray())
            {
                flagVariants.Add(ParseLedgerFlagsObject(entry));
            }
        }
        else if (args.GetRaw("ledgerFlags") is JsonElement ledgerElement &&
                 ledgerElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in ledgerElement.EnumerateArray())
            {
                flagVariants.Add(ParseLedgerFlagsObject(entry));
            }
        }
        else
        {
            flagVariants.Add(ParseLedgerFlagsField(args));
        }

        if (flagVariants.Count == 0)
        {
            flagVariants.Add(null);
        }

        var choicePlans = ResolveBranchChoicePlans(document, args, out var maxCombinations);
        var maxRuns = Math.Max(1, maxCombinations);
        var options = new PlaytestCoreOptions
        {
            Ticks = ticks,
            LedgerFlags = null,
            Doctrines = ParseDoctrinesField(args, _session.CampaignManifest),
            StoryCommands = ParseStoryCommands(args),
            ChoicePlan = null,
            CaptureTelemetry = false
        };

        var rows = new List<Dictionary<string, object?>>();
        var totalInvalid = 0;
        var combinationIndex = 0;
        foreach (var difficulty in difficulties)
        {
            foreach (var flagSet in flagVariants)
            {
                foreach (var plan in choicePlans)
                {
                    if (rows.Count >= maxRuns)
                    {
                        break;
                    }

                    var runOptions = new PlaytestCoreOptions
                    {
                        Ticks = ticks,
                        Difficulty = difficulty,
                        LedgerFlags = flagSet,
                        Doctrines = options.Doctrines,
                        Commands = new List<PlaytestCommand>(),
                        StoryCommands = options.StoryCommands.ToList(),
                        ChoicePlan = plan,
                        CaptureTelemetry = false
                    };
                    var result = RunPlaytestCore(document, runOptions);
                    var match = result.Match;
                    var tracker = match.ObjectiveTracker;
                    var outcomeId = tracker?.ResolvedOutcome?.Id;
                    var invalidCommands = (int)match.RejectedCommands;
                    totalInvalid += invalidCommands;
                    var objectives = tracker?.Objectives.Select(SerializeObjectiveProgress).ToArray()
                        ?? Array.Empty<Dictionary<string, object?>>();
                    var completedBonus = tracker?.Objectives
                        .Where(progress => !progress.Definition.Primary && progress.Completed)
                        .Select(progress => progress.Id)
                        .OrderBy(id => id, StringComparer.Ordinal)
                        .ToArray() ?? Array.Empty<string>();
                    rows.Add(new Dictionary<string, object?>
                    {
                        ["index"] = combinationIndex,
                        ["difficulty"] = DifficultyToken(difficulty),
                        ["ledgerFlags"] = flagSet is null
                            ? new Dictionary<string, int>()
                            : new Dictionary<string, int>(flagSet, StringComparer.Ordinal),
                        ["choices"] = plan.ToArray(),
                        ["outcome"] = OutcomeToken(match.Outcome),
                        ["outcomeId"] = outcomeId,
                        ["outcomeName"] = tracker?.ResolvedOutcome?.Name,
                        ["objectives"] = objectives,
                        ["completedBonusObjectives"] = completedBonus,
                        ["masteryStatus"] = SerializeMasteryStatus(tracker),
                        ["ticksSimulated"] = match.Tick,
                        ["storyTicks"] = match.StoryTick,
                        ["invalidCommands"] = invalidCommands,
                        ["commandsRejected"] = invalidCommands,
                        ["determinismHash"] = match.DeterminismHash()
                    });
                    combinationIndex++;
                }
            }
        }

        var declaredOutcomes = document.Story?.OutcomeList ?? Array.Empty<StoryOutcomeDefinition>();
        var outcomeReachability = new Dictionary<string, object?>(StringComparer.Ordinal);
        var outcomeMatrix = new List<Dictionary<string, object?>>();
        foreach (var outcome in declaredOutcomes)
        {
            var reachedRows = rows
                .Where(row => string.Equals(row["outcomeId"]?.ToString(), outcome.Id, StringComparison.Ordinal))
                .Select(row => row["index"])
                .ToArray();
            var reachable = reachedRows.Length > 0;
            outcomeReachability[outcome.Id] = reachable;
            outcomeMatrix.Add(new Dictionary<string, object?>
            {
                ["id"] = outcome.Id,
                ["name"] = outcome.Name,
                ["reachable"] = reachable,
                ["reachedInRuns"] = reachedRows,
                ["runCount"] = reachedRows.Length
            });
        }

        var objectiveReachability = new Dictionary<string, object?>(StringComparer.Ordinal);
        var bonusMatrix = new List<Dictionary<string, object?>>();
        foreach (var definition in document.Objectives)
        {
            var completedRows = rows
                .Where(row => row["objectives"] is Dictionary<string, object?>[] objectiveArray
                    ? objectiveArray.Any(progress =>
                        string.Equals(progress["id"]?.ToString(), definition.Id, StringComparison.Ordinal) &&
                        progress["completed"] is true)
                    : row["objectives"] is IEnumerable<Dictionary<string, object?>> enumerable &&
                      enumerable.Any(progress =>
                          string.Equals(progress["id"]?.ToString(), definition.Id, StringComparison.Ordinal) &&
                          progress["completed"] is true))
                .Select(row => row["index"])
                .ToArray();
            var reachable = completedRows.Length > 0;
            objectiveReachability[definition.Id] = reachable;
            if (!definition.Primary)
            {
                bonusMatrix.Add(new Dictionary<string, object?>
                {
                    ["id"] = definition.Id,
                    ["description"] = definition.Description,
                    ["reachable"] = reachable,
                    ["completedInRuns"] = completedRows,
                    ["runCount"] = completedRows.Length
                });
            }
        }

        var response = BaseResponse();
        response["ok"] = true;
        response["mapId"] = document.Id;
        response["ticksPerRun"] = ticks;
        response["totalRuns"] = rows.Count;
        response["combinationsTested"] = rows.Count;
        response["rows"] = rows.ToArray();
        response["outcomes"] = outcomeMatrix.ToArray();
        response["outcomeReachability"] = outcomeReachability;
        response["bonusObjectives"] = bonusMatrix.ToArray();
        response["objectiveReachability"] = objectiveReachability;
        response["invalidCommands"] = totalInvalid;
        response["totalInvalidCommands"] = totalInvalid;
        response["allOutcomesReachable"] = declaredOutcomes.Count == 0 || outcomeMatrix.All(entry => entry["reachable"] is true);
        response["allBonusObjectivesReachable"] = bonusMatrix.All(entry => entry["reachable"] is true);
        response["unreachableOutcomes"] = outcomeMatrix
            .Where(entry => entry["reachable"] is false)
            .Select(entry => entry["id"])
            .ToArray();
        response["unreachableBonusObjectives"] = bonusMatrix
            .Where(entry => entry["reachable"] is false)
            .Select(entry => entry["id"])
            .ToArray();
        response["determinismHashes"] = rows
            .Select(row => row["determinismHash"]?.ToString())
            .Where(hash => hash is not null)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return response;
    }

    private static List<IReadOnlyList<string>> ResolveBranchChoicePlans(
        MapDocument document,
        ToolArgs args,
        out int maxCombinations)
    {
        maxCombinations = Math.Clamp(args.GetInt("maxCombinations", 32), 1, 256);
        var rawPlans = args.GetRaw("choices") ?? args.GetRaw("choicePlans");
        if (rawPlans is JsonElement explicitPlans && explicitPlans.ValueKind != JsonValueKind.Null)
        {
            if (explicitPlans.ValueKind != JsonValueKind.Array)
            {
                throw new McpToolException("choices must be an array of option ids or an array of choice plans.");
            }

            var plans = new List<IReadOnlyList<string>>();
            var allArrays = explicitPlans.EnumerateArray().All(element => element.ValueKind == JsonValueKind.Array);
            if (allArrays)
            {
                foreach (var planElement in explicitPlans.EnumerateArray())
                {
                    plans.Add(planElement.EnumerateArray()
                        .Where(entry => entry.ValueKind == JsonValueKind.String)
                        .Select(entry => entry.GetString() ?? string.Empty)
                        .Where(id => id.Length > 0)
                        .ToArray());
                }
            }
            else
            {
                plans.Add(explicitPlans.EnumerateArray()
                    .Where(entry => entry.ValueKind == JsonValueKind.String)
                    .Select(entry => entry.GetString() ?? string.Empty)
                    .Where(id => id.Length > 0)
                    .ToArray());
            }

            return plans.Count > 0 ? plans : new List<IReadOnlyList<string>> { Array.Empty<string>() };
        }

        var optionGroups = new List<string[]>();
        foreach (var sequence in document.StorySequences)
        {
            foreach (var step in sequence.StepList)
            {
                if (step.Kind != StorySequenceStepKind.Choice)
                {
                    continue;
                }

                var ids = step.Options?
                    .Select(option => option.Id)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .ToArray()
                    ?? step.OptionsIds?.Where(id => !string.IsNullOrWhiteSpace(id)).ToArray()
                    ?? Array.Empty<string>();
                if (ids.Length > 0)
                {
                    optionGroups.Add(ids);
                }
            }
        }

        if (optionGroups.Count == 0)
        {
            return new List<IReadOnlyList<string>> { Array.Empty<string>() };
        }

        var combinations = new List<IReadOnlyList<string>> { new List<string>() };
        foreach (var group in optionGroups)
        {
            var next = new List<IReadOnlyList<string>>();
            foreach (var existing in combinations)
            {
                foreach (var option in group)
                {
                    var expanded = existing.ToList();
                    expanded.Add(option);
                    next.Add(expanded);
                    if (next.Count >= maxCombinations)
                    {
                        break;
                    }
                }

                if (next.Count >= maxCombinations)
                {
                    break;
                }
            }

            combinations = next;
        }

        return combinations.Count > 0 ? combinations : new List<IReadOnlyList<string>> { Array.Empty<string>() };
    }

    // ---------------------------------------------------------------------
    // Tier 2: analyze_mission_pacing
    // ---------------------------------------------------------------------

    private object AnalyzeMissionPacing(ToolArgs args)
    {
        var document = _session.Document;
        var parTicks = document.Story?.ParTicks ?? document.Story?.Mastery?.ParTicks;
        var defaultTicks = Math.Clamp(Math.Max(600, parTicks ?? 600), 60, 4000);
        var ticks = Math.Clamp(args.GetInt("ticks", defaultTicks), 1, 4000);
        var scenario = document.ToScenario(relaxEmptyStartNodeChecks: false);
        var options = new PlaytestCoreOptions
        {
            Ticks = ticks,
            Difficulty = ParseOptionalDifficulty(args, "difficulty", CampaignDifficulty.Standard) ?? CampaignDifficulty.Standard,
            LedgerFlags = ParseLedgerFlagsField(args),
            Doctrines = ParseDoctrinesField(args, _session.CampaignManifest),
            Commands = ParsePlaytestCommands(args, scenario, ticks),
            StoryCommands = ParseStoryCommands(args),
            ChoicePlan = ParseChoicePlan(args, "choices", "choicePlan"),
            CaptureTelemetry = true,
            Scenario = scenario
        };
        var result = RunPlaytestCore(document, options);
        var match = result.Match;
        var tickRate = Math.Max(1, _catalog.TickRate);
        var simulatedTicks = Math.Max(1, match.Tick);
        var durationSeconds = simulatedTicks / (double)tickRate;
        var durationMinutes = durationSeconds / 60d;
        var tracker = match.ObjectiveTracker;
        var warnings = new List<Dictionary<string, object?>>();

        // Dialogue cadence.
        var dialogue = result.Dialogues
            .Select(entry => new Dictionary<string, object?>
            {
                ["tick"] = entry.SimTick,
                ["storyTick"] = entry.StoryTick,
                ["speaker"] = entry.Line.Speaker,
                ["text"] = entry.Line.Text,
                ["portraitOrFlipbookId"] = entry.Line.PortraitOrFlipbookId,
                ["durationTicks"] = entry.Line.DurationTicks
            })
            .ToList();
        var dialogueTicks = result.StoryEvents
            .Where(entry => entry.Kind == "Dialogue")
            .Select(entry => entry.StoryTick)
            .OrderBy(tick => tick)
            .ToArray();
        if (dialogueTicks.Length == 0)
        {
            dialogueTicks = result.Dialogues.Select(entry => entry.StoryTick).OrderBy(tick => tick).ToArray();
        }

        var linesPerMinute = durationMinutes > 1e-6 ? dialogue.Count / durationMinutes : dialogue.Count;
        double? maxDialogueGap = null;
        if (dialogueTicks.Length >= 2)
        {
            maxDialogueGap = 0;
            for (var i = 1; i < dialogueTicks.Length; i++)
            {
                maxDialogueGap = Math.Max(maxDialogueGap!.Value, dialogueTicks[i] - dialogueTicks[i - 1]);
            }
        }

        // Dialogue pile-up detection: 2+ lines within 10 StoryTicks.
        var pileUpIndex = 0;
        while (pileUpIndex < dialogueTicks.Length)
        {
            var endIndex = pileUpIndex;
            while (endIndex + 1 < dialogueTicks.Length &&
                   dialogueTicks[endIndex + 1] - dialogueTicks[pileUpIndex] <= 10)
            {
                endIndex++;
            }

            var count = endIndex - pileUpIndex + 1;
            if (count >= 2)
            {
                var startTick = dialogueTicks[pileUpIndex];
                var endTick = dialogueTicks[endIndex];
                warnings.Add(new Dictionary<string, object?>
                {
                    ["code"] = "dialogue_pileup",
                    ["severity"] = "warning",
                    ["message"] = $"{count} dialogue lines queue within {endTick - startTick} ticks (pile-up risk).",
                    ["startTick"] = startTick,
                    ["endTick"] = endTick,
                    ["lineCount"] = count
                });
            }

            pileUpIndex = endIndex + 1;
        }

        // Combat engagement buckets (1 second each).
        var buckets = new Dictionary<int, (int MaxFriendly, int MaxHostile, int Damage, int Deaths, bool Engaged)>();
        foreach (var frame in result.Frames)
        {
            var bucket = frame.SimTick / tickRate;
            if (!buckets.TryGetValue(bucket, out var current))
            {
                current = (0, 0, 0, 0, false);
            }

            buckets[bucket] = (
                Math.Max(current.MaxFriendly, frame.FriendlyAlive),
                Math.Max(current.MaxHostile, frame.HostileAlive),
                current.Damage + frame.Damage,
                current.Deaths + frame.Deaths,
                current.Engaged || frame.Engaged);
        }

        var totalBuckets = Math.Max(1, (simulatedTicks + tickRate - 1) / tickRate);
        var combatBuckets = new List<Dictionary<string, object?>>();
        var windows = new List<Dictionary<string, object?>>();
        var downtimeGaps = new List<Dictionary<string, object?>>();
        Dictionary<string, object?>? currentWindow = null;
        Dictionary<string, object?>? currentGap = null;
        var engagedBuckets = 0;
        for (var bucket = 0; bucket < totalBuckets; bucket++)
        {
            buckets.TryGetValue(bucket, out var stats);
            var startTick = bucket * tickRate;
            var endTick = Math.Min(simulatedTicks, startTick + tickRate);
            var engaged = stats.Engaged || stats.Damage > 0 || stats.Deaths > 0;
            if (engaged)
            {
                engagedBuckets++;
            }

            combatBuckets.Add(new Dictionary<string, object?>
            {
                ["startTick"] = startTick,
                ["endTick"] = endTick,
                ["friendlyAlive"] = stats.MaxFriendly,
                ["hostileAlive"] = stats.MaxHostile,
                ["damage"] = stats.Damage,
                ["deaths"] = stats.Deaths,
                ["engaged"] = engaged
            });

            if (engaged)
            {
                if (currentGap is not null)
                {
                    currentGap["endTick"] = startTick;
                    currentGap["durationTicks"] = startTick - (int)currentGap["startTick"]!;
                    currentGap["durationSeconds"] = Math.Round((int)currentGap["durationTicks"]! / (double)tickRate, 2);
                    downtimeGaps.Add(currentGap);
                    currentGap = null;
                }

                if (currentWindow is null)
                {
                    currentWindow = new Dictionary<string, object?>
                    {
                        ["startTick"] = startTick,
                        ["endTick"] = endTick,
                        ["damage"] = stats.Damage,
                        ["deaths"] = stats.Deaths,
                        ["hostileAlivePeak"] = stats.MaxHostile
                    };
                }
                else
                {
                    currentWindow["endTick"] = endTick;
                    currentWindow["damage"] = (int)currentWindow["damage"]! + stats.Damage;
                    currentWindow["deaths"] = (int)currentWindow["deaths"]! + stats.Deaths;
                    currentWindow["hostileAlivePeak"] = Math.Max(
                        (int)currentWindow["hostileAlivePeak"]!,
                        stats.MaxHostile);
                }
            }
            else
            {
                if (currentWindow is not null)
                {
                    currentWindow["durationTicks"] = (int)currentWindow["endTick"]! - (int)currentWindow["startTick"]!;
                    currentWindow["durationSeconds"] = Math.Round((int)currentWindow["durationTicks"]! / (double)tickRate, 2);
                    windows.Add(currentWindow);
                    currentWindow = null;
                }

                if (currentGap is null)
                {
                    currentGap = new Dictionary<string, object?>
                    {
                        ["startTick"] = startTick
                    };
                }
            }
        }

        if (currentWindow is not null)
        {
            currentWindow["durationTicks"] = (int)currentWindow["endTick"]! - (int)currentWindow["startTick"]!;
            currentWindow["durationSeconds"] = Math.Round((int)currentWindow["durationTicks"]! / (double)tickRate, 2);
            windows.Add(currentWindow);
        }

        if (currentGap is not null)
        {
            currentGap["endTick"] = simulatedTicks;
            currentGap["durationTicks"] = simulatedTicks - (int)currentGap["startTick"]!;
            currentGap["durationSeconds"] = Math.Round((int)currentGap["durationTicks"]! / (double)tickRate, 2);
            downtimeGaps.Add(currentGap);
        }

        var deadZoneThresholdTicks = 3 * tickRate;
        foreach (var gap in downtimeGaps)
        {
            if ((int)gap["durationTicks"]! >= deadZoneThresholdTicks)
            {
                warnings.Add(new Dictionary<string, object?>
                {
                    ["code"] = "dead_zone",
                    ["severity"] = "warning",
                    ["message"] = $"No combat engagement for {gap["durationTicks"]} ticks ({gap["durationSeconds"]}s).",
                    ["startTick"] = gap["startTick"],
                    ["endTick"] = gap["endTick"],
                    ["durationTicks"] = gap["durationTicks"]
                });
            }
        }

        // Bowel / bark cadence.
        var barksPerMinute = durationMinutes > 1e-6 ? result.Barks.Count / durationMinutes : result.Barks.Count;
        if (barksPerMinute > 15d && result.Barks.Count >= 3)
        {
            warnings.Add(new Dictionary<string, object?>
            {
                ["code"] = "bark_spam",
                ["severity"] = "warning",
                ["message"] = $"Reactive barks fire at {barksPerMinute:0.0}/min ({result.Barks.Count} total)."
            });
        }

        // Objective timing vs par.
        var objectiveTiming = new List<Dictionary<string, object?>>();
        var objectiveCompletion = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (tracker is not null)
        {
            foreach (var progress in tracker.Objectives)
            {
                int? delta = null;
                bool? withinPar = null;
                if (progress.CompletedTick >= 0 && parTicks is > 0)
                {
                    delta = progress.CompletedTick - parTicks.Value;
                    withinPar = progress.CompletedTick <= parTicks.Value;
                }

                objectiveTiming.Add(new Dictionary<string, object?>
                {
                    ["id"] = progress.Id,
                    ["kind"] = ObjectiveKindToken(progress.Definition.Kind),
                    ["primary"] = progress.Definition.Primary,
                    ["state"] = ObjectiveStateToken(progress.State),
                    ["completed"] = progress.Completed,
                    ["failed"] = progress.Failed,
                    ["progress"] = progress.Progress,
                    ["goal"] = progress.Goal,
                    ["completedTick"] = progress.CompletedTick >= 0 ? progress.CompletedTick : null,
                    ["failedTick"] = progress.FailedTick >= 0 ? progress.FailedTick : null,
                    ["parTicks"] = parTicks,
                    ["deltaTicks"] = delta,
                    ["withinPar"] = withinPar
                });
                objectiveCompletion[progress.Id] = new Dictionary<string, object?>
                {
                    ["completedTick"] = progress.CompletedTick >= 0 ? progress.CompletedTick : null,
                    ["parTicks"] = parTicks,
                    ["deltaTicks"] = delta,
                    ["withinPar"] = withinPar,
                    ["state"] = ObjectiveStateToken(progress.State)
                };
            }
        }

        var unitUsageDistribution = new Dictionary<string, int>(
            result.UnitTypePeak.OrderBy(pair => pair.Key, StringComparer.Ordinal),
            StringComparer.Ordinal);
        if (unitUsageDistribution.Count == 0)
        {
            foreach (var group in match.Units.Where(unit => unit.IsAlive).GroupBy(unit => unit.TypeId))
            {
                unitUsageDistribution[group.Key] = group.Count();
            }
        }

        var response = BaseResponse();
        response["ok"] = true;
        response["mapId"] = document.Id;
        response["ticksRequested"] = ticks;
        response["ticksSimulated"] = simulatedTicks;
        response["storyTicks"] = match.StoryTick;
        response["durationTicks"] = simulatedTicks;
        response["durationSeconds"] = Math.Round(durationSeconds, 2);
        response["durationMinutes"] = Math.Round(durationMinutes, 2);
        response["tickRate"] = tickRate;
        response["parTicks"] = parTicks;
        response["outcome"] = OutcomeToken(match.Outcome);
        response["outcomeId"] = tracker?.ResolvedOutcome?.Id;
        response["masteryStatus"] = SerializeMasteryStatus(tracker);
        response["determinismHash"] = match.DeterminismHash();
        response["dialogueCadence"] = new Dictionary<string, object?>
        {
            ["lineCount"] = dialogue.Count,
            ["linesPerMinute"] = Math.Round(linesPerMinute, 2),
            ["maxGapTicks"] = maxDialogueGap,
            ["lines"] = dialogue.ToArray()
        };
        response["dialogueLinesPerMinute"] = Math.Round(linesPerMinute, 2);
        response["dialogueLineCount"] = dialogue.Count;
        response["combatEngagement"] = new Dictionary<string, object?>
        {
            ["bucketTicks"] = tickRate,
            ["buckets"] = combatBuckets.ToArray(),
            ["engagedBuckets"] = engagedBuckets,
            ["totalBuckets"] = totalBuckets,
            ["engagedSeconds"] = Math.Round(engagedBuckets * tickRate / (double)tickRate, 2),
            ["engagementRatio"] = Math.Round(engagedBuckets / (double)totalBuckets, 3),
            ["windows"] = windows.ToArray()
        };
        response["combatEngagementWindows"] = windows.ToArray();
        response["downtimeGaps"] = downtimeGaps.ToArray();
        response["unitUsageDistribution"] = unitUsageDistribution;
        response["unitUsage"] = new Dictionary<string, object?>
        {
            ["distribution"] = unitUsageDistribution,
            ["peakDistribution"] = unitUsageDistribution,
            ["typesSeen"] = result.UnitTypesSeen.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            ["typeCount"] = result.UnitTypesSeen.Count
        };
        response["objectiveCompletion"] = objectiveCompletion;
        response["objectiveCompletionTicks"] = objectiveCompletion.ToDictionary(
            pair => pair.Key,
            pair => pair.Value is Dictionary<string, object?> details
                ? details.GetValueOrDefault("completedTick")
                : null);
        response["objectiveTiming"] = objectiveTiming.ToArray();
        response["objectives"] = tracker?.Objectives.Select(SerializeObjectiveProgress).ToArray()
            ?? Array.Empty<Dictionary<string, object?>>();
        response["barkFrequency"] = new Dictionary<string, object?>
        {
            ["count"] = result.Barks.Count,
            ["barksPerMinute"] = Math.Round(barksPerMinute, 2),
            ["barks"] = result.Barks.Select(entry => new Dictionary<string, object?>
            {
                ["tick"] = entry.SimTick,
                ["storyTick"] = entry.StoryTick,
                ["barkId"] = entry.Bark.BarkId,
                ["speaker"] = entry.Bark.Speaker,
                ["text"] = entry.Bark.Text
            }).ToArray()
        };
        response["barksPerMinute"] = Math.Round(barksPerMinute, 2);
        response["warnings"] = warnings.ToArray();
        response["warningCount"] = warnings.Count;
        response["hasWarnings"] = warnings.Count > 0;
        response["deadZoneThresholdTicks"] = deadZoneThresholdTicks;
        return response;
    }

    // ---------------------------------------------------------------------
    // Tier 2: audit_campaign_continuity
    // ---------------------------------------------------------------------

    private object AuditCampaignContinuity(ToolArgs args)
    {
        var manifest = ResolveManifestForArgs(args, out var manifestPath);
        var audit = BuildCampaignAudit(manifest, manifestPath, args);
        var response = BaseResponse();
        response["ok"] = audit.ErrorCount == 0;
        response["errorCount"] = audit.ErrorCount;
        response["warningCount"] = audit.WarningCount;
        response["errors"] = audit.Issues.Where(issue => issue.Severity == "error").Select(SerializeAuditIssue).ToArray();
        response["warnings"] = audit.Issues.Where(issue => issue.Severity == "warning").Select(SerializeAuditIssue).ToArray();
        response["issues"] = audit.Issues.Select(SerializeAuditIssue).ToArray();
        response["manifest"] = audit.Manifest is null ? null : SerializeCampaignManifest(audit.Manifest);
        response["missionCount"] = audit.MissionCount;
        response["mapCount"] = audit.MapCount;
        response["maps"] = audit.Maps.ToArray();
        response["rosterReveal"] = audit.RosterReveal.ToArray();
        response["rosterRevealOrder"] = audit.RosterReveal
            .GroupBy(entry => entry["race"]?.ToString() ?? string.Empty, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(entry => new Dictionary<string, object?>
                {
                    ["kind"] = entry["kind"],
                    ["id"] = entry["id"],
                    ["missionId"] = entry["missionId"],
                    ["order"] = entry["order"]
                }).ToArray());
        response["hingeEvents"] = audit.HingeEvents.ToArray();
        response["hingeEventLandmarks"] = audit.HingeEvents.ToArray();
        response["ledgerFlags"] = audit.LedgerFlags.ToArray();
        response["ledgerCoverage"] = audit.LedgerFlags
            .ToDictionary(
                entry => entry["flag"]?.ToString() ?? string.Empty,
                entry => entry["covered"] is true);
        response["assets"] = audit.Assets;
        response["assetExistence"] = audit.Assets;
        response["coordinates"] = audit.Coordinates;
        var duplicateMapIds = audit.Coordinates.TryGetValue("duplicateMapIds", out var rawDuplicateMapIds) &&
                             rawDuplicateMapIds is string[] duplicateArray
            ? duplicateArray
            : Array.Empty<string>();
        response["uniqueMapCoordinates"] = duplicateMapIds.Length == 0;
        var duplicateRegionCount = audit.Coordinates.TryGetValue("duplicateRegions", out var rawDuplicateRegions) &&
                                   rawDuplicateRegions is Dictionary<string, object?>[] duplicateRegionArray
            ? duplicateRegionArray.Length
            : 0;
        response["uniqueRegionCoordinates"] = duplicateRegionCount == 0;
        return response;
    }

    private static Dictionary<string, object?> SerializeAuditIssue(CampaignAuditIssue issue)
    {
        var data = new Dictionary<string, object?>
        {
            ["severity"] = issue.Severity,
            ["code"] = issue.Code,
            ["message"] = issue.Message
        };
        AddIfNotNull(data, "mapId", issue.MapId);
        AddIfNotNull(data, "entityId", issue.EntityId);
        return data;
    }

    // ---------------------------------------------------------------------
    // Tier 2: generate_storyboard_report
    // ---------------------------------------------------------------------

    private object GenerateStoryboardReport(ToolArgs args)
    {
        var campaign = args.GetBool("campaign", false) ||
                       string.Equals(args.GetString("scope"), "campaign", StringComparison.OrdinalIgnoreCase);
        var missionId = args.GetString("missionId") ?? args.GetString("mapId");
        var outputPath = args.GetString("outputPath") ?? args.GetString("path");
        string markdown;
        string scope;
        int missionCount;

        if (campaign)
        {
            var manifest = ResolveManifestForArgs(args, out var manifestPath);
            if (manifest is null)
            {
                throw new McpToolException("generate_storyboard_report campaign scope requires a campaign manifest.");
            }

            var resolved = ResolveCampaignMissions(manifest, manifestPath, args, out _, out _);
            var builder = new StringBuilder();
            builder.AppendLine($"# Campaign Storyboard Dossier — {manifest.Title}");
            builder.AppendLine();
            builder.AppendLine($"Author: {manifest.Author}  ");
            builder.AppendLine($"Version: {manifest.Version}  ");
            builder.AppendLine($"Missions: {resolved.Count}  ");
            builder.AppendLine();
            if (!string.IsNullOrWhiteSpace(manifest.Description))
            {
                builder.AppendLine(manifest.Description);
                builder.AppendLine();
            }

            builder.AppendLine("## Campaign Summary");
            builder.AppendLine();
            builder.AppendLine("| Order | Mission | Race | Act | Map | Title |");
            builder.AppendLine("| --- | --- | --- | --- | --- | --- |");
            foreach (var entry in resolved.OrderBy(entry => entry.Mission.Order))
            {
                var title = entry.Document?.Story?.Title ?? entry.Mission.Id;
                builder.AppendLine(
                    $"| {entry.Mission.Order} | {entry.Mission.Id} | {entry.Mission.Race} | {entry.Mission.Act} | {entry.Mission.MapId} | {title} |");
            }

            builder.AppendLine();
            MapDocument? previous = null;
            foreach (var entry in resolved.OrderBy(entry => entry.Mission.Order))
            {
                var document = entry.Document;
                if (document is null)
                {
                    builder.AppendLine($"## Mission {entry.Mission.Id}");
                    builder.AppendLine();
                    builder.AppendLine($"_Map '{entry.Mission.MapId}' could not be resolved: {entry.Error}_");
                    builder.AppendLine();
                    continue;
                }

                builder.AppendLine($"## Mission {entry.Mission.Order} — {document.Story?.Title ?? entry.Mission.Id}");
                builder.AppendLine();
                AppendMissionStoryboard(builder, document, previous, entry.Mission);
                previous = document;
            }

            markdown = builder.ToString();
            scope = "campaign";
            missionCount = resolved.Count;
        }
        else
        {
            MapDocument? document = null;
            CampaignManifestDefinition? manifest = null;
            CampaignManifestMission? mission = null;
            string? manifestPath = args.GetString("manifestPath");
            var resolvedPrevious = new Dictionary<string, ResolvedMissionMap>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(missionId))
            {
                manifest = ResolveManifestForArgs(args, out manifestPath);
                if (manifest is not null)
                {
                    mission = manifest.Missions?.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, missionId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(candidate.MapId, missionId, StringComparison.OrdinalIgnoreCase));
                    var resolved = ResolveCampaignMissions(manifest, manifestPath, args, out _, out _);
                    foreach (var entry in resolved)
                    {
                        resolvedPrevious[entry.Mission.Id] = entry;
                    }

                    if (mission is not null)
                    {
                        document = resolved.FirstOrDefault(entry =>
                            string.Equals(entry.Mission.Id, mission.Id, StringComparison.Ordinal))?.Document;
                    }
                    else
                    {
                        document = resolved.FirstOrDefault(entry =>
                            string.Equals(entry.Mission.MapId, missionId, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(entry.Document?.Id, missionId, StringComparison.OrdinalIgnoreCase))?.Document;
                    }
                }
                else
                {
                    var current = _session.Document;
                    if (string.Equals(current.Id, missionId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(current.Story?.MissionId, missionId, StringComparison.OrdinalIgnoreCase))
                    {
                        document = current;
                    }
                }

                if (document is null)
                {
                    throw new McpToolException($"Mission/map '{missionId}' could not be resolved.");
                }
            }
            else
            {
                document = _session.Document;
            }

            MapDocument? previous = null;
            if (mission is not null && manifest?.Missions is not null)
            {
                var ordered = manifest.Missions.OrderBy(candidate => candidate.Order).ToList();
                var index = ordered.FindIndex(candidate =>
                    string.Equals(candidate.Id, mission.Id, StringComparison.Ordinal));
                if (index > 0)
                {
                    var previousMission = ordered[index - 1];
                    if (resolvedPrevious.TryGetValue(previousMission.Id, out var previousEntry))
                    {
                        previous = previousEntry.Document;
                    }
                }
            }

            var title = document.Story?.Title ?? document.Name;
            var builder = new StringBuilder();
            builder.AppendLine($"# Storyboard Dossier — {title}");
            builder.AppendLine();
            AppendMissionStoryboard(builder, document, previous, mission);
            markdown = builder.ToString();
            scope = "mission";
            missionCount = 1;
        }

        string? writtenPath = null;
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            writtenPath = Path.IsPathRooted(outputPath!)
                ? Path.GetFullPath(outputPath!)
                : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), outputPath!));
            var directory = Path.GetDirectoryName(writtenPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(writtenPath, markdown);
        }

        var response = BaseResponse();
        response["ok"] = true;
        response["scope"] = scope;
        response["missionCount"] = missionCount;
        response["mimeType"] = "text/markdown";
        response["markdown"] = markdown;
        response["report"] = markdown;
        response["path"] = writtenPath;
        response["bytes"] = Encoding.UTF8.GetByteCount(markdown);
        return response;
    }

    private static void AppendMissionStoryboard(
        StringBuilder builder,
        MapDocument document,
        MapDocument? previous,
        CampaignManifestMission? mission)
    {
        var story = document.Story;
        builder.AppendLine("### Mission Sheet");
        builder.AppendLine();
        builder.AppendLine("| Field | Value |");
        builder.AppendLine("| --- | --- |");
        builder.AppendLine($"| Mission ID | {(story?.MissionId ?? mission?.Id ?? document.Id)} |");
        builder.AppendLine($"| Map ID | {document.Id} |");
        builder.AppendLine($"| Title | {story?.Title ?? document.Name} |");
        builder.AppendLine($"| Campaign Group | {story?.CampaignGroup ?? mission?.Group ?? string.Empty} |");
        builder.AppendLine($"| Act | {story?.Act ?? mission?.Act ?? string.Empty} |");
        builder.AppendLine($"| Order | {story?.Order ?? mission?.Order ?? 0} |");
        builder.AppendLine($"| Race | {story?.Race ?? mission?.Race ?? string.Empty} |");
        builder.AppendLine($"| Enemy Race | {story?.EnemyRace ?? string.Empty} |");
        builder.AppendLine($"| AI Difficulty | {story?.AiDifficulty ?? string.Empty} |");
        builder.AppendLine($"| Par Ticks | {story?.ParTicks?.ToString(CultureInfo.InvariantCulture) ?? string.Empty} |");
        builder.AppendLine($"| Hinge Event | {story?.HingeEventId ?? string.Empty} |");
        builder.AppendLine($"| Level Kind | {story?.LevelKind ?? string.Empty} |");
        builder.AppendLine();
        if (!string.IsNullOrWhiteSpace(story?.Briefing))
        {
            builder.AppendLine("**Briefing:**");
            builder.AppendLine();
            builder.AppendLine(story!.Briefing);
            builder.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(story?.StoryRecap))
        {
            builder.AppendLine("**Story Recap:**");
            builder.AppendLine();
            builder.AppendLine(story!.StoryRecap);
            builder.AppendLine();
        }

        if (story?.Outcomes is not null && story.Outcomes.Count > 0)
        {
            builder.AppendLine("### Outcomes");
            builder.AppendLine();
            builder.AppendLine("| Id | Name | Requires Objectives | Next Mission | Ledger Flags |");
            builder.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var outcome in story.Outcomes)
            {
                var flags = outcome.GrantLedgerFlags is null
                    ? string.Empty
                    : string.Join(", ", outcome.GrantLedgerFlags.Select(pair => $"{pair.Key}={pair.Value}"));
                builder.AppendLine(
                    $"| {outcome.Id} | {outcome.Name} | {string.Join(", ", outcome.RequirementIds)} | {outcome.NextMissionId ?? string.Empty} | {flags} |");
            }

            builder.AppendLine();
        }

        builder.AppendLine("### Beat Sheet");
        builder.AppendLine();
        if (document.StorySequences.Count == 0)
        {
            builder.AppendLine("_No story sequences authored._");
            builder.AppendLine();
        }
        else
        {
            builder.AppendLine("| Sequence | At Tick | Step | Condition | Summary |");
            builder.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var sequence in document.StorySequences)
            {
                foreach (var step in sequence.StepList.OrderBy(step => step.AtTick))
                {
                    var summary = SummarizeStoryStep(step);
                    var condition = step.Condition is null ? string.Empty : FormatStepCondition(step.Condition);
                    builder.AppendLine(
                        $"| {sequence.Id} | {step.AtTick} | {SequenceStepKindToken(step.Kind)} | {EscapeMarkdown(condition)} | {EscapeMarkdown(summary)} |");
                }
            }

            builder.AppendLine();
        }

        builder.AppendLine("### Dialogue Script");
        builder.AppendLine();
        var hasDialogue = false;
        foreach (var sequence in document.StorySequences)
        {
            var dialogueSteps = sequence.StepList
                .Where(step => step.Kind == StorySequenceStepKind.Dialogue)
                .OrderBy(step => step.AtTick)
                .ToArray();
            if (dialogueSteps.Length == 0)
            {
                continue;
            }

            hasDialogue = true;
            builder.AppendLine($"**Sequence `{sequence.Id}` — {sequence.Name}**");
            builder.AppendLine();
            foreach (var step in dialogueSteps)
            {
                builder.AppendLine(
                    $"- `{step.AtTick}` **{step.Speaker ?? "Narrator"}** ({step.PortraitOrFlipbookId ?? "fallback"}): {step.Text ?? string.Empty}");
            }

            builder.AppendLine();
        }

        foreach (var bark in document.StoryBarks)
        {
            hasDialogue = true;
            builder.AppendLine(
                $"- **Bark [{BarkEventKindToken(bark.EventKind)}]** **{bark.Speaker}** ({bark.PortraitOrFlipbookId ?? "fallback"}): {bark.Text}");
        }

        if (!hasDialogue)
        {
            builder.AppendLine("_No dialogue script authored._");
        }

        builder.AppendLine();

        builder.AppendLine("### Shot List");
        builder.AppendLine();
        if (document.CameraShots.Count == 0)
        {
            builder.AppendLine("_No camera shots authored._");
            builder.AppendLine();
        }
        else
        {
            builder.AppendLine("| Id | Mode | Duration | Target | Look At | Keyframes | Eye Ratio | Flags |");
            builder.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var shot in document.CameraShots)
            {
                var flags = new List<string>();
                if (shot.Letterbox) flags.Add("letterbox");
                if (shot.SuppressHud) flags.Add("suppressHud");
                if (shot.IgnoreFog) flags.Add("ignoreFog");
                if (shot.Follow) flags.Add("follow");
                if (shot.Shake) flags.Add("shake");
                if (shot.PipInset) flags.Add("pipInset");
                builder.AppendLine(
                    $"| {shot.Id} | {CameraShotModeToken(shot.Mode)} | {shot.DurationTicks} | {EscapeMarkdown(FormatCameraTarget(shot.Target))} | {EscapeMarkdown(FormatCameraTarget(shot.LookAt))} | {shot.Keyframes?.Count ?? 0} | {shot.EyeHeightRatio.ToString("0.##", CultureInfo.InvariantCulture)} | {string.Join(", ", flags)} |");
            }

            builder.AppendLine();
        }

        builder.AppendLine("### Objective Tree");
        builder.AppendLine();
        if (document.Objectives.Count == 0)
        {
            builder.AppendLine("_No objectives authored._");
            builder.AppendLine();
        }
        else
        {
            var children = document.Objectives
                .Where(objective => objective.RequirementIds.Count == 0)
                .ToArray();
            var rendered = new HashSet<string>(StringComparer.Ordinal);
            foreach (var root in children)
            {
                AppendObjectiveTree(builder, document.Objectives, root, 0, rendered);
            }

            foreach (var leftover in document.Objectives.Where(objective => !rendered.Contains(objective.Id)))
            {
                AppendObjectiveTree(builder, document.Objectives, leftover, 0, rendered);
            }

            builder.AppendLine();
            builder.AppendLine("| Objective | Kind | Primary/Bonus | Target | Requires |");
            builder.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (var objective in document.Objectives)
            {
                var target = objective.Kind switch
                {
                    StoryObjectiveKind.SurviveTicks => $"{objective.TargetTicks} ticks",
                    StoryObjectiveKind.CustomCounter => $"{objective.VariableName} / {objective.TargetCount}",
                    _ => objective.TargetCount > 0
                        ? $"{objective.TargetCount}"
                        : objective.AreaId ?? objective.TargetTag ?? objective.UnitTypeId ?? objective.BuildingTypeId ?? string.Empty
                };
                builder.AppendLine(
                    $"| {objective.Id} — {EscapeMarkdown(objective.Description)} | {ObjectiveKindToken(objective.Kind)} | {(objective.Primary ? "Primary" : "Bonus")} | {EscapeMarkdown(target)} | {string.Join(", ", objective.RequirementIds)} |");
            }

            builder.AppendLine();
        }

        builder.AppendLine("### Roster Delta");
        builder.AppendLine();
        var previousRosters = previous?.PlayerSlots
            .GroupBy(slot => slot.Slot)
            .ToDictionary(group => group.Key, group => group.First().Roster);
        if (document.PlayerSlots.Count == 0)
        {
            builder.AppendLine("_No player slots configured._");
            builder.AppendLine();
        }
        else
        {
            foreach (var slot in document.PlayerSlots.OrderBy(slot => slot.Slot))
            {
                builder.AppendLine($"**Slot {slot.Slot}** — {(slot.Roster is null ? "unrestricted" : "restricted allowlist")}");
                if (slot.Roster is null)
                {
                    builder.AppendLine();
                    continue;
                }

                string[] added = Array.Empty<string>();
                string[] removed = Array.Empty<string>();
                var currentSet = FlattenRoster(slot.Roster);
                if (previousRosters is not null &&
                    previousRosters.TryGetValue(slot.Slot, out var previousRoster) &&
                    previousRoster is not null)
                {
                    var previousSet = FlattenRoster(previousRoster);
                    added = currentSet.Except(previousSet, StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray();
                    removed = previousSet.Except(currentSet, StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray();
                }

                builder.AppendLine($"- Units: {string.Join(", ", slot.Roster.Units ?? Array.Empty<string>())}");
                builder.AppendLine($"- Buildings: {string.Join(", ", slot.Roster.Buildings ?? Array.Empty<string>())}");
                builder.AppendLine($"- Upgrades: {string.Join(", ", slot.Roster.Upgrades ?? Array.Empty<string>())}");
                builder.AppendLine($"- Addons: {string.Join(", ", slot.Roster.Addons ?? Array.Empty<string>())}");
                if (previousRosters is not null)
                {
                    builder.AppendLine($"- New this mission: {(added.Length == 0 ? "(none)" : string.Join(", ", added))}");
                    builder.AppendLine($"- Removed from previous: {(removed.Length == 0 ? "(none)" : string.Join(", ", removed))}");
                }

                builder.AppendLine();
            }
        }

        var storyUnits = document.PreplacedUnits
            .Where(unit => unit.StoryRole is not null || unit.DisplayName is not null)
            .ToArray();
        if (storyUnits.Length > 0)
        {
            builder.AppendLine("**Story Units**");
            builder.AppendLine();
            foreach (var unit in storyUnits)
            {
                builder.AppendLine(
                    $"- `{unit.Id}` {unit.DisplayName ?? unit.Id} ({StoryUnitRoleToken(unit.StoryRole ?? StoryUnitRole.Guest)}, `{unit.UnitTypeId}`)");
            }

            builder.AppendLine();
        }

        if (document.Props.Count > 0 || document.QuietZones.Count > 0)
        {
            builder.AppendLine("### World, Props & Quiet Zones");
            builder.AppendLine();
            foreach (var prop in document.Props)
            {
                builder.AppendLine(
                    $"- Prop `{prop.Id}` ({prop.PropKind}) at ({prop.Position.X:0.##},{prop.Position.Y:0.##}) scale {prop.Scale:0.##} {(prop.Blocking ? "blocking" : "decorative")}");
            }

            foreach (var zone in document.QuietZones)
            {
                builder.AppendLine(
                    $"- Quiet Zone `{zone.Id}` ({zone.Shape}, {QuietZoneEffectToken(zone.Effect)}, severity {zone.Severity:0.##})");
            }

            builder.AppendLine();
        }
    }

    private static void AppendObjectiveTree(
        StringBuilder builder,
        IReadOnlyList<StoryObjectiveDefinition> objectives,
        StoryObjectiveDefinition objective,
        int depth,
        HashSet<string> rendered)
    {
        if (!rendered.Add(objective.Id))
        {
            return;
        }

        var indent = new string(' ', depth * 2);
        builder.AppendLine(
            $"{indent}- **{objective.Id}** ({(objective.Primary ? "Primary" : "Bonus")}, {ObjectiveKindToken(objective.Kind)}): {objective.Description}");
        var children = objectives.Where(candidate =>
            candidate.RequirementIds.Contains(objective.Id, StringComparer.Ordinal));
        foreach (var child in children)
        {
            AppendObjectiveTree(builder, objectives, child, depth + 1, rendered);
        }
    }

    private static IEnumerable<string> FlattenRoster(ScenarioRosterRestriction roster)
    {
        foreach (var id in roster.Units ?? Array.Empty<string>()) yield return "units:" + id;
        foreach (var id in roster.Buildings ?? Array.Empty<string>()) yield return "buildings:" + id;
        foreach (var id in roster.Upgrades ?? Array.Empty<string>()) yield return "upgrades:" + id;
        foreach (var id in roster.Addons ?? Array.Empty<string>()) yield return "addons:" + id;
    }

    private static string SummarizeStoryStep(StorySequenceStepDefinition step)
    {
        return step.Kind switch
        {
            StorySequenceStepKind.Dialogue => $"{step.Speaker ?? "Narrator"}: {step.Text}",
            StorySequenceStepKind.Choice => $"{step.Text} [{string.Join(" / ", step.Options?.Select(option => option.Id) ?? step.OptionsIds ?? Array.Empty<string>())}]",
            StorySequenceStepKind.CameraShot => $"Camera shot {step.ShotId}",
            StorySequenceStepKind.EndCameraShot => "End camera shot",
            StorySequenceStepKind.UnitFace => $"Face {step.UnitId ?? step.TargetId ?? step.TargetTag} toward {step.LookAtAreaId ?? step.LookAtPoint?.ToString() ?? "point"}",
            StorySequenceStepKind.UnitAnimate => $"Animate {step.UnitId ?? step.TargetId ?? step.TargetTag} clip {step.Clip}",
            StorySequenceStepKind.UnitMovePath => $"Move {step.UnitId ?? step.TargetId ?? step.TargetTag} ({step.Path?.Count ?? 0} waypoints)",
            StorySequenceStepKind.SetUnitInvulnerable => $"Invulnerable {step.UnitId ?? step.TargetId} = {step.Invulnerable}",
            StorySequenceStepKind.TransferOwnership => $"Transfer {step.UnitId ?? step.TargetId} -> {step.Owner}",
            StorySequenceStepKind.SetAiPaused => $"Pause AI {step.Owner ?? step.TargetId} = {step.Paused}",
            StorySequenceStepKind.ObjectiveAdd => $"Add objective {step.ObjectiveId ?? step.TargetId}",
            StorySequenceStepKind.ObjectiveComplete => $"Complete objective {step.ObjectiveId ?? step.TargetId}",
            StorySequenceStepKind.ObjectiveFail => $"Fail objective {step.ObjectiveId ?? step.TargetId}",
            StorySequenceStepKind.SetVariable => $"{step.VariableName} {step.Op ?? "set"} {step.Value}",
            StorySequenceStepKind.SetCampaignFlag => $"Ledger {step.FlagName} {step.Op ?? "set"} {step.Value}",
            StorySequenceStepKind.UnlockRoster => $"Unlock {step.RosterKind} {string.Join(", ", step.RosterIds ?? Array.Empty<string>())}",
            StorySequenceStepKind.ModifyTerrain => $"Terrain {step.AreaId} -> {step.TerrainKind}",
            StorySequenceStepKind.SetQuietZone => $"Quiet zone {step.QuietZoneId} {step.Action}",
            StorySequenceStepKind.MusicMood => $"Music mood {step.Mood}",
            StorySequenceStepKind.Atmosphere => $"Atmosphere {step.Biome} quiet={step.QuietIntensity}",
            StorySequenceStepKind.VfxCue => $"VFX {step.VfxKind} at {step.TargetId ?? step.AreaId}",
            StorySequenceStepKind.Sfx => $"SFX {step.SfxId}",
            StorySequenceStepKind.Fade => $"Fade {step.Enabled} {step.Color}",
            StorySequenceStepKind.Hud => $"HUD visible {step.Enabled}",
            StorySequenceStepKind.Letterbox => $"Letterbox {step.Enabled}",
            StorySequenceStepKind.Wait => $"Wait {step.DurationTicks} ticks",
            _ => step.Kind.ToString()
        };
    }

    private static string FormatStepCondition(StoryStepCondition condition)
    {
        return condition.Kind switch
        {
            StoryStepConditionKind.IfVariable => $"if {condition.VariableName} == {condition.Value}",
            StoryStepConditionKind.IfCampaignFlag => $"if flag {condition.FlagName ?? condition.VariableName} == {condition.Value}",
            StoryStepConditionKind.IfObjectiveState => $"if objective {condition.ObjectiveId} is {condition.ObjectiveState}",
            StoryStepConditionKind.IfDifficulty => $"if difficulty is {condition.Difficulty}",
            _ => condition.Kind.ToString()
        };
    }

    private static string FormatCameraTarget(StoryCameraTarget? target)
    {
        if (target is null)
        {
            return string.Empty;
        }

        return target.Kind switch
        {
            StoryCameraTargetKind.Unit => $"unit:{target.UnitId}",
            StoryCameraTargetKind.Tag => $"tag:{target.Tag}",
            StoryCameraTargetKind.Area => $"area:{target.AreaId}",
            StoryCameraTargetKind.Prop => $"prop:{target.PropId}",
            StoryCameraTargetKind.Point => $"point:{target.Point}",
            _ => target.Kind.ToString()
        };
    }

    private static string EscapeMarkdown(string value) =>
        value.Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}
