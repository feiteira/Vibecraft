using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Vibecraft.Sim;
using Vibecraft.Sim.Data;
using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Data;

public class DataValidatorTests
{
    [Fact]
    public void DataRoot_ValidatesWithNoIssuesAndMatchesGoldenSnapshot()
    {
        var goldenPath = TestData.DataPath("validation", "golden_snapshot.json");
        Assert.True(File.Exists(goldenPath), $"Golden snapshot missing: {goldenPath}");

        var report = DataValidator.ValidateDataRoot(TestData.DataRoot, goldenPath);

        Assert.True(report.Ok, FormatIssues(report));
        Assert.Empty(report.Issues);
        Assert.Equal(0, report.ErrorCount);
        Assert.Equal(0, report.WarningCount);
        Assert.NotNull(report.SnapshotJson);
        Assert.Equal(64, report.SnapshotHash.Length);
        Assert.Equal(
            DataValidator.NormalizeNewlines(File.ReadAllText(goldenPath)),
            DataValidator.NormalizeNewlines(report.SnapshotJson!));

        var snapshot = DataValidator.BuildSnapshot(TestData.DataRoot);
        Assert.Equal(DataValidator.SnapshotFormat, snapshot.Format);
        Assert.Equal(4, snapshot.Counts.Races);
        Assert.Equal(46, snapshot.Counts.Units);
        Assert.Equal(32, snapshot.Counts.Buildings);
        Assert.Equal(35, snapshot.Counts.Upgrades);
        Assert.Equal(32, snapshot.Counts.Abilities);
        Assert.Equal(22, snapshot.Counts.StatusEffects);
        Assert.Equal(52, snapshot.Counts.Scenarios);
        Assert.Equal(44, snapshot.Counts.CampaignMissions);
        Assert.Equal(88, snapshot.Counts.HotkeyActions);
        Assert.Equal(1, snapshot.Counts.HotkeyProfiles);
        Assert.Equal(1, snapshot.Counts.Maps);
        Assert.Equal(80, snapshot.Counts.AssetModels);
        Assert.Equal(33, snapshot.Counts.AssetAudio);
        Assert.Equal(106, snapshot.Counts.AssetPortraits);
        Assert.Equal(134, snapshot.Counts.AssetIcons);
        Assert.Equal(5, snapshot.Counts.AssetTextures);
        Assert.Equal(snapshot.Counts, DataValidator.BuildSnapshot(TestData.DataRoot).Counts);
        Assert.Equal(
            DataValidator.SerializeSnapshot(snapshot),
            DataValidator.SerializeSnapshot(DataValidator.BuildSnapshot(TestData.DataRoot)));
    }

