using System.Text.Json;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class ProgressMigrationTests
{
    private static CampaignMissionDefinition Mission(
        string id,
        string race = "earthans",
        IReadOnlyList<string>? requires = null) =>
        new(
            id,
            race,
            id,
            "custom",
            race,
            1,
            "easy",
            "Briefing",
            new[]
            {
                new CampaignObjectiveDefinition("primary", "Win", CampaignObjectiveKind.DestroyEnemyHeadquarters, 0, true)
            },
            Array.Empty<CampaignDialogueLine>(),
            RequiresMissionIds: requires);

    private static CampaignCatalog BuildSyntheticCatalog()
    {
        var missions = new List<CampaignMissionDefinition>
        {
            Mission("earthans.00", "earthans"),
            Mission("earthans.01", "earthans"),
            Mission("earthans.02", "earthans"),
            Mission("choir.01", "choir"),
            Mission("rorgh.01", "rorgh"),
            Mission("unwritten.01", "unwritten"),
            Mission("earthans.06", "earthans", new[] { "earthans.02" }),
            Mission("choir.06", "choir", new[] { "choir.01" }),
            Mission("rorgh.06", "rorgh", new[] { "rorgh.01" }),
            Mission("unwritten.06", "unwritten", new[] { "unwritten.01" }),
            Mission("finale.00", "earthans", new[] { "earthans.06", "choir.06", "rorgh.06", "unwritten.06" }),
            Mission("finale.01", "earthans", new[] { "earthans.06", "choir.06", "rorgh.06", "unwritten.06" })
        };
        return CampaignCatalog.FromMissions(missions);
    }

    [Fact]
    public void V1Progress_MigratesToSchemaV2WithoutLosingProgress()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_progress_v1_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
        {
          "completed": ["earthans.01", "earthans.02"],
          "outcomes": { "earthans.01": "default" },
          "lastMission": "earthans.02"
        }
        """);
        try
        {
            var progress = CampaignProgressStore.Load(path);
            Assert.Equal(2, progress.SchemaVersion);
            Assert.True(progress.IsCompleted("earthans.01"));
            Assert.True(progress.IsCompleted("earthans.02"));
            Assert.Equal("default", progress.GetOutcome("earthans.01"));
            Assert.Equal("earthans.02", progress.LastSelectedMissionId);
            Assert.Empty(progress.LedgerFlags);
            Assert.Empty(progress.MissionDifficulties);
            Assert.Empty(progress.MissionMastery);
            Assert.Empty(progress.SelectedDoctrines);
            Assert.Empty(progress.SeenIntermissions);
            Assert.Empty(progress.CompletedTrials);

            CampaignProgressStore.Save(path, progress);
            using (var document = JsonDocument.Parse(File.ReadAllText(path)))
            {
                Assert.Equal(2, document.RootElement.GetProperty("schemaVersion").GetInt32());
                Assert.True(document.RootElement.TryGetProperty("ledgerFlags", out _));
                Assert.True(document.RootElement.TryGetProperty("missionMastery", out _));
                Assert.True(document.RootElement.TryGetProperty("selectedDoctrines", out _));
            }

            var reloaded = CampaignProgressStore.Load(path);
            Assert.Equal(2, reloaded.SchemaVersion);
            Assert.Equal(progress.CompletedMissionIds.OrderBy(id => id), reloaded.CompletedMissionIds.OrderBy(id => id));
            Assert.Equal("earthans.02", reloaded.LastSelectedMissionId);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void V2Progress_RoundTripsLedgerDifficultyMasteryDoctrinesAndTrials()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_progress_v2_{Guid.NewGuid():N}.json");
        try
        {
            var progress = new CampaignProgress();
            progress.MarkCompleted("earthans.01");
            progress.RecordOutcome("earthans.01", "default");
            progress.LastSelectedMissionId = "earthans.02";
            progress.LedgerFlags["earthans.cores_saved"] = 2;
            progress.MissionDifficulties["earthans.01"] = CampaignDifficulty.Veteran;
            progress.MissionMastery["earthans.01"] = new MissionMasteryRecord(
                Ideal: true, Unbroken: true, SwiftDraft: false, BestTicks: 2890);
            progress.SelectedDoctrines["earthans"] = new[] { "earthans.memory.oathbound_standards" };
            progress.SeenIntermissions.Add("earthans.intermission_1");
            progress.CompletedTrials.Add("trial.no_workers");
            CampaignProgressStore.Save(path, progress);

            using (var document = JsonDocument.Parse(File.ReadAllText(path)))
            {
                Assert.Equal(2, document.RootElement.GetProperty("schemaVersion").GetInt32());
                Assert.Equal(2, document.RootElement.GetProperty("ledgerFlags").GetProperty("earthans.cores_saved").GetInt32());
                Assert.Equal("veteran", document.RootElement.GetProperty("missionDifficulties").GetProperty("earthans.01").GetString());
                Assert.True(document.RootElement.GetProperty("missionMastery").GetProperty("earthans.01").GetProperty("ideal").GetBoolean());
            }

            var loaded = CampaignProgressStore.Load(path);
            Assert.Equal(2, loaded.SchemaVersion);
            Assert.Equal(2, loaded.LedgerFlags["earthans.cores_saved"]);
            Assert.Equal(CampaignDifficulty.Veteran, loaded.MissionDifficulties["earthans.01"]);
            var mastery = loaded.MissionMastery["earthans.01"];
            Assert.True(mastery.Ideal);
            Assert.True(mastery.Unbroken);
            Assert.False(mastery.SwiftDraft);
            Assert.Equal(2890, mastery.BestTicks);
            Assert.Equal(new[] { "earthans.memory.oathbound_standards" }, loaded.SelectedDoctrines["earthans"]);
            Assert.Contains("earthans.intermission_1", loaded.SeenIntermissions);
            Assert.Contains("trial.no_workers", loaded.CompletedTrials);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ProgressMigration_UnlocksProloguesAndFinale00FromExistingProgress()
    {
        var catalog = BuildSyntheticCatalog();
        var fresh = new CampaignProgress();
        Assert.Equal(2, fresh.SchemaVersion);
        Assert.True(fresh.IsUnlocked(catalog, "earthans.00"));
        Assert.False(fresh.IsUnlocked(catalog, "earthans.01"));
        Assert.False(fresh.IsUnlocked(catalog, "finale.00"));
        Assert.True(fresh.IsUnlocked(catalog, "choir.01"));
        Assert.True(fresh.IsUnlocked(catalog, "rorgh.01"));
        Assert.True(fresh.IsUnlocked(catalog, "unwritten.01"));

        var legacyPath = Path.Combine(Path.GetTempPath(), $"vibecraft_progress_finale_{Guid.NewGuid():N}.json");
        File.WriteAllText(legacyPath, """
        {
          "completed": ["earthans.01", "earthans.02", "earthans.06", "choir.01", "choir.06", "rorgh.01", "rorgh.06", "unwritten.01", "unwritten.06"],
          "outcomes": {},
          "lastMission": "finale.01"
        }
        """);
        try
        {
            var migrated = CampaignProgressStore.Load(legacyPath);
            Assert.Equal(2, migrated.SchemaVersion);
            Assert.True(migrated.IsUnlocked(catalog, "earthans.00"));
            Assert.True(migrated.IsUnlocked(catalog, "finale.01"));
            Assert.True(migrated.IsUnlocked(catalog, "finale.00"));
            Assert.True(migrated.IsCompleted("earthans.06"));
            Assert.True(migrated.IsCompleted("unwritten.06"));
        }
        finally
        {
            File.Delete(legacyPath);
        }
    }
}

public class ReleaseBProgressMigrationTests
{
    private static (CampaignCatalog Catalog, string Root) LoadCatalog()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        return (CampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library), TestData.DataRoot);
    }

    [Fact]
    public void LegacySaveCompleted05a_Unlocks05a2AndKeeps06Unlocked()
    {
        var (catalog, _) = LoadCatalog();
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_release_b_05a_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
        {
          "schemaVersion": 2,
          "completed": ["earthans.00", "earthans.01", "earthans.02", "earthans.03", "earthans.04", "earthans.05a"],
          "outcomes": { "earthans.04": "open_sanctuary", "earthans.05a": "open_gate_complete" },
          "lastMission": "earthans.05a"
        }
        """);
        try
        {
            var migrated = CampaignProgressStore.Load(path);
            Assert.True(migrated.LegacyBranchUnlock);
            Assert.True(migrated.IsUnlocked(catalog, "earthans.05a2"));
            Assert.True(migrated.IsUnlocked(catalog, "earthans.06"));
            Assert.False(migrated.IsUnlocked(catalog, "earthans.05b2"));
            Assert.Equal("earthans.05a2", migrated.GetNextMissionId(catalog, "earthans.05a"));

            CampaignProgressStore.Save(path, migrated);
            var reloaded = CampaignProgressStore.Load(path);
            Assert.True(reloaded.LegacyBranchUnlock);
            Assert.True(reloaded.IsUnlocked(catalog, "earthans.05a2"));
            Assert.True(reloaded.IsUnlocked(catalog, "earthans.06"));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void LegacySaveCompleted05b_Unlocks05b2AndKeeps06Unlocked()
    {
        var (catalog, _) = LoadCatalog();
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_release_b_05b_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
        {
          "schemaVersion": 2,
          "completed": ["earthans.00", "earthans.01", "earthans.02", "earthans.03", "earthans.04", "earthans.05b"],
          "outcomes": { "earthans.04": "protectorate_line", "earthans.05b": "protectorate_complete" }
        }
        """);
        try
        {
            var migrated = CampaignProgressStore.Load(path);
            Assert.True(migrated.IsUnlocked(catalog, "earthans.05b2"));
            Assert.True(migrated.IsUnlocked(catalog, "earthans.06"));
            Assert.False(migrated.IsUnlocked(catalog, "earthans.05a2"));
            Assert.Equal("earthans.05b2", migrated.GetNextMissionId(catalog, "earthans.05b"));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void LegacySaveCompletedEnding_UnlocksBothBranchDeepeningMissions()
    {
        var (catalog, _) = LoadCatalog();
        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_release_b_06_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
        {
          "schemaVersion": 2,
          "completed": ["choir.00", "choir.01", "choir.02", "choir.03", "choir.04", "choir.05a", "choir.06"]
        }
        """);
        try
        {
            var migrated = CampaignProgressStore.Load(path);
            Assert.True(migrated.IsUnlocked(catalog, "choir.05a2"));
            Assert.True(migrated.IsUnlocked(catalog, "choir.05b2"));
            Assert.True(migrated.IsCompleted("choir.06"));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void FreshProgress_RequiresBranchDeepeningBeforeEnding()
    {
        var (catalog, _) = LoadCatalog();
        var progress = new CampaignProgress();
        Assert.False(progress.LegacyBranchUnlock);
        foreach (var id in new[] { "earthans.00", "earthans.01", "earthans.02", "earthans.03", "earthans.04" })
        {
            progress.MarkCompleted(id);
        }

        progress.RecordOutcome("earthans.04", "open_sanctuary");
        Assert.True(progress.IsUnlocked(catalog, "earthans.05a"));
        Assert.False(progress.IsUnlocked(catalog, "earthans.05a2"));
        Assert.False(progress.IsUnlocked(catalog, "earthans.06"));

        progress.MarkCompleted("earthans.05a");
        progress.RecordOutcome("earthans.05a", "open_gate_complete");
        Assert.True(progress.IsUnlocked(catalog, "earthans.05a2"));
        Assert.False(progress.IsUnlocked(catalog, "earthans.06"));
        Assert.Equal("earthans.05a2", progress.GetNextMissionId(catalog, "earthans.05a"));

        progress.MarkCompleted("earthans.05a2");
        progress.RecordOutcome("earthans.05a2", "long_table_kept");
        Assert.True(progress.IsUnlocked(catalog, "earthans.06"));
        Assert.Equal("earthans.06", progress.GetNextMissionId(catalog, "earthans.05a2"));

        var path = Path.Combine(Path.GetTempPath(), $"vibecraft_release_b_fresh_{Guid.NewGuid():N}.json");
        CampaignProgressStore.Save(path, progress);
        try
        {
            var reloaded = CampaignProgressStore.Load(path);
            Assert.False(reloaded.LegacyBranchUnlock);
            Assert.True(reloaded.IsUnlocked(catalog, "earthans.06"));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
