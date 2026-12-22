using Vibecraft.Sim;
using Vibecraft.Sim.Match;

namespace Vibecraft.Sim.Tests.Match;

public class ObjectiveTrackerTests
{
    private static MutableObjectiveWorldView NewWorld()
    {
        var world = new MutableObjectiveWorldView
        {
            HumanPlayerId = 0,
            CurrentTick = 0
        };
        world.AlliedPlayerIdList.Add(0);
        world.HostilePlayerIdList.Add(1);
        world.AreaList.Add(new MapAreaDefinition(
            "gate",
            "Gate",
            MapAreaShape.Circle,
            Vec2.Zero,
            Vec2.Zero,
            new Vec2(10f, 10f),
            2f));
        return world;
    }

    private static ObjectiveUnitSnapshot Unit(
        int id,
        int owner,
        string type,
        Vec2 position,
        string? tag = null,
        bool alive = true,
        int hp = 100,
        int maxHp = 100) =>
        new(id, owner, type, position, hp, maxHp, tag, IsAlive: alive);

    private static ObjectiveBuildingSnapshot Building(
        int id,
        int owner,
        string type,
        string? tag = null,
        BuildingRole? role = null,
        bool alive = true) =>
        new(id, owner, type, new Vec2(5f, 5f), 100, 100, tag, IsAlive: alive, Role: role);