    [Fact]
    public void ModelAssets_IncludeRiggedAnimationClips()
    {
        var manifestPath = TestData.DataPath("assets", "manifest.json");
        using var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifestPath));
        var models = manifest.RootElement.GetProperty("models");
        Assert.Equal(80, models.GetArrayLength());
        var expectedClips = new[] { "idle", "move", "attack", "cast", "death" };
        foreach (var entry in models.EnumerateArray())
        {
            var file = entry.GetProperty("file").GetString()!;
            var path = TestData.DataPath("assets", file);
            using var gltf = ReadGltfRoot(File.ReadAllBytes(path));
            Assert.True(gltf.RootElement.TryGetProperty("animations", out var animations), $"{file} missing animations");
            var clips = animations.EnumerateArray()
                .Select(animation => animation.GetProperty("name").GetString())
                .ToHashSet(StringComparer.Ordinal);
            foreach (var clip in expectedClips)
            {
                Assert.Contains(clip, clips);
            }

            Assert.All(animations.EnumerateArray(), animation =>
            {
                Assert.True(animation.GetProperty("channels").GetArrayLength() > 0);
                Assert.True(animation.GetProperty("samplers").GetArrayLength() > 0);
            });
        }
    }

    [Fact]
    public void ModelAssets_AcceptBinaryGlbAndRejectMalformedGlb()
    {
        using var copy = new TempDataCopy();
        const string modelId = "units_earthans_artisan";
        const string glbRelativePath = "assets/models/units/earthans_artisan_synthetic.glb";
        var expectedCode = $"asset-model:{modelId}";

        var validGlb = BuildSyntheticGlb(triangleCount: 4);
        WriteSyntheticModel(copy, glbRelativePath, validGlb, triangleCount: 4);
        var validReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(validReport.Ok, FormatIssues(validReport));
        Assert.Empty(validReport.Issues);

        var corruptionCases = new List<(string Name, byte[] Bytes)>();

        var badMagic = (byte[])validGlb.Clone();
        badMagic[0] = (byte)'X';
        corruptionCases.Add(("bad-magic", badMagic));

        var wrongLength = (byte[])validGlb.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(wrongLength.AsSpan(8, 4), (uint)(wrongLength.Length + 4));
        corruptionCases.Add(("wrong-length", wrongLength));

        var truncatedChunk = validGlb[..^4];
        BinaryPrimitives.WriteUInt32LittleEndian(truncatedChunk.AsSpan(8, 4), (uint)truncatedChunk.Length);
        corruptionCases.Add(("truncated-chunk", truncatedChunk));

        corruptionCases.Add(("broken-json", BuildGlb(Encoding.UTF8.GetBytes("{ broken json"), new byte[16])));

        var missingJsonChunk = (byte[])validGlb.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(missingJsonChunk.AsSpan(16, 4), 0x004E4942u);
        corruptionCases.Add(("missing-json-chunk", missingJsonChunk));

        corruptionCases.Add(("no-bin-chunk", BuildSyntheticGlb(triangleCount: 4, includeBinChunk: false)));
        corruptionCases.Add(("second-buffer-missing-uri", BuildSyntheticGlb(
            triangleCount: 4,
            mutateJson: root =>
            {
                root["buffers"]!.AsArray().Add(new JsonObject { ["byteLength"] = 16 });
            })));
        corruptionCases.Add(("buffer-exceeds-bin", BuildSyntheticGlb(
            triangleCount: 4,
            mutateJson: root =>
            {
                root["buffers"]![0]!["byteLength"] = 999999;
            })));

        foreach (var (name, bytes) in corruptionCases)
        {
            WriteSyntheticModel(copy, glbRelativePath, bytes, triangleCount: 4);
            var report = DataValidator.ValidateDataRoot(copy.Root);
            Assert.False(report.Ok, $"Expected GLB failure for {name}.");
            Assert.Contains(report.Issues, issue =>
                issue.Severity == DataValidationSeverity.Error &&
                issue.Code == expectedCode);
            Assert.Contains(report.Issues, issue =>
                issue.Severity == DataValidationSeverity.Error &&
                issue.Code == expectedCode &&
                issue.Message.Contains("FormatException", StringComparison.Ordinal));

            WriteSyntheticModel(copy, glbRelativePath, validGlb, triangleCount: 4);
            var restored = DataValidator.ValidateDataRoot(copy.Root);
            Assert.True(restored.Ok, $"Expected valid GLB after {name}: {FormatIssues(restored)}");
            Assert.Empty(restored.Issues);
        }

        // Triangle ceiling: 3000 accepted, 10001 rejected with a clear budget message.
        var allowedGlb = BuildSyntheticGlb(triangleCount: 3000);
        WriteSyntheticModel(copy, glbRelativePath, allowedGlb, triangleCount: 3000);
        var allowedReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(allowedReport.Ok, FormatIssues(allowedReport));
        Assert.Empty(allowedReport.Issues);

        var overBudgetGlb = BuildSyntheticGlb(triangleCount: 10001);
        WriteSyntheticModel(copy, glbRelativePath, overBudgetGlb, triangleCount: 10001);
        var overBudgetReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(overBudgetReport.Ok);
        var budgetIssue = Assert.Single(overBudgetReport.Issues.Where(issue => issue.Code == expectedCode));
        Assert.Equal(DataValidationSeverity.Error, budgetIssue.Severity);
        Assert.Contains("triangle", budgetIssue.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("budget", budgetIssue.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("10000", budgetIssue.Message, StringComparison.Ordinal);

        copy.Restore("assets/manifest.json");
        var finalReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(finalReport.Ok, FormatIssues(finalReport));
        Assert.Empty(finalReport.Issues);
    }

    [Fact]
    public void GoldenSnapshot_MissingOrMismatchedIsReportedAsError()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), $"vibecraft_golden_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDirectory);
        try
        {
            var missingPath = Path.Combine(tempDirectory, "missing.json");
            var missingReport = DataValidator.ValidateDataRoot(TestData.DataRoot, missingPath);
            Assert.False(missingReport.Ok);
            Assert.Contains(missingReport.Issues, issue => issue.Code == "golden-missing");

            var mismatchPath = Path.Combine(tempDirectory, "mismatch.json");
            File.WriteAllText(mismatchPath, "{\"format\":\"wrong\"}\n");
            var mismatchReport = DataValidator.ValidateDataRoot(TestData.DataRoot, mismatchPath);
            Assert.False(mismatchReport.Ok);
            Assert.Contains(mismatchReport.Issues, issue => issue.Code == "golden-mismatch");
        }
        finally
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void MalformedDataFiles_ReportStructuredErrorsWithoutThrowing()
    {
        using var copy = new TempDataCopy();
        var cases = new (string RelativePath, string Content, string ExpectedCodePart)[]
        {
            ("match/poc_match.json", "{ definitely not json", "match-catalog"),
            ("match/scenarios/hearthline_crossing.json", "{ \"starts\": broken", "scenario:hearthline_crossing"),
            ("campaign/poc_campaign.json", "{\"schemaVersion\":1}", "campaign-catalog"),
            ("terrain/movement_classes.json", "{}", "movement-table"),
            ("movement/crowd_settings.json", "{\"schemaVersion\":1,\"hashCellSize\":0}", "movement-settings"),
            ("economy/resources.json", "{\"schemaVersion\":1,\"supply\":{\"id\":\"supply\"},\"resources\":[]}", "economy-resources"),
            ("input/hotkey_actions.json", "{ broken", "hotkey-actions"),
            ("assets/models/loam_bed.glb", "{ broken glb", "asset-model:loam_bed"),
            ("assets/models/units/earthans_banner_guard.glb", "{ broken glb", "asset-model:units_earthans_banner_guard"),
            ("assets/models/buildings/earthans_chancery.glb", "{ broken glb", "asset-model:buildings_earthans_chancery"),
            ("assets/models/units/earthans_artisan.glb", "{ broken glb", "asset-model:units_earthans_artisan"),
            ("assets/models/buildings/choir_hearthroot.gltf", "{ broken gltf", "asset-model:buildings_choir_hearthroot"),
            ("assets/audio/sfx/click.wav", "not a wav file", "asset-audio:click"),
            ("assets/portraits/earthans.png", "not a png file", "asset-portrait:earthans"),
            ("assets/manifest.json", "{\"schemaVersion\":1,\"license\":\"MIT\"}", "asset-manifest")
        };

        foreach (var (relativePath, content, expectedCode) in cases)
        {
            copy.Write(relativePath, content);
            var report = DataValidator.ValidateDataRoot(copy.Root);
            Assert.False(report.Ok, $"Expected failure for {relativePath}");
            Assert.Contains(
                report.Issues,
                issue => issue.Severity == DataValidationSeverity.Error &&
                         issue.Code.Contains(expectedCode, StringComparison.Ordinal));
            copy.Restore(relativePath);
        }

        // Hotkey profile conflict is reported through profile validation.
        copy.Write("input/hotkey_profiles/classic.json", "{\"schemaVersion\":1,\"id\":\"classic\",\"name\":\"Classic\",\"bindings\":{\"order.move\":[\"A\"],\"order.attack_move\":[\"A\"]}}");
        var conflictReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(conflictReport.Ok);
        Assert.Contains(
            conflictReport.Issues,
            issue => issue.Severity == DataValidationSeverity.Error &&
                     issue.Code.StartsWith("hotkey-profile:classic", StringComparison.Ordinal) &&
                     issue.Message.Contains("conflict", StringComparison.OrdinalIgnoreCase));
        copy.Restore("input/hotkey_profiles/classic.json");

        var restoredReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restoredReport.Ok, FormatIssues(restoredReport));
        Assert.Empty(restoredReport.Issues);
    }

    [Fact]
    public void AssetManifestAndHashes_AreValidated()
    {
        using var copy = new TempDataCopy();
        var clickPath = Path.Combine(copy.Root, "assets", "audio", "sfx", "click.wav");
        File.AppendAllText(clickPath, "tampered");
        var tamperedReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(tamperedReport.Ok);
        Assert.Contains(
            tamperedReport.Issues,
            issue => issue.Severity == DataValidationSeverity.Error &&
                     issue.Code == "asset-audio:click" &&
                     issue.Message.Contains("sha256", StringComparison.OrdinalIgnoreCase));
        File.WriteAllBytes(clickPath, File.ReadAllBytes(TestData.DataPath("assets", "audio", "sfx", "click.wav")));

        copy.Write("assets/portraits/earthans.png", "not a png");
        var badPng = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(badPng.Ok);
        Assert.Contains(badPng.Issues, issue => issue.Code == "asset-portrait:earthans");
        copy.Restore("assets/portraits/earthans.png");

        copy.Write("assets/manifest.json", "{\"schemaVersion\":1,\"license\":\"CC-BY-SA-4.0\",\"generator\":\"tools/generate_original_assets.py\",\"models\":[],\"audio\":[],\"portraits\":[]}");
        var emptyManifest = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(emptyManifest.Ok);
        Assert.Contains(emptyManifest.Issues, issue => issue.Code == "asset-manifest");
        Assert.Contains(emptyManifest.Issues, issue => issue.Code == "asset-portrait" && issue.Message.Contains("Required portrait", StringComparison.Ordinal));
        copy.Restore("assets/manifest.json");

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
    }

    [Fact]
    public void AssetManifestV2_ValidatesEntityPortraitsIconsAndRejectsTampering()
    {
        using var copy = new TempDataCopy();
        var manifestPath = Path.Combine(copy.Root, "assets", "manifest.json");
        var manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        Assert.Equal(2, manifest["schemaVersion"]!.GetValue<int>());
        var icons = manifest["icons"]!.AsArray();
        Assert.Contains(icons, node =>
            node is System.Text.Json.Nodes.JsonObject obj &&
            obj["kind"]?.GetValue<string>() == "unit" &&
            obj["gameId"]?.GetValue<string>() == "earthans.banner_guard");
        var portraits = manifest["portraits"]!.AsArray();
        Assert.Contains(portraits, node =>
            node is System.Text.Json.Nodes.JsonObject obj &&
            obj["kind"]?.GetValue<string>() == "unit" &&
            obj["gameId"]?.GetValue<string>() == "earthans.banner_guard");

        var iconPath = Path.Combine(copy.Root, "assets", "icons", "units", "earthans_banner_guard.png");
        File.AppendAllText(iconPath, "tampered");
        var tamperedIcon = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(tamperedIcon.Ok);
        Assert.Contains(tamperedIcon.Issues, issue =>
            issue.Severity == DataValidationSeverity.Error &&
            issue.Code == "asset-icon:units_earthans_banner_guard" &&
            issue.Message.Contains("sha256", StringComparison.OrdinalIgnoreCase));
        File.WriteAllBytes(iconPath, File.ReadAllBytes(TestData.DataPath("assets", "icons", "units", "earthans_banner_guard.png")));

        copy.Write("assets/portraits/units/earthans_banner_guard.png", "not a png");
        var badEntityPortrait = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(badEntityPortrait.Ok);
        Assert.Contains(badEntityPortrait.Issues, issue =>
            issue.Severity == DataValidationSeverity.Error &&
            issue.Code == "asset-portrait:units_earthans_banner_guard");
        copy.Restore("assets/portraits/units/earthans_banner_guard.png");

        manifest["icons"]![0]!["kind"] = "bogus";
        copy.Write("assets/manifest.json", manifest.ToJsonString());
        var badIconKind = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(badIconKind.Ok);
        Assert.Contains(badIconKind.Issues, issue =>
            issue.Severity == DataValidationSeverity.Error &&
            issue.Code.StartsWith("asset-icon:", StringComparison.Ordinal));
        copy.Restore("assets/manifest.json");

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void AssetManifest_RequiresModelCoverageForEveryUnitAndBuilding()
    {
        using var copy = new TempDataCopy();
        var manifestPath = Path.Combine(copy.Root, "assets", "manifest.json");
        var manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        var models = manifest["models"]!.AsArray();
        foreach (var gameId in new[] { "choir.mammoth", "earthans.standards_hall", "earthans.censorate", "rorgh.radiance_spire", "unwritten.palimpsest_hall" })
        {
            var entry = models.FirstOrDefault(node =>
                node is System.Text.Json.Nodes.JsonObject obj &&
                obj["gameId"]?.GetValue<string>() == gameId);
            Assert.NotNull(entry);
            models.Remove(entry);
        }

        copy.Write("assets/manifest.json", manifest.ToJsonString());
        var report = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(report.Ok);
        Assert.Contains(report.Issues, issue => issue.Code == "asset-model:missing:choir.mammoth");
        Assert.Contains(report.Issues, issue => issue.Code == "asset-model:missing:earthans.standards_hall");
        Assert.Contains(report.Issues, issue => issue.Code == "asset-model:missing:earthans.censorate");
        Assert.Contains(report.Issues, issue => issue.Code == "asset-model:missing:rorgh.radiance_spire");
        Assert.Contains(report.Issues, issue => issue.Code == "asset-model:missing:unwritten.palimpsest_hall");

        copy.Restore("assets/manifest.json");
        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void CompetitiveScenarioMetadata_ValidatesSymmetryBudgetsPathingAndWater()
    {
        using var copy = new TempDataCopy();
        var scenarioRelative = "match/scenarios/twin_rivers.json";
        var originalScenario = File.ReadAllText(Path.Combine(copy.Root, scenarioRelative));
        var originalPathingTiles =
            System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject()["metadata"]!["pathingTiles"]!.GetValue<int>();

        // Wrong pathing cost metadata is rejected.
        var scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        scenarioNode["metadata"]!["pathingTiles"] = 1;
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var pathingReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(pathingReport.Ok);
        Assert.Contains(pathingReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("pathing", StringComparison.OrdinalIgnoreCase));

        // Mismatched resource budgets against metadata are rejected.
        scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        scenarioNode["metadata"]!["pathingTiles"] = originalPathingTiles;
        var nodes = scenarioNode["nodes"]!.AsArray();
        var firstLoam = nodes.First(node => node!["kind"]!.GetValue<string>() == "loam")!.AsObject();
        var mirroredX = 80.0 - firstLoam["position"]![0]!.GetValue<double>();
        var mirroredY = 52.0 - firstLoam["position"]![1]!.GetValue<double>();
        var mirrorNode = nodes.First(node =>
            node!["kind"]!.GetValue<string>() == "loam" &&
            Math.Abs(node["position"]![0]!.GetValue<double>() - mirroredX) < 0.01 &&
            Math.Abs(node["position"]![1]!.GetValue<double>() - mirroredY) < 0.01)!.AsObject();
        firstLoam["amount"] = firstLoam["amount"]!.GetValue<int>() + 100;
        mirrorNode["amount"] = mirrorNode["amount"]!.GetValue<int>() + 100;
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var budgetReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(budgetReport.Ok);
        Assert.Contains(budgetReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("budgets do not match metadata", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Breaking terrain symmetry is rejected.
        scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        var terrain = scenarioNode["terrain"]!.AsArray();
        var terrainRow = terrain[0]!.GetValue<string>().ToCharArray();
        terrainRow[0] = terrainRow[0] == '.' ? '#' : '.';
        terrain[0] = new string(terrainRow);
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var symmetryReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(symmetryReport.Ok);
        Assert.Contains(symmetryReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("rotationally symmetric", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void PveFourPlayerScenarioMetadata_Validates90DegreeSymmetryBudgetsAndLayers()
    {
        using var copy = new TempDataCopy();
        var scenarioRelative = "match/scenarios/fourfold_verge.json";
        var originalScenario = File.ReadAllText(Path.Combine(copy.Root, scenarioRelative));

        // Wrong adjacent-start pathing cost is rejected.
        var scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        Assert.Equal("pve_4p", scenarioNode["metadata"]!["layout"]!.GetValue<string>());
        Assert.Equal("rotational_90", scenarioNode["metadata"]!["symmetry"]!.GetValue<string>());
        scenarioNode["metadata"]!["pathingTiles"] = 1;
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var pathingReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(pathingReport.Ok);
        Assert.Contains(pathingReport.Issues, issue =>
            issue.Code == "scenario:fourfold_verge" &&
            issue.Message.Contains("pathing", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Mismatched per-player resource budget metadata is rejected.
        scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        scenarioNode["metadata"]!["loamPerPlayer"] =
            scenarioNode["metadata"]!["loamPerPlayer"]!.GetValue<int>() + 100;
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var budgetReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(budgetReport.Ok);
        Assert.Contains(budgetReport.Issues, issue =>
            issue.Code == "scenario:fourfold_verge" &&
            issue.Message.Contains("budgets do not match metadata", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Removing one of four watchtowers or changing one of four destructibles breaks 90-degree mirroring.
        scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        var towers = scenarioNode["watchtowers"]!.AsArray();
        towers.RemoveAt(towers.Count - 1);
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var towerReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(towerReport.Ok);
        Assert.Contains(towerReport.Issues, issue =>
            issue.Code == "scenario:fourfold_verge" &&
            issue.Message.Contains("Watchtower", StringComparison.OrdinalIgnoreCase));

        scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        scenarioNode["destructibles"]![0]!["hp"] = 999;
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var destructibleReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(destructibleReport.Ok);
        Assert.Contains(destructibleReport.Issues, issue =>
            issue.Code == "scenario:fourfold_verge" &&
            issue.Message.Contains("Destructible", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Breaking 90-degree terrain symmetry is rejected.
        scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        var terrain = scenarioNode["terrain"]!.AsArray();
        var terrainRow = terrain[0]!.GetValue<string>().ToCharArray();
        terrainRow[0] = terrainRow[0] == '.' ? '#' : '.';
        terrain[0] = new string(terrainRow);
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var symmetryReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(symmetryReport.Ok);
        Assert.Contains(symmetryReport.Issues, issue =>
            issue.Code == "scenario:fourfold_verge" &&
            issue.Message.Contains("90-degree rotationally symmetric", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void MapLayerMetadata_ValidatesElevationRamptowersAndDestructibles()
    {
        using var copy = new TempDataCopy();
        var scenarioRelative = "match/scenarios/highland_canal.json";
        var originalScenario = File.ReadAllText(Path.Combine(copy.Root, scenarioRelative));

        void WriteElevation(Func<List<string>, List<string>> mutate)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
            var elevation = node["elevation"]!.AsArray()
                .Select(entry => entry!.GetValue<string>())
                .ToList();
            elevation = mutate(elevation);
            var array = new System.Text.Json.Nodes.JsonArray();
            foreach (var line in elevation)
            {
                array.Add(line);
            }

            node["elevation"] = array;
            copy.Write(scenarioRelative, node.ToJsonString());
        }

        // Breaking elevation symmetry is rejected.
        WriteElevation(lines =>
        {
            var chars = lines[0].ToCharArray();
            chars[2] = chars[2] == '^' ? '.' : '^';
            lines[0] = new string(chars);
            return lines;
        });
        var elevationReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(elevationReport.Ok);
        Assert.Contains(elevationReport.Issues, issue =>
            issue.Code == "scenario:highland_canal" &&
            issue.Message.Contains("elevation", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Malformed elevation glyphs are reported.
        WriteElevation(lines => lines
            .Select(line => line.Replace(".", "?").Replace("^", "?").Replace("r", "?"))
            .ToList());
        var glyphReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(glyphReport.Ok);
        Assert.Contains(glyphReport.Issues, issue =>
            issue.Code == "scenario:highland_canal" &&
            issue.Message.Contains("elevation", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Removing one watchtower breaks competitive mirroring.
        var scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        var towers = scenarioNode["watchtowers"]!.AsArray();
        towers.RemoveAt(towers.Count - 1);
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var towerReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(towerReport.Ok);
        Assert.Contains(towerReport.Issues, issue =>
            issue.Code == "scenario:highland_canal" &&
            issue.Message.Contains("Watchtower", StringComparison.OrdinalIgnoreCase));

        // Changing one destructible without its mirror breaks mirroring.
        scenarioNode = System.Text.Json.Nodes.JsonNode.Parse(originalScenario)!.AsObject();
        var destructibles = scenarioNode["destructibles"]!.AsArray();
        destructibles[0]!["hp"] = 999;
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var destructibleReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(destructibleReport.Ok);
        Assert.Contains(destructibleReport.Issues, issue =>
            issue.Code == "scenario:highland_canal" &&
            issue.Message.Contains("Destructible", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void BaseResourceRules_ApplyToEveryMapAndRejectInvalidProfiles()
    {
        // Every built-in scenario (skirmish, PvE, Ninefold, campaign and co-op)
        // obeys the shared base profile and geometry rules.
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var coop = CoopCampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var allScenarios = library.Scenarios.Concat(coop.Scenarios.Values).ToArray();
        var profilesSeen = new HashSet<(int Loam, int Lumen)>();
        foreach (var scenario in allScenarios)
        {
            if (scenario.Starts.Count == 0 && scenario.Nodes.Count == 0 && scenario.BaseSites.Count == 0)
            {
                Assert.Equal(3, scenario.FormatVersion);
                Assert.NotNull(scenario.Story);
                Assert.True(scenario.PreplacedUnits.Count > 0);
                continue;
            }

            var violations = BaseLayoutRules.Validate(
                scenario.Starts,
                scenario.BaseSites,
                scenario.Nodes,
                scenario.Grid);
            Assert.True(
                violations.Count == 0,
                $"{scenario.Id}: {string.Join("; ", violations.Select(violation => violation.Message))}");

            var groups = scenario.BaseSites
                .Select(_ => new List<ResourceNodeDefinition>())
                .ToArray();
            foreach (var node in scenario.Nodes)
            {
                var nearest = Enumerable.Range(0, scenario.BaseSites.Count)
                    .OrderBy(index => Vec2.Distance(scenario.BaseSites[index], node.Position))
                    .ThenBy(index => index)
                    .First();
                groups[nearest].Add(node);
            }

            for (var index = 0; index < groups.Length; index++)
            {
                var loam = groups[index].Count(node => node.Kind == ResourceKind.Loam);
                var lumen = groups[index].Count(node => node.Kind == ResourceKind.Lumen);
                var profile = (loam, lumen);
                Assert.True(profile is (8, 2) or (12, 3), $"{scenario.Id} base {index} has {loam}/{lumen}");
                profilesSeen.Add(profile);
                var isMain = scenario.Starts.Any(start =>
                    Vec2.Distance(start.Center, scenario.BaseSites[index]) + BaseLayoutRules.HqFootprintRadius <=
                    BaseLayoutRules.MainBasePadRadius + 1e-3f);
                Assert.Null(BaseLayoutRules.ValidateResourceProfile(loam, lumen, mainBase: isMain));
            }
        }

        Assert.Contains((8, 2), profilesSeen);
        Assert.Contains((12, 3), profilesSeen);

        // Targeted rejections on a real campaign map (8/2 player base, 8/2 enemy base).
        using var copy = new TempDataCopy();
        var scenarioRelative = "match/scenarios/campaign_earthans_01.json";
        var originalScenario = File.ReadAllText(Path.Combine(copy.Root, scenarioRelative));

        JsonObject ScenarioWithMutation(Action<JsonArray> mutate)
        {
            var node = JsonNode.Parse(originalScenario)!.AsObject();
            var nodes = node["nodes"]!.AsArray();
            mutate(nodes);
            copy.Write(scenarioRelative, node.ToJsonString());
            return node;
        }

        void AssertProfileError(string expectedFragment, params string[] expectedFragments)
        {
            var report = DataValidator.ValidateDataRoot(copy.Root);
            Assert.False(report.Ok);
            Assert.Contains(report.Issues, issue =>
                issue.Code == "scenario:campaign_earthans_01" &&
                issue.Message.Contains(expectedFragment, StringComparison.OrdinalIgnoreCase) &&
                expectedFragments.All(fragment =>
                    issue.Message.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
        }

        // 7 Loam + 2 Hearthwells is below the 8-12 Loam range.
        ScenarioWithMutation(nodes =>
        {
            var firstLoam = nodes
                .OfType<JsonObject>()
                .First(node => node["kind"]!.GetValue<string>() == "loam");
            nodes.Remove(firstLoam);
        });
        AssertProfileError("8-12 Loam", "Hearthwells");
        copy.Write(scenarioRelative, originalScenario);

        // 10 Loam + 2 Hearthwells / 9 Loam + 2 Hearthwells stay in range but fail 4:1.
        var proportionalIssue = BaseLayoutRules.ValidateResourceProfile(10, 2);
        Assert.NotNull(proportionalIssue);
        Assert.Contains("proportionally at 4 Loam per Hearthwell", proportionalIssue);
        Assert.NotNull(BaseLayoutRules.ValidateResourceProfile(9, 2));
        Assert.Null(BaseLayoutRules.ValidateResourceProfile(12, 3));

        // Main bases must be exactly 8/2 or 12/3 (8/3 is rejected).
        ScenarioWithMutation(nodes =>
        {
            var firstLumen = nodes
                .OfType<JsonObject>()
                .First(node => node["kind"]!.GetValue<string>() == "lumen");
            nodes.Add(firstLumen.DeepClone());
        });
        AssertProfileError("Main base", "8 Loam + 2 Hearthwells or 12 Loam + 3 Hearthwells");
        copy.Write(scenarioRelative, originalScenario);

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void ScenarioBaseLayout_ValidatesPadsLumenPlacementAndBaseSites()
    {
        using var copy = new TempDataCopy();
        var scenarioRelative = "match/scenarios/twin_rivers.json";
        var originalScenario = File.ReadAllText(Path.Combine(copy.Root, scenarioRelative));

        void WriteElevation(Func<List<string>, List<string>> mutate)
        {
            var node = JsonNode.Parse(originalScenario)!.AsObject();
            var elevation = node["elevation"]!.AsArray()
                .Select(entry => entry!.GetValue<string>())
                .ToList();
            elevation = mutate(elevation);
            var array = new JsonArray();
            foreach (var line in elevation)
            {
                array.Add(line);
            }

            node["elevation"] = array;
            copy.Write(scenarioRelative, node.ToJsonString());
        }

        // Missing explicit baseSites metadata is rejected for every scenario.
        var scenarioNode = JsonNode.Parse(originalScenario)!.AsObject();
        scenarioNode.Remove("baseSites");
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var missingSitesReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(missingSitesReport.Ok);
        Assert.Contains(missingSitesReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("baseSites", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Main buildings must stay within 3.5-6.3 tiles of their main-base resources.
        scenarioNode = JsonNode.Parse(originalScenario)!.AsObject();
        var baseSiteCenter = scenarioNode["baseSites"]![0]!["center"]!;
        var siteX = baseSiteCenter[0]!.GetValue<double>();
        var siteY = baseSiteCenter[1]!.GetValue<double>();
        var originalStart0 = scenarioNode["starts"]![0]!["center"]!;
        var offsetX = originalStart0[0]!.GetValue<double>() - siteX;
        var offsetY = originalStart0[1]!.GetValue<double>() - siteY;
        var offsetLength = Math.Sqrt(offsetX * offsetX + offsetY * offsetY);
        // Put the HQ on the wrong side of the pad center (still inside the pad)
        // so the far arc nodes exceed the 6.3-tile main-building distance limit.
        var shiftedStartX = Math.Round(siteX - offsetX / offsetLength * 0.3, 3);
        var shiftedStartY = Math.Round(siteY - offsetY / offsetLength * 0.3, 3);
        scenarioNode["starts"]![0]!["center"] = new JsonArray(shiftedStartX, shiftedStartY);
        scenarioNode["starts"]![1]!["center"] = new JsonArray(80.0 - shiftedStartX, 52.0 - shiftedStartY);
        scenarioNode["metadata"]!["pathingTiles"] = 112;
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var mainBuildingDistanceReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(mainBuildingDistanceReport.Ok);
        Assert.Contains(mainBuildingDistanceReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("main building", StringComparison.OrdinalIgnoreCase) &&
            issue.Message.Contains("3.5-6.3", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Moving the symmetric Lumen pair between the base and its Loam arc is rejected.
        scenarioNode = JsonNode.Parse(originalScenario)!.AsObject();
        var nodes = scenarioNode["nodes"]!.AsArray();
        var startCenter = scenarioNode["starts"]![0]!["center"]!;
        var startX = startCenter[0]!.GetValue<double>();
        var startY = startCenter[1]!.GetValue<double>();
        double DistanceToMain(JsonNode? node) =>
            Math.Sqrt(
                Math.Pow(node!["position"]![0]!.GetValue<double>() - startX, 2) +
                Math.Pow(node["position"]![1]!.GetValue<double>() - startY, 2));
        var mainLumen = nodes
            .OfType<JsonObject>()
            .Where(node => node["kind"]!.GetValue<string>() == "lumen")
            .OrderBy(DistanceToMain)
            .First();
        var lumenX = mainLumen["position"]![0]!.GetValue<double>();
        var lumenY = mainLumen["position"]![1]!.GetValue<double>();
        var mirrorLumen = nodes
            .OfType<JsonObject>()
            .Single(node =>
                node["kind"]!.GetValue<string>() == "lumen" &&
                Math.Abs(node["position"]![0]!.GetValue<double>() - (80.0 - lumenX)) < 0.01 &&
                Math.Abs(node["position"]![1]!.GetValue<double>() - (52.0 - lumenY)) < 0.01);
        var directionX = startX - siteX;
        var directionY = startY - siteY;
        var targetAngle = Math.Atan2(directionY, directionX) - 5.0 * Math.PI / 180.0;
        var targetX = siteX + 6.3 * Math.Cos(targetAngle);
        var targetY = siteY + 6.3 * Math.Sin(targetAngle);
        mainLumen["position"] = new JsonArray(Math.Round(targetX, 3), Math.Round(targetY, 3));
        mirrorLumen["position"] = new JsonArray(Math.Round(80.0 - targetX, 3), Math.Round(52.0 - targetY, 3));
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var lumenReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(lumenReport.Ok);
        Assert.Contains(lumenReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("Lumen", StringComparison.OrdinalIgnoreCase) &&
            issue.Message.Contains("Loam", StringComparison.OrdinalIgnoreCase) &&
            issue.Message.Contains("between base and Loam", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // Every resource cluster must map to an explicit base site.
        scenarioNode = JsonNode.Parse(originalScenario)!.AsObject();
        var sites = scenarioNode["baseSites"]!.AsArray();
        sites.RemoveAt(sites.Count - 1);
        copy.Write(scenarioRelative, scenarioNode.ToJsonString());
        var siteCountReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(siteCountReport.Ok);
        Assert.Contains(siteCountReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("base site", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        // A base whose pad is broken by a different elevation tier is rejected.
        WriteElevation(lines =>
        {
            foreach (var (x, y) in new[] { (14, 15), (65, 36) })
            {
                var chars = lines[y].ToCharArray();
                chars[x] = '.';
                lines[y] = new string(chars);
            }

            return lines;
        });
        var padReport = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(padReport.Ok);
        Assert.Contains(padReport.Issues, issue =>
            issue.Code == "scenario:twin_rivers" &&
            issue.Message.Contains("buildable pad", StringComparison.OrdinalIgnoreCase));
        copy.Write(scenarioRelative, originalScenario);

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void AssetManifest_RequiresExpandedAudioCoverage()
    {
        using var copy = new TempDataCopy();
        var manifestPath = Path.Combine(copy.Root, "assets", "manifest.json");
        var manifest = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        var audio = manifest["audio"]!.AsArray();
        var entry = audio.FirstOrDefault(node =>
            node is System.Text.Json.Nodes.JsonObject obj &&
            obj["id"]?.GetValue<string>() == "campaign_theme");
        Assert.NotNull(entry);
        audio.Remove(entry);

        copy.Write("assets/manifest.json", manifest.ToJsonString());
        var report = DataValidator.ValidateDataRoot(copy.Root);
        Assert.False(report.Ok);
        Assert.Contains(report.Issues, issue => issue.Code == "asset-audio:missing:campaign_theme");

        copy.Restore("assets/manifest.json");
        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
        Assert.Empty(restored.Issues);
    }

    [Fact]
    public void MissingOrEmptyDataRoot_ReportsErrorsWithoutThrowing()
    {
        var missingRoot = Path.Combine(Path.GetTempPath(), $"vibecraft_missing_data_{Guid.NewGuid():N}");
        var missingReport = DataValidator.ValidateDataRoot(missingRoot);
        Assert.False(missingReport.Ok);
        Assert.Contains(missingReport.Issues, issue => issue.Code == "missing-data-root");

        var emptyRoot = Path.Combine(Path.GetTempPath(), $"vibecraft_empty_data_{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyRoot);
        try
        {
            var report = DataValidator.ValidateDataRoot(emptyRoot);
            Assert.False(report.Ok);
            Assert.Contains(report.Issues, issue => issue.Code == "movement-table");
            Assert.Contains(report.Issues, issue => issue.Code == "movement-settings");
            Assert.Contains(report.Issues, issue => issue.Code == "match-catalog");
            Assert.Contains(report.Issues, issue => issue.Code == "scenario-directory");
            Assert.Contains(report.Issues, issue => issue.Code == "hotkey-profiles");
            Assert.Contains(report.Issues, issue => issue.Code == "economy-resources");
            Assert.Contains(report.Issues, issue => issue.Code == "snapshot-build");
        }
        finally
        {
            if (Directory.Exists(emptyRoot))
            {
                Directory.Delete(emptyRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void MalformedMapFuzz_NeverThrowsAndAlwaysReportsErrors()
    {
        using var copy = new TempDataCopy();
        var scenarioRelative = "match/scenarios/hearthline_crossing.json";
        var originalScenario = File.ReadAllText(Path.Combine(copy.Root, scenarioRelative));
        var validTerrain = JsonNode.Parse(originalScenario)!.AsObject()["terrain"]!.AsArray()
            .Select(entry => entry!.GetValue<string>())
            .ToArray();

        var variants = new List<string[]>
        {
            Array.Empty<string>(),
            new[] { "; comment only" },
            new[] { "....", "...", "...." },
            new[] { "....X...." },
            validTerrain.Select(line => line.Replace('.', 'X')).ToArray(),
            validTerrain.Take(validTerrain.Length / 2).ToArray(),
            Enumerable.Repeat(new string('s', 40), 24).ToArray(),
            validTerrain.Select((line, index) => index == 0 ? line + "!" : line).ToArray()
        };

        foreach (var variant in variants)
        {
            WriteTerrain(copy, scenarioRelative, originalScenario, variant);
            var report = DataValidator.ValidateDataRoot(copy.Root);
            Assert.False(report.Ok, "Malformed map variant unexpectedly validated.");
            Assert.Contains(report.Issues, issue => issue.Severity == DataValidationSeverity.Error);
            Assert.True(
                report.Issues.Any(issue =>
                    issue.Code.StartsWith("scenario:", StringComparison.Ordinal) ||
                    issue.Code == "scenario-directory" ||
                    issue.Code == "snapshot-build"),
                FormatIssues(report));
        }

        copy.Write(scenarioRelative, originalScenario);
        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
    }

    private static void WriteTerrain(
        TempDataCopy copy,
        string scenarioRelative,
        string originalScenario,
        string[] terrain)
    {
        var node = JsonNode.Parse(originalScenario)!.AsObject();
        var array = new JsonArray();
        foreach (var line in terrain)
        {
            array.Add(line);
        }

        node["terrain"] = array;
        copy.Write(scenarioRelative, node.ToJsonString());
    }

    [Fact]
    public void MalformedJsonFuzz_NeverThrowsAndAlwaysReportsErrors()
    {
        using var copy = new TempDataCopy();
        var targets = new[]
        {
            "match/poc_match.json",
            "match/scenarios/hearthline_crossing.json",
            "match/scenarios/campaign_earthans_01.json",
            "campaign/poc_campaign.json",
            "input/hotkey_actions.json",
            "input/hotkey_profiles/classic.json",
            "movement/crowd_settings.json",
            "terrain/movement_classes.json",
            "economy/resources.json",
            "assets/manifest.json",
            "assets/models/hearthwell.gltf"
        };
        var random = new Random(20261216);
        const string garbage = " \u0001{\"broken\": [";
        for (var iteration = 0; iteration < 18; iteration++)
        {
            var relativePath = targets[iteration % targets.Length];
            var original = File.ReadAllText(Path.Combine(copy.Root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
            var cut = random.Next(0, Math.Max(1, original.Length));
            var mutated = original[..cut] + garbage;
            copy.Write(relativePath, mutated);

            DataValidationReport report;
            try
            {
                report = DataValidator.ValidateDataRoot(copy.Root);
            }
            catch (Exception exception)
            {
                Assert.Fail($"Validator threw on fuzz iteration {iteration} ({relativePath}): {exception}");
                return;
            }

            Assert.False(report.Ok, $"Fuzz iteration {iteration} ({relativePath}) unexpectedly validated.");
            Assert.Contains(report.Issues, issue => issue.Severity == DataValidationSeverity.Error);
            copy.Restore(relativePath);
        }

        var restored = DataValidator.ValidateDataRoot(copy.Root);
        Assert.True(restored.Ok, FormatIssues(restored));
    }

    private static System.Text.Json.JsonDocument ReadGltfRoot(byte[] bytes)
    {
        if (bytes.Length >= 4 &&
            bytes[0] == (byte)'g' && bytes[1] == (byte)'l' &&
            bytes[2] == (byte)'T' && bytes[3] == (byte)'F')
        {
            Assert.True(bytes.Length >= 20, "GLB is too short.");
            Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4)));
            Assert.Equal((uint)bytes.Length, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8, 4)));
            var offset = 12;
            while (offset + 8 <= bytes.Length)
            {
                var chunkLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset, 4));
                var chunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4, 4));
                var dataStart = offset + 8;
                Assert.True(dataStart + chunkLength <= bytes.Length, "GLB chunk extends out of bounds.");
                if (chunkType == 0x4E4F534A)
                {
                    var length = chunkLength;
                    while (length > 0 && bytes[dataStart + length - 1] is 0 or 0x20)
                    {
                        length--;
                    }

                    return System.Text.Json.JsonDocument.Parse(bytes.AsSpan(dataStart, length).ToArray());
                }

                offset = dataStart + chunkLength;
            }

            throw new InvalidDataException("GLB is missing a JSON chunk.");
        }

        var start = bytes.Length >= 3 &&
                    bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF
            ? 3
            : 0;
        return System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(bytes, start, bytes.Length - start));
    }

    private static byte[] BuildSyntheticGlb(
        int triangleCount,
        bool includeBinChunk = true,
        Action<JsonObject>? mutateJson = null)
    {
        var indexCount = triangleCount * 3;
        var vertexCount = indexCount;
        var positionBytes = vertexCount * 12;
        var texCoordBytes = vertexCount * 8;
        var indexBytes = indexCount * 2;
        var binLength = (positionBytes + texCoordBytes + indexBytes + 3) & ~3;
        var clips = string.Join(
            ",",
            new[] { "idle", "move", "attack", "cast", "death" }.Select(clip =>
                $$$"""{"name":"{{{clip}}}","channels":[{"sampler":0,"target":{"node":0,"path":"translation"}}],"samplers":[{"input":0,"output":1}]}"""));
        var json =
            $$"""
              {
                "asset": { "version": "2.0" },
                "scene": 0,
                "scenes": [ { "nodes": [ 0 ] } ],
                "nodes": [ { "name": "Root", "mesh": 0 } ],
                "meshes": [
                  {
                    "name": "SyntheticMesh",
                    "primitives": [
                      { "attributes": { "POSITION": 0, "TEXCOORD_0": 1 }, "indices": 2 }
                    ]
                  }
                ],
                "accessors": [
                  { "bufferView": 0, "componentType": 5126, "count": {{vertexCount}}, "type": "VEC3", "min": [0, 0, 0], "max": [1, 1, 0] },
                  { "bufferView": 1, "componentType": 5126, "count": {{vertexCount}}, "type": "VEC2" },
                  { "bufferView": 2, "componentType": 5123, "count": {{indexCount}}, "type": "SCALAR" }
                ],
                "bufferViews": [
                  { "buffer": 0, "byteOffset": 0, "byteLength": {{positionBytes}} },
                  { "buffer": 0, "byteOffset": {{positionBytes}}, "byteLength": {{texCoordBytes}} },
                  { "buffer": 0, "byteOffset": {{positionBytes + texCoordBytes}}, "byteLength": {{indexBytes}} }
                ],
                "buffers": [ { "byteLength": {{binLength}} } ],
                "animations": [ {{clips}} ]
              }
              """;
        var root = JsonNode.Parse(json)!.AsObject();
        mutateJson?.Invoke(root);
        var bin = new byte[binLength];
        return BuildGlb(Encoding.UTF8.GetBytes(root.ToJsonString()), includeBinChunk ? bin : null);
    }

    private static byte[] BuildGlb(byte[] jsonBytes, byte[]? binBytes)
    {
        var jsonPadded = PadToFour(jsonBytes, 0x20);
        var binPadded = binBytes is null ? null : PadToFour(binBytes, 0x00);
        var totalLength = 12 + 8 + jsonPadded.Length + (binPadded is null ? 0 : 8 + binPadded.Length);
        var result = new byte[totalLength];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0, 4), 0x46546C67u);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), 2u);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8, 4), (uint)totalLength);
        var offset = 12;
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, 4), (uint)jsonPadded.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset + 4, 4), 0x4E4F534Au);
        offset += 8;
        jsonPadded.CopyTo(result, offset);
        offset += jsonPadded.Length;
        if (binPadded is not null)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, 4), (uint)binPadded.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset + 4, 4), 0x004E4942u);
            offset += 8;
            binPadded.CopyTo(result, offset);
            offset += binPadded.Length;
        }

        Assert.Equal(totalLength, offset);
        return result;
    }

    private static byte[] PadToFour(byte[] bytes, byte padding)
    {
        var paddedLength = (bytes.Length + 3) & ~3;
        if (paddedLength == bytes.Length)
        {
            return bytes;
        }

        var padded = new byte[paddedLength];
        Array.Fill(padded, padding);
        bytes.CopyTo(padded, 0);
        return padded;
    }

    private static void WriteSyntheticModel(
        TempDataCopy copy,
        string assetRelativePath,
        byte[] glbBytes,
        int triangleCount)
    {
        copy.WriteBytes(assetRelativePath, glbBytes);
        var manifestPath = Path.Combine(copy.Root, "assets", "manifest.json");
        var manifest = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsObject();
        var entry = manifest["models"]!.AsArray()
            .OfType<JsonObject>()
            .First(node => node["id"]?.GetValue<string>() == "units_earthans_artisan");
        entry["file"] = assetRelativePath.StartsWith("assets/", StringComparison.Ordinal)
            ? assetRelativePath["assets/".Length..]
            : assetRelativePath;
        entry["sha256"] = Convert.ToHexString(SHA256.HashData(glbBytes)).ToLowerInvariant();
        entry["triangles"] = triangleCount;
        copy.Write("assets/manifest.json", manifest.ToJsonString());
    }

    private static string FormatIssues(DataValidationReport report) =>
        string.Join(Environment.NewLine, report.Issues.Select(issue => $"{issue.Severity} [{issue.Code}] {issue.Path}: {issue.Message}"));

    private sealed class TempDataCopy : IDisposable
    {
        private readonly Dictionary<string, byte[]> _backups = new(StringComparer.Ordinal);

        public TempDataCopy()
        {
            Root = Path.Combine(Path.GetTempPath(), $"vibecraft_data_{Guid.NewGuid():N}");
            CopyDirectory(TestData.DataRoot, Root);
        }

        public string Root { get; }

        public void Write(string relativePath, string content)
        {
            var path = Resolve(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path) && !_backups.ContainsKey(relativePath))
            {
                _backups[relativePath] = File.ReadAllBytes(path);
            }

            File.WriteAllText(path, content);
        }

        public void WriteBytes(string relativePath, byte[] content)
        {
            var path = Resolve(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path) && !_backups.ContainsKey(relativePath))
            {
                _backups[relativePath] = File.ReadAllBytes(path);
            }

            File.WriteAllBytes(path, content);
        }

        public void Restore(string relativePath)
        {
            if (!_backups.TryGetValue(relativePath, out var original))
            {
                return;
            }

            var path = Resolve(relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, original);
            _backups.Remove(relativePath);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root))
                {
                    Directory.Delete(Root, recursive: true);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private string Resolve(string relativePath) =>
            Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));

        private static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var directory in Directory.GetDirectories(source))
            {
                CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
            }

            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
            }
        }
    }
}
