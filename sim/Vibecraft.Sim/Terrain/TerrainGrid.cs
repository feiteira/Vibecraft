namespace Vibecraft.Sim.Terrain;

/// <summary>Rectangular grid of terrain cells.</summary>
public sealed class TerrainGrid
{
    private readonly TerrainKind[] _cells;
    private readonly byte[] _elevation;
    private readonly bool[] _ramps;

    public TerrainGrid(int width, int height, TerrainKind[] cells)
        : this(width, height, cells, null, null)
    {
    }

    public TerrainGrid(int width, int height, TerrainKind[] cells, byte[]? elevation, bool[]? ramps)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
        }

        ArgumentNullException.ThrowIfNull(cells);
        if (cells.Length != width * height)
        {
            throw new ArgumentException(
                $"Cell count {cells.Length} does not match {width}x{height} = {width * height}.",
                nameof(cells));
        }

        if ((elevation is null) != (ramps is null))
        {
            throw new ArgumentException("Elevation and ramp layers must be supplied together.", nameof(elevation));
        }

        if (elevation is not null && (elevation.Length != cells.Length || ramps!.Length != cells.Length))
        {
            throw new ArgumentException("Elevation layer dimensions must match terrain dimensions.", nameof(elevation));
        }

        if (elevation is not null)
        {
            for (var i = 0; i < elevation.Length; i++)
            {
                if (elevation[i] > 3)
                {
                    throw new ArgumentOutOfRangeException(nameof(elevation), "Elevation values must be 0..3.");
                }
            }
        }

        Width = width;
        Height = height;
        _cells = (TerrainKind[])cells.Clone();
        _elevation = elevation is null ? Array.Empty<byte>() : (byte[])elevation.Clone();
        _ramps = ramps is null ? Array.Empty<bool>() : (bool[])ramps.Clone();
    }

    public int Width { get; }

    public int Height { get; }

    public bool HasElevation => _elevation.Length > 0;

    public byte GetElevation(GridPos position) => GetElevation(position.X, position.Y);

    internal byte[] ElevationCells => _elevation;

    public byte GetElevation(int x, int y)
    {
        var index = Index(x, y);
        return _elevation.Length == 0 ? (byte)0 : _elevation[index];
    }

    public bool IsRamp(GridPos position) => IsRamp(position.X, position.Y);

    public bool IsRamp(int x, int y)
    {
        var index = Index(x, y);
        return _ramps.Length > 0 && _ramps[index];
    }

    /// <summary>
    /// Returns true when a unit of the given movement class may move from one cell to an
    /// adjacent cell considering the optional elevation/ramp layer. Air ignores elevation.
    /// </summary>
    public bool CanTraverse(GridPos from, GridPos to, MovementClass movementClass)
    {
        if (!HasElevation)
        {
            return true;
        }

        if (!InBounds(from) || !InBounds(to))
        {
            return false;
        }

        if (movementClass == MovementClass.Air || from == to)
        {
            return true;
        }

        var fromElevation = GetElevation(from);
        var toElevation = GetElevation(to);
        if (fromElevation == toElevation)
        {
            return true;
        }

        return (IsRamp(from) || IsRamp(to)) && Math.Abs(fromElevation - toElevation) == 1;
    }

    public TerrainGrid WithElevation(byte[] elevation, bool[] ramps) =>
        new(Width, Height, _cells, elevation, ramps);

    public static TerrainGrid ApplyElevationAscii(TerrainGrid grid, string text)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var rows = new List<string>();
        using var reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.TrimEnd('\r', ' ', '\t');
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.TrimStart().StartsWith(';'))
            {
                continue;
            }

            rows.Add(trimmed);
        }

        if (rows.Count != grid.Height)
        {
            throw new FormatException(
                $"Elevation map has {rows.Count} rows, expected {grid.Height}.");
        }

        var elevation = new byte[grid.Width * grid.Height];
        var ramps = new bool[grid.Width * grid.Height];
        for (var y = 0; y < grid.Height; y++)
        {
            var row = rows[y];
            if (row.Length != grid.Width)
            {
                throw new FormatException(
                    $"Elevation row {y} has length {row.Length}, expected {grid.Width}.");
            }

            for (var x = 0; x < grid.Width; x++)
            {
                var glyph = row[x];
                byte level;
                var ramp = false;
                switch (glyph)
                {
                    case '.':
                    case '0':
                        level = 0;
                        break;
                    case '^':
                    case '1':
                        level = 1;
                        break;
                    case '2':
                        level = 2;
                        break;
                    case '3':
                        level = 3;
                        break;
                    case 'r':
                        level = 0;
                        ramp = true;
                        break;
                    default:
                        throw new FormatException($"Unknown elevation glyph '{glyph}' at row {y}, column {x}.");
                }

                if ((level > 0 || ramp) && grid[x, y] != TerrainKind.Land)
                {
                    throw new FormatException(
                        $"Elevation/ramp glyph '{glyph}' at ({x},{y}) must sit on land, not {grid[x, y]}.");
                }

                var index = y * grid.Width + x;
                elevation[index] = level;
                ramps[index] = ramp;
            }
        }

        // A ramp glyph bridges its lower adjacent terrace to the next tier. Infer its
        // base level from adjacent non-ramp land cells so a single 'r' glyph works for
        // 0->1, 1->2 and 2->3 transitions without extra map syntax.
        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                var index = y * grid.Width + x;
                if (!ramps[index])
                {
                    continue;
                }

                var lowestNeighbor = (byte)3;
                var found = false;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var nx = x + dx;
                    var ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= grid.Width || ny >= grid.Height)
                    {
                        continue;
                    }

                    var neighborIndex = ny * grid.Width + nx;
                    if (ramps[neighborIndex] || grid[nx, ny] != TerrainKind.Land)
                    {
                        continue;
                    }

                    lowestNeighbor = Math.Min(lowestNeighbor, elevation[neighborIndex]);
                    found = true;
                }

                elevation[index] = found ? lowestNeighbor : (byte)0;
            }
        }

        return grid.WithElevation(elevation, ramps);
    }

    public TerrainKind this[GridPos position] => _cells[Index(position)];

    public TerrainKind this[int x, int y] => _cells[Index(x, y)];

    internal TerrainKind GetCellUnchecked(GridPos position) => _cells[position.Y * Width + position.X];

    internal TerrainKind GetCellByIndex(int index) => _cells[index];

    internal bool CanTraverseIndexes(int fromIndex, int toIndex, MovementClass movementClass)
    {
        if (!HasElevation || movementClass == MovementClass.Air || fromIndex == toIndex)
        {
            return true;
        }

        var fromElevation = _elevation[fromIndex];
        var toElevation = _elevation[toIndex];
        if (fromElevation == toElevation)
        {
            return true;
        }

        return (_ramps[fromIndex] || _ramps[toIndex]) && Math.Abs(fromElevation - toElevation) == 1;
    }

    public bool InBounds(GridPos position) =>
        position.X >= 0 && position.Y >= 0 && position.X < Width && position.Y < Height;

    public bool IsPassable(GridPos position, MovementClass movementClass, MovementTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return InBounds(position) && table.CanEnter(movementClass, this[position]);
    }

    public double GetSpeedMultiplier(GridPos position, MovementClass movementClass, MovementTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!InBounds(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "Position is outside the map.");
        }

        return table.GetSpeedMultiplier(movementClass, this[position]);
    }

    public int Index(GridPos position)
    {
        if (!InBounds(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "Position is outside the map.");
        }

        return Index(position.X, position.Y);
    }

    public int Index(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            throw new ArgumentOutOfRangeException($"({x},{y}) is outside the {Width}x{Height} map.");
        }

        return y * Width + x;
    }

    /// <summary>
    /// Parses simple ASCII terrain. Blank lines and lines starting with ';' are ignored.
    /// Glyphs: '.' land, 'b' bridge, 's' shallow water, 'd' deep water, '#' cliff.
    /// </summary>
    public static TerrainGrid ParseAscii(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var rows = new List<string>();
        using var reader = new StringReader(text);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.TrimEnd('\r', ' ', '\t');
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed.TrimStart().StartsWith(';'))
            {
                continue;
            }

            rows.Add(trimmed);
        }

        if (rows.Count == 0)
        {
            throw new FormatException("Terrain map contains no rows.");
        }

        var width = rows[0].Length;
        if (width == 0)
        {
            throw new FormatException("Terrain map rows must not be empty.");
        }

        var cells = new TerrainKind[width * rows.Count];
        for (var y = 0; y < rows.Count; y++)
        {
            var row = rows[y];
            if (row.Length != width)
            {
                throw new FormatException(
                    $"Row {y} has length {row.Length}, expected {width}. ASCII maps must be rectangular.");
            }

            for (var x = 0; x < width; x++)
            {
                cells[y * width + x] = row[x] switch
                {
                    '.' => TerrainKind.Land,
                    'b' => TerrainKind.Bridge,
                    's' => TerrainKind.ShallowWater,
                    'd' => TerrainKind.DeepWater,
                    '#' => TerrainKind.Cliff,
                    _ => throw new FormatException($"Unknown terrain glyph '{row[x]}' at row {y}, column {x}.")
                };
            }
        }

        return new TerrainGrid(width, rows.Count, cells);
    }

    public static TerrainGrid LoadAsciiFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return ParseAscii(File.ReadAllText(path));
    }
}
