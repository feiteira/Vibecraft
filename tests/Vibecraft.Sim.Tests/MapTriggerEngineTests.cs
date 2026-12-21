using Vibecraft.Ai.Belief;
using Vibecraft.Ai.Bot;
using Vibecraft.Sim;
using Vibecraft.Sim.Commands;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Tests;

public class MapTriggerEngineTests
{
    private static MatchScenario BuildSimpleScenario(
        IEnumerable<MapAreaDefinition>? areas = null,
        IEnumerable<PreplacedUnitDefinition>? preplacedUnits = null,
        IEnumerable<MapTriggerDefinition>? triggers = null)
    {
        const int width = 24;
        const int height = 14;
        var grid = new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray());
        var starts = new[]
        {
            new StartLocation(0, new Vec2(2.5f, 7f)),
            new StartLocation(1, new Vec2(21.5f, 7f))
        };
        var nodes = new[]
        {
            new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
            new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 12.5f), 1200),
            new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900),
            new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(21.5f, 12.5f), 1200)
        };
        return new MatchScenario(
            grid,
            starts,
            nodes,
            "simple",
            "Simple",
            formatVersion: 2,
            biome: "hearthline_meadow",
            areas: areas,
            preplacedUnits: preplacedUnits,
            triggers: triggers);
    }

    private static MatchSimulation CreateMatch(MatchScenario scenario)
    {
        var content = TestData.LoadMatchContent();
        return new MatchSimulation(
            content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
    }

    private static MatchScenario BuildAmbushScenario()
    {
        const int width = 40;
        const int height = 20;
        var areas = new[]
        {
            new MapAreaDefinition("area_x", "Area X", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(7f, 10f), 1.5f),
            new MapAreaDefinition("area_y", "Area Y", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(16f, 4f), 2.5f),
            new MapAreaDefinition("area_z", "Area Z", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(16f, 16f), 2.5f)
        };
        var triggers = new[]
        {
            new MapTriggerDefinition(
                "trig_bridge_ambush",
                "Bridge Ambush Counterattack",
                Conditions: new[]
                {
                    new TriggerConditionDefinition(
                        TriggerConditionKind.UnitInArea,
                        Owner: "player",
                        AreaId: "area_x",
                        Operator: ComparisonOperator.GreaterOrEqual,
                        Count: 1)
                },
                Tasks: new[]
                {
                    new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Speaker: "Scout Report", Text: "Enemy flankers spotted on the northern ridge!"),
                    new TriggerTaskDefinition(TriggerTaskKind.PingMinimap, TargetAreaId: "area_y", PingKind: "attack"),
                    new TriggerTaskDefinition(
                        TriggerTaskKind.OrderUnitsAttackMove,
                        Owner: "enemy",
                        SourceAreaId: "area_y",
                        TargetAreaId: "area_z",
                        LockTicks: 300)
                })
        };
        var preplacedUnits = new[]
        {
            new PreplacedUnitDefinition("scout", 0, "earthans.artisan", new Vec2(3.5f, 10f), "scout", "idle"),
            new PreplacedUnitDefinition("ambush_1", 1, "earthans.banner_guard", new Vec2(16f, 4f), "ridge_ambush", "hold"),
            new PreplacedUnitDefinition("ambush_2", 1, "earthans.banner_guard", new Vec2(16.5f, 4.5f), "ridge_ambush", "hold")
        };
        return new MatchScenario(
            new TerrainGrid(width, height, Enumerable.Repeat(TerrainKind.Land, width * height).ToArray()),
            new[]
            {
                new StartLocation(0, new Vec2(2.5f, 10f)),
                new StartLocation(1, new Vec2(37.5f, 10f))
            },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(2.5f, 18.5f), 1200),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(38.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Lumen, new Vec2(37.5f, 18.5f), 1200)
            },
            "ambush_crossing",
            "Ambush Crossing",
            formatVersion: 2,
            biome: "hearthline_meadow",
            preplacedUnits: preplacedUnits,
            areas: areas,
            triggers: triggers);
    }

    private sealed record AmbushRun(
        string Hash,
        int TriggerFiredTick,
        float InitialDistance,
        float MinDistance,
        int MessageCount,
        int PingCount,
        int AliveAmbushUnits);

    private static AmbushRun RunAmbush()
    {
        var scenario = BuildAmbushScenario();
        var content = TestData.LoadMatchContent();
        var match = new MatchSimulation(
            content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        var bot = new EconomyBot(content.Catalog, scenario.Grid, new Vec2(37.5f, 10f));
        var belief = new BeliefState();

        var scout = match.Units.Single(unit => unit.Tag == "scout");
        var ambushIds = match.Units.Where(unit => unit.Tag == "ridge_ambush").Select(unit => unit.Id).ToArray();
        Assert.Equal(2, ambushIds.Length);
        var areaZ = scenario.Areas.Single(area => area.Id == "area_z");
        var initialDistance = ambushIds.Sum(id =>
            Vec2.Distance(match.Units.Single(unit => unit.Id == id).Body.Position, areaZ.TargetPoint));
        var minDistance = initialDistance;

        match.Submit(new MoveUnitsCommand(0, new[] { scout.Id }, new Vec2(7f, 10f)));

        var triggerFiredTick = -1;
        for (var tick = 0; tick < 1500 && match.Outcome == MatchOutcome.Ongoing; tick++)
        {
            var observation = match.Observe(1);
            BotObservationAdapter.UpdateBelief(belief, observation);
            var context = BotObservationAdapter.CreateContext(observation, belief);
            foreach (var command in bot.Decide(context))
            {
                match.Submit(command);
            }

            match.Step();
            if (triggerFiredTick < 0 && match.TriggerRuntime!.ExecutionLog.Count > 0)
            {
                triggerFiredTick = match.Tick;
            }

            var distance = ambushIds
                .Where(id => match.Units.Any(unit => unit.Id == id && unit.IsAlive))
                .Sum(id => Vec2.Distance(match.Units.Single(unit => unit.Id == id).Body.Position, areaZ.TargetPoint));
            minDistance = Math.Min(minDistance, distance);
        }

        var alive = ambushIds.Count(id => match.Units.Any(unit => unit.Id == id && unit.IsAlive));
        return new AmbushRun(
            match.DeterminismHash(),
            triggerFiredTick,
            initialDistance,
            minDistance,
            match.TriggerRuntime!.Messages.Count,
            match.TriggerRuntime!.Pings.Count,
            alive);
    }

    [Fact]
    public void Trigger_UnitEntersAreaX_OrdersEnemyUnitsInAreaYToAttackMoveToAreaZ_WithEconomyBot()
    {
        var run = RunAmbush();

        Assert.True(run.TriggerFiredTick > 1, "The trigger should fire only after the scout enters Area X.");
        Assert.Equal(2, run.AliveAmbushUnits);
        Assert.Equal(1, run.MessageCount);
        Assert.Equal(1, run.PingCount);
        Assert.True(
            run.MinDistance < 3f,
            $"Ambush units never reached Area Z (initial {run.InitialDistance}, closest {run.MinDistance}).");
    }

    [Fact]
    public void Trigger_EndToEnd_IsDeterministic()
    {
        var first = RunAmbush();
        var second = RunAmbush();

        Assert.Equal(first.Hash, second.Hash);
        Assert.Equal(first.TriggerFiredTick, second.TriggerFiredTick);
        Assert.Equal(first.MinDistance, second.MinDistance);
        Assert.Equal(16, first.Hash.Length);
    }

    [Fact]
    public void Trigger_ElapsedTicks_FiresOnceAtTick()
    {
        var scenario = BuildSimpleScenario(triggers: new[]
        {
            new MapTriggerDefinition("t1", "Elapsed", Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Operator: ComparisonOperator.GreaterOrEqual, Ticks: 5)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Speaker: "S", Text: "hello")
            })
        });
        var match = CreateMatch(scenario);
        for (var i = 0; i < 10; i++)
        {
            match.Step();
        }

        var runtime = match.TriggerRuntime!;
        Assert.Single(runtime.ExecutionLog);
        Assert.Equal(5, runtime.ExecutionLog[0].Tick);
        Assert.Single(runtime.Messages);
    }

    [Fact]
    public void Trigger_SpawnUnits_TagsAndOrdersSpawnedUnits()
    {
        var scenario = BuildSimpleScenario(
            areas: new[]
            {
                new MapAreaDefinition("spawn", "Spawn", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(10f, 7f), 2f),
                new MapAreaDefinition("goal", "Goal", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(16f, 7f), 2f)
            },
            triggers: new[]
            {
                new MapTriggerDefinition("t1", "Spawn", Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
                }, Tasks: new[]
                {
                    new TriggerTaskDefinition(
                        TriggerTaskKind.SpawnUnits,
                        Owner: "enemy",
                        UnitTypeId: "earthans.banner_guard",
                        TargetAreaId: "spawn",
                        Count: 2,
                        Tag: "wave",
                        PostSpawnOrder: "attack_move",
                        OrderTargetAreaId: "goal",
                        LockTicks: 100)
                })
            });
        var match = CreateMatch(scenario);
        match.Step();

        var spawned = match.Units.Where(unit => unit.OwnerId == 1 && unit.Tag == "wave").ToArray();
        Assert.Equal(2, spawned.Length);
        Assert.All(spawned, unit => Assert.Equal(UnitOrderKind.AttackMove, unit.Order));
        Assert.All(spawned, unit => Assert.True(unit.ScriptedOrderLockUntilTick > match.Tick));
    }

    [Fact]
    public void Trigger_GrantResources_SetVariable_RevealArea_EndMatch()
    {
        var scenario = BuildSimpleScenario(
            areas: new[]
            {
                new MapAreaDefinition("reveal", "Reveal", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(10f, 7f), 3f)
            },
            triggers: new[]
            {
                new MapTriggerDefinition("t1", "Effects", Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
                }, Tasks: new[]
                {
                    new TriggerTaskDefinition(TriggerTaskKind.GrantResources, Owner: "player", Loam: 500, Lumen: 100),
                    new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "phase", VariableOp: "set", Value: 2),
                    new TriggerTaskDefinition(TriggerTaskKind.RevealArea, Owner: "player", TargetAreaId: "reveal", Radius: 4f, DurationTicks: 50),
                    new TriggerTaskDefinition(TriggerTaskKind.EndMatch, Owner: "player", Text: "done")
                })
            });
        var match = CreateMatch(scenario);
        var player0 = match.Players.Single(player => player.Id == 0);
        var loamBefore = player0.Loam;
        match.Step();

        Assert.Equal(loamBefore + 500, player0.Loam);
        Assert.Equal(2, match.TriggerRuntime!.Variables["phase"]);
        Assert.Single(match.TriggerRuntime!.ActiveReveals);
        Assert.Equal(MatchOutcome.Winner, match.Outcome);
        Assert.Equal(0, match.WinnerTeamId);
        Assert.Equal("done", match.TriggerOutcomeReason);
    }

    [Fact]
    public void Trigger_RemoveUnits_DespawnsMatchingUnits()
    {
        var scenario = BuildSimpleScenario(
            areas: new[]
            {
                new MapAreaDefinition("zone", "Zone", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(16f, 3f), 3f)
            },
            preplacedUnits: new[]
            {
                new PreplacedUnitDefinition("a", 1, "earthans.banner_guard", new Vec2(16f, 3f), "doomed", "hold"),
                new PreplacedUnitDefinition("b", 1, "earthans.banner_guard", new Vec2(16.5f, 3.5f), "doomed", "hold")
            },
            triggers: new[]
            {
                new MapTriggerDefinition("t1", "Remove", Conditions: new[]
                {
                    new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
                }, Tasks: new[]
                {
                    new TriggerTaskDefinition(
                        TriggerTaskKind.RemoveUnits,
                        Owner: "enemy",
                        SourceAreaId: "zone",
                        Tag: "doomed",
                        KillMode: "despawn")
                })
            });
        var match = CreateMatch(scenario);
        Assert.Equal(2, match.Units.Count(unit => unit.Tag == "doomed"));
        match.Step();
        Assert.Empty(match.Units.Where(unit => unit.Tag == "doomed"));
    }

    [Fact]
    public void Trigger_SetTriggerEnabled_DisablesAnotherTrigger()
    {
        var scenario = BuildSimpleScenario(triggers: new[]
        {
            new MapTriggerDefinition("disabler", "Disabler", Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.SetTriggerEnabled, TargetTriggerId: "victim", EnabledValue: false)
            }),
            new MapTriggerDefinition("victim", "Victim", Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 2)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Speaker: "V", Text: "should not fire")
            })
        });
        var match = CreateMatch(scenario);
        for (var i = 0; i < 5; i++)
        {
            match.Step();
        }

        Assert.Single(match.TriggerRuntime!.ExecutionLog);
        Assert.Equal("disabler", match.TriggerRuntime!.ExecutionLog[0].TriggerId);
        Assert.Empty(match.TriggerRuntime!.Messages);
    }

    [Fact]
    public void Trigger_AnyLogicAndNegate_Work()
    {
        var scenario = BuildSimpleScenario(triggers: new[]
        {
            new MapTriggerDefinition("any", "Any", ConditionLogic: TriggerConditionLogic.Any, Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1000),
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 3)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Speaker: "A", Text: "any")
            }),
            new MapTriggerDefinition("negate", "Negate", Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1000, Negate: true)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "n", VariableOp: "set", Value: 1)
            })
        });
        var match = CreateMatch(scenario);
        for (var i = 0; i < 5; i++)
        {
            match.Step();
        }

        Assert.Equal(2, match.TriggerRuntime!.ExecutionLog.Count);
        Assert.Equal(1, match.TriggerRuntime!.ExecutionLog[0].Tick);
        Assert.Equal(3, match.TriggerRuntime!.ExecutionLog[1].Tick);
        Assert.Single(match.TriggerRuntime!.Messages);
    }

    [Fact]
    public void Trigger_Repeatable_RespectsCooldownAndMaxExecutions()
    {
        var scenario = BuildSimpleScenario(triggers: new[]
        {
            new MapTriggerDefinition("t1", "Repeat", Repeatable: true, CooldownTicks: 3, MaxExecutions: 2, Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "n", VariableOp: "add", Value: 1)
            })
        });
        var match = CreateMatch(scenario);
        for (var i = 0; i < 20; i++)
        {
            match.Step();
        }

        Assert.Equal(2, match.TriggerRuntime!.ExecutionLog.Count);
        Assert.Equal(2, match.TriggerRuntime!.Variables["n"]);
    }

    [Fact]
    public void Trigger_VariableCompareAndTriggerFired_ChainDeterministically()
    {
        var scenario = BuildSimpleScenario(triggers: new[]
        {
            new MapTriggerDefinition("setter", "Setter", Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "phase", VariableOp: "set", Value: 2)
            }),
            new MapTriggerDefinition("reader", "Reader", Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.VariableCompare, VariableName: "phase", Operator: ComparisonOperator.Equal, Value: 2),
                new TriggerConditionDefinition(TriggerConditionKind.TriggerFired, TargetId: "setter", Count: 1)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Speaker: "R", Text: "chained")
            })
        });
        var match = CreateMatch(scenario);
        for (var i = 0; i < 5; i++)
        {
            match.Step();
        }

        Assert.Equal(2, match.TriggerRuntime!.ExecutionLog.Count);
        Assert.Equal("reader", match.TriggerRuntime!.ExecutionLog[1].TriggerId);
        Assert.Single(match.TriggerRuntime!.Messages);
    }

    [Fact]
    public void DeterminismHash_IncludesScriptedStateOnlyWhenPresent()
    {
        var plain = BuildSimpleScenario();
        var plainA = CreateMatch(plain);
        var plainB = CreateMatch(plain);
        for (var i = 0; i < 5; i++)
        {
            plainA.Step();
            plainB.Step();
        }

        Assert.Equal(plainA.DeterminismHash(), plainB.DeterminismHash());

        var triggered = BuildSimpleScenario(triggers: new[]
        {
            new MapTriggerDefinition("t1", "T", Conditions: new[]
            {
                new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
            }, Tasks: new[]
            {
                new TriggerTaskDefinition(TriggerTaskKind.SetVariable, VariableName: "x", VariableOp: "set", Value: 1)
            })
        });
        var triggeredMatch = CreateMatch(triggered);
        for (var i = 0; i < 5; i++)
        {
            triggeredMatch.Step();
        }

        Assert.NotEqual(plainA.DeterminismHash(), triggeredMatch.DeterminismHash());
    }

    [Fact]
    public void Trigger_AmbushBotDoesNotOverrideScriptedAttackMove()
    {
        var scenario = BuildAmbushScenario();
        var content = TestData.LoadMatchContent();
        var match = new MatchSimulation(
            content.Catalog,
            scenario,
            new[] { new PlayerSetup(0, "earthans", 0), new PlayerSetup(1, "earthans", 1) },
            TestData.LoadMovementTable(),
            TestData.LoadMovementSettings());
        var bot = new EconomyBot(content.Catalog, scenario.Grid, new Vec2(37.5f, 10f));
        var belief = new BeliefState();
        var scout = match.Units.Single(unit => unit.Tag == "scout");
        var ambushUnits = match.Units.Where(unit => unit.Tag == "ridge_ambush").ToArray();
        match.Submit(new MoveUnitsCommand(0, new[] { scout.Id }, new Vec2(7f, 10f)));

        var triggerFired = false;
        var sawAttackMove = false;
        var areaZ = scenario.Areas.Single(area => area.Id == "area_z");
        var minDistance = float.MaxValue;
        for (var tick = 0; tick < 200 && match.Outcome == MatchOutcome.Ongoing; tick++)
        {
            var observation = match.Observe(1);
            BotObservationAdapter.UpdateBelief(belief, observation);
            var context = BotObservationAdapter.CreateContext(observation, belief);
            foreach (var command in bot.Decide(context))
            {
                match.Submit(command);
            }

            match.Step();
            if (match.TriggerRuntime!.ExecutionLog.Count > 0)
            {
                triggerFired = true;
                if (ambushUnits.All(unit => unit.IsAlive && unit.Order == UnitOrderKind.AttackMove))
                {
                    sawAttackMove = true;
                }
            }

            if (triggerFired)
            {
                minDistance = Math.Min(
                    minDistance,
                    ambushUnits.Max(unit => Vec2.Distance(unit.Body.Position, areaZ.TargetPoint)));
            }
        }

        Assert.True(triggerFired, "Trigger should fire after the scout enters Area X.");
        Assert.True(sawAttackMove, "Scripted ambush units should receive AttackMove orders.");
        Assert.All(ambushUnits, unit => Assert.True(unit.IsAlive));
        Assert.True(minDistance < 3f, $"EconomyBot prevented ambush units from reaching Area Z (closest {minDistance}).");
    }

    [Fact]
    public void MissingAreaReference_DoesNotMatchWholeMap()
    {
        var scenario = BuildSimpleScenario(
            triggers: new[]
            {
                new MapTriggerDefinition(
                    "bad_area_cond",
                    "Missing Area Condition",
                    Conditions: new[]
                    {
                        new TriggerConditionDefinition(
                            TriggerConditionKind.UnitInArea,
                            Owner: "any",
                            AreaId: "does_not_exist",
                            Operator: ComparisonOperator.GreaterOrEqual,
                            Count: 1)
                    },
                    Tasks: new[]
                    {
                        new TriggerTaskDefinition(TriggerTaskKind.ShowMessage, Speaker: "Bad", Text: "Should not fire")
                    }),
                new MapTriggerDefinition(
                    "bad_area_task",
                    "Missing Source Area Task",
                    Conditions: new[]
                    {
                        new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
                    },
                    Tasks: new[]
                    {
                        new TriggerTaskDefinition(
                            TriggerTaskKind.OrderUnitsMove,
                            Owner: "player",
                            SourceAreaId: "does_not_exist",
                            TargetPosition: new Vec2(12f, 7f))
                    })
            });

        var match = CreateMatch(scenario);
        for (var i = 0; i < 5; i++)
        {
            match.Step();
        }

        Assert.DoesNotContain(match.TriggerRuntime!.ExecutionLog, e => e.TriggerId == "bad_area_cond");
        Assert.Empty(match.TriggerRuntime!.Messages);
        var taskLog = Assert.Single(match.TriggerRuntime!.ExecutionLog, e => e.TriggerId == "bad_area_task");
        Assert.Empty(taskLog.TasksExecuted);
    }

    [Fact]
    public void RevealArea_DerivesRadiusFromReferencedArea()
    {
        var bigArea = new MapAreaDefinition("big_zone", "Big Zone", MapAreaShape.Circle, Vec2.Zero, Vec2.Zero, new Vec2(12f, 7f), 9.5f);
        var scenario = BuildSimpleScenario(
            areas: new[] { bigArea },
            triggers: new[]
            {
                new MapTriggerDefinition(
                    "reveal_big",
                    "Reveal Big Zone",
                    Conditions: new[]
                    {
                        new TriggerConditionDefinition(TriggerConditionKind.ElapsedTicks, Ticks: 1)
                    },
                    Tasks: new[]
                    {
                        new TriggerTaskDefinition(
                            TriggerTaskKind.RevealArea,
                            Owner: "player",
                            TargetAreaId: "big_zone",
                            DurationTicks: 40,
                            Radius: 0f)
                    })
            });

        var match = CreateMatch(scenario);
        match.Step();

        var reveal = Assert.Single(match.TriggerRuntime!.ActiveReveals);
        Assert.Equal(9.5f, reveal.Radius, precision: 3);
    }

    [Fact]
    public void SpawnScriptedBuilding_OnInvalidTerrain_ReturnsNullSafely()
    {
        const int width = 24;
        const int height = 14;
        var cells = Enumerable.Repeat(TerrainKind.Land, width * height).ToArray();
        cells[7 * width + 12] = TerrainKind.DeepWater;
        var grid = new TerrainGrid(width, height, cells);
        var scenario = new MatchScenario(
            grid,
            new[] { new StartLocation(0, new Vec2(2.5f, 7f)), new StartLocation(1, new Vec2(21.5f, 7f)) },
            new[]
            {
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(1.5f, 1.5f), 900),
                new ResourceNodeDefinition(ResourceKind.Loam, new Vec2(22.5f, 1.5f), 900)
            },
            "water_spawn",
            "Water Spawn",
            formatVersion: 2);

        var match = CreateMatch(scenario);
        var building = match.SpawnScriptedBuilding(0, "earthans.banner_fort", new Vec2(12.5f, 7.5f), true, "bad_loc");
        Assert.Null(building);
    }
}
