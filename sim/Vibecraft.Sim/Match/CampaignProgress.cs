using System.Text.Json;

namespace Vibecraft.Sim.Match;

public sealed class CampaignProgress
{
    private readonly Dictionary<string, string> _missionOutcomes = new(StringComparer.Ordinal);

    public int SchemaVersion { get; set; } = 2;

    public HashSet<string> CompletedMissionIds { get; } = new(StringComparer.Ordinal);

    public string? LastSelectedMissionId { get; set; }

    public IReadOnlyDictionary<string, string> MissionOutcomes => _missionOutcomes;

    public Dictionary<string, int> LedgerFlags { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, CampaignDifficulty> MissionDifficulties { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, MissionMasteryRecord> MissionMastery { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, IReadOnlyList<string>> SelectedDoctrines { get; } = new(StringComparer.Ordinal);

    public HashSet<string> SeenIntermissions { get; } = new(StringComparer.Ordinal);

    public HashSet<string> CompletedTrials { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// True for migrated Release A saves that already cleared 05a/05b before
    /// Release B inserted the 05a2/05b2 branch-deepening chapters. Such saves
    /// unlock 05a2/05b2 from their completed parent and never lose access to 06.
    /// </summary>
    public bool LegacyBranchUnlock { get; set; }

    public bool IsCompleted(string missionId) => CompletedMissionIds.Contains(missionId);

    public void MarkCompleted(string missionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(missionId);
        CompletedMissionIds.Add(missionId);
    }

    public string? GetOutcome(string missionId) =>
        _missionOutcomes.TryGetValue(missionId, out var outcomeId) ? outcomeId : null;

    public void RecordOutcome(string missionId, string? outcomeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(missionId);
        if (string.IsNullOrWhiteSpace(outcomeId))
        {
            _missionOutcomes.Remove(missionId);
            return;
        }

        _missionOutcomes[missionId] = outcomeId;
    }

    public void SetLedgerFlag(string flagName, int value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flagName);
        LedgerFlags[flagName] = value;
    }

    /// <summary>
    /// Builds the read-only campaign variable map passed into
    /// <see cref="MatchSimulation"/> at mission launch: every persisted
    /// Hearthline Ledger flag plus <c>campaign.completed.&lt;missionId&gt; = 1</c>
    /// for every completed mission (enabling Cross-Perspective Perspective Echoes).
    /// </summary>
    public IReadOnlyDictionary<string, int> BuildCampaignLedgerFlags()
    {
        var merged = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var pair in LedgerFlags)
        {
            merged[pair.Key] = pair.Value;
        }

        foreach (var missionId in CompletedMissionIds.OrderBy(id => id, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(missionId))
            {
                continue;
            }

            merged["campaign.completed." + missionId] = 1;
        }

        return new Dictionary<string, int>(merged, StringComparer.Ordinal);
    }

    public bool IsAnyRaceArcCompleted()
    {
        foreach (var missionId in CompletedMissionIds)
        {
            var suffix = missionId.Contains('.') ? missionId[(missionId.LastIndexOf('.') + 1)..] : missionId;
            if (string.Equals(suffix, "06", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public void RecordCompletedTrial(string trialId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(trialId);
        CompletedTrials.Add(trialId);
    }

    /// <summary>Number of completed race missions that earned a bonus objective (ideal outcome or ideal mastery).</summary>
    public int BonusObjectiveCount(CampaignCatalog catalog, string raceId)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var count = 0;
        foreach (var mission in catalog.GetMissionsForGroup(raceId))
        {
            if (!IsCompleted(mission.Id))
            {
                continue;
            }

            var idealMastery = MissionMastery.TryGetValue(mission.Id, out var mastery) && mastery.Ideal;
            var outcomeId = GetOutcome(mission.Id);
            var outcome = outcomeId is null ? null : mission.FindOutcome(outcomeId);
            var idealOutcome = outcome is not null && outcome.RequiresObjectiveIds.Count > 0;
            if (idealMastery || idealOutcome)
            {
                count++;
            }
        }

        return count;
    }

    public void RecordDifficulty(string missionId, CampaignDifficulty difficulty)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(missionId);
        MissionDifficulties[missionId] = difficulty;
    }

    public void RecordMastery(string missionId, MissionMasteryRecord record)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(missionId);
        ArgumentNullException.ThrowIfNull(record);
        if (MissionMastery.TryGetValue(missionId, out var existing))
        {
            var bestTicks = existing.BestTicks is int oldBest && record.BestTicks is int newBest
                ? Math.Min(oldBest, newBest)
                : record.BestTicks ?? existing.BestTicks;
            MissionMastery[missionId] = new MissionMasteryRecord(
                Ideal: existing.Ideal || record.Ideal,
                Unbroken: existing.Unbroken || record.Unbroken,
                SwiftDraft: existing.SwiftDraft || record.SwiftDraft,
                BestTicks: bestTicks);
            return;
        }

        MissionMastery[missionId] = record;
    }

    public int GetLedgerFlag(string flagName) =>
        LedgerFlags.TryGetValue(flagName, out var value) ? value : 0;

    public bool IsUnlocked(CampaignCatalog catalog, string missionId)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (IsCompleted(missionId))
        {
            return true;
        }

        if (missionId.EndsWith(".00", StringComparison.Ordinal))
        {
            if (string.Equals(missionId, "finale.00", StringComparison.Ordinal))
            {
                var finale = catalog.GetMission("finale.00");
                if (finale.RequiredMissionIds.Count > 0)
                {
                    return finale.RequiredMissionIds.All(IsCompleted);
                }

                if (catalog.Missions.Any(candidate => string.Equals(candidate.Id, "finale.01", StringComparison.Ordinal)))
                {
                    return IsCompleted("finale.01") || IsUnlocked(catalog, "finale.01");
                }
            }
            else
            {
                return true;
            }
        }

        var mission = catalog.GetMission(missionId);

        var racePrefix = missionId.Contains('.') ? missionId[..missionId.IndexOf('.')] : mission.EffectiveGroupId;

        // Release B migration: completing 06 unlocks both branch-deepening
        // chapters for replays; a completed 05a/05b unlocks its own 05a2/05b2.
        if (IsDeepBranchMission(missionId))
        {
            var parentId = missionId[..^1];
            if (catalog.Missions.Any(candidate => string.Equals(candidate.Id, parentId, StringComparison.Ordinal)) &&
                IsCompleted(parentId))
            {
                return true;
            }

            var endingId = racePrefix + ".06";
            if (catalog.Missions.Any(candidate => string.Equals(candidate.Id, endingId, StringComparison.Ordinal)) &&
                IsCompleted(endingId))
            {
                return true;
            }
        }

        // Release B migration: old saves that completed 05a/05b keep 06
        // unlocked while also unlocking their 05a2/05b2 deepening mission.
        if (string.Equals(missionId, racePrefix + ".06", StringComparison.Ordinal))
        {
            if (IsCompleted(racePrefix + ".05a2") || IsCompleted(racePrefix + ".05b2"))
            {
                return true;
            }

            if (LegacyBranchUnlock &&
                (IsCompleted(racePrefix + ".05a") || IsCompleted(racePrefix + ".05b")))
            {
                return true;
            }
        }

        var outcomeUnlocks = catalog.GetUnlockingOutcomes(missionId);
        if (outcomeUnlocks.Count > 0)
        {
            if (outcomeUnlocks.Any(unlock =>
                    IsCompleted(unlock.Mission.Id) &&
                    string.Equals(GetOutcome(unlock.Mission.Id), unlock.Outcome.Id, StringComparison.Ordinal)))
            {
                return true;
            }

            // Outcome chains that only ever lead to this same next mission (e.g.
            // prologue -> 01 or 05a/05b -> 06) unlock once the source mission is
            // completed, even if an outcome id was not recorded (migrated saves).
            // True branch forks (04 -> 05a/05b) still require the matching outcome.
            if (outcomeUnlocks.All(unlock =>
                    unlock.Mission.MissionOutcomes
                        .Select(outcome => outcome.NextMissionId)
                        .Where(next => !string.IsNullOrWhiteSpace(next))
                        .Distinct(StringComparer.Ordinal)
                        .Count() <= 1))
            {
                return outcomeUnlocks.Any(unlock => IsCompleted(unlock.Mission.Id));
            }

            return false;
        }

        if (mission.RequiredMissionIds.Count > 0)
        {
            return mission.RequiredMissionIds.All(IsCompleted);
        }

        if (IsDeepBranchMission(missionId))
        {
            var parentId = missionId[..^1];
            if (catalog.Missions.Any(candidate => string.Equals(candidate.Id, parentId, StringComparison.Ordinal)))
            {
                return IsCompleted(parentId);
            }
        }

        var groupMissions = catalog.GetMissionsForGroup(mission.EffectiveGroupId);
        for (var i = 0; i < groupMissions.Count; i++)
        {
            if (groupMissions[i].Id != missionId)
            {
                continue;
            }

            if (i == 0)
            {
                return true;
            }

            if (missionId.EndsWith(".06", StringComparison.Ordinal))
            {
                var branchPrefix = mission.EffectiveGroupId + ".05";
                var branchMissions = groupMissions
                    .Take(i)
                    .Where(candidate =>
                        candidate.Id.StartsWith(branchPrefix, StringComparison.Ordinal) ||
                        candidate.Id.Contains(".05a", StringComparison.Ordinal) ||
                        candidate.Id.Contains(".05b", StringComparison.Ordinal))
                    .ToArray();
                if (branchMissions.Length > 0)
                {
                    return branchMissions.Any(candidate => IsCompleted(candidate.Id));
                }
            }

            return IsCompleted(groupMissions[i - 1].Id);
        }

        return false;
    }

    private static bool IsDeepBranchMission(string missionId)
    {
        var suffix = missionId.Contains('.') ? missionId[(missionId.LastIndexOf('.') + 1)..] : missionId;
        return suffix.EndsWith("a2", StringComparison.Ordinal) || suffix.EndsWith("b2", StringComparison.Ordinal);
    }

    public string? GetNextMissionId(CampaignCatalog catalog, string missionId)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var mission = catalog.GetMission(missionId);
        if (mission.MissionOutcomes.Count > 0 && GetOutcome(missionId) is { } outcomeId)
        {
            var outcome = mission.FindOutcome(outcomeId);
            if (outcome is not null)
            {
                return outcome.NextMissionId;
            }
        }

        var suffix = missionId.Contains('.') ? missionId[(missionId.LastIndexOf('.') + 1)..] : missionId;
        var groupPrefix = missionId.Contains('.') ? missionId[..missionId.IndexOf('.')] : mission.EffectiveGroupId;
        if (suffix is "05a" or "05b")
        {
            var deepeningId = missionId + "2";
            if (catalog.Missions.Any(candidate => string.Equals(candidate.Id, deepeningId, StringComparison.Ordinal)))
            {
                return deepeningId;
            }
        }
        else if (suffix is "05a2" or "05b2")
        {
            var endingId = groupPrefix + ".06";
            if (catalog.Missions.Any(candidate => string.Equals(candidate.Id, endingId, StringComparison.Ordinal)))
            {
                return endingId;
            }
        }

        var groupMissions = catalog.GetMissionsForGroup(mission.EffectiveGroupId);
        for (var i = 0; i < groupMissions.Count; i++)
        {
            if (groupMissions[i].Id == missionId)
            {
                return i + 1 < groupMissions.Count ? groupMissions[i + 1].Id : null;
            }
        }

        return null;
    }
}

public static class CampaignProgressStore
{
    public static CampaignProgress Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var progress = new CampaignProgress();
        if (!File.Exists(path))
        {
            return progress;
        }

        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        var schemaVersion = 1;
        if (root.TryGetProperty("schemaVersion", out var versionElement) &&
            versionElement.ValueKind == JsonValueKind.Number &&
            versionElement.TryGetInt32(out var parsedVersion))
        {
            schemaVersion = parsedVersion;
        }

