using System.Collections.ObjectModel;
using System.Text.Json;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed class MatchCatalog
{
    private readonly ReadOnlyDictionary<string, UnitDefinition> _units;
    private readonly ReadOnlyDictionary<string, BuildingDefinition> _buildings;
    private readonly ReadOnlyDictionary<string, UpgradeDefinition> _upgrades;
    private readonly ReadOnlyDictionary<string, AbilityDefinition> _abilities;
    private readonly ReadOnlyDictionary<string, StatusEffectDefinition> _statusEffects;
    private readonly ReadOnlyDictionary<string, MorphDefinition> _morphs;
    private readonly ReadOnlyDictionary<string, AddonDefinition> _addons;
    private readonly ReadOnlyDictionary<string, RaceDefinition> _races;

    private MatchCatalog(
        int tickRate,
        int startingWorkers,
        int startingLoam,
        int startingLumen,
        int maxSupply,
        HarvestRules harvest,
        Dictionary<string, UnitDefinition> units,
        Dictionary<string, BuildingDefinition> buildings,
        Dictionary<string, UpgradeDefinition> upgrades,
        Dictionary<string, AbilityDefinition> abilities,
        Dictionary<string, StatusEffectDefinition> statusEffects,
        Dictionary<string, MorphDefinition> morphs,
        Dictionary<string, AddonDefinition> addons,
        Dictionary<string, RaceDefinition> races)
    {
        TickRate = tickRate;
        StartingWorkers = startingWorkers;
        StartingLoam = startingLoam;
        StartingLumen = startingLumen;
        MaxSupply = maxSupply;
        Harvest = harvest;
        _units = new ReadOnlyDictionary<string, UnitDefinition>(units);
        _buildings = new ReadOnlyDictionary<string, BuildingDefinition>(buildings);
        _upgrades = new ReadOnlyDictionary<string, UpgradeDefinition>(upgrades);
        _abilities = new ReadOnlyDictionary<string, AbilityDefinition>(abilities);
        _statusEffects = new ReadOnlyDictionary<string, StatusEffectDefinition>(statusEffects);
        _morphs = new ReadOnlyDictionary<string, MorphDefinition>(morphs);
        _addons = new ReadOnlyDictionary<string, AddonDefinition>(addons);
        _races = new ReadOnlyDictionary<string, RaceDefinition>(races);
    }

    public int TickRate { get; }

    public int StartingWorkers { get; }

    public int StartingLoam { get; }

    public int StartingLumen { get; }

    public int MaxSupply { get; }

    public HarvestRules Harvest { get; }

    public IReadOnlyDictionary<string, UnitDefinition> Units => _units;

    public IReadOnlyDictionary<string, BuildingDefinition> Buildings => _buildings;

    public IReadOnlyDictionary<string, UpgradeDefinition> Upgrades => _upgrades;

    public IReadOnlyDictionary<string, AbilityDefinition> Abilities => _abilities;

    public IReadOnlyDictionary<string, StatusEffectDefinition> StatusEffects => _statusEffects;

    public IReadOnlyDictionary<string, MorphDefinition> Morphs => _morphs;

    public IReadOnlyDictionary<string, AddonDefinition> Addons => _addons;

    public IReadOnlyDictionary<string, RaceDefinition> Races => _races;

    public UnitDefinition GetUnit(string id) =>
        _units.TryGetValue(id, out var unit)
            ? unit
            : throw new KeyNotFoundException($"Unknown unit definition '{id}'.");

    public BuildingDefinition GetBuilding(string id) =>
        _buildings.TryGetValue(id, out var building)
            ? building
            : throw new KeyNotFoundException($"Unknown building definition '{id}'.");

    public UpgradeDefinition GetUpgrade(string id) =>
        _upgrades.TryGetValue(id, out var upgrade)
            ? upgrade
            : throw new KeyNotFoundException($"Unknown upgrade definition '{id}'.");

    public AbilityDefinition GetAbility(string id) =>
        _abilities.TryGetValue(id, out var ability)
            ? ability
            : throw new KeyNotFoundException($"Unknown ability definition '{id}'.");

    public StatusEffectDefinition GetStatusEffect(string id) =>
        _statusEffects.TryGetValue(id, out var status)
            ? status
            : throw new KeyNotFoundException($"Unknown status effect definition '{id}'.");

    public MorphDefinition GetMorph(string id) =>
        _morphs.TryGetValue(id, out var morph)
            ? morph
            : throw new KeyNotFoundException($"Unknown morph definition '{id}'.");

    public AddonDefinition GetAddon(string id) =>
        _addons.TryGetValue(id, out var addon)
            ? addon
            : throw new KeyNotFoundException($"Unknown addon definition '{id}'.");

    public RaceDefinition GetRace(string id) =>
        _races.TryGetValue(id, out var race)
            ? race
            : throw new KeyNotFoundException($"Unknown race definition '{id}'.");

    public IReadOnlyList<BuildingDefinition> GetBuildingsForRace(string raceId)
    {
        var race = GetRace(raceId);
        return race.BuildingIds.Select(GetBuilding).ToArray();
    }

    /// <summary>
    /// Returns a catalog with a different tick rate while preserving all rules,
    /// definitions and upgrades. Used by the 30 Hz performance benchmarks.
    /// </summary>
    public MatchCatalog WithTickRate(int tickRate)
    {
        if (tickRate <= 0 || tickRate > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(tickRate), "Tick rate must be in 1..1000.");
        }

        return new MatchCatalog(
            tickRate,
            StartingWorkers,
            StartingLoam,
            StartingLumen,
            MaxSupply,
            Harvest,
            new Dictionary<string, UnitDefinition>(_units, StringComparer.Ordinal),
            new Dictionary<string, BuildingDefinition>(_buildings, StringComparer.Ordinal),
            new Dictionary<string, UpgradeDefinition>(_upgrades, StringComparer.Ordinal),
            new Dictionary<string, AbilityDefinition>(_abilities, StringComparer.Ordinal),
            new Dictionary<string, StatusEffectDefinition>(_statusEffects, StringComparer.Ordinal),
            new Dictionary<string, MorphDefinition>(_morphs, StringComparer.Ordinal),
            new Dictionary<string, AddonDefinition>(_addons, StringComparer.Ordinal),
            new Dictionary<string, RaceDefinition>(_races, StringComparer.Ordinal));
    }

    public static MatchCatalog LoadFromDataRoot(string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        return LoadFromFiles(
            Path.Combine(dataRoot, "races", "poc_rosters.json"),
            Path.Combine(dataRoot, "match", "poc_match.json"));
    }

    public static MatchCatalog LoadFromFiles(string rosterPath, string matchPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rosterPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(matchPath);

        using var rosterDoc = ParseFile(rosterPath);
        using var matchDoc = ParseFile(matchPath);
        var rosterRoot = rosterDoc.RootElement;
        var matchRoot = matchDoc.RootElement;

        var tickRate = ReadRequiredInt(matchRoot, "tickRate");
        if (tickRate <= 0 || tickRate > 1000)
        {
            throw new FormatException($"tickRate {tickRate} is outside 1..1000.");
        }

        var startingWorkers = ReadRequiredInt(matchRoot, "startingWorkers");
        var startingLoam = ReadRequiredInt(matchRoot, "startingLoam");
        var startingLumen = ReadRequiredInt(matchRoot, "startingLumen");
        var maxSupply = ReadRequiredInt(matchRoot, "maxSupply");
        if (startingWorkers <= 0 || startingLoam < 0 || startingLumen < 0 || maxSupply <= 0)
        {
            throw new FormatException("Starting economy values are invalid.");
        }

        var harvest = ParseHarvest(ReadRequiredObject(matchRoot, "harvest"));
        var stats = ParseUnitStats(ReadRequiredObject(matchRoot, "unitStats"));

        if (rosterRoot.ValueKind != JsonValueKind.Object ||
            !rosterRoot.TryGetProperty("races", out var racesElement) ||
            racesElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Roster file must contain a 'races' array.");
        }

        var units = new Dictionary<string, UnitDefinition>(StringComparer.Ordinal);
        var raceBuilders = new Dictionary<string, RaceBuilder>(StringComparer.Ordinal);
        var usedStats = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raceElement in racesElement.EnumerateArray())
        {
            var raceId = ReadRequiredString(raceElement, "id");
            var raceName = ReadRequiredString(raceElement, "name");
            if (raceBuilders.ContainsKey(raceId))
            {
                throw new FormatException($"Duplicate race id '{raceId}'.");
            }

            if (!raceElement.TryGetProperty("units", out var unitsElement) ||
                unitsElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException($"Race '{raceId}' must contain a 'units' array.");
            }

            var unitIds = new List<string>();
            var workers = new List<string>();
            foreach (var unitElement in unitsElement.EnumerateArray())
            {
                var id = ReadRequiredString(unitElement, "id");
                if (!id.StartsWith(raceId + ".", StringComparison.Ordinal))
                {
                    throw new FormatException($"Unit '{id}' does not belong to race '{raceId}'.");
                }

                if (units.ContainsKey(id))
                {
                    throw new FormatException($"Duplicate unit id '{id}'.");
                }

                if (!stats.TryGetValue(id, out var stat))
                {
                    throw new FormatException($"Unit '{id}' is missing match stats.");
                }

                usedStats.Add(id);
                var name = ReadRequiredString(unitElement, "name");
                var role = ReadRequiredString(unitElement, "role");
                var movementClass = EnumParsing.ParseSnake<MovementClass>(ReadRequiredString(unitElement, "movementClass"));
                var radius = ReadRequiredDouble(unitElement, "radius");
                var mass = ReadRequiredDouble(unitElement, "mass");
                var supply = ReadRequiredInt(unitElement, "supply");
                var loam = ReadRequiredInt(unitElement, "loam");
                var lumen = ReadRequiredInt(unitElement, "lumen");
                var isWorker = string.Equals(role, "Worker", StringComparison.Ordinal);

                if (radius <= 0.0 || mass <= 0.0 || supply < 0 || loam < 0 || lumen < 0)
                {
                    throw new FormatException($"Unit '{id}' has invalid roster values.");
                }

                if (isWorker && (movementClass != MovementClass.Terrestrial || lumen != 0 || loam <= 0))
                {
                    throw new FormatException($"Worker '{id}' must be Terrestrial and cost Loam only.");
                }

                var definition = new UnitDefinition(
                    id,
                    raceId,
                    name,
                    role,
                    isWorker,
                    movementClass,
                    (float)radius,
                    (float)mass,
                    stat.Speed,
                    stat.Vision,
                    stat.MaxHp,
                    stat.AttackDamage,
                    stat.AttackRange,
                    stat.AttackCooldownTicks,
                    stat.TrainTicks,
                    loam,
                    lumen,
                    supply,
                    stat.Armor,
                    stat.Shields,
                    stat.Tags,
                    stat.BonusDamage,
                    stat.BonusVs,
                    stat.WaterTraits,
                    stat.Abilities,
                    stat.TransportCapacity,
                    stat.IsDetector,
                    stat.RequiresUpgradeId,
                    unitElement.TryGetProperty("hatchable", out var hatchableElement) &&
                    hatchableElement.ValueKind == JsonValueKind.True,
                    unitElement.TryGetProperty("warpable", out var warpableElement) &&
                    warpableElement.ValueKind == JsonValueKind.True);
                ValidateUnit(definition);
                units.Add(id, definition);
                unitIds.Add(id);
                if (isWorker)
                {
                    workers.Add(id);
                }
            }

            if (workers.Count != 1)
            {
                throw new FormatException($"Race '{raceId}' must define exactly one Worker unit.");
            }

            if (unitIds.Count < 2)
            {
                throw new FormatException($"Race '{raceId}' needs at least one combat unit.");
            }

            raceBuilders.Add(raceId, new RaceBuilder(raceId, raceName, workers[0], unitIds));
        }

        if (usedStats.Count != stats.Count)
        {
            var orphan = stats.Keys.First(id => !usedStats.Contains(id));
            throw new FormatException($"Unit stats reference unknown unit '{orphan}'.");
        }

        var upgrades = new Dictionary<string, UpgradeDefinition>(StringComparer.Ordinal);
        if (matchRoot.TryGetProperty("upgrades", out var upgradesElement))
        {
            if (upgradesElement.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Match data 'upgrades' must be an array.");
            }

            foreach (var upgradeElement in upgradesElement.EnumerateArray())
            {
                var id = ReadRequiredString(upgradeElement, "id");
                if (upgrades.ContainsKey(id))
                {
                    throw new FormatException($"Duplicate upgrade id '{id}'.");
                }

                var raceId = ReadRequiredString(upgradeElement, "race");
                if (!raceBuilders.ContainsKey(raceId))
                {
                    throw new FormatException($"Upgrade '{id}' references unknown race '{raceId}'.");
                }

                var buildingId = ReadRequiredString(upgradeElement, "building");
                if (!buildingId.StartsWith(raceId + ".", StringComparison.Ordinal))
                {
                    throw new FormatException($"Upgrade '{id}' building '{buildingId}' does not belong to race '{raceId}'.");
                }

                var definition = new UpgradeDefinition(
                    id,
                    raceId,
                    ReadRequiredString(upgradeElement, "name"),
                    ReadRequiredString(upgradeElement, "description"),
                    buildingId,
                    ReadRequiredInt(upgradeElement, "loam"),
                    ReadRequiredInt(upgradeElement, "lumen"),
                    ReadRequiredInt(upgradeElement, "researchTicks"),
                    ReadRequiredInt(upgradeElement, "attackBonus"),
                    ReadRequiredInt(upgradeElement, "armorBonus"),
                    ReadRequiredDouble(upgradeElement, "visionBonus"),
                    upgradeElement.TryGetProperty("requires", out var requiresElement) &&
                    requiresElement.ValueKind == JsonValueKind.String
                        ? requiresElement.GetString()
                        : null,
                    upgradeElement.TryGetProperty("requiredAddon", out var requiredAddonElement) &&
                    requiredAddonElement.ValueKind == JsonValueKind.String
                        ? requiredAddonElement.GetString()
                        : null,
                    ReadOptionalInt(upgradeElement, "standardHpBonus", 0),
                    ReadOptionalInt(upgradeElement, "standardAuraRadiusBonus", 0),
                    ReadOptionalInt(upgradeElement, "edictCooldownReductionTicks", 0),
                    ReadOptionalInt(upgradeElement, "censusSurveyCooldownReductionTicks", 0),
                    ReadOptionalInt(upgradeElement, "productionSpeedBonusPercent", 0),
                    ReadOptionalInt(upgradeElement, "packTacticsCapBonus", 0),
                    ReadOptionalInt(upgradeElement, "seedChargeCapBonus", 0),
                    ReadOptionalInt(upgradeElement, "seedRegenReductionTicks", 0),
                    ReadOptionalInt(upgradeElement, "successionCostReduction", 0),
                    ReadOptionalInt(upgradeElement, "successionTransitionReductionTicks", 0),
                    ReadOptionalInt(upgradeElement, "latticeArmorBonus", 0),
                    ReadOptionalDouble(upgradeElement, "latticeRadiusBonus", 0.0),
                    ReadOptionalInt(upgradeElement, "welcomeDurationBonusTicks", 0),
                    ReadOptionalInt(upgradeElement, "testimonyBonus", 0),
                    ReadOptionalInt(upgradeElement, "insightBonus", 0),
                    ReadOptionalInt(upgradeElement, "echoReformReductionTicks", 0),
                    ReadOptionalInt(upgradeElement, "maxDebtBonus", 0),
                    ReadOptionalInt(upgradeElement, "advanceSurchargeReductionPercent", 0),
                    ReadOptionalDouble(upgradeElement, "frameRadiusBonus", 0.0));
                if (definition.Loam < 0 || definition.Lumen < 0 || definition.ResearchTicks <= 0 ||
                    definition.AttackBonus < 0 || definition.ArmorBonus < 0 || definition.VisionBonus < 0.0 ||
                    definition.StandardHpBonus < 0 || definition.StandardAuraRadiusBonus < 0 ||
                    definition.EdictCooldownReductionTicks < 0 ||
                    definition.CensusSurveyCooldownReductionTicks < 0 ||
                    definition.ProductionSpeedBonusPercent < 0 ||
                    definition.PackTacticsCapBonus < 0 || definition.SeedChargeCapBonus < 0 ||
                    definition.SeedRegenReductionTicks < 0 || definition.SuccessionCostReduction < 0 ||
                    definition.SuccessionTransitionReductionTicks < 0 ||
                    definition.LatticeArmorBonus < 0 || definition.LatticeRadiusBonus < 0.0 ||
                    definition.WelcomeDurationBonusTicks < 0 || definition.TestimonyBonus < 0 ||
                    definition.InsightBonus < 0 || definition.EchoReformReductionTicks < 0 ||
                    definition.MaxDebtBonus < 0 || definition.AdvanceSurchargeReductionPercent < 0 ||
                    definition.FrameRadiusBonus < 0.0 ||
                    (definition.AttackBonus == 0 && definition.ArmorBonus == 0 && definition.VisionBonus == 0.0 &&
                     definition.StandardHpBonus == 0 && definition.StandardAuraRadiusBonus == 0 &&
                     definition.EdictCooldownReductionTicks == 0 &&
                     definition.CensusSurveyCooldownReductionTicks == 0 &&
                     definition.ProductionSpeedBonusPercent == 0 &&
                     definition.PackTacticsCapBonus == 0 && definition.SeedChargeCapBonus == 0 &&
                     definition.SeedRegenReductionTicks == 0 && definition.SuccessionCostReduction == 0 &&
                     definition.SuccessionTransitionReductionTicks == 0 &&
                     definition.LatticeArmorBonus == 0 && definition.LatticeRadiusBonus == 0.0 &&
                     definition.WelcomeDurationBonusTicks == 0 && definition.TestimonyBonus == 0 &&
                     definition.InsightBonus == 0 && definition.EchoReformReductionTicks == 0 &&
                     definition.MaxDebtBonus == 0 && definition.AdvanceSurchargeReductionPercent == 0 &&
                     definition.FrameRadiusBonus == 0.0))
                {
                    throw new FormatException($"Upgrade '{id}' has invalid costs or effects.");
                }

                upgrades.Add(id, definition);
            }
        }

        foreach (var upgrade in upgrades.Values)
        {
            if (upgrade.RequiresUpgradeId is null)
            {
                continue;
            }

            if (upgrade.RequiresUpgradeId == upgrade.Id ||
                !upgrades.TryGetValue(upgrade.RequiresUpgradeId, out var required) ||
                required.RaceId != upgrade.RaceId)
            {
                throw new FormatException($"Upgrade '{upgrade.Id}' has invalid prerequisite '{upgrade.RequiresUpgradeId}'.");
            }
        }

        foreach (var unit in units.Values)
        {
            if (unit.RequiresUpgradeId is null)
            {
                continue;
            }

            if (!upgrades.TryGetValue(unit.RequiresUpgradeId, out var required) ||
                required.RaceId != unit.RaceId)
            {
                throw new FormatException($"Unit '{unit.Id}' has invalid prerequisite '{unit.RequiresUpgradeId}'.");
            }
        }

        var statusEffects = new Dictionary<string, StatusEffectDefinition>(StringComparer.Ordinal);
        if (matchRoot.TryGetProperty("statusEffects", out var statusRoot))
        {
            if (statusRoot.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Match data 'statusEffects' must be an array.");
            }

            foreach (var statusElement in statusRoot.EnumerateArray())
            {
                var id = ReadRequiredString(statusElement, "id");
                if (statusEffects.ContainsKey(id))
                {
                    throw new FormatException($"Duplicate status effect id '{id}'.");
                }

                var status = new StatusEffectDefinition(
                    id,
                    ReadRequiredString(statusElement, "name"),
                    ReadRequiredString(statusElement, "description"),
                    ReadRequiredInt(statusElement, "durationTicks"),
                    ReadOptionalInt(statusElement, "attackBonus", 0),
                    ReadOptionalInt(statusElement, "armorBonus", 0),
                    ReadOptionalDouble(statusElement, "visionBonus", 0.0),
                    (float)ReadOptionalDouble(statusElement, "speedMultiplier", 1.0),
                    statusElement.TryGetProperty("disablesMovement", out var disabledElement) && disabledElement.GetBoolean(),
                    ReadOptionalInt(statusElement, "damagePerSecond", 0),
                    ReadOptionalInt(statusElement, "healPerSecond", 0),
                    statusElement.TryGetProperty("stealth", out var stealthElement) && stealthElement.GetBoolean(),
                    statusElement.TryGetProperty("silencesAbilities", out var silenceElement) &&
                    silenceElement.ValueKind == JsonValueKind.True,
                    statusElement.TryGetProperty("breaksLattice", out var breakLatticeElement) &&
                    breakLatticeElement.ValueKind == JsonValueKind.True);
                if (status.DurationTicks <= 0 || status.SpeedMultiplier <= 0f ||
                    status.DamagePerSecond < 0 || status.HealPerSecond < 0)
                {
                    throw new FormatException($"Status effect '{id}' has invalid values.");
                }

                statusEffects.Add(id, status);
            }
        }

        var addons = new Dictionary<string, AddonDefinition>(StringComparer.Ordinal);
        if (matchRoot.TryGetProperty("addons", out var addonsRoot))
        {
            if (addonsRoot.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Match data 'addons' must be an array.");
            }

            foreach (var addonElement in addonsRoot.EnumerateArray())
            {
                var id = ReadRequiredString(addonElement, "id");
                if (addons.ContainsKey(id))
                {
                    throw new FormatException($"Duplicate addon id '{id}'.");
                }

                var raceId = ReadRequiredString(addonElement, "race");
                if (!raceBuilders.ContainsKey(raceId))
                {
                    throw new FormatException($"Addon '{id}' references unknown race '{raceId}'.");
                }

                var attachesTo = ReadRequiredString(addonElement, "attachesTo");
                if (!attachesTo.StartsWith(raceId + ".", StringComparison.Ordinal))
                {
                    throw new FormatException($"Addon '{id}' host '{attachesTo}' is not in race '{raceId}'.");
                }

                var addon = new AddonDefinition(
                    id,
                    raceId,
                    ReadRequiredString(addonElement, "name"),
                    ReadRequiredString(addonElement, "description"),
                    attachesTo,
                    ReadRequiredInt(addonElement, "loam"),
                    ReadRequiredInt(addonElement, "lumen"),
                    ReadRequiredInt(addonElement, "buildTicks"),
                    ReadRequiredInt(addonElement, "maxHp"),
                    ReadRequiredInt(addonElement, "productionSpeedBonusPercent"));
                if (addon.Loam < 0 || addon.Lumen < 0 || addon.BuildTicks <= 0 ||
                    addon.MaxHp <= 0 || addon.ProductionSpeedBonusPercent < 0)
                {
                    throw new FormatException($"Addon '{id}' has invalid values.");
                }

                addons.Add(id, addon);
            }
        }

        var abilities = new Dictionary<string, AbilityDefinition>(StringComparer.Ordinal);
        if (matchRoot.TryGetProperty("abilities", out var abilitiesRoot))
        {
            if (abilitiesRoot.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Match data 'abilities' must be an array.");
            }

            foreach (var abilityElement in abilitiesRoot.EnumerateArray())
            {
                var id = ReadRequiredString(abilityElement, "id");
                if (abilities.ContainsKey(id))
                {
                    throw new FormatException($"Duplicate ability id '{id}'.");
                }

                var raceId = ReadRequiredString(abilityElement, "race");
                if (!raceBuilders.ContainsKey(raceId))
                {
                    throw new FormatException($"Ability '{id}' references unknown race '{raceId}'.");
                }

                var unitId = ReadRequiredString(abilityElement, "unit");
                if (!units.TryGetValue(unitId, out var abilityUnit) || abilityUnit.RaceId != raceId)
                {
                    throw new FormatException($"Ability '{id}' references invalid unit '{unitId}'.");
                }

                var definition = new AbilityDefinition(
                    id,
                    raceId,
                    ReadRequiredString(abilityElement, "name"),
                    ReadRequiredString(abilityElement, "description"),
                    unitId,
                    EnumParsing.ParseSnake<AbilityTargetMode>(ReadRequiredString(abilityElement, "targetMode")),
                    EnumParsing.ParseSnake<AbilityEffectKind>(ReadRequiredString(abilityElement, "effect")),
                    ReadRequiredInt(abilityElement, "amount"),
                    (float)ReadRequiredDouble(abilityElement, "radius"),
                    (float)ReadRequiredDouble(abilityElement, "range"),
                    ReadRequiredInt(abilityElement, "cooldownTicks"),
                    abilityElement.TryGetProperty("statusEffect", out var statusRefElement) &&
                    statusRefElement.ValueKind == JsonValueKind.String
                        ? statusRefElement.GetString()
                        : null,
                    ReadOptionalInt(abilityElement, "channelTicks", 0),
                    !abilityElement.TryGetProperty("interruptOnDamage", out var interruptElement) ||
                    interruptElement.ValueKind != JsonValueKind.False);
                if (definition.Amount < 0 || definition.Radius < 0f || definition.Range < 0f ||
                    definition.CooldownTicks <= 0 || definition.ChannelTicks < 0 ||
                    (definition.Effect != AbilityEffectKind.ApplyStatus && definition.Amount <= 0) ||
                    ((definition.Effect is AbilityEffectKind.AreaDamage or AbilityEffectKind.Reveal or
                      AbilityEffectKind.DeployProcessionField ||
                      (definition.Effect == AbilityEffectKind.ApplyStatus &&
                       definition.TargetMode is AbilityTargetMode.AlliedArea or AbilityTargetMode.HostileArea)) &&
                     definition.Radius <= 0f) ||
                    (definition.TargetMode is AbilityTargetMode.FriendlyUnit or AbilityTargetMode.EnemyUnit &&
                     definition.Range <= 0f))
                {
                    throw new FormatException($"Ability '{id}' has invalid numeric values.");
                }

                if (definition.Effect == AbilityEffectKind.ApplyStatus &&
                    (definition.StatusEffectId is null || !statusEffects.ContainsKey(definition.StatusEffectId)))
                {
                    throw new FormatException($"Ability '{id}' references unknown status effect.");
                }

                if (!abilityUnit.Abilities.Contains(id, StringComparer.Ordinal))
                {
                    throw new FormatException($"Ability '{id}' is not listed on unit '{unitId}'.");
                }

                abilities.Add(id, definition);
            }
        }

        foreach (var unit in units.Values)
        {
            foreach (var abilityId in unit.Abilities)
            {
                if (!abilities.TryGetValue(abilityId, out var ability) || ability.UnitId != unit.Id)
                {
                    throw new FormatException($"Unit '{unit.Id}' references invalid ability '{abilityId}'.");
                }
            }
        }

        var morphs = new Dictionary<string, MorphDefinition>(StringComparer.Ordinal);
        if (matchRoot.TryGetProperty("morphs", out var morphsRoot))
        {
            if (morphsRoot.ValueKind != JsonValueKind.Array)
            {
                throw new FormatException("Match data 'morphs' must be an array.");
            }

            foreach (var morphElement in morphsRoot.EnumerateArray())
            {
                var id = ReadRequiredString(morphElement, "id");
                if (morphs.ContainsKey(id))
                {
                    throw new FormatException($"Duplicate morph id '{id}'.");
                }

                var raceId = ReadRequiredString(morphElement, "race");
                if (!raceBuilders.ContainsKey(raceId))
                {
                    throw new FormatException($"Morph '{id}' references unknown race '{raceId}'.");
                }

                var fromUnit = ReadRequiredString(morphElement, "fromUnit");
                var toUnit = ReadRequiredString(morphElement, "toUnit");
                if (!units.TryGetValue(fromUnit, out var fromDefinition) || fromDefinition.RaceId != raceId ||
                    !units.TryGetValue(toUnit, out var toDefinition) || toDefinition.RaceId != raceId)
                {
                    throw new FormatException($"Morph '{id}' references invalid unit ids.");
                }

                var morph = new MorphDefinition(
                    id,
                    raceId,
                    ReadRequiredString(morphElement, "name"),
                    ReadRequiredString(morphElement, "description"),
                    fromUnit,
                    toUnit,
                    ReadRequiredInt(morphElement, "loam"),
                    ReadRequiredInt(morphElement, "lumen"),
                    ReadRequiredInt(morphElement, "morphTicks"),
                    morphElement.TryGetProperty("requires", out var requiresElement) &&
                    requiresElement.ValueKind == JsonValueKind.String
                        ? requiresElement.GetString()
                        : null);
                if (morph.Loam < 0 || morph.Lumen < 0 || morph.MorphTicks <= 0 ||
                    (morph.RequiresUpgradeId is not null &&
                     (!upgrades.TryGetValue(morph.RequiresUpgradeId, out var required) || required.RaceId != raceId)))
                {
                    throw new FormatException($"Morph '{id}' has invalid values or prerequisite.");
                }

                morphs.Add(id, morph);
            }
        }

        if (!matchRoot.TryGetProperty("buildings", out var buildingsElement) ||
            buildingsElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Match data must contain a 'buildings' array.");
        }

        var buildings = new Dictionary<string, BuildingDefinition>(StringComparer.Ordinal);
        var buildingsByRace = new Dictionary<string, List<BuildingDefinition>>(StringComparer.Ordinal);
        foreach (var buildingElement in buildingsElement.EnumerateArray())
        {
            var id = ReadRequiredString(buildingElement, "id");
            if (buildings.ContainsKey(id))
            {
                throw new FormatException($"Duplicate building id '{id}'.");
            }

            var raceId = ReadRequiredString(buildingElement, "race");
            if (!raceBuilders.ContainsKey(raceId))
            {
                throw new FormatException($"Building '{id}' references unknown race '{raceId}'.");
            }

            if (!id.StartsWith(raceId + ".", StringComparison.Ordinal))
            {
                throw new FormatException($"Building '{id}' does not belong to race '{raceId}'.");
            }

            var trainsElement = ReadRequiredArray(buildingElement, "trains");
            var trains = new List<string>();
            foreach (var trainElement in trainsElement.EnumerateArray())
            {
                if (trainElement.ValueKind != JsonValueKind.String)
                {
                    throw new FormatException($"Building '{id}' has a non-string train entry.");
                }

                var trained = trainElement.GetString() ?? string.Empty;
                if (!units.TryGetValue(trained, out var trainedUnit) || trainedUnit.RaceId != raceId)
                {
                    throw new FormatException($"Building '{id}' trains unknown or foreign unit '{trained}'.");
                }

                trains.Add(trained);
            }

            var researches = new List<string>();
            if (buildingElement.TryGetProperty("researches", out var researchesElement))
            {
                if (researchesElement.ValueKind != JsonValueKind.Array)
                {
                    throw new FormatException($"Building '{id}' has non-array researches.");
                }

                foreach (var researchElement in researchesElement.EnumerateArray())
                {
                    if (researchElement.ValueKind != JsonValueKind.String)
                    {
                        throw new FormatException($"Building '{id}' has non-string research entry.");
                    }

                    var upgradeId = researchElement.GetString() ?? string.Empty;
                    if (!upgrades.TryGetValue(upgradeId, out var upgrade) || upgrade.BuildingId != id)
                    {
                        throw new FormatException($"Building '{id}' references invalid research '{upgradeId}'.");
                    }

                    researches.Add(upgradeId);
                }
            }

            var addonIds = new List<string>();
            if (buildingElement.TryGetProperty("addons", out var addonsElement))
            {
                if (addonsElement.ValueKind != JsonValueKind.Array)
                {
                    throw new FormatException($"Building '{id}' has non-array addons.");
                }

                foreach (var addonRef in addonsElement.EnumerateArray())
                {
                    var addonId = addonRef.GetString() ?? string.Empty;
                    if (!addons.TryGetValue(addonId, out var addon) || addon.AttachesToBuildingId != id)
                    {
                        throw new FormatException($"Building '{id}' references invalid addon '{addonId}'.");
                    }

                    addonIds.Add(addonId);
                }
            }

            var auraRadius = (float)ReadOptionalDouble(buildingElement, "auraRadius", 0.0);
            var auraAttackBonus = ReadOptionalInt(buildingElement, "auraAttackBonus", 0);
            var auraArmorBonus = ReadOptionalInt(buildingElement, "auraArmorBonus", 0);
            var auraVisionBonus = ReadOptionalDouble(buildingElement, "auraVisionBonus", 0.0);
            var auraName = buildingElement.TryGetProperty("auraName", out var auraNameElement) &&
                           auraNameElement.ValueKind == JsonValueKind.String
                ? auraNameElement.GetString() ?? string.Empty
                : string.Empty;
            if (auraRadius < 0f || auraAttackBonus < 0 || auraArmorBonus < 0 || auraVisionBonus < 0.0)
            {
                throw new FormatException($"Building '{id}' has invalid aura values.");
            }

            var definition = new BuildingDefinition(
                id,
                raceId,
                ReadRequiredString(buildingElement, "name"),
                EnumParsing.ParseSnake<BuildingRole>(ReadRequiredString(buildingElement, "role")),
                ReadRequiredInt(buildingElement, "loam"),
                ReadRequiredInt(buildingElement, "lumen"),
                ReadRequiredInt(buildingElement, "maxHp"),
                ReadRequiredInt(buildingElement, "buildTicks"),
                ReadRequiredInt(buildingElement, "vision"),
                (float)ReadRequiredDouble(buildingElement, "radius"),
                ReadRequiredInt(buildingElement, "supplyProvided"),
                ReadRequiredBool(buildingElement, "dropOff"),
                trains.ToArray(),
                ReadOptionalInt(buildingElement, "armor", 0),
                researches.ToArray(),
                addonIds.ToArray(),
                auraRadius,
                auraAttackBonus,
                auraArmorBonus,
                auraVisionBonus,
                auraName,
                buildingElement.TryGetProperty("canDecamp", out var canDecampElement) &&
                canDecampElement.ValueKind == JsonValueKind.True,
                (float)ReadOptionalDouble(buildingElement, "canopyRadius", 0.0),
                (float)ReadOptionalDouble(buildingElement, "processionRadius", 0.0),
                (float)ReadOptionalDouble(buildingElement, "frameRadius", 0.0),
                buildingElement.TryGetProperty("requires", out var requiresBuildingElement) &&
                requiresBuildingElement.ValueKind == JsonValueKind.String
                    ? requiresBuildingElement.GetString()
                    : null,
                buildingElement.TryGetProperty("constructionMode", out var constructionModeElement) &&
                constructionModeElement.ValueKind == JsonValueKind.String
                    ? EnumParsing.ParseSnake<ConstructionMode>(constructionModeElement.GetString() ?? string.Empty)
                    : ConstructionMode.WorkerChannel,
                ReadOptionalBool(buildingElement, "requiresCanopy", false),
                ReadOptionalBool(buildingElement, "requiresProcessionPower", false),
                ReadOptionalInt(buildingElement, "initChannelTicks", 0),
                ReadOptionalBool(buildingElement, "allowMultiWorkerAssist", false),
                ReadOptionalInt(buildingElement, "frameSpeedBonusPercent", 0),
                ReadOptionalInt(buildingElement, "draftingEchoMaxHp", 0));
            if (definition.InitChannelTicks < 0 ||
                definition.FrameSpeedBonusPercent < 0 ||
                definition.DraftingEchoMaxHp < 0)
            {
                throw new FormatException($"Building '{id}' has invalid construction values.");
            }
            ValidateBuilding(definition, units, raceBuilders[raceId]);
            buildings.Add(id, definition);
            if (!buildingsByRace.TryGetValue(raceId, out var list))
            {
                list = new List<BuildingDefinition>();
                buildingsByRace.Add(raceId, list);
            }

            list.Add(definition);
        }

        foreach (var building in buildings.Values)
        {
            if (building.RequiresBuildingId is null)
            {
                continue;
            }

            if (building.RequiresBuildingId == building.Id ||
                !buildings.TryGetValue(building.RequiresBuildingId, out var prerequisite) ||
                prerequisite.RaceId != building.RaceId)
            {
                throw new FormatException(
                    $"Building '{building.Id}' has invalid prerequisite '{building.RequiresBuildingId}'.");
            }

            var visited = new HashSet<string>(StringComparer.Ordinal) { building.Id };
            var cursor = prerequisite;
            while (cursor.RequiresBuildingId is not null)
            {
                if (!visited.Add(cursor.Id) || !buildings.TryGetValue(cursor.RequiresBuildingId, out var next))
                {
                    throw new FormatException(
                        $"Building '{building.Id}' has a cyclic prerequisite chain.");
                }

                cursor = next;
            }
        }

        foreach (var addon in addons.Values)
        {
            if (!buildings.TryGetValue(addon.AttachesToBuildingId, out var hostBuilding) ||
                hostBuilding.RaceId != addon.RaceId ||
                !hostBuilding.Addons.Contains(addon.Id, StringComparer.Ordinal))
            {
                throw new FormatException($"Addon '{addon.Id}' is not wired to building '{addon.AttachesToBuildingId}'.");
            }
        }

        foreach (var upgrade in upgrades.Values)
        {
            if (!buildings.TryGetValue(upgrade.BuildingId, out var researchBuilding) ||
                researchBuilding.RaceId != upgrade.RaceId ||
                !researchBuilding.Researches.Contains(upgrade.Id, StringComparer.Ordinal))
            {
                throw new FormatException($"Upgrade '{upgrade.Id}' is not wired to building '{upgrade.BuildingId}'.");
            }

            if (upgrade.RequiredAddonId is not null &&
                (!addons.TryGetValue(upgrade.RequiredAddonId, out var requiredAddon) ||
                 requiredAddon.RaceId != upgrade.RaceId ||
                 requiredAddon.AttachesToBuildingId != upgrade.BuildingId ||
                 !researchBuilding.Addons.Contains(requiredAddon.Id, StringComparer.Ordinal)))
            {
                throw new FormatException($"Upgrade '{upgrade.Id}' has invalid required addon '{upgrade.RequiredAddonId}'.");
            }
        }

        var races = new Dictionary<string, RaceDefinition>(StringComparer.Ordinal);
        foreach (var builder in raceBuilders.Values)
        {
            if (!buildingsByRace.TryGetValue(builder.Id, out var raceBuildings))
            {
                throw new FormatException($"Race '{builder.Id}' has no buildings.");
            }

            foreach (var role in new[] { BuildingRole.Headquarters, BuildingRole.Supply, BuildingRole.Hearthtap })
            {
                var matches = raceBuildings.Where(building => building.Role == role).ToArray();
                if (matches.Length != 1)
                {
                    throw new FormatException(
                        $"Race '{builder.Id}' must define exactly one {EnumParsing.ToSnake(role)} building.");
                }
            }

            if (!raceBuildings.Any(building => building.Role == BuildingRole.Production))
            {
                throw new FormatException($"Race '{builder.Id}' must define at least one production building.");
            }

            var trained = raceBuildings.SelectMany(building => building.Trains).ToHashSet(StringComparer.Ordinal);
            foreach (var unitId in builder.UnitIds)
            {
                if (!trained.Contains(unitId))
                {
                    throw new FormatException($"Race '{builder.Id}' unit '{unitId}' is not trained by any building.");
                }
            }

            races.Add(
                builder.Id,
                new RaceDefinition(
                    builder.Id,
                    builder.Name,
                    builder.WorkerUnitId,
                    builder.UnitIds.ToArray(),
                    raceBuildings.Select(building => building.Id).ToArray()));
        }

        return new MatchCatalog(
            tickRate,
            startingWorkers,
            startingLoam,
            startingLumen,
            maxSupply,
            harvest,
            units,
            buildings,
            upgrades,
            abilities,
            statusEffects,
            morphs,
            addons,
            races);
    }

    private static void ValidateUnit(UnitDefinition unit)
    {
        if (unit.MaxHp <= 0 || unit.AttackDamage < 0 || unit.AttackRange < 0.0f ||
            unit.AttackCooldownTicks <= 0 || unit.TrainTicks <= 0 ||
            unit.Speed <= 0.0f || unit.Vision <= 0.0 || unit.Supply < 0 ||
            unit.Loam < 0 || unit.Lumen < 0 || unit.Armor < 0 || unit.Shields < 0 ||
            unit.BonusDamage < 0 || unit.Tags.Count == 0 ||
            unit.WaterTraits.DamageBonus < 0 || unit.WaterTraits.VisionBonus < 0.0 ||
            unit.WaterTraits.Regen < 0)
        {
            throw new FormatException($"Unit '{unit.Id}' has invalid match stats.");
        }
    }

    private static void ValidateBuilding(
        BuildingDefinition building,
        IReadOnlyDictionary<string, UnitDefinition> units,
        RaceBuilder race)
    {
        if (building.Loam < 0 || building.Lumen < 0 || building.MaxHp <= 0 ||
            building.BuildTicks <= 0 || building.Vision <= 0 || building.Radius <= 0.0f ||
            building.SupplyProvided < 0 || building.Armor < 0)
        {
            throw new FormatException($"Building '{building.Id}' has invalid numeric values.");
        }

        switch (building.Role)
        {
            case BuildingRole.Headquarters:
                if (!building.DropOff || building.SupplyProvided <= 0 ||
                    building.Trains.Any(id => id != race.WorkerUnitId))
                {
                    throw new FormatException($"Headquarters '{building.Id}' must drop off, grant supply, and train only its worker.");
                }
                break;
            case BuildingRole.Production:
                if (building.DropOff || building.Trains.Count == 0 || building.Trains.Any(id => units[id].IsWorker))
                {
                    throw new FormatException($"Production building '{building.Id}' must train non-worker units only.");
                }
                break;
            case BuildingRole.Supply:
                if (building.DropOff || building.SupplyProvided <= 0 || building.Trains.Count != 0)
                {
                    throw new FormatException($"Supply building '{building.Id}' must grant supply and train nothing.");
                }
                break;
            case BuildingRole.Hearthtap:
                if (building.DropOff || building.SupplyProvided != 0 || building.Trains.Count != 0)
                {
                    throw new FormatException($"Hearthtap '{building.Id}' must train nothing and grant no supply.");
                }
                break;
            case BuildingRole.Tech:
                if (building.DropOff || building.SupplyProvided != 0 ||
                    building.Trains.Any(id => units[id].IsWorker))
                {
                    throw new FormatException($"Tech building '{building.Id}' must drop off nothing, grant no supply, and train non-worker units only.");
                }
                break;
            default:
                throw new FormatException($"Building '{building.Id}' has unknown role {building.Role}.");
        }
    }

    private static HarvestRules ParseHarvest(JsonElement element)
    {
        var rules = new HarvestRules(
            ReadRequiredInt(element, "loamCarry"),
            ReadRequiredInt(element, "lumenCarry"),
            ReadRequiredInt(element, "loamTicksPerUnit"),
            ReadRequiredInt(element, "lumenTicksPerUnit"),
            (float)ReadRequiredDouble(element, "harvestRange"),
            (float)ReadRequiredDouble(element, "dropOffBuffer"),
            (float)ReadRequiredDouble(element, "buildRangeBuffer"));
        if (rules.LoamCarry <= 0 || rules.LumenCarry <= 0 ||
            rules.LoamTicksPerUnit <= 0 || rules.LumenTicksPerUnit <= 0 ||
            rules.HarvestRange <= 0f || rules.DropOffBuffer < 0f || rules.BuildRangeBuffer < 0f)
        {
            throw new FormatException("Harvest rules must be positive.");
        }

        return rules;
    }

    private static Dictionary<string, UnitStat> ParseUnitStats(JsonElement element)
    {
        var result = new Dictionary<string, UnitStat>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException($"Unit stats for '{property.Name}' must be an object.");
            }

            var tags = new List<DamageTag>();
            if (property.Value.TryGetProperty("tags", out var tagsElement))
            {
                if (tagsElement.ValueKind != JsonValueKind.Array)
                {
                    throw new FormatException($"Unit stats for '{property.Name}' has non-array tags.");
                }

                foreach (var tagElement in tagsElement.EnumerateArray())
                {
                    if (tagElement.ValueKind != JsonValueKind.String)
                    {
                        throw new FormatException($"Unit stats for '{property.Name}' has non-string tag.");
                    }

                    tags.Add(EnumParsing.ParseSnake<DamageTag>(tagElement.GetString() ?? string.Empty));
                }
            }

            if (tags.Count == 0)
            {
                tags.Add(DamageTag.Light);
            }

            DamageTag? bonusVs = null;
            if (property.Value.TryGetProperty("bonusVs", out var bonusVsElement) &&
                bonusVsElement.ValueKind == JsonValueKind.String)
            {
                bonusVs = EnumParsing.ParseSnake<DamageTag>(bonusVsElement.GetString() ?? string.Empty);
            }

            var water = WaterTraits.None;
            if (property.Value.TryGetProperty("waterTraits", out var waterElement) &&
                waterElement.ValueKind == JsonValueKind.Object)
            {
                water = new WaterTraits(
                    ReadOptionalInt(waterElement, "damageBonus", 0),
                    ReadOptionalDouble(waterElement, "visionBonus", 0.0),
                    ReadOptionalInt(waterElement, "regen", 0),
                    waterElement.TryGetProperty("summary", out var summaryElement) &&
                    summaryElement.ValueKind == JsonValueKind.String
                        ? summaryElement.GetString() ?? string.Empty
                        : string.Empty);
            }

            var abilities = new List<string>();
            if (property.Value.TryGetProperty("abilities", out var abilitiesElement) &&
                abilitiesElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var abilityElement in abilitiesElement.EnumerateArray())
                {
                    if (abilityElement.ValueKind != JsonValueKind.String)
                    {
                        throw new FormatException($"Unit stats for '{property.Name}' has non-string ability.");
                    }

                    abilities.Add(abilityElement.GetString() ?? string.Empty);
                }
            }

            var isDetector = property.Value.TryGetProperty("detector", out var detectorElement) &&
                             detectorElement.ValueKind == JsonValueKind.True;
            var requiresUpgrade = property.Value.TryGetProperty("requires", out var requiresElement) &&
                                  requiresElement.ValueKind == JsonValueKind.String
                ? requiresElement.GetString()
                : null;
            var transportCapacity = ReadOptionalInt(property.Value, "transportCapacity", 0);
            if (transportCapacity < 0)
            {
                throw new FormatException($"Unit stats for '{property.Name}' has negative transportCapacity.");
            }

            var stat = new UnitStat(
                ReadRequiredInt(property.Value, "maxHp"),
                (float)ReadRequiredDouble(property.Value, "speed"),
                ReadRequiredDouble(property.Value, "vision"),
                ReadRequiredInt(property.Value, "attackDamage"),
                (float)ReadRequiredDouble(property.Value, "attackRange"),
                ReadRequiredInt(property.Value, "attackCooldownTicks"),
                ReadRequiredInt(property.Value, "trainTicks"),
                ReadOptionalInt(property.Value, "armor", 0),
                ReadOptionalInt(property.Value, "shields", 0),
                tags.ToArray(),
                ReadOptionalInt(property.Value, "bonusDamage", 0),
                bonusVs,
                water,
                abilities.ToArray(),
                transportCapacity,
                isDetector,
                requiresUpgrade);
            result.Add(property.Name, stat);
        }

        return result;
    }

    private static bool ReadOptionalBool(JsonElement element, string name, bool defaultValue)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return defaultValue;
        }

        if (value.ValueKind != JsonValueKind.True && value.ValueKind != JsonValueKind.False)
        {
            throw new FormatException($"Property '{name}' must be a boolean.");
        }

        return value.GetBoolean();
    }

    private static int ReadOptionalInt(JsonElement element, string name, int defaultValue)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return defaultValue;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Property '{name}' must be an integer.");
        }

        return result;
    }

    private static double ReadOptionalDouble(JsonElement element, string name, double defaultValue)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return defaultValue;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var result) ||
            !double.IsFinite(result))
        {
            throw new FormatException($"Property '{name}' must be a finite number.");
        }

        return result;
    }

    private static JsonDocument ParseFile(string path)
    {
        using var stream = File.OpenRead(path);
        return JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
    }

    private static string ReadRequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Missing string property '{name}'.");
        }

        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FormatException($"Property '{name}' must not be empty.");
        }

        return text;
    }

    private static int ReadRequiredInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var result))
        {
            throw new FormatException($"Missing integer property '{name}'.");
        }

        return result;
    }

    private static double ReadRequiredDouble(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetDouble(out var result) || !double.IsFinite(result))
        {
            throw new FormatException($"Missing finite number property '{name}'.");
        }

        return result;
    }

    private static bool ReadRequiredBool(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) ||
            (value.ValueKind != JsonValueKind.True && value.ValueKind != JsonValueKind.False))
        {
            throw new FormatException($"Missing boolean property '{name}'.");
        }

        return value.GetBoolean();
    }

    private static JsonElement ReadRequiredObject(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException($"Missing object property '{name}'.");
        }

        return value;
    }

    private static JsonElement ReadRequiredArray(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException($"Missing array property '{name}'.");
        }

        return value;
    }

    private sealed record UnitStat(
        int MaxHp,
        float Speed,
        double Vision,
        int AttackDamage,
        float AttackRange,
        int AttackCooldownTicks,
        int TrainTicks,
        int Armor,
        int Shields,
        IReadOnlyList<DamageTag> Tags,
        int BonusDamage,
        DamageTag? BonusVs,
        WaterTraits WaterTraits,
        IReadOnlyList<string> Abilities,
        int TransportCapacity,
        bool IsDetector,
        string? RequiresUpgradeId);

    private sealed record RaceBuilder(
        string Id,
        string Name,
        string WorkerUnitId,
        IReadOnlyList<string> UnitIds);
}
