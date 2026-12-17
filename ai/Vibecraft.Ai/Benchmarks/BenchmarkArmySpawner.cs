using Vibecraft.Sim;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Ai.Benchmarks;

/// <summary>
/// Deterministic large-army spawner for match benchmarks. Distributes each
/// player's units across land cells nearest to that player's start so hundreds
/// of units fit without relying on editor/runtime cheats.
/// </summary>
public static class BenchmarkArmySpawner
{
    private static readonly string[] EarthansUnits =
    {
        "earthans.banner_guard",
        "earthans.repeater_crossbow",
        "earthans.firecart",
        "earthans.dragon_cannon",
        "earthans.sky_lantern",
        "earthans.jade_ox",
        "earthans.sky_kite",
        "earthans.augur",
        "earthans.dragon_junk"
    };

    private static readonly string[] ChoirUnits =
    {
        "choir.wolfpack",
        "choir.quillback",
        "choir.scythe_mantis",
        "choir.skyherd",
        "choir.spitter",
        "choir.blastcap_beetle",
        "choir.rootweaver",
        "choir.storm_owl",
        "choir.chorister",
        "choir.hornet_cloud",
        "choir.mammoth"
    };

    private static readonly string[] RorghUnits =
    {
        "rorgh.willbearer",
        "rorgh.chanter",
        "rorgh.weaver",
        "rorgh.visitor",
        "rorgh.shepherd",
        "rorgh.cantor",
        "rorgh.censer",
        "rorgh.herald",
        "rorgh.seraph"
    };

    private static readonly string[] UnwrittenUnits =
    {
        "unwritten.skirmisher",
        "unwritten.eraser",
        "unwritten.marginal",
        "unwritten.revisionist",
        "unwritten.skyfold",
        "unwritten.surveyor",
        "unwritten.redactor",
        "unwritten.draft_golem",
        "unwritten.palewing"
    };

    public static int SpawnArmy(MatchSimulation match, int ownerId, int targetCount, int seed)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (targetCount <= 0)
        {
            return 0;
        }

        var player = match.Players.FirstOrDefault(candidate => candidate.Id == ownerId) ??
                     throw new ArgumentOutOfRangeException(nameof(ownerId), "Unknown player id.");
        var unitTypes = UnitTypesForRace(match.Catalog, player.RaceId);
        if (unitTypes.Length == 0)
        {
            return 0;
        }

        var anchors = BuildTerritoryAnchors(match, ownerId);
        if (anchors.Count == 0)
        {
            return 0;
        }

        var random = new Random(unchecked(seed * 397 ^ ownerId * 7919));
        Shuffle(anchors, random);
        const int batchSize = 6;
        var spawned = 0;
        var cursor = 0;
        var attempts = 0;
        var maxAttempts = Math.Max(anchors.Count * 4, (targetCount / batchSize + 1) * 12);
        while (spawned < targetCount && attempts < maxAttempts)
        {
            var anchor = anchors[cursor % anchors.Count];
            var jitter = new Vec2(
                ((float)random.NextDouble() - 0.5f) * 0.45f,
                ((float)random.NextDouble() - 0.5f) * 0.45f);
            var unitType = unitTypes[(cursor + ownerId * 3) % unitTypes.Length];
            var batch = Math.Min(batchSize, targetCount - spawned);
            var added = match.SpawnScriptedUnits(ownerId, unitType, batch, anchor + jitter);
            spawned += added;
            cursor++;
            attempts++;
            if (attempts > anchors.Count && added == 0)
            {
                break;
            }
        }

        return spawned;
    }

    public static string[] UnitTypesForRace(MatchCatalog catalog, string raceId)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var preferred = raceId switch
        {
            "earthans" => EarthansUnits,
            "choir" => ChoirUnits,
            "rorgh" => RorghUnits,
            "unwritten" => UnwrittenUnits,
            _ => Array.Empty<string>()
        };
        return preferred.Where(catalog.Units.ContainsKey).ToArray();
    }

    private static List<Vec2> BuildTerritoryAnchors(MatchSimulation match, int ownerId)
    {
        var grid = match.Grid;
        var scenario = match.Scenario;
        var activeStarts = match.Players
            .Select(player => (
                PlayerId: player.Id,
                Start: scenario.GetStart(player.StartSlot).Center))
            .OrderBy(entry => entry.PlayerId)
            .ToArray();
        var anchors = new List<Vec2>();
        var fallback = new List<Vec2>();
        var ownStart = activeStarts.First(entry => entry.PlayerId == ownerId).Start;
        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                if (grid[x, y] is not (TerrainKind.Land or TerrainKind.Bridge))
                {
                    continue;
                }

                var center = new Vec2(x + 0.5f, y + 0.5f);
                fallback.Add(center);
                var nearest = activeStarts[0];
                var nearestDistance = Vec2.DistanceSquared(center, nearest.Start);
                for (var i = 1; i < activeStarts.Length; i++)
                {
                    var distance = Vec2.DistanceSquared(center, activeStarts[i].Start);
                    if (distance < nearestDistance ||
                        (MathF.Abs(distance - nearestDistance) < 0.0001f && activeStarts[i].PlayerId < nearest.PlayerId))
                    {
                        nearest = activeStarts[i];
                        nearestDistance = distance;
                    }
                }

                if (nearest.PlayerId == ownerId)
                {
                    anchors.Add(center);
                }
            }
        }

        if (anchors.Count == 0)
        {
            anchors.AddRange(fallback.OrderBy(cell => Vec2.DistanceSquared(cell, ownStart)));
        }

        return anchors;
    }

    private static void Shuffle<T>(IList<T> values, Random random)
    {
        for (var i = values.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }
}