        progress.SchemaVersion = 2;

        if (root.TryGetProperty("completed", out var completed) && completed.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in completed.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(entry.GetString()))
                {
                    progress.MarkCompleted(entry.GetString()!);
                }
            }
        }

        if (root.TryGetProperty("outcomes", out var outcomes) && outcomes.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in outcomes.EnumerateObject())
            {
                if (!string.IsNullOrWhiteSpace(entry.Name) &&
                    entry.Value.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(entry.Value.GetString()))
                {
                    progress.RecordOutcome(entry.Name, entry.Value.GetString());
                }
            }
        }

        if (root.TryGetProperty("lastMission", out var lastMission) && lastMission.ValueKind == JsonValueKind.String)
        {
            progress.LastSelectedMissionId = lastMission.GetString();
        }

        if (root.TryGetProperty("ledgerFlags", out var ledgerFlags) && ledgerFlags.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in ledgerFlags.EnumerateObject())
            {
                if (!string.IsNullOrWhiteSpace(entry.Name) &&
                    entry.Value.ValueKind == JsonValueKind.Number &&
                    entry.Value.TryGetInt32(out var value))
                {
                    progress.LedgerFlags[entry.Name] = value;
                }
            }
        }

        if (root.TryGetProperty("missionDifficulties", out var difficulties) &&
            difficulties.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in difficulties.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(entry.Name) || entry.Value.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                if (TryParseDifficulty(entry.Value.GetString(), out var difficulty))
                {
                    progress.MissionDifficulties[entry.Name] = difficulty;
                }
            }
        }

        if (root.TryGetProperty("missionMastery", out var mastery) && mastery.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in mastery.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(entry.Name) || entry.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var record = entry.Value;
                progress.MissionMastery[entry.Name] = new MissionMasteryRecord(
                    Ideal: record.TryGetProperty("ideal", out var ideal) && ideal.ValueKind == JsonValueKind.True,
                    Unbroken: record.TryGetProperty("unbroken", out var unbroken) && unbroken.ValueKind == JsonValueKind.True,
                    SwiftDraft: record.TryGetProperty("swiftDraft", out var swift) && swift.ValueKind == JsonValueKind.True,
                    BestTicks: record.TryGetProperty("bestTicks", out var best) &&
                               best.ValueKind == JsonValueKind.Number &&
                               best.TryGetInt32(out var ticks)
                        ? ticks
                        : null);
            }
        }

        if (root.TryGetProperty("selectedDoctrines", out var doctrines) && doctrines.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in doctrines.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(entry.Name) || entry.Value.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                var ids = entry.Value.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString())
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Select(id => id!)
                    .ToArray();
                progress.SelectedDoctrines[entry.Name] = ids;
            }
        }

        if (root.TryGetProperty("seenIntermissions", out var intermissions) &&
            intermissions.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in intermissions.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(entry.GetString()))
                {
                    progress.SeenIntermissions.Add(entry.GetString()!);
                }
            }
        }

        if (root.TryGetProperty("completedTrials", out var trials) && trials.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in trials.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(entry.GetString()))
                {
                    progress.CompletedTrials.Add(entry.GetString()!);
                }
            }
        }

        if (root.TryGetProperty("legacyBranchUnlock", out var legacyBranch) &&
            legacyBranch.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            progress.LegacyBranchUnlock = legacyBranch.GetBoolean();
        }
        else
        {
            // Pre-Release B saves have no migration marker. If they already
            // cleared a 05a/05b branch or 06 ending, keep the old path open.
            progress.LegacyBranchUnlock = progress.CompletedMissionIds.Any(id =>
            {
                var suffix = id.Contains('.') ? id[(id.LastIndexOf('.') + 1)..] : id;
                return suffix is "05a" or "05b" or "06";
            });
        }

        // v1 saves are migrated in-place: schemaVersion becomes 2 and the
        // new collections start empty while every legacy record is preserved.
        if (schemaVersion < 2)
        {
            progress.SchemaVersion = 2;
        }

        return progress;
    }

    public static void Save(string path, CampaignProgress progress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(progress);
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var payload = new
        {
            schemaVersion = 2,
            completed = progress.CompletedMissionIds.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            outcomes = progress.MissionOutcomes
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            lastMission = progress.LastSelectedMissionId,
            ledgerFlags = progress.LedgerFlags
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            missionDifficulties = progress.MissionDifficulties
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => DifficultyToken(pair.Value), StringComparer.Ordinal),
            missionMastery = progress.MissionMastery
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(
                    pair => pair.Key,
                    pair => new
                    {
                        ideal = pair.Value.Ideal,
                        unbroken = pair.Value.Unbroken,
                        swiftDraft = pair.Value.SwiftDraft,
                        bestTicks = pair.Value.BestTicks
                    },
                    StringComparer.Ordinal),
            selectedDoctrines = progress.SelectedDoctrines
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal),
            seenIntermissions = progress.SeenIntermissions.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            completedTrials = progress.CompletedTrials.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            legacyBranchUnlock = progress.LegacyBranchUnlock
        };
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
    }

    private static string DifficultyToken(CampaignDifficulty difficulty) => difficulty switch
    {
        CampaignDifficulty.Story => "story",
        CampaignDifficulty.Standard => "standard",
        CampaignDifficulty.Veteran => "veteran",
        CampaignDifficulty.Master => "master",
        _ => "standard"
    };

    private static bool TryParseDifficulty(string? token, out CampaignDifficulty difficulty)
    {
        var normalized = token?.Replace("_", string.Empty).Trim().ToLowerInvariant();
        switch (normalized)
        {
            case "story":
                difficulty = CampaignDifficulty.Story;
                return true;
            case "standard":
                difficulty = CampaignDifficulty.Standard;
                return true;
            case "veteran":
                difficulty = CampaignDifficulty.Veteran;
                return true;
            case "master":
                difficulty = CampaignDifficulty.Master;
                return true;
            default:
                difficulty = CampaignDifficulty.Standard;
                return false;
        }
    }
}
