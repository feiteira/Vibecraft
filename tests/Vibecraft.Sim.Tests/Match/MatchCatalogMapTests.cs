using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests.Match;

public class MatchCatalogMapTests
{
    [Fact]
    public void MatchContent_DefinesFourCompleteRacesAndBuildings()
    {
        var content = MatchContent.LoadFromDataRoot(TestData.DataRoot);
        var catalog = content.Catalog;

        Assert.Equal(20, catalog.TickRate);
        Assert.Equal(6, catalog.StartingWorkers);
        Assert.Equal(200, catalog.StartingLoam);
        Assert.Equal(0, catalog.StartingLumen);
        Assert.Equal(200, catalog.MaxSupply);
        Assert.Equal(4, catalog.Races.Count);
        Assert.Equal(46, catalog.Units.Count);
        Assert.Equal(32, catalog.Buildings.Count);

        foreach (var race in catalog.Races.Values)
        {
            var units = race.UnitIds.Select(catalog.GetUnit).ToArray();
            var expectedUnits = race.Id == "choir" ? 13 : 11;
            Assert.Equal(expectedUnits, units.Length);
            var worker = Assert.Single(units.Where(unit => unit.IsWorker));
            Assert.Equal(race.WorkerUnitId, worker.Id);
            Assert.Equal(0, worker.Lumen);
            Assert.True(worker.Loam > 0);
            Assert.Equal(expectedUnits - 1, units.Count(unit => !unit.IsWorker));

            var buildings = catalog.GetBuildingsForRace(race.Id);
            Assert.Equal(8, buildings.Count);
            Assert.Single(buildings, building => building.Role == BuildingRole.Headquarters);
            Assert.Contains(buildings, building => building.Role == BuildingRole.Production);
            Assert.Single(buildings, building => building.Role == BuildingRole.Supply);
            Assert.Single(buildings, building => building.Role == BuildingRole.Hearthtap);
            Assert.Equal(3, buildings.Count(building => building.Role == BuildingRole.Production));
            Assert.Equal(2, buildings.Count(building => building.Role == BuildingRole.Tech));

            var headquarters = buildings.Single(building => building.Role == BuildingRole.Headquarters);
            Assert.True(headquarters.DropOff);
            Assert.True(headquarters.SupplyProvided > 0);
            Assert.Equal(new[] { worker.Id }, headquarters.Trains);
            var trained = buildings.SelectMany(building => building.Trains).ToHashSet(StringComparer.Ordinal);
            Assert.All(units, unit => Assert.Contains(unit.Id, trained));

            foreach (var unit in units)
            {
                Assert.True(unit.MaxHp > 0);
                Assert.True(unit.Speed > 0f);
                Assert.True(unit.Vision > 0.0);
                Assert.True(unit.TrainTicks > 0);
                Assert.True(unit.AttackDamage > 0);
                Assert.True(unit.AttackCooldownTicks > 0);
            }
        }
    }

    [Fact]
    public void HearthlineCrossing_IsRotationallySymmetricAndLandConnected()
    {
        var content = MatchContent.LoadFromDataRoot(TestData.DataRoot);
        var scenario = content.Scenario;

        Assert.Equal("origin_land", scenario.Biome);
        Assert.Equal(80, scenario.Grid.Width);
        Assert.Equal(52, scenario.Grid.Height);
        Assert.Equal(2, scenario.Starts.Count);
        Assert.Equal(12, scenario.BaseSites.Count);
        Assert.Equal(6, scenario.Metadata!.BasesPerPlayer);
        Assert.Equal(130, scenario.Nodes.Count);
        Assert.Equal(104, scenario.Nodes.Count(node => node.Kind == ResourceKind.Loam));
        Assert.Equal(26, scenario.Nodes.Count(node => node.Kind == ResourceKind.Lumen));
        Assert.True(scenario.Grid.HasElevation);
        Assert.Equal(4, scenario.Watchtowers.Count);
        Assert.Equal(4, scenario.Destructibles.Count);

        for (var y = 0; y < scenario.Grid.Height; y++)
        {
            for (var x = 0; x < scenario.Grid.Width; x++)
            {
                Assert.Equal(
                    scenario.Grid[x, y],
                    scenario.Grid[scenario.Grid.Width - 1 - x, scenario.Grid.Height - 1 - y]);
            }
        }

        var starts = scenario.Starts.OrderBy(start => start.Slot).ToArray();
        Assert.Equal(scenario.Grid.Width, starts[0].Center.X + starts[1].Center.X, 3);
        Assert.Equal(scenario.Grid.Height, starts[0].Center.Y + starts[1].Center.Y, 3);

        var nodePositions = scenario.Nodes
            .Select(node => (node.Kind, X: Math.Round(scenario.Grid.Width - node.Position.X, 3), Y: Math.Round(scenario.Grid.Height - node.Position.Y, 3)))
            .ToArray();
        foreach (var node in scenario.Nodes)
        {
            Assert.Contains(
                nodePositions,
                mirrored =>
                    mirrored.Kind == node.Kind &&
                    Math.Abs(mirrored.X - node.Position.X) < 0.001 &&
                    Math.Abs(mirrored.Y - node.Position.Y) < 0.001);
        }

        scenario.ValidateTerrestrialConnectivity(TestData.LoadMovementTable());
    }