    [Fact]
    public void ObjectiveTracker_EvaluatesAllThirteenKinds()
    {
        var world = NewWorld();
        var hostileHq = Building(1, 1, "choir.hearthroot", "enemy_hq", BuildingRole.Headquarters);
        var hostileTagged = Building(2, 1, "choir.seedpod", "vault");
        var hostileUnit = Unit(10, 1, "choir.wolfpack", new Vec2(15f, 10f), "wolf");
        var hostileUnit2 = Unit(11, 1, "choir.wolfpack", new Vec2(16f, 10f), "wolf");
        var escort = Unit(20, 0, "earthans.banner_guard", new Vec2(3f, 3f), "escort_unit");
        var hero = Unit(21, 0, "earthans.augur", new Vec2(4f, 4f), "protected");
        var defenderBuilding = Building(3, 0, "earthans.chancery", "keep", BuildingRole.Headquarters);
        world.BuildingList.Add(hostileHq);
        world.BuildingList.Add(hostileTagged);
        world.BuildingList.Add(defenderBuilding);
        world.UnitList.Add(hostileUnit);
        world.UnitList.Add(hostileUnit2);
        world.UnitList.Add(escort);
        world.UnitList.Add(hero);

        var definitions = new[]
        {
            new StoryObjectiveDefinition("hq", "Destroy HQ", StoryObjectiveKind.DestroyEnemyHeadquarters),
            new StoryObjectiveDefinition("all", "Destroy all", StoryObjectiveKind.DestroyAllEnemyBuildings),
            new StoryObjectiveDefinition("survive", "Survive", StoryObjectiveKind.SurviveTicks, TargetTicks: 5),
            new StoryObjectiveDefinition("kills", "Kills", StoryObjectiveKind.KillEnemyUnits, TargetCount: 2),
            new StoryObjectiveDefinition("escort", "Escort", StoryObjectiveKind.Escort, TargetCount: 1,
                UnitTypeId: "earthans.banner_guard", AreaId: "gate"),
            new StoryObjectiveDefinition("capture", "Capture", StoryObjectiveKind.Capture, TargetTicks: 3,
                TargetCount: 1, AreaId: "gate"),
            new StoryObjectiveDefinition("boss", "Boss", StoryObjectiveKind.Boss, TargetCount: 1,
                UnitTypeId: "choir.wolfpack"),
            new StoryObjectiveDefinition("tagged", "Tagged", StoryObjectiveKind.DestroyTaggedBuildings,
                TargetCount: 1, TargetTag: "vault"),
            new StoryObjectiveDefinition("defend", "Defend", StoryObjectiveKind.DefendTaggedBuildings,
                TargetTicks: 5, TargetCount: 1, TargetTag: "keep"),
            new StoryObjectiveDefinition("reach", "Reach", StoryObjectiveKind.ReachArea, TargetCount: 1,
                AreaId: "gate", TargetTag: "escort_unit"),
            new StoryObjectiveDefinition("protect", "Protect", StoryObjectiveKind.ProtectTaggedUnits,
                TargetTicks: 5, TargetCount: 1, TargetTag: "protected"),
            new StoryObjectiveDefinition("produce", "Produce", StoryObjectiveKind.ProduceEntity,
                TargetCount: 2, UnitTypeId: "earthans.banner_guard"),
            new StoryObjectiveDefinition("counter", "Counter", StoryObjectiveKind.CustomCounter,
                TargetCount: 3, VariableName: "cores")
        };
        var tracker = new ObjectiveTracker(definitions, humanPlayerId: 0);
        tracker.Update(world);
        Assert.Equal(13, tracker.Objectives.Count);
        Assert.All(tracker.Objectives, objective => Assert.False(objective.Completed));

        // Survive / defend / protect progress over ticks.
        world.CurrentTick = 6;
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("survive"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("defend"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("protect"));

        // Escort and reach area once friendly units enter the region.
        escort = escort with { Position = new Vec2(10.5f, 10.5f) };
        world.UnitList[2] = escort;
        world.CurrentTick = 7;
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("escort"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("reach"));

        // Capture fills over three uncontested ticks.
        for (var i = 0; i < 4; i++)
        {
            world.CurrentTick++;
            tracker.Update(world);
        }

        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("capture"));

        // Produce entity and custom counter.
        world.RecordUnitTrained(0, "earthans.banner_guard", 2);
        world.SetVariable("cores", 3);
        world.CurrentTick++;
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("produce"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("counter"));

        // Remove hostile entities -> kill / boss / tagged / HQ / all buildings complete.
        world.UnitList.RemoveAll(unit => unit.OwnerId == 1);
        world.HostileLosses += 2;
        world.BuildingList.Remove(hostileHq);
        world.BuildingList.Remove(hostileTagged);
        world.CurrentTick++;
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("hq"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("all"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("tagged"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("boss"));
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("kills"));
        Assert.True(tracker.IsVictory);
    }

    [Fact]
    public void ObjectiveTracker_RequiresGatingAndProtectLoss()
    {
        var world = NewWorld();
        var hero = Unit(21, 0, "earthans.augur", new Vec2(4f, 4f), "protected");
        world.UnitList.Add(hero);
        var tracker = new ObjectiveTracker(new[]
        {
            new StoryObjectiveDefinition("first", "Survive", StoryObjectiveKind.SurviveTicks, TargetTicks: 2),
            new StoryObjectiveDefinition("second", "Reach", StoryObjectiveKind.ReachArea, TargetCount: 1,
                AreaId: "gate", Requires: new[] { "first" }),
            new StoryObjectiveDefinition("protect", "Protect", StoryObjectiveKind.ProtectTaggedUnits,
                TargetTicks: 100, TargetCount: 1, TargetTag: "protected", FailOnLoss: true)
        }, humanPlayerId: 0);
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Locked, tracker.GetObjectiveState("second"));
        Assert.Contains("Locked", tracker.GetProgress("second")!.Status);

        world.CurrentTick = 2;
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Completed, tracker.GetObjectiveState("first"));
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Active, tracker.GetObjectiveState("second"));
        Assert.False(tracker.GetProgress("protect")!.Failed);

        // Protect tracks the unit then fails when it dies.
        world.UnitList.Clear();
        world.CurrentTick = 3;
        tracker.Update(world);
        Assert.Equal(StoryObjectiveState.Failed, tracker.GetObjectiveState("protect"));
        Assert.True(tracker.IsDefeat);
    }

    [Fact]
    public void ObjectiveTracker_CaptureDecaysWhileContested()
    {
        var world = NewWorld();
        world.UnitList.Add(Unit(1, 0, "earthans.banner_guard", new Vec2(10f, 10f)));
        var tracker = new ObjectiveTracker(new[]
        {
            new StoryObjectiveDefinition("capture", "Hold the gate", StoryObjectiveKind.Capture,
                TargetTicks: 5, TargetCount: 1, AreaId: "gate")
        }, humanPlayerId: 0);
        for (var i = 0; i < 3; i++)
        {
            world.CurrentTick++;
            tracker.Update(world);
        }

        Assert.Equal(3, tracker.GetProgress("capture")!.Progress);
        world.UnitList.Add(Unit(2, 1, "choir.wolfpack", new Vec2(10.5f, 10.5f)));
        world.CurrentTick++;
        tracker.Update(world);
        Assert.Equal(2, tracker.GetProgress("capture")!.Progress);
        Assert.Contains("Contested", tracker.GetProgress("capture")!.Status);
    }

    [Fact]
    public void ObjectiveTracker_MasteryOutcomesAndLedgerFlagGrants()
    {
        var world = NewWorld();
        var hostileHq = Building(1, 1, "choir.hearthroot", "enemy_hq", BuildingRole.Headquarters);
        world.BuildingList.Add(hostileHq);
        world.SetVariable("bonus_value", 0);
        var outcomes = new[]
        {
            new StoryOutcomeDefinition(
                "ideal",
                "Ideal",
                "Ideal outcome",
                new[] { "main", "bonus" },
                GrantLedgerFlags: new Dictionary<string, int> { ["earthans.cores_saved"] = 2 }),
            new StoryOutcomeDefinition("fallback", "Fallback", "Fallback outcome", Array.Empty<string>())
        };
        var mastery = new StoryMasteryDefinition(10, "bonus", IdealRequiresAllBonus: true);
        var tracker = new ObjectiveTracker(
            new[]
            {
                new StoryObjectiveDefinition("main", "Destroy HQ", StoryObjectiveKind.DestroyEnemyHeadquarters),
                new StoryObjectiveDefinition("bonus", "Bonus", StoryObjectiveKind.CustomCounter,
                    Primary: false, TargetCount: 1, VariableName: "bonus_value")
            },
            outcomes,
            mastery,
            parTicks: 10,
            humanPlayerId: 0);
        tracker.Update(world);
        world.SetVariable("bonus_value", 1);
        world.CurrentTick = 3;
        tracker.Update(world);
        world.BuildingList.Clear();
        world.CurrentTick = 5;
        tracker.Update(world);

        Assert.True(tracker.IsVictory);
        Assert.Equal("ideal", tracker.ResolvedOutcome!.Id);
        Assert.True(tracker.IsIdeal);
        Assert.True(tracker.IsUnbroken);
        Assert.True(tracker.IsSwiftDraft);
        Assert.Equal(5, tracker.BestTicks);
        Assert.Equal(1, tracker.GrantedFlags["earthans.cores_saved"] == 2 ? 1 : 0);
        Assert.Equal(2, tracker.LedgerFlags["earthans.cores_saved"]);
        var masteryRecord = tracker.Mastery;
        Assert.True(masteryRecord.Ideal);
        Assert.True(masteryRecord.Unbroken);
        Assert.True(masteryRecord.SwiftDraft);
        Assert.Equal(5, masteryRecord.BestTicks);

        // Fallback outcome when bonus is missed.
        var fallbackWorld = NewWorld();
        fallbackWorld.BuildingList.Add(Building(1, 1, "choir.hearthroot", "enemy_hq", BuildingRole.Headquarters));
        var fallbackTracker = new ObjectiveTracker(
            new[]
            {
                new StoryObjectiveDefinition("main", "Destroy HQ", StoryObjectiveKind.DestroyEnemyHeadquarters),
                new StoryObjectiveDefinition("bonus", "Bonus", StoryObjectiveKind.CustomCounter,
                    Primary: false, TargetCount: 1, VariableName: "bonus_value")
            },
            outcomes,
            mastery,
            parTicks: 10,
            humanPlayerId: 0);
        fallbackTracker.Update(fallbackWorld);
        fallbackWorld.BuildingList.Clear();
        fallbackWorld.CurrentTick = 20;
        fallbackTracker.Update(fallbackWorld);
        Assert.True(fallbackTracker.IsVictory);
        Assert.Equal("fallback", fallbackTracker.ResolvedOutcome!.Id);
        Assert.False(fallbackTracker.IsIdeal);
        Assert.False(fallbackTracker.IsSwiftDraft);
        Assert.Empty(fallbackTracker.GrantedFlags);
    }
}
