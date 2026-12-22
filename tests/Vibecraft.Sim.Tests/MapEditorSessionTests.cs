using Vibecraft.Sim.Editor;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class MapEditorSessionTests
{
    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "vibecraft-editor-tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    [Fact]
    public void CatalogDiscovery_FindsAllBuiltInMaps()
    {
        var entries = MapCatalogDiscovery.Discover(TestData.DataRoot, customMapsDir: null);
        Assert.Equal(62, entries.Count);
        Assert.Equal(8, entries.Count(entry => entry.Category == MapCategory.Skirmish));
        Assert.Equal(44, entries.Count(entry => entry.Category == MapCategory.Campaign));
        Assert.Equal(10, entries.Count(entry => entry.Category == MapCategory.Coop));
        Assert.Equal(0, entries.Count(entry => entry.Category == MapCategory.Custom));
        Assert.All(entries, entry =>
        {
            Assert.True(entry.IsReadOnly);
            Assert.True(File.Exists(entry.FilePath));
            Assert.True(entry.Width > 0 && entry.Height > 0);
            Assert.True(entry.MaxPlayers >= 2);
            Assert.False(string.IsNullOrWhiteSpace(entry.Biome));
        });
        Assert.Equal(8, MapCatalogDiscovery.FilterByCategory(entries, "skirmish").Count);
        Assert.Equal(44, MapCatalogDiscovery.FilterByCategory(entries, "campaign").Count);
        Assert.Equal(10, MapCatalogDiscovery.FilterByCategory(entries, "coop").Count);
        Assert.Equal(62, MapCatalogDiscovery.FilterByCategory(entries, "all").Count);
    }

    [Fact]
    public void AllBuiltInMaps_OpenRoundTripAndValidate()
    {
        var catalog = MatchCatalog.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var entries = MapCatalogDiscovery.Discover(TestData.DataRoot);
        var tempDirectory = CreateTempDirectory();
        try
        {
            foreach (var entry in entries)
            {
                var session = new MapEditorSession();
                session.LoadFromFile(entry.FilePath, TestData.DataRoot);
                Assert.Equal(entry.Id, session.Document.Id);
                Assert.Equal(entry.Width, session.Document.Width);
                Assert.Equal(entry.Height, session.Document.Height);
                Assert.False(session.IsDirty);

                var scenario = session.Document.ToScenario();
                Assert.Equal(entry.Category is MapCategory.Campaign or MapCategory.Coop ? 3 : 2, scenario.FormatVersion);
                Assert.Equal(session.Document.Width, scenario.Grid.Width);
                Assert.Equal(session.Document.Height, scenario.Grid.Height);
                Assert.Equal(session.Document.Starts.Count, scenario.Starts.Count);
                Assert.Equal(session.Document.Nodes.Count, scenario.Nodes.Count);

                var report = session.Validate(catalog, table);
                Assert.True(
                    report.Ok,
                    $"{entry.Id}: {string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}"))}"
                );

                var firstJson = session.Document.ToJson();
                var file = Path.Combine(tempDirectory, $"{entry.Id}.vcmap.json");
                session.Save(file);
                Assert.False(session.IsDirty);
                var reopened = new MapEditorSession();
                reopened.LoadFromFile(file, TestData.DataRoot);
                Assert.Equal(firstJson, reopened.Document.ToJson());
                Assert.True(reopened.Validate(catalog, table).Ok);
            }
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void TerrainBrushes_FloodFillAndLine_EditCellsAndResetElevation()
    {
        var session = new MapEditorSession();
        session.NewMap("brush_test", "Brush Test", 32, 32);

        session.PaintTerrainCells(new[] { new GridPos(4, 4) }, TerrainKind.Land);
        session.PaintElevation(new[] { new GridPos(4, 4) }, ElevationEditOp.SetTier, 2);
        Assert.Equal(2, session.Document.Elevation[4 * 32 + 4]);

        session.PaintTerrainBrush(new GridPos(4, 4), 1, TerrainKind.ShallowWater, applySymmetry: false);
        Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[4 * 32 + 4]);
        Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[4 * 32 + 5]);
        Assert.Equal(0, session.Document.Elevation[4 * 32 + 4]);
        Assert.False(session.Document.Ramps[4 * 32 + 4]);

        session.PaintTerrainRect(new GridPos(10, 10), new GridPos(12, 11), TerrainKind.DeepWater);
        for (var y = 10; y <= 11; y++)
        {
            for (var x = 10; x <= 12; x++)
            {
                Assert.Equal(TerrainKind.DeepWater, session.Document.Cells[y * 32 + x]);
            }
        }

        session.FloodFillTerrain(new GridPos(10, 10), TerrainKind.Bridge);
        for (var y = 10; y <= 11; y++)
        {
            for (var x = 10; x <= 12; x++)
            {
                Assert.Equal(TerrainKind.Bridge, session.Document.Cells[y * 32 + x]);
            }
        }

        session.PaintTerrainLine(new GridPos(20, 5), new GridPos(25, 5), 0, TerrainKind.Cliff);
        for (var x = 20; x <= 25; x++)
        {
            Assert.Equal(TerrainKind.Cliff, session.Document.Cells[5 * 32 + x]);
        }
    }

    [Theory]
    [InlineData(MapSymmetryMode.Rotational180)]
    [InlineData(MapSymmetryMode.Rotational90)]
    [InlineData(MapSymmetryMode.MirrorX)]
    [InlineData(MapSymmetryMode.MirrorY)]
    public void TerrainSymmetry_MirrorsPaintedCells(MapSymmetryMode mode)
    {
        var session = new MapEditorSession();
        session.NewMap("symmetry_test", "Symmetry Test", 32, 32, symmetry: mode);
        var source = new GridPos(2, 3);
        session.PaintTerrainCells(new[] { source }, TerrainKind.ShallowWater, applySymmetry: true);
        foreach (var mirrored in MapSymmetry.ExpandCell(source, 32, 32, mode))
        {
            Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[mirrored.Y * 32 + mirrored.X]);
        }

        if (mode == MapSymmetryMode.Rotational180)
        {
            Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[28 * 32 + 29]);
        }
        else if (mode == MapSymmetryMode.Rotational90)
        {
            Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[2 * 32 + 28]);
            Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[29 * 32 + 3]);
        }
        else if (mode == MapSymmetryMode.MirrorX)
        {
            Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[3 * 32 + 29]);
        }
        else
        {
            Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[28 * 32 + 2]);
        }

        if (mode == MapSymmetryMode.Rotational90)
        {
            session.NewMap("non_square", "Non Square", 40, 30, symmetry: mode);
            session.PaintTerrainCells(new[] { new GridPos(3, 4) }, TerrainKind.Cliff);
            Assert.NotNull(MapSymmetry.GetWarning(40, 30, MapSymmetryMode.Rotational90));
        }
    }

    [Fact]
    public void SymmetryMode_NoneDoesNotMirror()
    {
        var session = new MapEditorSession();
        session.NewMap("no_symmetry", "No Symmetry", 32, 32);
        session.PaintTerrainCells(new[] { new GridPos(2, 3) }, TerrainKind.Cliff);
        Assert.Equal(TerrainKind.Cliff, session.Document.Cells[3 * 32 + 2]);
        Assert.Equal(TerrainKind.Land, session.Document.Cells[3 * 32 + 29]);
        Assert.Equal(TerrainKind.Land, session.Document.Cells[20 * 32 + 29]);
    }

    [Fact]
    public void ElevationBrushes_EnforceLandAndRecalculateRamps()
    {
        var session = new MapEditorSession();
        session.NewMap("elevation_test", "Elevation Test", 32, 32);
        session.PaintTerrainCells(new[] { new GridPos(4, 5), new GridPos(5, 5), new GridPos(6, 5) }, TerrainKind.Land);

        session.PaintElevation(
            new[] { new GridPos(4, 5), new GridPos(6, 5) },
            ElevationEditOp.SetTier,
            1,
            applySymmetry: false);
        session.PaintElevation(new[] { new GridPos(5, 5) }, ElevationEditOp.SetRamp, applySymmetry: false);
        Assert.True(session.Document.Ramps[5 * 32 + 5]);
        Assert.Equal(0, session.Document.Elevation[5 * 32 + 5]);
        Assert.Equal(1, session.Document.Elevation[5 * 32 + 4]);
        Assert.Equal(1, session.Document.Elevation[5 * 32 + 6]);

        session.PaintElevation(new[] { new GridPos(5, 5) }, ElevationEditOp.Raise, applySymmetry: false);
        Assert.False(session.Document.Ramps[5 * 32 + 5]);
        Assert.Equal(1, session.Document.Elevation[5 * 32 + 5]);
        session.PaintElevation(new[] { new GridPos(5, 5) }, ElevationEditOp.Lower, applySymmetry: false);
        Assert.Equal(0, session.Document.Elevation[5 * 32 + 5]);

        session.PaintElevation(new[] { new GridPos(5, 5) }, ElevationEditOp.SetRamp, applySymmetry: false);
        session.PaintElevation(new[] { new GridPos(5, 5) }, ElevationEditOp.ClearRamp, applySymmetry: false);
        Assert.False(session.Document.Ramps[5 * 32 + 5]);

        session.PaintTerrainCells(new[] { new GridPos(4, 5) }, TerrainKind.DeepWater, applySymmetry: false);
        Assert.Equal(TerrainKind.DeepWater, session.Document.Cells[5 * 32 + 4]);
        Assert.Equal(0, session.Document.Elevation[5 * 32 + 4]);
        Assert.False(session.Document.Ramps[5 * 32 + 4]);
    }

    [Fact]
    public void UndoRedo_AndStrokeBatching_BehaveDeterministically()
    {
        var session = new MapEditorSession();
        session.NewMap("undo_test", "Undo Test", 32, 32);

        session.BeginStroke();
        for (var y = 2; y <= 8; y++)
        {
            for (var x = 2; x <= 8; x++)
            {
                session.PaintTerrainCells(
                    new[] { new GridPos(x, y) },
                    TerrainKind.ShallowWater,
                    applySymmetry: false);
            }
        }

        session.EndStroke();
        Assert.Equal(1, session.UndoDepth);
        Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[4 * 32 + 4]);

        Assert.True(session.Undo());
        Assert.Equal(TerrainKind.Land, session.Document.Cells[4 * 32 + 4]);
        Assert.False(session.CanUndo);

        Assert.True(session.Redo());
        Assert.Equal(TerrainKind.ShallowWater, session.Document.Cells[4 * 32 + 4]);
        Assert.False(session.CanRedo);

        session.PaintTerrainCells(new[] { new GridPos(12, 12) }, TerrainKind.Cliff, applySymmetry: false);
        Assert.Equal(2, session.UndoDepth);
        session.Undo();
        session.PaintTerrainCells(new[] { new GridPos(13, 13) }, TerrainKind.Bridge, applySymmetry: false);
        Assert.False(session.CanRedo);
        Assert.Equal(TerrainKind.Land, session.Document.Cells[12 * 32 + 12]);
        Assert.Equal(TerrainKind.Bridge, session.Document.Cells[13 * 32 + 13]);

        for (var i = 0; i < MapEditorSession.MaxHistoryDepth + 10; i++)
        {
            session.PaintTerrainCells(
                new[] { new GridPos(i % 32, 20) },
                i % 2 == 0 ? TerrainKind.Cliff : TerrainKind.Land,
                applySymmetry: false);
        }

        Assert.Equal(MapEditorSession.MaxHistoryDepth, session.UndoDepth);
    }

    [Fact]
    public void StampBase_CreatesValidMainBaseLayoutAndSupportsSymmetry()
    {
        var catalog = MatchCatalog.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var session = new MapEditorSession();
        session.NewMap("base_test", "Base Test", 48, 36);
        session.StampBase(new Vec2(10f, 12f), isMainBase: true, arcAngleDegrees: 0f, addStartSlot: true);
        Assert.Single(session.Document.Starts);
        Assert.Single(session.Document.BaseSites);
        Assert.Equal(10, session.Document.Nodes.Count);
        Assert.Equal(8, session.Document.Nodes.Count(node => node.Kind == ResourceKind.Loam));
        Assert.Equal(2, session.Document.Nodes.Count(node => node.Kind == ResourceKind.Lumen));
        Assert.True(Vec2.Distance(session.Document.Starts[0].Center, session.Document.BaseSites[0]) > 0.5f);

        var report = session.Validate(catalog, table);
        Assert.True(report.Ok, string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));

        session.NewMap("base_sym_test", "Base Symmetry Test", 48, 36, symmetry: MapSymmetryMode.Rotational180);
        session.StampBase(
            new Vec2(10f, 12f),
            isMainBase: true,
            arcAngleDegrees: 0f,
            addStartSlot: true,
            applySymmetry: true);
        Assert.Equal(2, session.Document.BaseSites.Count);
        Assert.Equal(2, session.Document.Starts.Count);
        Assert.Equal(20, session.Document.Nodes.Count);
        Assert.Contains(session.Document.BaseSites, site => Vec2.Distance(site, new Vec2(38f, 24f)) <= 0.05f);
        Assert.All(session.Document.Starts, start => Assert.Equal(TerrainKind.Land, session.Document.Cells[(int)start.Center.Y * 48 + (int)start.Center.X]));
    }

    [Fact]
    public void StampBase_EnforcesEightTwoOrTwelveThreeProfiles()
    {
        var catalog = MatchCatalog.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var session = new MapEditorSession();
        session.NewMap("large_base_test", "Large Base Test", 64, 48);
        session.StampBase(
            new Vec2(14f, 24f),
            isMainBase: true,
            arcAngleDegrees: 0f,
            loamCount: 12,
            lumenCount: 3,
            addStartSlot: true,
            applySymmetry: false);
        Assert.Equal(15, session.Document.Nodes.Count);
        Assert.Equal(12, session.Document.Nodes.Count(node => node.Kind == ResourceKind.Loam));
        Assert.Equal(3, session.Document.Nodes.Count(node => node.Kind == ResourceKind.Lumen));
        var report = session.Validate(catalog, table);
        Assert.True(report.Ok, string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));

        Assert.Throws<ArgumentException>(() => session.StampBase(
            new Vec2(14f, 24f),
            isMainBase: true,
            arcAngleDegrees: 0f,
            loamCount: 4,
            lumenCount: 1,
            addStartSlot: false,
            applySymmetry: false));
        Assert.Throws<ArgumentException>(() => session.StampBase(
            new Vec2(14f, 24f),
            isMainBase: true,
            arcAngleDegrees: 0f,
            loamCount: 10,
            lumenCount: 3,
            addStartSlot: false,
            applySymmetry: false));
    }

    [Fact]
    public void StampBase_FlattensWaterAndElevationIntoPad()
    {
        var catalog = MatchCatalog.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var session = new MapEditorSession();
        session.NewMap("base_flatten", "Base Flatten", 40, 32);
        session.PaintTerrainRect(new GridPos(4, 4), new GridPos(16, 16), TerrainKind.DeepWater, applySymmetry: false);
        session.PaintElevation(
            new[] { new GridPos(5, 5), new GridPos(6, 5) },
            ElevationEditOp.SetTier,
            2,
            applySymmetry: false);
        session.StampBase(new Vec2(10f, 10f), isMainBase: true, arcAngleDegrees: 90f, addStartSlot: true);

        var report = session.Validate(catalog, table);
        Assert.True(report.Ok, string.Join("; ", report.Issues.Select(issue => $"{issue.Code}: {issue.Message}")));
        Assert.Equal(TerrainKind.Land, session.Document.Cells[10 * 40 + 10]);
        Assert.Equal(0, session.Document.Elevation[10 * 40 + 10]);
    }

    [Fact]
    public void AreasAndTriggers_CrudAndReorder()
    {
        var session = new MapEditorSession();
        session.NewMap("crud_test", "Crud Test", 32, 32);

        var rect = new MapAreaDefinition(
            "area_x",
            "Area X",
            MapAreaShape.Rect,
            new Vec2(2, 2),
            new Vec2(6, 6),
            Vec2.Zero,
            0f);
        var circle = new MapAreaDefinition(
            "area_y",
            "Area Y",
            MapAreaShape.Circle,
            Vec2.Zero,
            Vec2.Zero,
            new Vec2(20, 20),
            3f,
            "#ff0000");
        session.UpsertArea(rect);
        session.UpsertArea(circle);
        Assert.Equal(2, session.Document.Areas.Count);
        var movedRect = rect with { Min = new Vec2(3, 3), Max = new Vec2(7, 7) };
        session.UpsertArea(movedRect);
        Assert.Equal(2, session.Document.Areas.Count);
        Assert.Equal(new Vec2(3, 3), session.Document.Areas.Single(area => area.Id == "area_x").Min);
        session.RemoveArea("area_y");
        Assert.Single(session.Document.Areas);

        var triggerA = new MapTriggerDefinition(
            "trig_a",
            "Trigger A",
            Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.UnitInArea, AreaId: "area_x")
            },
            Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Text: "hello")
            });
        var triggerB = new MapTriggerDefinition("trig_b", "Trigger B");
        session.UpsertTrigger(triggerA);
        session.UpsertTrigger(triggerB);
        Assert.Equal(new[] { "trig_a", "trig_b" }, session.Document.Triggers.Select(trigger => trigger.Id));
        session.ReorderTrigger("trig_b", 0);
        Assert.Equal(new[] { "trig_b", "trig_a" }, session.Document.Triggers.Select(trigger => trigger.Id));
        session.UpsertTrigger(triggerB with { Name = "Trigger B Updated" });
        Assert.Equal("Trigger B Updated", session.Document.Triggers[0].Name);
        session.RemoveTrigger("trig_a");
        Assert.Single(session.Document.Triggers);
    }

    [Fact]
    public void ObjectsAndPlayers_Crud()
    {
        var session = new MapEditorSession();
        session.NewMap("objects_test", "Objects Test", 32, 32, symmetry: MapSymmetryMode.Rotational180);
        session.UpsertStart(0, new Vec2(4.5f, 4.5f));
        session.UpsertResourceNode(null, ResourceKind.Loam, new Vec2(8.5f, 8.5f), 900);
        session.UpsertResourceNode(0, ResourceKind.Lumen, new Vec2(9.5f, 8.5f), 1200);
        Assert.Equal(ResourceKind.Lumen, session.Document.Nodes[0].Kind);
        session.UpsertResourceNode(null, ResourceKind.Loam, new Vec2(12.5f, 12.5f), 900, applySymmetry: true);
        Assert.True(session.Document.Nodes.Count >= 3);
        session.RemoveResourceNode(session.Document.Nodes.Count - 1);

        session.UpsertWatchtower("tower_1", new Vec2(16.5f, 16.5f));
        Assert.Single(session.Document.Watchtowers);
        session.UpsertWatchtower("tower_1", new Vec2(17.5f, 16.5f), vision: 12, captureRadius: 4);
        Assert.Equal(17.5f, session.Document.Watchtowers[0].Position.X);
        session.RemoveWatchtower("tower_1");
        Assert.Empty(session.Document.Watchtowers);

        session.UpsertDestructible("rock_1", new Vec2(10.5f, 10.5f), radius: 0.6f, maxHp: 300);
        Assert.Single(session.Document.Destructibles);
        session.RemoveDestructible("rock_1");

        session.UpsertPreplacedUnit("unit_1", 0, "earthans.artisan", new Vec2(6.5f, 6.5f), "scout", "idle");
        Assert.Single(session.Document.PreplacedUnits);
        session.UpsertPreplacedUnit("unit_1", 0, "earthans.artisan", new Vec2(7.5f, 6.5f), "scout", "hold");
        Assert.Equal("hold", session.Document.PreplacedUnits[0].InitialOrder);
        session.RemovePreplacedUnit("unit_1");

        session.UpsertPreplacedBuilding(
            "building_1",
            0,
            "earthans.earthforge",
            new Vec2(14.5f, 14.5f),
            isComplete: true,
            tag: "outpost");
        Assert.Single(session.Document.PreplacedBuildings);
        session.RemovePreplacedBuilding("building_1");

        session.ConfigurePlayerSlot(new ScenarioPlayerSlotDefinition(
            0,
            "earthans",
            0,
            ScenarioSlotController.Human,
            StartingLoam: 300,
            StartingLumen: 50));
        session.ConfigurePlayerSlot(new ScenarioPlayerSlotDefinition(
            1,
            "rorgh",
            1,
            ScenarioSlotController.Scripted,
            SpawnDefaultHeadquarters: false));
        Assert.Equal(2, session.Document.PlayerSlots.Count);
        session.ConfigurePlayerSlot(session.Document.PlayerSlots[0] with { StartingLoam = 400 });
        Assert.Equal(400, session.Document.PlayerSlots[0].StartingLoam);
        session.RemoveStart(0);
        Assert.Empty(session.Document.Starts);
    }

    [Fact]
    public void Validation_ReportsAuthoringErrorsWithFocusedIssues()
    {
        var catalog = MatchCatalog.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var session = new MapEditorSession();
        session.NewMap("invalid_test", "Invalid Test", 32, 32);
        var blankReport = session.Validate(catalog, table);
        Assert.False(blankReport.Ok);
        Assert.Contains(blankReport.Issues, issue => issue.Code == "start-missing");
        Assert.Contains(blankReport.Issues, issue => issue.Code == "node-missing");

        session.SetBiome("unknown_biome");
        session.PaintTerrainCells(new[] { new GridPos(4, 4) }, TerrainKind.DeepWater, applySymmetry: false);
        session.UpsertStart(0, new Vec2(4.5f, 4.5f));
        session.UpsertResourceNode(null, ResourceKind.Loam, new Vec2(10.5f, 10.5f), 900);
        session.UpsertWatchtower("tower_water", new Vec2(4.5f, 4.5f));
        session.UpsertArea(new MapAreaDefinition(
            "area_x",
            "Area X",
            MapAreaShape.Circle,
            Vec2.Zero,
            Vec2.Zero,
            new Vec2(16f, 16f),
            2f));
        session.UpsertTrigger(new MapTriggerDefinition(
            "trig_bad",
            "Bad Trigger",
            Conditions: new[]
            {
                new TriggerConditionDefinition(
                    TriggerConditionKind.UnitInArea,
                    Owner: "bogus",
                    AreaId: "missing_area",
                    UnitTypeId: "unknown.unit")
            },
            Tasks: new[]
            {
                new TriggerTaskDefinition(
                    TriggerTaskKind.OrderUnitsAttackMove,
                    Owner: "enemy",
                    SourceAreaId: "area_y",
                    TargetAreaId: "area_z",
                    UnitTypeId: "unknown.unit"),
                new TriggerTaskDefinition(
                    TriggerTaskKind.SpawnBuilding,
                    BuildingTypeId: "unknown.building")
            }));
        session.PaintElevation(new[] { new GridPos(12, 12) }, ElevationEditOp.SetRamp, applySymmetry: false);

        var report = session.Validate(catalog, table);
        Assert.False(report.Ok);
        var codes = report.Issues.Select(issue => issue.Code).ToHashSet();
        Assert.Contains("biome", codes);
        Assert.Contains("start-not-land", codes);
        Assert.Contains("watchtower-not-land", codes);
        Assert.Contains("trigger-owner-token", codes);
        Assert.Contains("trigger-area-missing", codes);
        Assert.Contains("trigger-unit-type", codes);
        Assert.Contains("trigger-building-type", codes);
        Assert.Contains("ramp-invalid", codes);
        Assert.Contains(report.Issues, issue => issue.FocusPoint is not null);
    }

    [Fact]
    public void BlankDocument_PreviewFallbackAllowsToScenario()
    {
        var session = new MapEditorSession();
        session.NewMap("blank_preview", "Blank Preview", 24, 24);
        var scenario = session.Document.ToScenario();
        Assert.Single(scenario.Starts);
        Assert.Single(scenario.Nodes);
        Assert.Equal("blank_preview", scenario.Id);
    }

    [Fact]
    public void Resize_AnchorsOldContentAndPreservesElevation()
    {
        var session = new MapEditorSession();
        session.NewMap("resize_test", "Resize Test", 24, 24);
        session.PaintTerrainCells(new[] { new GridPos(1, 1) }, TerrainKind.Cliff, applySymmetry: false);
        session.PaintElevation(new[] { new GridPos(2, 2) }, ElevationEditOp.SetTier, 2, applySymmetry: false);
        session.Resize(32, 32, 0f, 0f);
        Assert.Equal(32, session.Document.Width);
        Assert.Equal(TerrainKind.Cliff, session.Document.Cells[1 * 32 + 1]);
        Assert.Equal(2, session.Document.Elevation[2 * 32 + 2]);
        session.Undo();
        Assert.Equal(24, session.Document.Width);
    }

    [Fact]
    public void PaintingWaterUnderWatchtowerOrDestructible_DoesNotCrashPreviewToScenario()
    {
        var session = new MapEditorSession();
        session.NewMap("water_under_obj", "Water Under Objects", 24, 24);
        session.UpsertStart(0, new Vec2(5.5f, 5.5f));
        session.UpsertResourceNode(null, ResourceKind.Loam, new Vec2(9.5f, 5.5f), 900);
        session.UpsertWatchtower("wt1", new Vec2(12.5f, 12.5f), 10.0, 3.0f);
        session.UpsertDestructible("rock1", new Vec2(14.5f, 12.5f), 0.55f, 240);

        session.PaintTerrainCells(
            new[] { new GridPos(12, 12), new GridPos(14, 12) },
            TerrainKind.DeepWater,
            applySymmetry: false);

        // Editor preview mode must not throw while the user is actively painting.
        var preview = session.Document.ToScenario(relaxEmptyStartNodeChecks: true);
        Assert.Empty(preview.Watchtowers);
        Assert.Empty(preview.Destructibles);

        // Strict mode and MapValidator must still reject the misplaced objects.
        Assert.Throws<ArgumentException>(() => session.Document.ToScenario(relaxEmptyStartNodeChecks: false));
        var report = session.Validate(TestData.LoadMatchContent().Catalog, TestData.LoadMovementTable());
        Assert.False(report.Ok);
        Assert.Contains(report.Issues, issue => issue.Code == "watchtower-not-land");
        Assert.Contains(report.Issues, issue => issue.Code == "destructible-not-land");
    }
}