    [Fact]
    public void CompetitiveSkirmishPool_HasSixRotationallySymmetricTwoPlayerMaps()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var competitiveIds = new[]
        {
            "hearthline_crossing",
            "twin_rivers",
            "drowned_terrace",
            "highland_canal",
            "glass_flats",
            "ember_basin"
        };
        var expectedBiomes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["hearthline_crossing"] = "origin_land",
            ["highland_canal"] = "origin_land",
            ["twin_rivers"] = "heartgrove",
            ["drowned_terrace"] = "heartgrove",
            ["ember_basin"] = "chorus_sanctum",
            ["glass_flats"] = "thin_margin"
        };
        foreach (var id in competitiveIds)
        {
            var scenario = library.GetScenario(id);
            Assert.Equal(2, scenario.MaxPlayers);
            Assert.Equal(2, scenario.Starts.Count);
            Assert.True(scenario.Grid.Width >= 80 && scenario.Grid.Height >= 52,
                $"{id} should be a large map");
            Assert.Equal(expectedBiomes[id], scenario.Biome);
            Assert.Equal(12, scenario.BaseSites.Count);
            Assert.Equal(6, scenario.Metadata!.BasesPerPlayer);
            Assert.Equal(130, scenario.Nodes.Count);
            Assert.Equal(4, scenario.Watchtowers.Count);
            Assert.Equal(4, scenario.Destructibles.Count);
            Assert.Contains(scenario.Nodes, node => node.Kind == ResourceKind.Loam);
            Assert.Contains(scenario.Nodes, node => node.Kind == ResourceKind.Lumen);
            var hasWater = false;
            for (var y = 0; y < scenario.Grid.Height; y++)
            {
                for (var x = 0; x < scenario.Grid.Width; x++)
                {
                    var terrain = scenario.Grid[x, y];
                    Assert.Equal(terrain, scenario.Grid[scenario.Grid.Width - 1 - x, scenario.Grid.Height - 1 - y]);
                    if (terrain is TerrainKind.Bridge or TerrainKind.ShallowWater or TerrainKind.DeepWater)
                    {
                        hasWater = true;
                    }
                }
            }

            Assert.True(hasWater, $"{id} should include water/bridge terrain");
            var starts = scenario.Starts.OrderBy(start => start.Slot).ToArray();
            Assert.Equal(scenario.Grid.Width, starts[0].Center.X + starts[1].Center.X, 3);
            Assert.Equal(scenario.Grid.Height, starts[0].Center.Y + starts[1].Center.Y, 3);
            scenario.ValidateTerrestrialConnectivity(table);
        }

        Assert.Equal(4, expectedBiomes.Values.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains("origin_land", expectedBiomes.Values);
        Assert.Contains("heartgrove", expectedBiomes.Values);
        Assert.Contains("chorus_sanctum", expectedBiomes.Values);
        Assert.Contains("thin_margin", expectedBiomes.Values);

        var ninefold = library.GetScenario("ninefold_basin");
        Assert.Equal(9, ninefold.MaxPlayers);
        Assert.Equal(104, ninefold.Grid.Width);
        Assert.Equal(104, ninefold.Grid.Height);
        Assert.Equal(27, ninefold.BaseSites.Count);
        Assert.Equal(315, ninefold.Nodes.Count);
        Assert.True(ninefold.Grid.HasElevation);
    }

    [Fact]
    public void FourfoldVerge_IsDedicatedFourPlayerPveMapWith90DegreeSymmetry()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var table = TestData.LoadMovementTable();
        var scenario = library.GetScenario("fourfold_verge");

        Assert.Equal(4, scenario.MaxPlayers);
        Assert.Equal(4, scenario.Starts.Count);
        Assert.Equal(96, scenario.Grid.Width);
        Assert.Equal(96, scenario.Grid.Height);
        Assert.Equal(20, scenario.BaseSites.Count);
        Assert.Equal(5, scenario.Metadata!.BasesPerPlayer);
        Assert.Equal(220, scenario.Nodes.Count);
        Assert.Equal(176, scenario.Nodes.Count(node => node.Kind == ResourceKind.Loam));
        Assert.Equal(44, scenario.Nodes.Count(node => node.Kind == ResourceKind.Lumen));
        Assert.Equal(8, scenario.Watchtowers.Count);
        Assert.Equal(8, scenario.Destructibles.Count);

        for (var y = 0; y < scenario.Grid.Height; y++)
        {
            for (var x = 0; x < scenario.Grid.Width; x++)
            {
                var terrain = scenario.Grid[x, y];
                Assert.Equal(terrain, scenario.Grid[scenario.Grid.Height - 1 - y, x]);
                Assert.Equal(terrain, scenario.Grid[scenario.Grid.Width - 1 - x, scenario.Grid.Height - 1 - y]);
                Assert.Equal(terrain, scenario.Grid[y, scenario.Grid.Width - 1 - x]);
            }
        }

        var starts = scenario.Starts.OrderBy(start => start.Slot).ToArray();
        Assert.Equal(scenario.Grid.Width, starts[0].Center.X + starts[2].Center.X, 3);
        Assert.Equal(scenario.Grid.Height, starts[0].Center.Y + starts[2].Center.Y, 3);
        Assert.Equal(scenario.Grid.Width, starts[1].Center.Y + starts[3].Center.Y, 3);
        Assert.Contains(scenario.Watchtowers, tower => tower.CaptureRadius >= 3f && tower.Vision >= 10.0);
        Assert.Contains(scenario.Destructibles, rock => rock.MaxHp >= 240);
        scenario.ValidateTerrestrialConnectivity(table);
    }

    [Fact]
    public void CampaignMaps_UseRaceThemedMapStyles()
    {
        var library = MatchLibrary.LoadFromDataRoot(TestData.DataRoot);
        var expectedPrefixBiome = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["campaign_earthans"] = "origin_land",
            ["campaign_choir"] = "heartgrove",
            ["campaign_rorgh"] = "chorus_sanctum",
            ["campaign_unwritten"] = "thin_margin",
            ["campaign_finale"] = "ninefold_sanctum"
        };
        var campaignScenarios = library.Scenarios
            .Where(scenario => scenario.Id.StartsWith("campaign_", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(44, campaignScenarios.Length);
        var allowedBiomes = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["campaign_earthans"] = new[] { "origin_land", "hearthline_meadow", "highland_canal", "ember_basin" },
            ["campaign_choir"] = new[] { "heartgrove", "drowned_terrace" },
            ["campaign_rorgh"] = new[] { "chorus_sanctum", "ember_basin" },
            ["campaign_unwritten"] = new[] { "thin_margin", "glass_flats" },
            ["campaign_finale"] = new[] { "ninefold_sanctum", "heartgrove" }
        };
        foreach (var scenario in campaignScenarios)
        {
            var prefix = allowedBiomes.Keys.Single(key => scenario.Id.StartsWith(key, StringComparison.Ordinal));
            Assert.Contains(scenario.Biome, allowedBiomes[prefix]);
            var expected = expectedPrefixBiome[prefix];
            if (prefix != "campaign_finale" || !scenario.Id.Contains("_02", StringComparison.Ordinal))
            {
                Assert.NotNull(scenario.Biome);
            }
        }

        var coop = CoopCampaignCatalog.LoadFromDataRoot(TestData.DataRoot, library.Catalog, library);
        var expectedCoop = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["coop_01_drowned_oath"] = "heartgrove",
            ["coop_02_glass_theta"] = "thin_margin",
            ["coop_03_highland_quarantine"] = "heartgrove",
            ["coop_04a_ember_root"] = "heartgrove",
            ["coop_04b_ember_cordon"] = "chorus_sanctum",
            ["coop_05_sanctum_chorus"] = "chorus_sanctum",
            ["coop_06_glass_archive"] = "thin_margin",
            ["coop_07a_highland_threshold"] = "origin_land",
            ["coop_07b_drowned_threshold"] = "heartgrove",
            ["coop_08_long_garden_heart"] = "ninefold_sanctum"
        };
        foreach (var pair in expectedCoop)
        {
            Assert.Equal(pair.Value, coop.Scenarios[pair.Key].Biome);
        }
    }

    [Fact]
    public void MatchData_LoadsTagsArmorShieldsBonusesAndWaterTraits()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        var eraser = catalog.GetUnit("unwritten.eraser");
        Assert.Contains(DamageTag.Armored, eraser.Tags);
        Assert.Equal(10, eraser.BonusDamage);
        Assert.Equal(DamageTag.Armored, eraser.BonusVs);
        Assert.False(string.IsNullOrWhiteSpace(eraser.WaterTraits.Summary));

        var willbearer = catalog.GetUnit("rorgh.willbearer");
        Assert.Equal(80, willbearer.Shields);
        Assert.Equal(1, willbearer.Armor);

        var tideSerpent = catalog.GetUnit("choir.tide_serpent");
        Assert.Equal(4, tideSerpent.WaterTraits.Regen);
        Assert.Equal(3, tideSerpent.WaterTraits.DamageBonus);
        Assert.Equal(2.0, tideSerpent.WaterTraits.VisionBonus);

        var firecart = catalog.GetUnit("earthans.firecart");
        Assert.Equal(3, firecart.WaterTraits.DamageBonus);

        foreach (var unit in catalog.Units.Values)
        {
            Assert.NotEmpty(unit.Tags);
            Assert.False(string.IsNullOrWhiteSpace(unit.WaterTraits.Summary));
        }

        Assert.True(catalog.GetBuilding("earthans.chancery").Armor >= 0);
    }

    [Fact]
    public void MatchData_DefinesUpgradeTreesWiredToBuildings()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        Assert.Equal(35, catalog.Upgrades.Count);
        foreach (var race in catalog.Races.Values)
        {
            var upgrades = catalog.Upgrades.Values.Where(upgrade => upgrade.RaceId == race.Id).ToArray();
            Assert.Equal(race.Id == "choir" ? 8 : 9, upgrades.Length);
            Assert.Contains(upgrades, upgrade => upgrade.AttackBonus > 0);
            Assert.Contains(upgrades, upgrade => upgrade.ArmorBonus > 0);
            Assert.Contains(upgrades, upgrade => upgrade.VisionBonus > 0.0);
            foreach (var upgrade in upgrades)
            {
                var building = catalog.GetBuilding(upgrade.BuildingId);
                Assert.Equal(race.Id, building.RaceId);
                Assert.Contains(upgrade.Id, building.Researches);
            }
        }
    }

    [Fact]
    public void MatchData_DefinesAbilitiesStatusEffectsAndWiresThemToUnits()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        Assert.Equal(32, catalog.Abilities.Count);
        Assert.Equal(22, catalog.StatusEffects.Count);
        foreach (var race in catalog.Races.Values)
        {
            Assert.NotEmpty(catalog.Abilities.Values.Where(candidate => candidate.RaceId == race.Id));
        }

        foreach (var ability in catalog.Abilities.Values)
        {
            var unit = catalog.GetUnit(ability.UnitId);
            Assert.Contains(ability.Id, unit.Abilities);
            Assert.Equal(ability.RaceId, unit.RaceId);
            Assert.True(ability.CooldownTicks > 0);
            if (ability.Effect != AbilityEffectKind.ApplyStatus)
            {
                Assert.True(ability.Amount > 0);
            }
        }

        Assert.Equal(AbilityEffectKind.AreaDamage, catalog.GetAbility("choir.scythe_whirl").Effect);
        Assert.Equal(AbilityTargetMode.EnemyUnit, catalog.GetAbility("unwritten.unwrite").TargetMode);
        Assert.Equal("unwritten.drafting_hall", catalog.GetBuilding("unwritten.observatory").RequiresBuildingId);
        Assert.Equal("unwritten.drafting_hall", catalog.GetBuilding("unwritten.cathedral").RequiresBuildingId);
        Assert.Equal("unwritten.revision_desk", catalog.GetUpgrade("unwritten.attack_2").RequiredAddonId);
        Assert.Equal("unwritten.revision_desk", catalog.GetUpgrade("unwritten.armor_2").RequiredAddonId);
        Assert.Equal(AbilityEffectKind.RestoreShield, catalog.GetAbility("rorgh.chorus_ward").Effect);
        Assert.Equal(AbilityEffectKind.Heal, catalog.GetAbility("earthans.lantern_mend").Effect);
        Assert.Equal(AbilityEffectKind.ApplyStatus, catalog.GetAbility("earthans.rallying_cry").Effect);
        Assert.Equal(AbilityTargetMode.AlliedArea, catalog.GetAbility("earthans.rallying_cry").TargetMode);
        Assert.Equal(AbilityTargetMode.HostileArea, catalog.GetAbility("choir.terrifying_howl").TargetMode);
        Assert.Equal("earthans.rallying_cry", catalog.GetAbility("earthans.rallying_cry").StatusEffectId);
        Assert.True(catalog.GetStatusEffect("earthans.rallying_cry").DurationTicks > 0);
        Assert.True(catalog.GetStatusEffect("choir.terrified").SpeedMultiplier < 1f);
        Assert.True(catalog.GetStatusEffect("unwritten.erasing_mark").DamagePerSecond > 0);

        var armorUpgrade = catalog.GetUpgrade("earthans.armor_1");
        Assert.Equal("earthans.attack_1", armorUpgrade.RequiresUpgradeId);
        Assert.Equal("earthans.attack_1", catalog.GetUnit("earthans.dragon_cannon").RequiresUpgradeId);
        Assert.True(catalog.GetUnit("rorgh.visitor").IsDetector);
        Assert.False(catalog.GetUnit("choir.forager").IsDetector);
        Assert.True(catalog.GetStatusEffect("choir.cloaked").Stealth);
        Assert.Equal(25, catalog.GetAddon("earthans.conscription_post").ProductionSpeedBonusPercent);
        Assert.Contains("earthans.conscription_post", catalog.GetBuilding("earthans.drill_hall").Addons);
        Assert.Contains("earthans.drill_yard", catalog.GetBuilding("earthans.drill_hall").Addons);
        Assert.Equal(AbilityEffectKind.Reveal, catalog.GetAbility("earthans.augur_farsight").Effect);
        Assert.Equal(AbilityTargetMode.EnemyUnit, catalog.GetAbility("earthans.augur_oathmark").TargetMode);
        Assert.Equal("earthans.oathmarked", catalog.GetAbility("earthans.augur_oathmark").StatusEffectId);
        Assert.Equal(AbilityEffectKind.AreaDamage, catalog.GetAbility("earthans.fireburst").Effect);
        Assert.Equal(2, catalog.GetUnit("earthans.augur").Abilities.Count);
        Assert.Contains("earthans.fireburst", catalog.GetUnit("earthans.firecart").Abilities);
        Assert.Contains("earthans.emp_pulse", catalog.GetUnit("earthans.censor").Abilities);
        Assert.Equal(AbilityTargetMode.HostileArea, catalog.GetAbility("earthans.emp_pulse").TargetMode);
        Assert.Equal("earthans.emp_jammed", catalog.GetAbility("earthans.emp_pulse").StatusEffectId);
        Assert.True(catalog.GetStatusEffect("earthans.emp_jammed").SilencesAbilities);
        Assert.True(catalog.GetStatusEffect("earthans.emp_jammed").BreaksLattice);
        Assert.Contains("rorgh.forward_procession", catalog.GetUnit("rorgh.shepherd").Abilities);
        Assert.Equal(AbilityEffectKind.DeployProcessionField, catalog.GetAbility("rorgh.forward_procession").Effect);
        Assert.Equal(AbilityTargetMode.Self, catalog.GetAbility("rorgh.forward_procession").TargetMode);
        Assert.Equal("earthans.drill_yard", catalog.GetUpgrade("earthans.attack_2").RequiredAddonId);
        Assert.Equal("earthans.attack_1", catalog.GetUpgrade("earthans.attack_2").RequiresUpgradeId);
        Assert.Equal(150, catalog.GetUpgrade("earthans.standard_doctrine").StandardHpBonus);
        Assert.Equal(2, catalog.GetUpgrade("earthans.standard_doctrine").StandardAuraRadiusBonus);
        Assert.Equal(10, catalog.GetUpgrade("earthans.quartermaster").ProductionSpeedBonusPercent);
        Assert.True(catalog.GetStatusEffect("earthans.oathmarked").ArmorBonus < 0);
        Assert.True(catalog.GetStatusEffect("earthans.oathmarked").SpeedMultiplier < 1f);
        Assert.Equal(1, catalog.GetBuilding("earthans.chancery").AuraArmorBonus);
        Assert.True(catalog.GetBuilding("earthans.chancery").AuraRadius > 0f);

        Assert.Equal("earthans.drill_hall", catalog.GetBuilding("earthans.sky_dock").RequiresBuildingId);
        Assert.Equal("earthans.drill_hall", catalog.GetBuilding("earthans.standards_hall").RequiresBuildingId);
        Assert.Equal(40, catalog.GetAbility("earthans.brace").ChannelTicks);
        Assert.Equal("earthans.braced", catalog.GetAbility("earthans.brace").StatusEffectId);
        Assert.Equal(2, catalog.GetStatusEffect("earthans.braced").ArmorBonus);
        Assert.Contains("earthans.brace", catalog.GetUnit("earthans.dragon_cannon").Abilities);

        var signalBastion = catalog.GetBuilding("earthans.signal_bastion");
        Assert.Equal(BuildingRole.Tech, signalBastion.Role);
        Assert.Equal(1.5, signalBastion.AuraVisionBonus, 3);
        Assert.Equal("earthans.standards_hall", signalBastion.RequiresBuildingId);
        Assert.Equal("choir.hearttree", catalog.GetBuilding("choir.spore_spire").RequiresBuildingId);
        Assert.True(catalog.GetBuilding("choir.spore_spire").CanopyRadius > 0f);
        Assert.Equal("rorgh.sanctum", catalog.GetBuilding("rorgh.nexus_beacon").RequiresBuildingId);
        Assert.True(catalog.GetBuilding("rorgh.nexus_beacon").ProcessionRadius > 0f);
        Assert.Equal("unwritten.observatory", catalog.GetBuilding("unwritten.margin_spire").RequiresBuildingId);
        Assert.True(catalog.GetBuilding("unwritten.margin_spire").FrameRadius > 0f);

        var hearttree = catalog.GetBuilding("choir.hearttree");
        Assert.Equal(BuildingRole.Tech, hearttree.Role);
        Assert.Equal(7f, hearttree.CanopyRadius, 3);
        Assert.Contains("choir.chorister", hearttree.Trains);
        Assert.True(catalog.GetBuilding("choir.hearthroot").CanopyRadius > 0f);
        Assert.Equal(3, catalog.GetBuildingsForRace("choir").Count(building => building.Role == BuildingRole.Production));
        Assert.True(catalog.GetUnit("choir.skyherd").IsDetector);
        Assert.True(catalog.GetUnit("choir.wolfpack").Hatchable);
        Assert.True(catalog.GetUnit("choir.spitter").Hatchable);
        Assert.False(catalog.GetUnit("choir.quillback").Hatchable);
        Assert.Equal(2, catalog.GetUnit("choir.rootweaver").Abilities.Count);
        Assert.Equal(AbilityEffectKind.AreaDamage, catalog.GetAbility("choir.blastcap_burst").Effect);
        Assert.Equal("choir.acid_burn", catalog.GetAbility("choir.acid_spit").StatusEffectId);
        Assert.Equal("choir.rooted", catalog.GetAbility("choir.root_snare").StatusEffectId);
        Assert.Equal("choir.storm_shocked", catalog.GetAbility("choir.storm_call").StatusEffectId);
        Assert.Equal("choir.brood_ward", catalog.GetAbility("choir.brood_ward").StatusEffectId);
        Assert.Equal(2, catalog.GetUpgrade("choir.pack_instincts").PackTacticsCapBonus);
        Assert.Equal(1, catalog.GetUpgrade("choir.brood_pulse").SeedChargeCapBonus);
        Assert.Equal(10, catalog.GetUpgrade("choir.succession_mastery").SuccessionCostReduction);
        Assert.Equal("choir.attack_1", catalog.GetUpgrade("choir.attack_2").RequiresUpgradeId);
        Assert.Equal("choir.molt_chamber", catalog.GetUpgrade("choir.attack_2").RequiredAddonId);
        Assert.Equal("choir.molt_chamber", catalog.GetUpgrade("choir.armor_2").RequiredAddonId);
        Assert.Equal("choir.brood_grove", hearttree.RequiresBuildingId);
        Assert.Equal("choir.hearttree", catalog.GetBuilding("choir.cloud_roost").RequiresBuildingId);
        Assert.Equal("choir.cloud_roost", catalog.GetBuilding("choir.elder_glade").RequiresBuildingId);
        Assert.True(catalog.GetStatusEffect("choir.acid_burn").DamagePerSecond > 0);
        Assert.True(catalog.GetStatusEffect("choir.rooted").SpeedMultiplier < 0.5f);
        var elderGlade = catalog.GetBuilding("choir.elder_glade");
        Assert.Equal(BuildingRole.Production, elderGlade.Role);
        Assert.Equal(5f, elderGlade.CanopyRadius, 3);
        Assert.Contains("choir.mammoth", elderGlade.Trains);
        Assert.Contains("choir.hornet_cloud", catalog.GetBuilding("choir.cloud_roost").Trains);
        Assert.Equal(5, catalog.GetUnit("choir.mammoth").Supply);
        Assert.Equal("Armored", catalog.GetUnit("choir.mammoth").Tags[0].ToString());
        Assert.Equal(AbilityEffectKind.AreaDamage, catalog.GetAbility("choir.stampede").Effect);
        Assert.Equal("choir.venomed", catalog.GetAbility("choir.hornet_swarm").StatusEffectId);
        Assert.True(catalog.GetStatusEffect("choir.venomed").DamagePerSecond > 0);

        var sanctum = catalog.GetBuilding("rorgh.sanctum");
        Assert.Equal(BuildingRole.Tech, sanctum.Role);
        Assert.Equal(7f, sanctum.ProcessionRadius, 3);
        Assert.True(catalog.GetBuilding("rorgh.relay").ProcessionRadius > 0f);
        Assert.Contains("rorgh.cantor", catalog.GetBuilding("rorgh.procession_gate").Trains);
        Assert.True(catalog.GetUnit("rorgh.willbearer").Warpable);
        Assert.True(catalog.GetUnit("rorgh.cantor").Warpable);
        Assert.False(catalog.GetUnit("rorgh.seraph").Warpable);
        Assert.Equal("rorgh.welcomed", catalog.GetAbility("rorgh.welcome").StatusEffectId);
        Assert.Equal("rorgh.seared", catalog.GetAbility("rorgh.censure_beam").StatusEffectId);
        Assert.Equal("rorgh.slowed", catalog.GetAbility("rorgh.herald_orb").StatusEffectId);
        Assert.Equal(AbilityEffectKind.Damage, catalog.GetAbility("rorgh.seraph_lance").Effect);
        Assert.Equal("rorgh.chorus_hall", catalog.GetBuilding("rorgh.sanctum").RequiresBuildingId);
        Assert.Equal("rorgh.chorus_hall", catalog.GetBuilding("rorgh.procession_gate").RequiresBuildingId);
        Assert.Equal("rorgh.chorus_amplifier", catalog.GetUpgrade("rorgh.attack_2").RequiredAddonId);
        Assert.Equal("rorgh.chorus_amplifier", catalog.GetUpgrade("rorgh.armor_2").RequiredAddonId);
        Assert.Equal(1, catalog.GetUpgrade("rorgh.lattice_communion").LatticeArmorBonus);
        Assert.Equal(1.5, catalog.GetUpgrade("rorgh.lattice_communion").LatticeRadiusBonus, 3);
        Assert.Equal(100, catalog.GetUpgrade("rorgh.welcome_doctrine").WelcomeDurationBonusTicks);
        Assert.Equal(1, catalog.GetUpgrade("rorgh.welcome_doctrine").TestimonyBonus);
        Assert.Equal(10, catalog.GetUpgrade("rorgh.processional_industry").ProductionSpeedBonusPercent);
        Assert.True(catalog.GetStatusEffect("rorgh.seared").DamagePerSecond > 0);
        Assert.True(catalog.GetStatusEffect("rorgh.slowed").SpeedMultiplier < 1f);

        // Launch-tier additions: Earthans Censor/Censorate, Rorgh Hymn/Radiance Spire,
        // Unwritten Treatise/Palimpsest Hall and their abilities/statuses/upgrades.
        var censorate = catalog.GetBuilding("earthans.censorate");
        Assert.Equal(BuildingRole.Production, censorate.Role);
        Assert.True(censorate.CanDecamp);
        Assert.Equal(new[] { "earthans.censor" }, censorate.Trains);
        Assert.Contains("earthans.censor_doctrine", censorate.Researches);
        Assert.Equal("earthans.censorate", catalog.GetUpgrade("earthans.censor_doctrine").BuildingId);
        Assert.Equal(AbilityEffectKind.ApplyStatus, catalog.GetAbility("earthans.censor_veil").Effect);
        Assert.Equal(AbilityTargetMode.Self, catalog.GetAbility("earthans.censor_veil").TargetMode);
        Assert.Equal("earthans.veiled", catalog.GetAbility("earthans.censor_veil").StatusEffectId);
        Assert.True(catalog.GetStatusEffect("earthans.veiled").Stealth);
        Assert.True(catalog.GetStatusEffect("earthans.veiled").AttackBonus > 0);

        var spire = catalog.GetBuilding("rorgh.radiance_spire");
        Assert.Equal(BuildingRole.Production, spire.Role);
        Assert.Equal(9f, spire.ProcessionRadius, 3);
        Assert.Equal(new[] { "rorgh.hymn" }, spire.Trains);
        Assert.True(catalog.GetUnit("rorgh.hymn").Warpable);
        Assert.Equal(7.4f, catalog.GetUnit("rorgh.hymn").AttackRange, 3);
        Assert.Equal(AbilityEffectKind.Damage, catalog.GetAbility("rorgh.hymn_barrage").Effect);
        Assert.Equal(AbilityTargetMode.EnemyUnit, catalog.GetAbility("rorgh.hymn_barrage").TargetMode);
        Assert.Equal("rorgh.radiance_spire", catalog.GetUpgrade("rorgh.radiance_doctrine").BuildingId);

        var palimpsest = catalog.GetBuilding("unwritten.palimpsest_hall");
        Assert.Equal(BuildingRole.Production, palimpsest.Role);
        Assert.Equal(7f, palimpsest.FrameRadius, 3);
        Assert.Equal(new[] { "unwritten.treatise" }, palimpsest.Trains);
        Assert.Contains("unwritten.treatise", catalog.GetRace("unwritten").UnitIds);
        Assert.Equal(60, catalog.GetUpgrade("unwritten.editorial_cycle").EchoReformReductionTicks);
        Assert.Equal(1.0, catalog.GetUpgrade("unwritten.editorial_cycle").FrameRadiusBonus, 3);
        Assert.Equal(AbilityEffectKind.ApplyStatus, catalog.GetAbility("unwritten.redline_barrage").Effect);
        Assert.Equal("unwritten.redlined", catalog.GetAbility("unwritten.redline_barrage").StatusEffectId);
        Assert.True(catalog.GetStatusEffect("unwritten.redlined").ArmorBonus < 0);
        Assert.True(catalog.GetStatusEffect("unwritten.redlined").SpeedMultiplier < 1f);
    }

    [Fact]
    public void MatchData_DefinesMorphAndTransportCapacity()
    {
        var catalog = TestData.LoadMatchContent().Catalog;
        var morph = catalog.GetMorph("choir.wolfpack_to_scythe_mantis");
        Assert.Equal("choir.wolfpack", morph.FromUnitId);
        Assert.Equal("choir.scythe_mantis", morph.ToUnitId);
        Assert.True(morph.MorphTicks > 0);
        Assert.Equal(4, catalog.GetUnit("choir.skyherd").TransportCapacity);
        Assert.Equal(4, catalog.GetUnit("earthans.sky_lantern").TransportCapacity);
        Assert.Equal(0, catalog.GetUnit("choir.forager").TransportCapacity);
    }
}
