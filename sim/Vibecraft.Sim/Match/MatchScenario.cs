using System.Text.Json;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Sim.Match;

public sealed record WatchtowerDefinition(
    string Id,
    Vec2 Position,
    double Vision,
    float CaptureRadius);

public sealed record DestructibleDefinition(
    string Id,
    Vec2 Position,
    float Radius,
    int MaxHp);

public sealed class MatchScenario
{
    public MatchScenario(
        TerrainGrid grid,
        IEnumerable<StartLocation> starts,
        IEnumerable<ResourceNodeDefinition> nodes,
        string id = "custom",
        string name = "Custom",
        IEnumerable<WatchtowerDefinition>? watchtowers = null,
        IEnumerable<DestructibleDefinition>? destructibles = null)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(nodes);

        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Scenario id must not be empty.", nameof(id));
        }

        Id = id;
        Name = string.IsNullOrWhiteSpace(name) ? id : name;
        Grid = grid;
        var startArray = starts.ToArray();
        var nodeArray = nodes.ToArray();
        if (startArray.Length == 0)
        {
            throw new ArgumentException("A scenario needs at least one start location.", nameof(starts));
        }

        if (nodeArray.Length == 0)
        {
            throw new ArgumentException("A scenario needs at least one resource node.", nameof(nodes));
        }

        if (startArray.Select(start => start.Slot).Distinct().Count() != startArray.Length)
        {
            throw new ArgumentException("Start slot ids must be unique.", nameof(starts));
        }

        foreach (var start in startArray)
        {
            ValidatePoint(start.Center, nameof(starts));
        }

        foreach (var node in nodeArray)
        {
            ValidatePoint(node.Position, nameof(nodes));
            if (node.Amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(nodes), "Resource node amounts must be positive.");
            }
        }

        var watchtowerArray = watchtowers?.ToArray() ?? Array.Empty<WatchtowerDefinition>();
        var destructibleArray = destructibles?.ToArray() ?? Array.Empty<DestructibleDefinition>();
        if (watchtowerArray.Select(tower => tower.Id).Distinct(StringComparer.Ordinal).Count() != watchtowerArray.Length)
        {
            throw new ArgumentException("Watchtower ids must be unique.", nameof(watchtowers));
        }

        if (destructibleArray.Select(destructible => destructible.Id).Distinct(StringComparer.Ordinal).Count() != destructibleArray.Length)
        {
            throw new ArgumentException("Destructible ids must be unique.", nameof(destructibles));
        }

        foreach (var tower in watchtowerArray)
        {
            if (string.IsNullOrWhiteSpace(tower.Id) || !float.IsFinite(tower.Position.X) ||
                !float.IsFinite(tower.Position.Y) || !double.IsFinite(tower.Vision) ||
                tower.Vision <= 0.0 || !float.IsFinite(tower.CaptureRadius) || tower.CaptureRadius <= 0f)
            {
                throw new ArgumentException($"Watchtower '{tower.Id}' has invalid values.", nameof(watchtowers));
            }

            var cell = GridGeometry.CellOf(tower.Position);
            if (!Grid.InBounds(cell) || Grid[cell] != TerrainKind.Land)
            {
                throw new ArgumentException($"Watchtower '{tower.Id}' must sit on land.", nameof(watchtowers));
            }
        }

        foreach (var destructible in destructibleArray)
        {
            if (string.IsNullOrWhiteSpace(destructible.Id) ||
                !float.IsFinite(destructible.Position.X) || !float.IsFinite(destructible.Position.Y) ||
                !float.IsFinite(destructible.Radius) || destructible.Radius <= 0f ||
                destructible.MaxHp <= 0)
            {
                throw new ArgumentException($"Destructible '{destructible.Id}' has invalid values.", nameof(destructibles));
            }

            var cell = GridGeometry.CellOf(destructible.Position);
            if (!Grid.InBounds(cell) || Grid[cell] != TerrainKind.Land)
            {
                throw new ArgumentException($"Destructible '{destructible.Id}' must sit on land.", nameof(destructibles));
            }
        }

        Starts = Array.AsReadOnly(startArray.OrderBy(start => start.Slot).ToArray());
        Nodes = Array.AsReadOnly(nodeArray);
        Watchtowers = Array.AsReadOnly(watchtowerArray);
        Destructibles = Array.AsReadOnly(destructibleArray);
    }

    public string Id { get; }

    public string Name { get; }

    public TerrainGrid Grid { get; }

    public int MaxPlayers => Starts.Count;

    public IReadOnlyList<StartLocation> Starts { get; }

    public IReadOnlyList<ResourceNodeDefinition> Nodes { get; }

    public IReadOnlyList<WatchtowerDefinition> Watchtowers { get; }

    public IReadOnlyList<DestructibleDefinition> Destructibles { get; }

    public StartLocation GetStart(int slot) =>
        Starts.FirstOrDefault(start => start.Slot == slot) ??
        throw new KeyNotFoundException($"Scenario has no start slot {slot}.");

    public static MatchScenario LoadFromFile(string matchPath, string dataRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(matchPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);

        using var stream = File.OpenRead(matchPath);
        using var document = JsonDocument.Parse(stream, new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Match scenario root must be an object.");
        }

        if (!root.TryGetProperty("mapFile", out var mapFileElement) ||
            mapFileElement.ValueKind != JsonValueKind.String)
        {
            throw new FormatException("Match scenario is missing 'mapFile'.");
        }

        var mapFile = mapFileElement.GetString();
        if (string.IsNullOrWhiteSpace(mapFile))
        {
            throw new FormatException("mapFile must not be empty.");
        }

        var id = root.TryGetProperty("id", out var idElement) && idElement.ValueKind == JsonValueKind.String
            ? idElement.GetString() ?? Path.GetFileNameWithoutExtension(matchPath)
            : Path.GetFileNameWithoutExtension(matchPath);
        var name = root.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
            ? nameElement.GetString() ?? id
            : id;

        var mapPath = Path.IsPathRooted(mapFile) ? mapFile : Path.Combine(dataRoot, mapFile);
        var grid = TerrainGrid.LoadAsciiFile(mapPath);
        if (root.TryGetProperty("elevationFile", out var elevationFileElement) &&
            elevationFileElement.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(elevationFileElement.GetString()))
        {
            var elevationFile = elevationFileElement.GetString()!;
            var elevationPath = Path.IsPathRooted(elevationFile)
                ? elevationFile
                : Path.Combine(dataRoot, elevationFile);
            grid = TerrainGrid.ApplyElevationAscii(grid, File.ReadAllText(elevationPath));
        }

        if (!root.TryGetProperty("starts", out var startsElement) || startsElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Match scenario is missing 'starts'.");
        }

        var starts = new List<StartLocation>();
        foreach (var startElement in startsElement.EnumerateArray())
        {
            starts.Add(new StartLocation(
                ReadRequiredInt(startElement, "slot"),
                ReadPosition(startElement, "center")));
        }

        if (!root.TryGetProperty("nodes", out var nodesElement) || nodesElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Match scenario is missing 'nodes'.");
        }

        var nodes = new List<ResourceNodeDefinition>();
        foreach (var nodeElement in nodesElement.EnumerateArray())
        {
            var kindToken = ReadRequiredString(nodeElement, "kind");
            var kind = kindToken switch
            {
                "loam" => ResourceKind.Loam,
                "lumen" => ResourceKind.Lumen,
                _ => throw new FormatException($"Unknown resource node kind '{kindToken}'.")
            };
            nodes.Add(new ResourceNodeDefinition(
                kind,
                ReadPosition(nodeElement, "position"),
                ReadRequiredInt(nodeElement, "amount")));
        }

        var watchtowers = new List<WatchtowerDefinition>();
        if (root.TryGetProperty("watchtowers", out var watchtowersElement) &&
            watchtowersElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var towerElement in watchtowersElement.EnumerateArray())
            {
                watchtowers.Add(new WatchtowerDefinition(
                    ReadRequiredString(towerElement, "id"),
                    ReadPosition(towerElement, "position"),
                    ReadRequiredDouble(towerElement, "vision"),
                    (float)ReadRequiredDouble(towerElement, "captureRadius")));
            }
        }

        var destructibles = new List<DestructibleDefinition>();
        if (root.TryGetProperty("destructibles", out var destructiblesElement) &&
            destructiblesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var destructibleElement in destructiblesElement.EnumerateArray())
            {
                destructibles.Add(new DestructibleDefinition(
                    ReadRequiredString(destructibleElement, "id"),
                    ReadPosition(destructibleElement, "position"),
                    (float)ReadRequiredDouble(destructibleElement, "radius"),
                    ReadRequiredInt(destructibleElement, "hp")));
            }
        }

        return new MatchScenario(grid, starts, nodes, id, name, watchtowers, destructibles);
    }

    public void ValidateTerrestrialConnectivity(MovementTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        foreach (var start in Starts)
        {
            var startCell = GridGeometry.CellOf(start.Center);
            if (!Grid.IsPassable(startCell, MovementClass.Terrestrial, table) ||
                Grid[startCell] != TerrainKind.Land)
            {
                throw new FormatException($"Start slot {start.Slot} is not on land.");
            }
        }

        foreach (var node in Nodes)
        {
            var nodeCell = GridGeometry.CellOf(node.Position);
            if (Grid[nodeCell] != TerrainKind.Land)
            {
                throw new FormatException($"Resource node at {node.Position} is not on land.");
            }
        }

        var origin = GridGeometry.CellOf(Starts[0].Center);
        var reachable = new bool[Grid.Width * Grid.Height];
        var queue = new Queue<GridPos>();
        reachable[Grid.Index(origin)] = true;
        queue.Enqueue(origin);
        var neighbours = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var (dx, dy) in neighbours)
            {
                var next = new GridPos(current.X + dx, current.Y + dy);
                if (!Grid.IsPassable(next, MovementClass.Terrestrial, table) ||
                    !Grid.CanTraverse(current, next, MovementClass.Terrestrial) ||
                    reachable[Grid.Index(next)])
                {
                    continue;
                }

                reachable[Grid.Index(next)] = true;
                queue.Enqueue(next);
            }
        }

        foreach (var start in Starts)
        {
            var cell = GridGeometry.CellOf(start.Center);
            if (!reachable[Grid.Index(cell)])
            {
                throw new FormatException($"Start slot {start.Slot} is not Terrestrial-reachable from slot {Starts[0].Slot}.");
            }
        }

        foreach (var node in Nodes)
        {
            var cell = GridGeometry.CellOf(node.Position);
            if (!reachable[Grid.Index(cell)])
            {
                throw new FormatException($"Resource node at {node.Position} is not Terrestrial-reachable.");
            }
        }
    }

    private static Vec2 ReadPosition(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array ||
            value.GetArrayLength() != 2 ||
            value[0].ValueKind != JsonValueKind.Number || value[1].ValueKind != JsonValueKind.Number)
        {
            throw new FormatException($"Property '{name}' must be an [x, y] position.");
        }

        return new Vec2(value[0].GetSingle(), value[1].GetSingle());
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

    private static string ReadRequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            throw new FormatException($"Missing string property '{name}'.");
        }

        return value.GetString() ?? string.Empty;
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

    private static void ValidatePoint(Vec2 point, string name)
    {
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
        {
            throw new ArgumentException("Positions must be finite.", name);
        }
    }
}
