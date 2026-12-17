using System.Text.Json;

namespace Vibecraft.Sim.Match;

public sealed class CampaignProgress
{
    private readonly Dictionary<string, string> _missionOutcomes = new(StringComparer.Ordinal);

    public HashSet<string> CompletedMissionIds { get; } = new(StringComparer.Ordinal);

    public string? LastSelectedMissionId { get; set; }

    public IReadOnlyDictionary<string, string> MissionOutcomes => _missionOutcomes;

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

    public bool IsUnlocked(CampaignCatalog catalog, string missionId)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var mission = catalog.GetMission(missionId);
        var outcomeUnlocks = catalog.GetUnlockingOutcomes(missionId);
        if (outcomeUnlocks.Count > 0)
        {
            return outcomeUnlocks.Any(unlock =>
                IsCompleted(unlock.Mission.Id) &&
                string.Equals(GetOutcome(unlock.Mission.Id), unlock.Outcome.Id, StringComparison.Ordinal));
        }

        if (mission.RequiredMissionIds.Count > 0 && !mission.RequiredMissionIds.All(IsCompleted))
        {
            return false;
        }

        var groupMissions = catalog.GetMissionsForGroup(mission.EffectiveGroupId);
        for (var i = 0; i < groupMissions.Count; i++)
        {
            if (groupMissions[i].Id != missionId)
            {
                continue;
            }

            return i == 0 || IsCompleted(groupMissions[i - 1].Id);
        }

        return false;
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
        if (root.TryGetProperty("completed", out var completed) &&
            completed.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in completed.EnumerateArray())
            {
                if (entry.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrWhiteSpace(entry.GetString()))
                {
                    progress.MarkCompleted(entry.GetString()!);
                }
            }
        }

        if (root.TryGetProperty("outcomes", out var outcomes) &&
            outcomes.ValueKind == JsonValueKind.Object)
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

        if (root.TryGetProperty("lastMission", out var lastMission) &&
            lastMission.ValueKind == JsonValueKind.String)
        {
            progress.LastSelectedMissionId = lastMission.GetString();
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
            completed = progress.CompletedMissionIds.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            outcomes = progress.MissionOutcomes
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal),
            lastMission = progress.LastSelectedMissionId
        };
        File.WriteAllText(
            path,
            JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
    }
}
