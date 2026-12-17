using Vibecraft.Sim;
using Vibecraft.Ai.Belief;

namespace Vibecraft.Ai.Bot;

public sealed record TeamDefenseRequest(int RequesterPlayerId, Vec2 Position, int Tick);

/// <summary>
/// Shared fair coordination board for allied AI players. It only aggregates
/// public map starts, currently visible enemy contacts reported from team
/// observations, and explicit defense calls from teammates.
/// </summary>
public sealed class TeamCoordinator
{
    private readonly Vec2 _defaultAttackGoal;
    private readonly IReadOnlyDictionary<int, Vec2> _teamStartsByPlayer;
    private readonly Dictionary<int, (Vec2 Position, int Tick)> _visibleEnemyBuildings = new();
    private readonly List<BuildSiteClaim> _buildClaims = new();
    private TeamDefenseRequest? _lastDefenseRequest;

    private sealed record BuildSiteClaim(int PlayerId, Vec2 Position, float Radius, int Tick);

    public TeamCoordinator(
        IEnumerable<Vec2> teamStarts,
        IReadOnlyDictionary<int, Vec2> hostileStartsByPlayer,
        IReadOnlyDictionary<int, Vec2>? teamStartsByPlayer = null)
    {
        ArgumentNullException.ThrowIfNull(teamStarts);
        ArgumentNullException.ThrowIfNull(hostileStartsByPlayer);
        var teamArray = teamStarts.ToArray();
        _teamStartsByPlayer = teamStartsByPlayer ??
            teamArray.Select((position, index) => (position, index))
                .ToDictionary(pair => pair.index, pair => pair.position);
        var centroid = teamArray.Length == 0
            ? Vec2.Zero
            : new Vec2(teamArray.Average(position => position.X), teamArray.Average(position => position.Y));
        var focus = hostileStartsByPlayer
            .OrderBy(pair => Vec2.DistanceSquared(pair.Value, centroid))
            .ThenBy(pair => pair.Key)
            .Select(pair => (Vec2?)pair.Value)
            .FirstOrDefault();
        _defaultAttackGoal = focus ?? centroid;
    }

    public Vec2 DefaultAttackGoal => _defaultAttackGoal;

    public void ReportVisibleEnemies(
        int reporterPlayerId,
        IEnumerable<EnemyContact> contacts,
        int tick)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        foreach (var contact in contacts)
        {
            if (contact.IsCurrentlyVisible && contact.IsBuilding)
            {
                if (!_visibleEnemyBuildings.TryGetValue(contact.UnitId, out var existing) ||
                    tick >= existing.Tick)
                {
                    _visibleEnemyBuildings[contact.UnitId] = (contact.LastSeenPosition, tick);
                }
            }
        }
    }

    public Vec2 GetAttackGoal(int tick, Vec2 fallback)
    {
        var freshest = _visibleEnemyBuildings
            .Where(pair => pair.Value.Tick >= tick - 60)
            .OrderByDescending(pair => pair.Value.Tick)
            .ThenBy(pair => pair.Key)
            .Select(pair => (Vec2?)pair.Value.Position)
            .FirstOrDefault();
        return freshest ?? _defaultAttackGoal;
    }

    public bool IsBuildSiteClaimedByOther(int playerId, Vec2 position, float radius, int tick)
    {
        _buildClaims.RemoveAll(claim => claim.Tick < tick - 6000);
        foreach (var claim in _buildClaims)
        {
            if (claim.PlayerId == playerId)
            {
                continue;
            }

            var minDistance = radius + claim.Radius + 0.35f;
            if (Vec2.DistanceSquared(position, claim.Position) < minDistance * minDistance)
            {
                return true;
            }
        }

        foreach (var pair in _teamStartsByPlayer)
        {
            if (pair.Key == playerId)
            {
                continue;
            }

            var minDistance = radius + 2.0f;
            if (Vec2.DistanceSquared(position, pair.Value) < minDistance * minDistance)
            {
                return true;
            }
        }

        return false;
    }

    public bool IsNearOtherTeamStart(int playerId, Vec2 position, float distance)
    {
        var distanceSquared = distance * distance;
        foreach (var pair in _teamStartsByPlayer)
        {
            if (pair.Key != playerId && Vec2.DistanceSquared(position, pair.Value) < distanceSquared)
            {
                return true;
            }
        }

        return false;
    }

    public void ClaimBuildSite(int playerId, Vec2 position, float radius, int tick)
    {
        _buildClaims.RemoveAll(claim => claim.Tick < tick - 6000);
        _buildClaims.Add(new BuildSiteClaim(playerId, position, radius, tick));
    }

    public void RequestDefense(int requesterPlayerId, Vec2 position, int tick)
    {
        _lastDefenseRequest = new TeamDefenseRequest(requesterPlayerId, position, tick);
    }

    public bool TryGetDefenseRequest(
        int viewerPlayerId,
        int tick,
        int maxAgeTicks,
        out TeamDefenseRequest request)
    {
        if (_lastDefenseRequest is not null &&
            _lastDefenseRequest.RequesterPlayerId != viewerPlayerId &&
            _lastDefenseRequest.Tick >= tick - maxAgeTicks)
        {
            request = _lastDefenseRequest;
            return true;
        }

        request = default!;
        return false;
    }
}
