using Vibecraft.Ai.Belief;
using Vibecraft.Sim.Match;

namespace Vibecraft.Ai.Bot;

/// <summary>
/// Converts a fair simulation observation into the bot-facing context. This is the
/// only bridge between match state and bots; it never forwards hidden entities.
/// </summary>
public static class BotObservationAdapter
{
    public static void UpdateBelief(BeliefState belief, MatchObservation observation)
    {
        ArgumentNullException.ThrowIfNull(belief);
        ArgumentNullException.ThrowIfNull(observation);
        belief.Update(
            observation.Tick,
            observation.VisibleEnemies
                .Select(enemy => new VisibleEnemy(
                    enemy.EntityId,
                    enemy.TypeId,
                    enemy.Position,
                    enemy.IsBuilding,
                    enemy.Hp,
                    enemy.MaxHp,
                    enemy.Shield,
                    enemy.MaxShield))
                .ToArray());
    }

    public static BotContext CreateContext(
        MatchObservation observation,
        IBeliefState belief,
        TeamCoordinator? team = null)
    {
        ArgumentNullException.ThrowIfNull(observation);
        ArgumentNullException.ThrowIfNull(belief);

        return new BotContext(
            observation.PlayerId,
            observation.Tick,
            observation.OwnUnits
                .Select(unit => new OwnUnit(
                    unit.UnitId,
                    unit.UnitTypeId,
                    unit.Position,
                    unit.MovementClass,
                    unit.Radius,
                    unit.IsIdle,
                    unit.GatherNodeId,
                    unit.StandardCooldownTicks,
                    unit.HasPlantedStandard,
                    unit.Hp,
                    unit.MaxHp,
                    unit.Shield,
                    unit.MaxShield,
                    unit.IsSilenced,
                    unit.IsObserved,
                    unit.AbilityCooldowns,
                    unit.Reading,
                    unit.IsScriptedLocked,
                    unit.BuildTargetBuildingId,
                    unit.Tag,
                    unit.DisplayName,
                    unit.StoryRole,
                    unit.Invulnerable))
                .ToArray(),
            belief,
            new BotEconomy(
                observation.Economy.Loam,
                observation.Economy.Lumen,
                observation.Economy.SupplyUsed,
                observation.Economy.SupplyCap,
                observation.Economy.EdictId,
                observation.Economy.EdictCooldownTicks,
                observation.Economy.CallBannersCooldownTicks,
                observation.Economy.CensusCooldownTicks,
                observation.Economy.SurveyCooldownTicks,
                observation.Economy.Biomass,
                observation.Economy.SeedCharges,
                observation.Economy.SeedChargeCap,
                observation.Economy.SuccessionBiomeId,
                observation.Economy.PendingSuccessionBiomeId,
                observation.Economy.SuccessionTransitionTicks,
                observation.Economy.TestimonyEarthans,
                observation.Economy.TestimonyChoir,
                observation.Economy.TestimonyUnwritten,
                observation.Economy.PerspectiveEarthans,
                observation.Economy.PerspectiveChoir,
                observation.Economy.PerspectiveUnwritten,
                observation.Economy.WarpCooldownTicks,
                observation.Economy.Insight,
                observation.Economy.AdvanceDebtLoam,
                observation.Economy.AdvanceDebtLumen,
                observation.Economy.AdvanceDueTicks,
                observation.Economy.AdvanceLockTicks,
                observation.Economy.UpgradeIds),
            observation.OwnBuildings
                .Select(building => new OwnBuilding(
                    building.BuildingId,
                    building.BuildingTypeId,
                    building.Role,
                    building.Position,
                    building.Radius,
                    building.IsComplete,
                    building.QueueCount,
                    building.IsIdle,
                    building.AddonId,
                    building.AddonComplete,
                    building.ResearchQueueUpgradeIds,
                    building.ResearchQueueCount,
                    building.ConstructionMode,
                    building.IsPowerStalled,
                    building.IsDraftStalled,
                    building.DraftingEchoHp,
                    building.DraftingEchoMaxHp,
                    building.IsPowered,
                    building.InitChannelTicksRemaining,
                    building.ForagerConsumed))
                .ToArray(),
            observation.Nodes
                .Select(node => new BotResourceNode(
                    node.NodeId,
                    node.Kind,
                    node.Position,
                    node.Remaining,
                    node.HasOwnHearthtap))
                .ToArray(),
            team,
            observation.OwnProcessionFields,
            observation.CanopyClearZones,
            observation.AllowedUnits,
            observation.AllowedBuildings,
            observation.AllowedUpgrades,
            observation.AllowedAddons,
            observation.AiPaused,
            observation.Difficulty,
            observation.StoryObservation);
    }
}
